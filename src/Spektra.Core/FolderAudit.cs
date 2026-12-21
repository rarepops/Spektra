using System.Collections.Concurrent;

namespace Spektra.Core;

/// A file selected for audit, with the identity fields the cache keys on.
public sealed record AuditTarget(string Path, long SizeBytes, long MtimeTicks);

/// One audited file: the flat report row plus identity and provenance.
public sealed record AuditEntry(AuditTarget Target, AuditRow Row, bool HasProblem, bool FromCache);

/// One file offered to an analysis run: the target plus whether a verdict
/// is already known. The caller decides WHICH files to offer (a checked
/// set, one right-clicked file, one folder's subtree); SelectWorklist
/// decides which of those actually need work.
public sealed record WorklistCandidate(AuditTarget Target, bool IsAnalyzed);

/// One file's combined bandwidth + integrity audit.
public sealed record AuditResult(FileReport Report, IntegrityReport? Integrity, string? IntegrityError)
{
    public AuditRow ToRow() => Reporting.ToAuditRow(Report, Integrity, IntegrityError);

    /// True when the file warrants attention: unreadable, upsampled, corrupt,
    /// a lossy codec under a lossless-only file name (an mp3 renamed .flac,
    /// whatever its bandwidth reads), or a transcode (a Lossy verdict counts
    /// only when TranscodeCheck says the wall does not belong there - lossy
    /// content in a lossless container, or an mp3/aac far below its bitrate's
    /// expected cutoff).
    public bool HasProblem =>
        FolderAudit.IsProblem(
            Report.Error,
            Report.Path,
            Report.Verdict?.Kind is VerdictKind.Upsampled,
            Report.Verdict?.Kind is VerdictKind.Mixed,
            Report.Verdict?.Kind is VerdictKind.Lossy,
            Report.Metadata?.Codec, Report.Metadata?.BitRateBps,
            Report.Metadata?.Channels, Report.Verdict?.CutoffHz,
            IntegrityError is not null || Integrity?.Status == IntegrityStatus.Corrupt);
}

/// How bad a single audited row is, low to high. Drives the grid's
/// severity filter and the tree marker colors.
public enum RowSeverity { Clean = 0, Suspect = 1, Problem = 2 }

/// How a folder worklist is scheduled for analysis. FolderOrder follows the
/// browse tree top to bottom; the size orders trade that for quicker early
/// results (smallest) or a faster-settling time estimate (largest).
public enum AnalysisOrder { FolderOrder = 0, SmallestFirst = 1, LargestFirst = 2 }

/// The combined bandwidth + integrity audit over a folder's files (see Run).
public static class FolderAudit
{
    public static RowSeverity Severity(AuditEntry entry) =>
        entry.HasProblem ? RowSeverity.Problem
        : entry.Row.Integrity is "Suspect" || IsSuspectBandwidth(entry.Row)
            ? RowSeverity.Suspect
            : RowSeverity.Clean;

    /// Severity from a bare row, for exports that carry AuditRow without the
    /// entry. Shares the problem rule with AuditResult.HasProblem through
    /// IsProblem, then adds the Suspect tier the entry-based Severity also does.
    public static RowSeverity RowSeverityOf(AuditRow row)
    {
        var problem = IsProblem(
            row.Error,
            row.File,
            row.Bandwidth is "Upsampled",
            row.Bandwidth is "Mixed",
            row.Bandwidth is "Lossy",
            row.Codec, row.BitrateBps, row.Channels, row.CutoffHz,
            row.Integrity is "Corrupt" or "Error");
        return problem ? RowSeverity.Problem
            : row.Integrity is "Suspect" || IsSuspectBandwidth(row)
                ? RowSeverity.Suspect
                : RowSeverity.Clean;
    }

