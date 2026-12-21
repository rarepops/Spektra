using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Spektra.Core;

/// Persistent audit-result cache (SQLite, WAL). Disposable data: safe to
/// delete at any time, never a source of truth. Entries are valid only when
/// path, size, mtime, and AnalysisVersion all match.
public sealed class AuditCache : IDisposable
{
    /// Bump whenever verdict or integrity analysis changes so stale rows
    /// re-analyze (see the release checklist in CONTRIBUTING.md).
    /// 2: transcode-based problem semantics + the Channels row field.
    /// 3: integrity false-positive hardening (no bits_left counting, stray
    ///    errors are Suspect, no truncation verdict on estimated durations).
    /// 4: silent gaps are informational and no longer raise Suspect.
    /// 5: zero-allocation radix-2 FFT (dB values shift by <~0.001 dB;
    ///    re-analyze once as insurance, no verdict is expected to change).
    /// 6: decode errors counted with default ffmpeg detection only; the
    ///    +crccheck+buffer flags marked whole libraries of quirky-encoder
    ///    mp3s (bits_left padding, bogus frame CRCs) Corrupt though they
    ///    decode clean.
    /// 7: high-cutoff suspicion zone: a sharp wall at or above 20 kHz reads
    ///    Suspicious (was full-band Lossless at 44.1 kHz, accusatory Lossy
    ///    elsewhere), so cached Bandwidth verdicts and cutoffs change.
    /// 8: ProvenanceScan replaces the whole-file cutoff read, so a compilation
    ///    hiding a transcoded segment now yields Mixed where it previously
    ///    cached as clean.
    /// 9: real-input FFT plus 10*log10(power) in place of 20*log10(sqrt).
    ///    Broadband dB values shift by ~1e-4, near-null bins of a tone by a few
    ///    tenths (different summation order through a cancellation); every
    ///    fixture's verdict was checked identical across the two paths, so this
    ///    is the same insurance bump as 5.
    public const int AnalysisVersion = 9;

    /// Bump whenever FingerprintExtractor's bits change shape or meaning, so
    /// stale fingerprints re-extract. Independent of AnalysisVersion: verdict
    /// bumps must not throw fingerprints away, nor the reverse.
    public const int FingerprintVersion = 1;

    /// Bump whenever TrackIds.FromTags reads tags differently, so cached IDs are read again.
    /// Independent of AnalysisVersion and FingerprintVersion.
    public const int TrackIdsVersion = 1;

