using Spektra.Core;

namespace Spektra.Tests;

public sealed class FolderAuditTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("spektra-fa").FullName;
    private string DbPath => Path.Combine(_dir, "cache.db");

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static readonly string Fixtures = Path.Combine(AppContext.BaseDirectory, "fixtures");
    private static readonly FfmpegPaths Ff = FfmpegLocator.Locate([])!;
    private static string P(string file) => Path.Combine(Fixtures, file);

    /// Synchronous, thread-safe progress collector (Progress<T> would marshal
    /// through a sync context and race the assertion).
    private sealed class Collector : IProgress<AuditEntry>
    {
        public readonly List<AuditEntry> Seen = [];
        public void Report(AuditEntry value) { lock (Seen) Seen.Add(value); }
    }

    private static AuditTarget T(string file) => TargetAt(P(file));

    private static AuditTarget TargetAt(string path)
    {
        var info = new FileInfo(path);
        return new AuditTarget(info.FullName, info.Length, info.LastWriteTimeUtc.Ticks);
    }

    /// sine-1khz.mp3 copied into a fresh temp folder as renamed.flac: an mp3
    /// whose name promises lossless audio. The caller deletes the folder.
    private static string RenamedMp3Copy()
    {
        var path = Path.Combine(Directory.CreateTempSubdirectory("spektra-renamed").FullName, "renamed.flac");
        File.Copy(P("sine-1khz.mp3"), path);
        return path;
    }

    [Test]
    public async Task Run_KeepsInputOrder_DespiteParallelism()
    {
        AuditTarget[] targets = [T("sine-1khz.mp3"), T("chirp.wav"), T("noise.wav"), T("sine-1khz.flac")];
        var entries = FolderAudit.Run(Ff, targets, jobs: 4);
        await Assert.That(entries.Length).IsEqualTo(targets.Length);
        for (var i = 0; i < targets.Length; i++)
        {
            await Assert.That(entries[i].Target.Path).IsEqualTo(targets[i].Path);
            await Assert.That(entries[i].FromCache).IsFalse();
        }
    }

    [Test]
    public async Task Run_UnreadableFile_YieldsErrorRow_AndProblem_AndIsNotCached()
    {
        using var cache = AuditCache.Open(DbPath);
        var target = T("notaudio.txt");
        var entries = FolderAudit.Run(Ff, [target], jobs: 1, cache);
        await Assert.That(entries[0].Row.Error).IsNotNull();
        await Assert.That(entries[0].HasProblem).IsTrue();
        await Assert.That(cache.TryGet(target)).IsNull(); // error rows are never cached
    }

    [Test]
    public async Task Run_AnFfmpegThatCannotStart_YieldsErrorRow_AndIsNotCached()
    {
        using var cache = AuditCache.Open(DbPath);
        var target = T("chirp.wav");
        var entries = FolderAudit.Run(
            Ff with { FfmpegPath = TestAudio.Missing.FfmpegPath }, [target], jobs: 1, cache);
        await Assert.That(entries[0].Row.Error!).StartsWith("Could not start ffmpeg: ");
        await Assert.That(cache.TryGet(target)).IsNull();
    }

    [Test]
    public async Task HasProblem_TranscodeIsProblem_HonestLossyIsNot()
    {
        // A lossy wall inside a lossless container is a transcode.
        var transcode = FolderAudit.AnalyzeFile(Ff, P("transcode.flac"));
        await Assert.That(transcode.HasProblem).IsTrue();

        // The same wall in the mp3 it came from is just an mp3 being an mp3.
        var honest = FolderAudit.AnalyzeFile(Ff, P("chirp-mp3-64.mp3"));
        await Assert.That(honest.Report.Verdict?.Kind).IsEqualTo(VerdictKind.Lossy);
        await Assert.That(honest.HasProblem).IsFalse();

        var clean = FolderAudit.AnalyzeFile(Ff, P("chirp.wav"));
        await Assert.That(clean.HasProblem).IsFalse();
        await Assert.That(clean.ToRow().Error).IsNull();
    }

    [Test]
    public async Task HasProblem_AgreesWithRowSeverityOf_OnTheCommonShapes()
    {
        // The entry-based HasProblem and the row-only RowSeverityOf share one
        // problem rule (FolderAudit.IsProblem), so a file must classify the same
        // once flattened to a row. Covers a transcode (problem), an honest lossy
        // (clean), a clean wav, an unreadable file (problem via the error term),
        // and an mp3 renamed .flac (problem via the file name: the entry reads a
        // full path, the row a bare name). Guards against the two predicates
        // being split apart again.
        var renamed = RenamedMp3Copy();
        try
        {
            string[] paths =
                [P("transcode.flac"), P("chirp-mp3-64.mp3"), P("chirp.wav"), P("notaudio.txt"), renamed];
            foreach (var path in paths)
            {
                var result = FolderAudit.AnalyzeFile(Ff, path);
                var rowIsProblem = FolderAudit.RowSeverityOf(result.ToRow()) == RowSeverity.Problem;
                await Assert.That(result.HasProblem).IsEqualTo(rowIsProblem);
            }
        }
        finally { Directory.Delete(Path.GetDirectoryName(renamed)!, recursive: true); }
    }

    [Test]
    public async Task Run_Mp3RenamedFlac_IsAProblem()
    {
        // The codec alone calls this an honest mp3; the .flac name promises
        // lossless audio, so the file is a problem whatever its bandwidth reads
        // (a pure tone may well read Unknown, so the verdict is not asserted).
        var renamed = RenamedMp3Copy();
        try
        {
            var entries = FolderAudit.Run(Ff, [TargetAt(renamed)], jobs: 1);
            await Assert.That(entries[0].Row.Codec).IsEqualTo("mp3");
            await Assert.That(entries[0].HasProblem).IsTrue();
            await Assert.That(FolderAudit.Severity(entries[0])).IsEqualTo(RowSeverity.Problem);
        }
        finally { Directory.Delete(Path.GetDirectoryName(renamed)!, recursive: true); }
    }

    [Test]
    public async Task Run_ReportsEachEntryOnce()
    {
        AuditTarget[] targets = [T("chirp.wav"), T("noise.wav"), T("sine-1khz.wav")];
        var progress = new Collector();
        FolderAudit.Run(Ff, targets, jobs: 2, progress: progress);
        await Assert.That(progress.Seen.Count).IsEqualTo(3);
        await Assert.That(progress.Seen.Select(e => e.Target.Path).OrderBy(p => p)
            .SequenceEqual(targets.Select(t => t.Path).OrderBy(p => p))).IsTrue();
    }

    [Test]
    public async Task Run_PreCancelled_Throws()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.That(() => FolderAudit.Run(Ff, [T("chirp.wav")], jobs: 1, ct: cts.Token))
            .Throws<OperationCanceledException>();
    }

    [Test]
    public async Task Run_ReplaysCacheHits_WithoutAnalyzing()
    {
        using var cache = AuditCache.Open(DbPath);
        AuditTarget[] targets = [T("chirp.wav"), T("noise.wav")];
        var first = FolderAudit.Run(Ff, targets, jobs: 2, cache);

        // Bogus ffmpeg paths: any analysis attempt would fail loudly.
        var bogus = new FfmpegPaths(@"C:\nope\ffmpeg.exe", @"C:\nope\ffprobe.exe");
        var progress = new Collector();
        var second = FolderAudit.Run(bogus, targets, jobs: 2, cache, progress: progress);

        await Assert.That(second.All(e => e.FromCache)).IsTrue();
        await Assert.That(second.Select(e => e.Row).SequenceEqual(first.Select(e => e.Row))).IsTrue();
        await Assert.That(progress.Seen.Count).IsEqualTo(2);
        await Assert.That(second.Select(e => e.Target.Path).SequenceEqual(targets.Select(t => t.Path))).IsTrue();
    }

    [Test]
    public async Task Run_Fresh_IgnoresAPoisonedEntry_AndOverwritesIt()
    {
        using var cache = AuditCache.Open(DbPath);
        var target = T("chirp.wav");
        var poisoned = new AuditRow(
            "chirp.wav", "flac", 1, 1, 1, 1, "Lossy", 1000, "Corrupt", 9, 9, true, null);
        cache.Put(target, poisoned, hasProblem: true);

        var entries = FolderAudit.Run(Ff, [target], jobs: 1, cache, fresh: true);

        await Assert.That(entries[0].FromCache).IsFalse();
        await Assert.That(entries[0].Row.Bandwidth).IsNotEqualTo("Lossy");
        await Assert.That(cache.TryGet(target)!.Row).IsEqualTo(entries[0].Row); // overwritten
    }

    [Test]
    public async Task Run_Cancelled_KeepsCompletedEntriesInCache()
    {
        var db = DbPath;
        AuditTarget[] targets = [T("chirp.wav"), T("noise.wav")];
        using var cts = new CancellationTokenSource();
        var cancelAfterFirst = new CancelAfterFirst(cts);
        using (var cache = AuditCache.Open(db))
        {
            await Assert.That(() => FolderAudit.Run(Ff, targets, jobs: 1, cache, progress: cancelAfterFirst, ct: cts.Token))
                .Throws<OperationCanceledException>();
        }
        using var reopened = AuditCache.Open(db);
        await Assert.That(reopened.TryGet(cancelAfterFirst.First!.Target)).IsNotNull();
    }

    private sealed class CancelAfterFirst(CancellationTokenSource cts) : IProgress<AuditEntry>
    {
        public AuditEntry? First;
        public void Report(AuditEntry value) { First ??= value; cts.Cancel(); }
    }

    [Test]
    public async Task CollectTargets_ReturnsOnlyAudio_WithRealSizesAndMtimes()
    {
        var dir = Directory.CreateTempSubdirectory("spektra-targets").FullName;
        try
        {
            File.Copy(P("chirp.wav"), Path.Combine(dir, "chirp.wav"));
            File.WriteAllText(Path.Combine(dir, "notes.txt"), "not audio");

            var targets = FolderAudit.CollectTargets(dir);

            await Assert.That(targets).HasSingleItem();
            var t = targets.Single();
            await Assert.That(t.Path).IsEqualTo(Path.Combine(dir, "chirp.wav"));
            await Assert.That(t.SizeBytes).IsEqualTo(new FileInfo(t.Path).Length);
            await Assert.That(t.MtimeTicks).IsEqualTo(File.GetLastWriteTimeUtc(t.Path).Ticks);
            await Assert.That(t.SizeBytes > 0).IsTrue();
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task CollectTargets_NormalizesTheFolderSpelling_SoCacheKeysMatch()
    {
        // The cache keys on Target.Path verbatim, and EnumerateFiles echoes the
        // folder argument's spelling into every result: `audit C:/Music` must
        // produce the same keys as the canonical backslash spelling, or every
        // later hit against it turns into a silent miss.
        var dir = Directory.CreateTempSubdirectory("spektra-norm").FullName;
        try
        {
            File.Copy(P("chirp.wav"), Path.Combine(dir, "chirp.wav"));
            var altSpelling = dir.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var targets = FolderAudit.CollectTargets(altSpelling);
            await Assert.That(targets.Single().Path).IsEqualTo(Path.Combine(dir, "chirp.wav"));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    private static AuditEntry Entry(string? codec, string bandwidth, double? cutoffHz) =>
        new(new AuditTarget("x", 1, 1),
            new AuditRow("x", codec, 44100, 2, 900_000, 60, bandwidth, cutoffHz, "Ok", 0, 0, false, null),
            HasProblem: false, FromCache: false);

    [Test]
    public async Task Severity_SuspiciousHighWall_FlagsLossless_NotHonestLossy()
    {
        // The same 20.5 kHz Suspicious wall: in FLAC it is worth a look
        // (yellow), in an mp3 it is just a top-bitrate encode's own low-pass.
        await Assert.That(FolderAudit.Severity(Entry("flac", "Suspicious", 20_500)))
            .IsEqualTo(RowSeverity.Suspect);
        await Assert.That(FolderAudit.Severity(Entry("mp3", "Suspicious", 20_500)))
            .IsEqualTo(RowSeverity.Clean);
    }

    [Test]
    public async Task Severity_SuspiciousBelowTheLine_StaysSuspect_EvenWhenLossy()
    {
        // A 16 kHz rolloff in an mp3 is ordinary suspicion, not a high wall.
        await Assert.That(FolderAudit.Severity(Entry("mp3", "Suspicious", 16_000)))
            .IsEqualTo(RowSeverity.Suspect);
    }

    [Test]
    public async Task AnalyzeFile_SilentGap_DetectsDropoutAndKeepsVerdict()
    {
        // Exercises the audit's combined decode: one pass has to feed both the
        // bandwidth verdict and the silence scan.
        var r = FolderAudit.AnalyzeFile(Ff, P("gap.wav"));
        await Assert.That(r.Report.Verdict).IsNotNull();
        await Assert.That(r.Integrity).IsNotNull();
        await Assert.That(r.Integrity!.Dropouts).HasSingleItem();
        await Assert.That(r.Integrity.Status).IsEqualTo(IntegrityStatus.Ok);
    }

    [Test]
    public async Task AnalyzeFile_CorruptFile_IsFlaggedAsProblem()
    {
        // corrupt.flac is truncated: either the decode errors out (error row) or
        // it decodes short and the integrity pass reports Corrupt.
        var r = FolderAudit.AnalyzeFile(Ff, P("corrupt.flac"));
        await Assert.That(r.HasProblem).IsTrue();
        await Assert.That(r.Report.Error is not null || r.Integrity?.Status == IntegrityStatus.Corrupt).IsTrue();
    }

    [Test]
    public async Task Run_AnalyzesOnlyTheGivenSubset_AndCachesOnlyThose()
    {
        using var cache = AuditCache.Open(DbPath);
        AuditTarget[] all =
        [
            T("chirp.wav"), T("noise.wav"), T("sine-1khz.wav"),
            T("sine-1khz.mp3"), T("sine-1khz.flac"),
        ];
        AuditTarget[] worklist = [all[0], all[1]];

        var entries = FolderAudit.Run(Ff, worklist, jobs: 2, cache);

        await Assert.That(entries.Length).IsEqualTo(2);
        await Assert.That(entries.Select(e => e.Target.Path)
            .SequenceEqual(worklist.Select(t => t.Path))).IsTrue();
        await Assert.That(cache.TryGet(all[0])).IsNotNull();
        await Assert.That(cache.TryGet(all[1])).IsNotNull();
        await Assert.That(cache.TryGet(all[2])).IsNull();
        await Assert.That(cache.TryGet(all[3])).IsNull();
        await Assert.That(cache.TryGet(all[4])).IsNull();
    }

    [Test]
    public async Task AnalyzeFile_ChunkObserver_SeesTheWholeDecode()
    {
        long observed = 0;
        var r = FolderAudit.AnalyzeFile(Ff, P("chirp.wav"), CancellationToken.None,
            chunk => Interlocked.Add(ref observed, chunk.Length));
        await Assert.That(r.Report.Error).IsNull();

        var meta = new AnalysisSession(Ff).ReadMetadata(P("chirp.wav"));
        var expected = meta.Duration.TotalSeconds * meta.SampleRate;
        await Assert.That(Math.Abs(observed - expected) < meta.SampleRate * 0.2).IsTrue();
    }

    [Test]
    public async Task RowSeverityOf_MatchesEntrySeverity_ForTheCommonShapes()
    {
        // The row-only mirror must agree with the entry-based classifier
        // (exports carry bare rows). Codec/bitrate/cutoff combinations cover
        // problem (transcode), suspect (high wall in flac), and clean.
        var transcode = new AuditRow("f", "flac", 44100, 2, 900_000, 60, "Lossy", 16_000, "Ok", 0, 0, false, null);
        var highWall = new AuditRow("f", "flac", 44100, 2, 900_000, 60, "Suspicious", 20_500, "Ok", 0, 0, false, null);
        var honest = new AuditRow("f", "mp3", 44100, 2, 320_000, 60, "Lossy", 20_500, "Ok", 0, 0, false, null);
        var corrupt = new AuditRow("f", "flac", 44100, 2, 900_000, 60, "Lossless", null, "Corrupt", 9, 0, false, null);
        await Assert.That(FolderAudit.RowSeverityOf(transcode)).IsEqualTo(RowSeverity.Problem);
        await Assert.That(FolderAudit.RowSeverityOf(highWall)).IsEqualTo(RowSeverity.Suspect);
        await Assert.That(FolderAudit.RowSeverityOf(honest)).IsEqualTo(RowSeverity.Clean);
        await Assert.That(FolderAudit.RowSeverityOf(corrupt)).IsEqualTo(RowSeverity.Problem);
    }

    [Test]
    public async Task Mixed_IsAProblem_InBothShapes()
    {
        // A Mixed verdict is lossy-as-lossless by another name: a transcode
        // hidden inside an otherwise-clean file, so it flags like the transcodes
        // the audit already catches.
        var row = new AuditRow("f", "flac", 44100, 2, 900_000, 60, "Mixed", 16_000, "Ok", 0, 0, false, null);
        await Assert.That(FolderAudit.RowSeverityOf(row)).IsEqualTo(RowSeverity.Problem);

        var meta = new AudioMetadata("flac", 44100, 2, 16, 900_000, TimeSpan.FromSeconds(120));
        var report = new FileReport("f", meta,
            new LosslessVerdict(VerdictKind.Mixed, 16_000, "mixed", "MP3 128 / AAC ~128"), null);
        var result = new AuditResult(report, null, null);
        await Assert.That(result.HasProblem).IsTrue();
        await Assert.That(result.ToRow().Bandwidth).IsEqualTo("Mixed");
    }

    [Test]
    public async Task QualityRanker_ToleratesAMixedRow_WithoutThrowing()
    {
        // Graceful handling only (per spec non-goal): the ranker must not choke
        // on the new verdict word. It is not re-tuned to rank Mixed here.
        var clean = new AuditRow("a.flac", "flac", 44100, 2, 900_000, 60, "Lossless", null, "Ok", 0, 0, false, null);
        var mixed = new AuditRow("b.flac", "flac", 44100, 2, 900_000, 60, "Mixed", 16_000, "Ok", 0, 0, false, null);
        var ranking = QualityRanker.Rank([("a.flac", clean), ("b.flac", mixed)], (_, _) => 0.0);
        await Assert.That(ranking.Winners.All(w => w is "a.flac" or "b.flac")).IsTrue();
    }
}