    /// The single problem rule, over the primitives both the rich AuditResult
    /// and the flattened AuditRow can supply (see HasProblem and RowSeverityOf).
    /// A new problem dimension is a new parameter here, which the compiler then
    /// forces both callers to fill, so the two can no longer silently drift.
    internal static bool IsProblem(
        string? error, string? fileName, bool upsampled, bool mixed, bool lossy,
        string? codec, long? bitRateBps, int? channels, double? cutoffHz,
        bool integrityBad) =>
        error is not null
        || upsampled
        || mixed
        || (lossy && TranscodeCheck.IsSuspectLossy(codec, bitRateBps, channels, cutoffHz))
        || TranscodeCheck.IsLossyUnderLosslessName(fileName, codec)
        || integrityBad;

    // A Suspicious verdict colors the row yellow, unless it is an honest
    // lossy file's own high-bitrate wall (nothing a listener can act on).
    private static bool IsSuspectBandwidth(AuditRow row) =>
        row.Bandwidth is "Suspicious"
        && !TranscodeCheck.IsHonestHighCutoff(row.Codec, row.CutoffHz);

    /// Enumerates a folder's audio files with the size/mtime identity the
    /// cache keys on, taken straight off the walk (no extra stat per file).
    /// The folder is canonicalized first:
    /// enumeration echoes the argument's spelling into every path, and the
    /// cache keys on that path verbatim, so a forward-slash or relative
    /// spelling would write keys the canonical spelling never hits again.
    public static AuditTarget[] CollectTargets(string folder, bool recursive = true) =>
        BandwidthReport.FindAudioFileInfos(Path.GetFullPath(folder), recursive)
            .Select(info => new AuditTarget(info.FullName, info.Length, info.LastWriteTimeUtc.Ticks))
            .ToArray();

    /// Bandwidth + integrity for one file, sharing a single decode: the mono
    /// stream is teed through the spectrogram engine (bandwidth verdict) and the
    /// silence scan (dropouts + truncation) at once, so only the separate
    /// error-count pass decodes a second time (two decodes total, not three).
    /// The optional chunkObserver sees every decoded mono chunk before column
    /// merging; the dupes scan feeds its fingerprint extractor through it,
    /// keeping bandwidth, integrity, and fingerprint on ONE decode.
    /// A file that cannot be read is a result with an error. An ffmpeg or ffprobe
    /// that cannot start says nothing about the file and throws: Run makes it that
    /// file's error row, the dupes scan stops at it.
    public static AuditResult AnalyzeFile(
        FfmpegPaths ffmpeg, string path, CancellationToken ct = default, Action<float[]>? chunkObserver = null)
    {
        var session = new AnalysisSession(ffmpeg);
        AudioMetadata meta;
        List<float[]> columns;
        IReadOnlyList<DropoutRegion> dropouts;
        long decodedSamples;
        try
        {
            meta = session.ReadMetadata(path, ct);
            var settings = new SpectrogramSettings(WindowSize: 2048);
            (columns, dropouts, decodedSamples) =
                session.AnalyzeColumnsWithSilence(path, meta, settings, ct, chunkObserver);
        }
        catch (Exception ex) when (ex is AudioDecodeException { LaunchFailed: false } or IOException or InvalidOperationException)
        {
            // ffprobe or the decode failed: no verdict and no samples to judge, so
            // this is an error row and (as before) integrity is skipped.
            return new AuditResult(new FileReport(path, null, null, ex.Message), null, null);
        }

        var report = new FileReport(path, meta, ProvenanceScan.Analyze(columns, meta), null);

        IntegrityReport? integrity = null;
        string? integrityError = null;
        try { integrity = new IntegrityScanner(ffmpeg).CheckPreDecoded(path, meta, dropouts, decodedSamples, ct); }
        catch (Exception ex) when (ex is AudioDecodeException { LaunchFailed: false } or IOException) { integrityError = ex.Message; }

        return new AuditResult(report, integrity, integrityError);
    }

    /// Filters candidates down to the files an analysis run must actually do.
    /// A file with a known verdict is skipped unless `fresh` forces a re-run.
    /// Input order is preserved, because OrderWorklist's FolderOrder relies on
    /// the caller's (tree) order surviving this step.
    public static IReadOnlyList<AuditTarget> SelectWorklist(
        IEnumerable<WorklistCandidate> candidates, bool fresh) =>
        [.. candidates.Where(c => fresh || !c.IsAnalyzed).Select(c => c.Target)];

