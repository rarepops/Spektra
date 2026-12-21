using System.Collections.Concurrent;

namespace Spektra.Core;

public sealed record DupesProgress(string Phase, double Fraction, int Done, int Total);

public sealed record NotAnalyzedFile(string Path, string Reason);

/// A file that fingerprinted fine and matched nothing. Duplicate Detective has
/// no use for these; a folder diff is mostly made of them, because "only in
/// this folder" is the commonest kind of difference. Root is whichever scan
/// root the file sits under, so a diff can say which side is missing it.
public sealed record UnpairedFile(string Path, string Root, AuditRow Row, long SizeBytes)
{
    /// A file under another scan root that names the same track, when this one
    /// matched nothing by audio but the track is present over there anyway.
    /// Null when the other side really does not have it.
    ///
    /// Evidence for a folder diff, never for grouping: see TitleTwin for why
    /// the two questions are allowed different answers.
    public string? TwinPath { get; init; }
}

public sealed record DupesGroupReport(
    DuplicateGroup Group, QualityRanking Quality,
    IReadOnlyDictionary<string, AuditRow> Rows, IReadOnlyDictionary<string, long> Sizes,
    long ReclaimableBytes)
{
    /// Confidently the same recording, so a folder diff can ignore it: every
    /// member matched above the high threshold across the full length.
    ///
    /// Similarity, NOT quality. A FLAC and the MP3 made from it are the same
    /// track however far apart they rank, and which to keep is the ordinary
    /// view's question. Keying this off QualityRanking instead would hide
    /// nothing at all in the commonest case, since one side always wins there.
    ///
    /// A Medium group stays visible on purpose: a weak match is exactly what a
    /// person should look at rather than have hidden.
    public bool IsSameTrack => Group.SamenessTier == "High";
}

public sealed record DupesResult(
    IReadOnlyList<DupesGroupReport> Groups, IReadOnlyList<NotAnalyzedFile> NotAnalyzed,
    int FilesScanned, long ReclaimableBytes)
{
    /// Usable files that joined no group. Init-only with an empty default so
    /// every existing construction site and test compiles untouched.
    public IReadOnlyList<UnpairedFile> Unpaired { get; init; } = [];

    /// Pairs of files under different roots that share a name, exactly or
    /// nearly (see SuspectPair.Strength), while no audio group they share
    /// vouches for them: what a folder diff lists as "same name, different
    /// audio". Drawn from every collected file, grouped or not and analyzed
    /// or not, so it is not a view over Unpaired. Init-only with an empty
    /// default, like Unpaired.
    public IReadOnlyList<SuspectPair> Suspects { get; init; } = [];

    /// Every collected file, grouped or not and analyzed or not, in the scan's
    /// path order.
    public IReadOnlyList<ScannedFile> Files { get; init; } = [];

    /// The fingerprint similarity of two files the scan matched, by their
    /// paths in either order; 0 for any pair it did not match. The number each
    /// group's ranking reads to call a tie.
    public Func<string, string, double> Similarity { get; init; } = static (_, _) => 0;
}

/// Flat, stable export row: one per group member, winners first. Lives in Core
/// (not the CLI) so the desktop app's future Duplicates window can reuse the
/// same builder for its own grid/export instead of re-flattening DupesResult.
public sealed record DupesRow(
    int Group, string Label, string SamenessTier, string File, string? Codec,
    double? CutoffKhz, string Bandwidth, string Integrity, long SizeBytes,
    double Sameness, bool FoundByAudio, bool Winner, string QualityConfidence, string QualityReason);

/// The Duplicate Detective engine: enumerate roots, get every file's audit row and
/// fingerprint (cached; one decode covers both when neither is cached), match
/// fingerprints, group, rank quality. View-only by design: nothing here ever
/// touches the files themselves.
public static class DuplicateScan
{
    /// Candidates must be within this much decoded duration of each other; a
    /// radio edit will not pair with the extended mix (spec: stated limit).
    public const double MaxDurationDeltaSeconds = 15.0;

    /// Files shorter than this fingerprint too little to trust; they are
    /// reported as not analyzed rather than silently dropped.
    public const double MinDurationSeconds = 20.0;

