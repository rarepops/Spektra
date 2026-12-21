using Spektra.Core;

namespace Spektra.Tests;

public class SpectralDiffTests
{
    private static readonly string Fixtures = Path.Combine(AppContext.BaseDirectory, "fixtures");
    private static readonly FfmpegPaths Ff = FfmpegLocator.Locate([])!;
    private static AudioMetadata Meta(string file) =>
        new AnalysisSession(Ff).ReadMetadata(Path.Combine(Fixtures, file));
    private static string P(string file) => Path.Combine(Fixtures, file);

    [Test]
    public async Task Identical_Inputs_ProduceZeroDiff()
    {
        var meta = Meta("chirp.wav");
        var cols = new SpectralDiff(Ff).Compute(
            P("chirp.wav"), meta, null, P("chirp.wav"), meta, null,
            0, 3, 0, 256, 2048, WindowFunctionKind.Hann, CancellationToken.None);
        var maxAbs = cols.SelectMany(c => c).Max(MathF.Abs);
        await Assert.That(maxAbs < 0.5f).IsTrue(); // identical diff should be ~0
    }

    [Test]
    public async Task FullBand_vs_LowPassed_IsPositiveAboveCutoff()
    {
        var cols = new SpectralDiff(Ff).Compute(
            P("chirp.wav"), Meta("chirp.wav"), null,
            P("chirp-lp16k.wav"), Meta("chirp-lp16k.wav"), null,
            0, 3, 0, 256, 2048, WindowFunctionKind.Hann, CancellationToken.None);
        // 44100 Hz, window 2048 → 21.5 Hz/bin. bin 820 ≈ 17.6 kHz (deep in B's
        // stopband); bin 350 ≈ 7.5 kHz (both share the chirp).
        var above = cols.SelectMany(c => c.Skip(820)).ToList();
        await Assert.That(above.Max() > 25f).IsTrue(); // expected strong positive diff above cutoff
        await Assert.That(above.Min() > -10f).IsTrue(); // B must not exceed A above cutoff
        var below = cols.SelectMany(c => c.Take(350)).ToList();
        await Assert.That(below.Max() < 12f && below.Min() > -12f).IsTrue(); // below-cutoff diff should be small
    }

    [Test]
    public async Task DifferentSampleRates_WhatOnlyTheHigherOneHolds_IsADifference()
    {
        var dir = Directory.CreateTempSubdirectory("spektra-diff-rates").FullName;
        try
        {
            // The same 1 kHz tone in both; the 96 kHz file also holds one at 30 kHz,
            // which a 48 kHz file has no room for.
            var high = Path.Combine(dir, "high.wav");
            var low = Path.Combine(dir, "low.wav");
            TestAudio.Ffmpeg("-f", "lavfi", "-i",
                "aevalsrc=0.25*sin(2*PI*1000*t)+0.25*sin(2*PI*30000*t):s=96000:d=2", high);
            TestAudio.Ffmpeg("-f", "lavfi", "-i", "aevalsrc=0.25*sin(2*PI*1000*t):s=48000:d=2", low);

            // 96000 Hz, window 2048: 46.875 Hz/bin. 1 kHz is bin 21, 30 kHz bin 640.
            var highMinusLow = Diff(high, low);
            await Assert.That(highMinusLow.Count).IsGreaterThan(0);
            await Assert.That(highMinusLow.Min(c => c[640])).IsGreaterThan(25f);
            await Assert.That(highMinusLow.Max(c => MathF.Abs(c[21]))).IsLessThan(3f);

            var lowMinusHigh = Diff(low, high);
            await Assert.That(lowMinusHigh.Max(c => c[640])).IsLessThan(-25f);
        }
        finally { Directory.Delete(dir, recursive: true); }

        static IReadOnlyList<float[]> Diff(string a, string b)
        {
            var session = new AnalysisSession(Ff);
            return new SpectralDiff(Ff).Compute(
                a, session.ReadMetadata(a), null, b, session.ReadMetadata(b), null,
                0, 2, 0, 256, 2048, WindowFunctionKind.Hann, CancellationToken.None);
        }
    }
}