    /// Order a worklist for analysis. FolderOrder keeps the given (tree)
    /// order; the size orders are stable, so equal-size files keep their
    /// tree order. Scheduling only: the result set is identical either way.
    public static IReadOnlyList<AuditTarget> OrderWorklist(
        IReadOnlyList<AuditTarget> worklist, AnalysisOrder order) => order switch
        {
            AnalysisOrder.SmallestFirst => [.. worklist.OrderBy(t => t.SizeBytes)],
            AnalysisOrder.LargestFirst => [.. worklist.OrderByDescending(t => t.SizeBytes)],
            _ => worklist,
        };

    /// Read-only positional cache lookup for a tree drop: one slot per target,
    /// the cached entry on a hit and null on a miss/stale/null-cache. Never
    /// runs ffmpeg, so the drop paints known verdicts instantly.
    public static AuditEntry?[] HydrateFromCache(
        AuditCache? cache, IReadOnlyList<AuditTarget> targets)
    {
        var entries = new AuditEntry?[targets.Count];
        if (cache is null)
            return entries;
        for (var i = 0; i < targets.Count; i++)
            entries[i] = cache.TryGet(targets[i]);
        return entries;
    }

    /// Runs the combined bandwidth + integrity audit over the targets, in
    /// parallel (bounded by `jobs`), returning entries in input order.
    /// Cache hits (unless `fresh`) replay first, in input order, without
    /// touching ffmpeg; misses START in input order too (completion jitters
    /// within a jobs-wide window), so an OrderWorklist schedule is visible
    /// live. Each miss is upserted into the cache the moment it finishes,
    /// so cancel/crash keeps completed work. Error rows are never cached
    /// (a transient failure must not stick).
    /// `progress` receives every entry once. Cancellation throws
    /// OperationCanceledException. Shared by the CLI `audit` verb, the GUI
    /// report export, and the GUI folder tab.
    public static AuditEntry[] Run(
        FfmpegPaths ffmpeg, IReadOnlyList<AuditTarget> targets, int jobs,
        AuditCache? cache = null, bool fresh = false,
        IProgress<AuditEntry>? progress = null, CancellationToken ct = default)
    {
        var entries = new AuditEntry?[targets.Count];
        var missing = new List<int>();
        for (var i = 0; i < targets.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var hit = fresh ? null : cache?.TryGet(targets[i]);
            if (hit is not null)
            {
                entries[i] = hit;
                progress?.Report(hit);
            }
            else missing.Add(i);
        }

        // One index at a time, in order (NoBuffering): Parallel.For's range
        // partitioner would hand each worker its own contiguous chunk of
        // the list, scattering the start points across the whole worklist
        // and erasing whatever order the caller scheduled. The per-item
        // lock is noise next to a per-file ffmpeg run.
        Parallel.ForEach(
            Partitioner.Create(Enumerable.Range(0, missing.Count), EnumerablePartitionerOptions.NoBuffering),
            new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, jobs), CancellationToken = ct },
            k =>
            {
                var i = missing[k];
                var target = targets[i];
                AuditResult result;
                try { result = AnalyzeFile(ffmpeg, target.Path, ct); }
                catch (AudioDecodeException ex)
                {
                    // ffmpeg or ffprobe could not start. An error row like any other
                    // (so never cached), and one failed launch does not end a long run.
                    result = new AuditResult(new FileReport(target.Path, null, null, ex.Message), null, null);
                }
                var entry = new AuditEntry(target, result.ToRow(), result.HasProblem, FromCache: false);
                if (result.Report.Error is null && result.IntegrityError is null)
                    cache?.Put(target, entry.Row, entry.HasProblem);
                entries[i] = entry;
                progress?.Report(entry);
            });

        return entries.Select(e => e!).ToArray();
    }
}