    /// Total-corpus-size cutoff, not a per-word cap: at or below this many
    /// usable files, candidate pairs are generated directly (see the comment
    /// at the call site) instead of through FingerprintIndex, because the
    /// naive O(n^2) all-pairs comparison is trivially cheap at this size (the
    /// pair count stays around 2000) so building the index buys nothing.
    /// This value is INDEPENDENT of and unrelated to
    /// FingerprintIndex.MaxPostingFanout (a per-word posting-list length cap
    /// that answers a different question); the two happen to share the
    /// number 64 by coincidence, not by design. Changing either one must not
    /// be assumed to affect the other's justification.
    private const int AllPairsBelow = 64;

    /// One collected file after analysis: its audit row and its fingerprint,
    /// or the reason it has neither.
    private readonly record struct Artifact(AuditEntry? Entry, FingerprintEntry? Fp, string? Error);

    /// A file that analyzed and is long enough to match. Its position in the
    /// usable list is the id every later phase speaks: candidate pairs,
    /// matched pairs and the grouper's identities all index into that list.
    private readonly record struct Usable(AuditTarget Target, AuditEntry Entry, FingerprintEntry Fp);

    public static DupesResult Run(
        FfmpegPaths ffmpeg, IReadOnlyList<string> roots, int jobs,
        AuditCache? cache = null, bool fresh = false,
        IProgress<DupesProgress>? progress = null, CancellationToken ct = default,
        double minDurationSeconds = MinDurationSeconds)
    {
        // CollectTargets enumerates the full path of each root, so a root spelled
        // any other way (relative, forward slashes, "..") is a prefix of none of
        // the files found under it. Normalizing once gives collection, RootOf,
        // FindUnpaired and SuspectPairs.Find one list to agree on.
        roots = [.. roots.Select(Path.GetFullPath)];

        var files = CollectFiles(roots);
        var artifacts = AnalyzeAll(ffmpeg, files, jobs, cache, fresh, progress, ct);
        var (usable, notAnalyzed) = Partition(files, artifacts, minDurationSeconds);
        ct.ThrowIfCancellationRequested();

        var pairs = MatchPairs(usable, Candidates(usable), progress, ct);
        var identities = usable
            .Select(u => new DuplicateGrouper.FileIdentity(u.Target.Path, u.Fp.Artist, u.Fp.Title))
            .ToList();
        var groups = DuplicateGrouper.Group(identities, pairs);

        // Run owns the pair scores rather than BuildReports, so the result hands
        // on the very numbers each group's ranking read to call a tie.
        var simByPair = new Dictionary<(string, string), double>();
        foreach (var (a, b, m) in pairs)
            simByPair[PairKey(usable[a].Target.Path, usable[b].Target.Path)] = m.Similarity;
        var similarity = (string x, string y) => simByPair.GetValueOrDefault(PairKey(x, y));

        var reports = BuildReports(groups, usable, similarity);
        var unpaired = FindUnpaired(usable, groups, roots, files);
        var scanned = ListFiles(files, artifacts, groups, roots);
        var suspects = FindSuspects(scanned, roots);

        return new DupesResult(
            [.. reports.OrderByDescending(r => r.ReclaimableBytes)],
            notAnalyzed, files.Length, reports.Sum(r => r.ReclaimableBytes))
        {
            Unpaired = [.. unpaired.OrderBy(u => u.Path, StringComparer.OrdinalIgnoreCase)],
            Suspects = suspects,
            Files = scanned,
            Similarity = similarity,
        };
    }