    // DoNotVerify: without it GetFolderPath answers "" for a folder that does not
    // exist, which ~/.config often does not (a container, a server, a new user).
    // The path was relative then, and the cache landed in whatever folder the tool
    // ran from. Open creates the folder.
    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "Spektra", "audit-cache.db");

    private readonly SqliteConnection _db;
    private readonly object _gate = new();

    private AuditCache(SqliteConnection db) => _db = db;

    /// Opens (creating schema as needed). A corrupt database is deleted and
    /// recreated once; a second failure propagates so callers can fall back
    /// to running uncached. Only true corruption recreates: BUSY/IOERR/FULL
    /// and friends propagate, so a second running instance or a flaky disk
    /// cannot wipe a healthy cache.
    public static AuditCache Open(string dbPath)
    {
        var dir = Path.GetDirectoryName(dbPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        try
        {
            return OpenOnce(dbPath);
        }
        catch (SqliteException e) when (IsCorruptionError(e))
        {
            foreach (var f in new[] { dbPath, dbPath + "-wal", dbPath + "-shm" })
                if (File.Exists(f)) File.Delete(f);
            return OpenOnce(dbPath);
        }
    }

    /// Opens the cache, or returns null with the failure reason when it cannot
    /// be opened (a locked or unusable db). Only OutOfMemoryException is left to
    /// propagate; every caller falls back to running uncached, so this collapses
    /// the try/Open/catch block repeated across the CLI verbs and tool windows.
    public static AuditCache? TryOpen(out string? error) => TryOpen(DefaultPath, out error);

    public static AuditCache? TryOpen(string dbPath, out string? error)
    {
        try
        {
            error = null;
            return Open(dbPath);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            error = ex.Message;
            return null;
        }
    }

    /// SQLITE_CORRUPT (11) and SQLITE_NOTADB (26): the file itself is bad and
    /// a rebuild helps. Pure; unit-tested.
    public static bool IsCorruptionError(SqliteException e) =>
        e.SqliteErrorCode is 11 or 26;

    private static AuditCache OpenOnce(string dbPath)
    {
        // Pooling=False: pooled handles keep the file locked after Dispose,
        // which breaks corrupt-db recreation and temp cleanup.
        //
        // synchronous=NORMAL is worth ~30x on every write: at the default FULL,
        // each Put commits with a disk flush (measured ~1.5 ms per row, so a
        // 10k-file audit spends ~15 s in fsync alone). Under WAL, NORMAL risks
        // only the last transactions on a power cut, never corruption, and this
        // cache is disposable by design (see the class comment), so the worst
        // case is re-analyzing a handful of files. Unlike journal_mode,
        // synchronous is per-connection and NOT persisted in the file, so it
        // has to be set here on every open, not once at creation.
        var db = new SqliteConnection($"Data Source={dbPath};Pooling=False");
        try
        {
            db.Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = """
                PRAGMA journal_mode=WAL;
                PRAGMA synchronous=NORMAL;
                CREATE TABLE IF NOT EXISTS files(
                    path TEXT PRIMARY KEY,
                    size INTEGER NOT NULL,
                    mtime_ticks INTEGER NOT NULL,
                    analysis_version INTEGER NOT NULL,
                    has_problem INTEGER NOT NULL,
                    row_json TEXT NOT NULL);
                CREATE TABLE IF NOT EXISTS fingerprints(
                    path TEXT PRIMARY KEY,
                    size INTEGER NOT NULL,
                    mtime_ticks INTEGER NOT NULL,
                    fp_version INTEGER NOT NULL,
                    duration_s REAL NOT NULL,
                    artist TEXT NULL,
                    title TEXT NULL,
                    fp BLOB NOT NULL);
                CREATE TABLE IF NOT EXISTS track_ids(
                    path TEXT PRIMARY KEY,
                    size INTEGER NOT NULL,
                    mtime_ticks INTEGER NOT NULL,
                    ids_version INTEGER NOT NULL,
                    spotify_id TEXT NULL,
                    isrc TEXT NULL);
                """;
            cmd.ExecuteNonQuery();
            return new AuditCache(db);
        }
        catch
        {
            db.Dispose();
            throw;
        }
    }

    /// This connection's `synchronous` setting: 0 OFF, 1 NORMAL, 2 FULL.
    /// Public because the value is a deliberate durability trade (see OpenOnce)
    /// rather than an implementation detail, and because losing it is invisible:
    /// every test still passes, writes just get ~30x slower.
    public int SynchronousMode()
    {
        lock (_gate)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "PRAGMA synchronous";
            return Convert.ToInt32(cmd.ExecuteScalar());
        }
    }

    public AuditEntry? TryGet(AuditTarget target)
    {
        lock (_gate)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = """
                SELECT size, mtime_ticks, analysis_version, row_json
                FROM files WHERE path = $path
                """;
            cmd.Parameters.AddWithValue("$path", target.Path);
            using var r = cmd.ExecuteReader();
            if (!r.Read()) return null;
            if (r.GetInt64(0) != target.SizeBytes
                || r.GetInt64(1) != target.MtimeTicks
                || r.GetInt32(2) != AnalysisVersion)
                return null;
            AuditRow? row;
            try
            {
                row = JsonSerializer.Deserialize<AuditRow>(r.GetString(3));
            }
            catch (JsonException)
            {
                return null; // corrupt row_json: treat as a miss so the file re-analyzes
            }
            // The problem flag is derived on read, not taken from has_problem, so
            // a problem-rule change over facts the row already holds reaches
            // cached rows without re-analysis. Put still writes has_problem
            // because older builds sharing this file read it.
            return row is null ? null
                : new AuditEntry(target, row, FolderAudit.RowSeverityOf(row) == RowSeverity.Problem, FromCache: true);
        }
    }

    public void Put(AuditTarget target, AuditRow row, bool hasProblem)
    {
        lock (_gate)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = """
                INSERT INTO files(path, size, mtime_ticks, analysis_version, has_problem, row_json)
                VALUES($path, $size, $mtime, $ver, $prob, $json)
                ON CONFLICT(path) DO UPDATE SET
                    size = $size, mtime_ticks = $mtime, analysis_version = $ver,
                    has_problem = $prob, row_json = $json
                """;
            cmd.Parameters.AddWithValue("$path", target.Path);
            cmd.Parameters.AddWithValue("$size", target.SizeBytes);
            cmd.Parameters.AddWithValue("$mtime", target.MtimeTicks);
            cmd.Parameters.AddWithValue("$ver", AnalysisVersion);
            cmd.Parameters.AddWithValue("$prob", hasProblem ? 1 : 0);
            cmd.Parameters.AddWithValue("$json", JsonSerializer.Serialize(row));
            cmd.ExecuteNonQuery();
        }
    }

    public FingerprintEntry? TryGetFingerprint(AuditTarget target)
    {
        lock (_gate)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = """
                SELECT size, mtime_ticks, fp_version, duration_s, artist, title, fp
                FROM fingerprints WHERE path = $path
                """;
            cmd.Parameters.AddWithValue("$path", target.Path);
            using var r = cmd.ExecuteReader();
            if (!r.Read()) return null;
            if (r.GetInt64(0) != target.SizeBytes
                || r.GetInt64(1) != target.MtimeTicks
                || r.GetInt32(2) != FingerprintVersion)
                return null;
            var fp = Fingerprint.FromBlob((byte[])r[6]);
            return fp is null ? null : new FingerprintEntry(
                fp, r.GetDouble(3),
                r.IsDBNull(4) ? null : r.GetString(4),
                r.IsDBNull(5) ? null : r.GetString(5));
        }
    }

    public void PutFingerprint(
        AuditTarget target, Fingerprint fp, double durationSeconds, string? artist, string? title)
    {
        lock (_gate)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = """
                INSERT INTO fingerprints(path, size, mtime_ticks, fp_version, duration_s, artist, title, fp)
                VALUES($path, $size, $mtime, $ver, $dur, $artist, $title, $fp)
                ON CONFLICT(path) DO UPDATE SET
                    size = $size, mtime_ticks = $mtime, fp_version = $ver,
                    duration_s = $dur, artist = $artist, title = $title, fp = $fp
                """;
            cmd.Parameters.AddWithValue("$path", target.Path);
            cmd.Parameters.AddWithValue("$size", target.SizeBytes);
            cmd.Parameters.AddWithValue("$mtime", target.MtimeTicks);
            cmd.Parameters.AddWithValue("$ver", FingerprintVersion);
            cmd.Parameters.AddWithValue("$dur", durationSeconds);
            cmd.Parameters.AddWithValue("$artist", (object?)artist ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$title", (object?)title ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$fp", fp.ToBlob());
            cmd.ExecuteNonQuery();
        }
    }

    /// The IDs cached for exactly this file (path, size, modified time) at TrackIdsVersion, or null
    /// when there are none cached. A file known to carry no ID gives TrackIds.None, never null.
    public TrackIds? TryGetTrackIds(AuditTarget target)
    {
        lock (_gate)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = """
                SELECT size, mtime_ticks, ids_version, spotify_id, isrc
                FROM track_ids WHERE path = $path
                """;
            cmd.Parameters.AddWithValue("$path", target.Path);
            using var r = cmd.ExecuteReader();
            if (!r.Read()) return null;
            if (r.GetInt64(0) != target.SizeBytes
                || r.GetInt64(1) != target.MtimeTicks
                || r.GetInt32(2) != TrackIdsVersion)
                return null;
            return new TrackIds(
                r.IsDBNull(3) ? null : r.GetString(3),
                r.IsDBNull(4) ? null : r.GetString(4));
        }
    }

    public void PutTrackIds(AuditTarget target, TrackIds ids)
    {
        lock (_gate)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = """
                INSERT INTO track_ids(path, size, mtime_ticks, ids_version, spotify_id, isrc)
                VALUES($path, $size, $mtime, $ver, $spotify, $isrc)
                ON CONFLICT(path) DO UPDATE SET
                    size = $size, mtime_ticks = $mtime, ids_version = $ver,
                    spotify_id = $spotify, isrc = $isrc
                """;
            cmd.Parameters.AddWithValue("$path", target.Path);
            cmd.Parameters.AddWithValue("$size", target.SizeBytes);
            cmd.Parameters.AddWithValue("$mtime", target.MtimeTicks);
            cmd.Parameters.AddWithValue("$ver", TrackIdsVersion);
            cmd.Parameters.AddWithValue("$spotify", (object?)ids.SpotifyId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$isrc", (object?)ids.Isrc ?? DBNull.Value);
            cmd.ExecuteNonQuery();
        }
    }

    /// Deletes rows for files under `folder` that no longer exist there
    /// (`livePaths` is the current enumeration). Rows for other folders are
    /// untouched, so entries for unmounted drives survive. Call only after a
    /// completed (not cancelled) enumeration of the folder's live files.
    public void PruneFolder(string folder, IReadOnlyCollection<string> livePaths)
    {
        var live = new HashSet<string>(livePaths, StringComparer.OrdinalIgnoreCase);
        lock (_gate)
        {
            // One transaction for all three tables. A per-row DELETE commits (and
            // flushes) on its own, measured at ~1.5 ms per row, so 2500 stale
            // rows took 3.7 s, paid inside the folder walk on every tab open
            // and every Refresh. Batching is safe here in a way batching Put is
            // not: this is one bulk pass, not N independent workers whose
            // finished results must survive a cancel.
            using var txn = _db.BeginTransaction();
            PruneTable("files", folder, live, txn);
            PruneTable("fingerprints", folder, live, txn);
            PruneTable("track_ids", folder, live, txn);
            txn.Commit();
        }
    }

    private void PruneTable(string table, string folder, HashSet<string> live, SqliteTransaction txn)
    {
        var stale = new List<string>();
        using (var select = _db.CreateCommand())
        {
            select.Transaction = txn;
            select.CommandText = $"SELECT path FROM {table}";
            using var r = select.ExecuteReader();
            while (r.Read())
            {
                var p = r.GetString(0);
                if (PathScope.IsUnder(p, folder) && !live.Contains(p))
                    stale.Add(p);
            }
        }
        if (stale.Count == 0) return;

        using var delete = _db.CreateCommand();
        delete.Transaction = txn;
        delete.CommandText = $"DELETE FROM {table} WHERE path = $path";
        var param = delete.Parameters.Add("$path", SqliteType.Text);
        foreach (var p in stale)
        {
            param.Value = p;
            delete.ExecuteNonQuery();
        }
    }

    public void Dispose() => _db.Dispose();
}

/// One cached fingerprint with the display metadata that rides along with it
/// (tags are seasoning for labels and confidence, never grouping authority).
public sealed record FingerprintEntry(
    Fingerprint Fingerprint, double DurationSeconds, string? Artist, string? Title);