    /// Every audio file under the roots, once each and in path order. A file
    /// reachable through two roots, one nested in the other, must not be
    /// analyzed twice: it would pair with itself and read as a duplicate.
    private static AuditTarget[] CollectFiles(IReadOnlyList<string> roots)
    {
        var targets = new Dictionary<string, AuditTarget>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in roots)
            foreach (var t in FolderAudit.CollectTargets(root, recursive: true))
                targets.TryAdd(t.Path, t);
        return [.. targets.Values.OrderBy(t => t.Path, StringComparer.OrdinalIgnoreCase)];
    }

    private static Artifact[] AnalyzeAll(
        FfmpegPaths ffmpeg, AuditTarget[] files, int jobs, AuditCache? cache, bool fresh,
        IProgress<DupesProgress>? progress, CancellationToken ct)
    {
        var artifacts = new Artifact[files.Length];
        var done = 0;
        Parallel.ForEach(
            Partitioner.Create(Enumerable.Range(0, files.Length), EnumerablePartitionerOptions.NoBuffering),
            new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, jobs), CancellationToken = ct },
            i =>
            {
                artifacts[i] = AnalyzeOne(ffmpeg, files[i], cache, fresh, ct);
                var n = Interlocked.Increment(ref done);
                progress?.Report(new DupesProgress("Analyzing", (double)n / files.Length, n, files.Length));
            });
        return artifacts;
    }

    private static (List<Usable> Usable, List<NotAnalyzedFile> NotAnalyzed) Partition(
        AuditTarget[] files, Artifact[] artifacts, double minDurationSeconds)
    {
        var usable = new List<Usable>();
        var notAnalyzed = new List<NotAnalyzedFile>();
        for (var i = 0; i < files.Length; i++)
        {
            var (entry, fp, error) = artifacts[i];
            if (entry is null || fp is null)
                notAnalyzed.Add(new NotAnalyzedFile(files[i].Path, error ?? "analysis incomplete"));
            else if (fp.Fingerprint.DurationSeconds < minDurationSeconds)
                notAnalyzed.Add(new NotAnalyzedFile(files[i].Path, $"shorter than {minDurationSeconds:0} s"));
            else
                usable.Add(new Usable(files[i], entry, fp));
        }
        return (usable, notAnalyzed);
    }

    // The word index is a candidate-generation PRE-FILTER, not a precision
    // gate (FingerprintMatcher's own MinVotes/MidThreshold in MatchPairs is that);
    // it exists so a large library never pays an all-pairs match. Below
    // AllPairsBelow usable files the naive pair count is small enough
    // (<= ~2000 direct matches) that skipping the index costs nothing
    // measurable and avoids a real failure mode: short or low-entropy
    // recordings (brief jingles, sweeps, sub-minute clips) can have so
    // few distinct fingerprint words that two genuine duplicates share
    // fewer than DefaultMinSharedWords of them even though the direct
    // matcher clears MidThreshold comfortably, so the index would silently
    // drop a real match before the matcher ever sees the pair.
    private static IReadOnlyList<(int A, int B)> Candidates(List<Usable> usable)
    {
        if (usable.Count <= AllPairsBelow) return AllPairs(usable.Count);
        var index = new FingerprintIndex();
        foreach (var u in usable)
            index.Add(u.Fp.Fingerprint); // index id == position in `usable`
        return index.CandidatePairs();
    }

    private static List<(int A, int B, FingerprintMatcher.MatchResult Match)> MatchPairs(
        List<Usable> usable, IReadOnlyList<(int A, int B)> candidates,
        IProgress<DupesProgress>? progress, CancellationToken ct)
    {
        var pairs = new List<(int A, int B, FingerprintMatcher.MatchResult Match)>();
        var checked_ = 0;
        foreach (var (a, b) in candidates)
        {
            ct.ThrowIfCancellationRequested();
            var fa = usable[a].Fp.Fingerprint;
            var fb = usable[b].Fp.Fingerprint;
            if (Math.Abs(fa.DurationSeconds - fb.DurationSeconds) <= MaxDurationDeltaSeconds
                && FingerprintMatcher.Match(fa, fb) is { } m
                && m.Similarity >= FingerprintMatcher.MidThreshold)
                pairs.Add((a, b, m));
            checked_++;
            // Throttled, unlike the per-file loop in AnalyzeAll: a pair is cheap, so
            // reporting each one posts a dispatcher message (and two bound
            // property updates) per pair through the UI's Progress<T>, which
            // costs more than the matching. The last pair always reports so the
            // bar lands on full.
            if ((checked_ & 0xFF) == 0 || checked_ == candidates.Count)
                progress?.Report(new DupesProgress(
                    "Matching", (double)checked_ / Math.Max(1, candidates.Count), checked_, candidates.Count));
        }
        return pairs;
    }

    private static List<DupesGroupReport> BuildReports(
        IReadOnlyList<DuplicateGroup> groups, List<Usable> usable,
        Func<string, string, double> similarity)
    {
        var byPath = usable.ToDictionary(u => u.Target.Path, StringComparer.OrdinalIgnoreCase);

        var reports = new List<DupesGroupReport>();
        foreach (var g in groups)
        {
            var rows = g.Members.ToDictionary(
                m => m.Path, m => byPath[m.Path].Entry.Row, StringComparer.OrdinalIgnoreCase);
            var sizes = g.Members.ToDictionary(
                m => m.Path, m => byPath[m.Path].Target.SizeBytes, StringComparer.OrdinalIgnoreCase);
            var ranking = QualityRanker.Rank(
                [.. g.Members.Select(m => (m.Path, rows[m.Path]))],
                similarity);
            var winnerSize = ranking.Winners.Max(w => sizes[w]);
            var reclaimable = sizes.Values.Sum() - winnerSize;
            reports.Add(new DupesGroupReport(g, ranking, rows, sizes, reclaimable));
        }
        return reports;
    }

    private static List<UnpairedFile> FindUnpaired(
        List<Usable> usable, IReadOnlyList<DuplicateGroup> groups,
        IReadOnlyList<string> roots, AuditTarget[] files)
    {
        // Unpaired is a subtraction over what the scan already knows:
        // everything that fingerprinted, minus everything that matched.
        // DuplicateGrouper is deliberately not involved. Its
        // `Where(c => c.Count >= 2)` looks like where these files are lost and
        // is not: `components` is built from `best.Keys`, which only ever gains
        // an index that appeared in an admitted pair, so a file matching
        // nothing never enters the grouper's bookkeeping at all.
        var grouped = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var g in groups)
            foreach (var m in g.Members)
                grouped.Add(m.Path);

        var unpaired = new List<UnpairedFile>();
        foreach (var u in usable)
        {
            var path = u.Target.Path;
            if (grouped.Contains(path)) continue;
            unpaired.Add(new UnpairedFile(path, RootOf(path, roots), u.Entry.Row, u.Target.SizeBytes));
        }

        // Matching nothing by audio is not the same as being absent, and a
        // diff that conflates them buries its own answer: on the owner's
        // library 278 of 319 "only in this folder" files were sitting on the
        // other side under a name that says so. The haystack is every
        // collected file rather than the analyzed ones, because a track too
        // short or too broken to fingerprint is still a track the other folder
        // has.
        var twins = TitleTwin.FindAcrossRoots(
            unpaired.Select(f => (f.Path, f.Root)),
            files.Select(f => (f.Path, Root: RootOf(f.Path, roots))));
        for (var i = 0; i < unpaired.Count; i++)
            if (twins.TryGetValue(unpaired[i].Path, out var twin))
                unpaired[i] = unpaired[i] with { TwinPath = twin };
        return unpaired;
    }

    /// Name twins under different roots that no shared audio group vouches
    /// for. Every collected file takes part, analyzed or not and grouped or
    /// not, because a file too short or too broken to fingerprint can still
    /// hold different audio under a name the other folder has. It is the
    /// haystack FindUnpaired searches for twins, which is what puts every
    /// unpaired file that has a TwinPath into some pair here.
    private static IReadOnlyList<SuspectPair> FindSuspects(
        IReadOnlyList<ScannedFile> files, IReadOnlyList<string> roots)
    {
        // A pair needs a file under each of two roots, so with fewer than two the
        // cross-root name walk can only come back empty: a single-folder scan skips it.
        if (roots.Count < 2) return [];
        return SuspectPairs.Find(files, roots);
    }

    /// Every collected file with what the scan learned of it, whatever the
    /// number of roots: the suspect walk reads it, and so does the result.
    private static ScannedFile[] ListFiles(
        AuditTarget[] files, Artifact[] artifacts,
        IReadOnlyList<DuplicateGroup> groups, IReadOnlyList<string> roots)
    {
        // One id space: DuplicateGrouper numbers every group, High and Medium,
        // from a single counter, so a group's Id names it across the whole
        // result. Any shared group clears a pair, whatever its tier.
        var groupOf = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var g in groups)
            foreach (var m in g.Members)
                groupOf[m.Path] = g.Id;

        // Lengths come from the audit rows, not from `usable`: a file under the
        // fingerprint minimum has a row and no place in the usable list.
        var scanned = new ScannedFile[files.Length];
        for (var i = 0; i < files.Length; i++)
        {
            var path = files[i].Path;
            var row = artifacts[i].Entry?.Row;
            scanned[i] = new ScannedFile(
                path, RootOf(path, roots), groupOf.TryGetValue(path, out var id) ? id : null,
                row?.DurationSeconds)
            {
                Row = row,
                SizeBytes = files[i].SizeBytes,
                MtimeTicks = files[i].MtimeTicks,
            };
        }
        return scanned;
    }

    /// The scan root a path sits under, ignoring case, or "" when it sits
    /// under none. With nested roots the deepest is the honest answer, so the
    /// longest matching root wins. The result is an element of `roots` itself,
    /// never a normalized copy, because SuspectPairs.Find matches it back
    /// against that same list.
    internal static string RootOf(string path, IReadOnlyList<string> roots) =>
        roots.OrderByDescending(r => r.Length)
            .FirstOrDefault(r => path.StartsWith(r, StringComparison.OrdinalIgnoreCase)) ?? "";

    /// Flat export rows, one per member, winners first inside each group.
    public static IReadOnlyList<DupesRow> ToRows(DupesResult result) =>
        [.. result.Groups.SelectMany(g => g.Group.Members
            .OrderByDescending(m => g.Quality.Winners.Contains(m.Path))
            .ThenBy(m => m.Path, StringComparer.OrdinalIgnoreCase)
            .Select(m => new DupesRow(
                g.Group.Id, g.Group.Label, g.Group.SamenessTier, m.Path,
                g.Rows[m.Path].Codec, g.Rows[m.Path].CutoffHz / 1000.0,
                g.Rows[m.Path].Bandwidth, g.Rows[m.Path].Integrity, g.Sizes[m.Path],
                m.Sameness, m.FoundByAudio, g.Quality.Winners.Contains(m.Path),
                g.Quality.Confidence, g.Quality.Reason)))];

    /// Splits results-filter text into lowercase tokens: spaces, commas and
    /// semicolons separate, duplicates collapse.
    public static IReadOnlyList<string> ParseFilterTokens(string? text) =>
        [.. FilterTokens.Split(text)
            .Select(t => t.ToLowerInvariant())
            .Distinct()];

    /// A group stays when EVERY token appears in its label or in some
    /// member's path, case-insensitive; the targets may differ per token, so
    /// "artist 2019" narrows to that artist's groups touching a 2019 folder.
    public static bool GroupMatches(DupesGroupReport report, IReadOnlyCollection<string> tokens) =>
        tokens.All(t =>
            report.Group.Label.Contains(t, StringComparison.OrdinalIgnoreCase)
            || report.Group.Members.Any(m => m.Path.Contains(t, StringComparison.OrdinalIgnoreCase)));

    private static (string, string) PairKey(string x, string y) =>
        string.CompareOrdinal(x, y) <= 0 ? (x, y) : (y, x);

    private static List<(int A, int B)> AllPairs(int n)
    {
        var pairs = new List<(int, int)>(n * (n - 1) / 2);
        for (var a = 0; a < n; a++)
            for (var b = a + 1; b < n; b++)
                pairs.Add((a, b));
        return pairs;
    }

    private static Artifact AnalyzeOne(
        FfmpegPaths ffmpeg, AuditTarget target, AuditCache? cache, bool fresh, CancellationToken ct)
    {
        var entry = fresh ? null : cache?.TryGet(target);
        var fp = fresh ? null : cache?.TryGetFingerprint(target);
        if (entry is not null && fp is not null) return new Artifact(entry, fp, null);
        try
        {
            // Metadata is probed here for the extractor's sample rate and the
            // tag ride-along; AnalyzeFile probes again internally. Two ffprobe
            // runs cost tens of milliseconds against a decode that costs
            // seconds, and only on cache misses.
            var meta = new AnalysisSession(ffmpeg).ReadMetadata(target.Path, ct);
            if (entry is null)
            {
                var extractor = new FingerprintExtractor(meta.SampleRate);
                var result = FolderAudit.AnalyzeFile(ffmpeg, target.Path, ct, chunk => extractor.Feed(chunk));
                if (result.Report.Error is not null)
                    return new Artifact(null, null, result.Report.Error);
                entry = new AuditEntry(target, result.ToRow(), result.HasProblem, FromCache: false);
                if (result.IntegrityError is null)
                    cache?.Put(target, entry.Row, entry.HasProblem);
                fp = StoreFingerprint(cache, target, extractor.Finish(), meta);
            }
            else
            {
                var print = new DecodedFingerprintSource(ffmpeg).Extract(target.Path, meta, ct);
                fp = StoreFingerprint(cache, target, print, meta);
            }
            return new Artifact(entry, fp, null);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) when (ex is AudioDecodeException { LaunchFailed: false } or IOException or InvalidOperationException)
        {
            // An ffmpeg or ffprobe that cannot start stops the scan instead. Listing
            // every file as not analyzed would leave an empty result, which reads as
            // "no duplicates"; what is finished is cached, so a re-run goes on.
            return new Artifact(null, null, ex.Message);
        }
    }

    private static FingerprintEntry StoreFingerprint(
        AuditCache? cache, AuditTarget target, Fingerprint fp, AudioMetadata meta)
    {
        cache?.PutFingerprint(fp: fp, target: target,
            durationSeconds: fp.DurationSeconds, artist: meta.Artist, title: meta.Title);
        return new FingerprintEntry(fp, fp.DurationSeconds, meta.Artist, meta.Title);
    }
}
