using Spektra.Core;

namespace Spektra.Tests;

public sealed class FreqAxisTests
{
    [Test]
    [Arguments(192_000, 48_000, 96_000)]
    [Arguments(48_000, 192_000, 96_000)]
    [Arguments(44_100, 96_000, 48_000)]
    [Arguments(44_100, 0, 22_050)] // B has not loaded yet
    [Arguments(0, 44_100, 22_050)]
    public async Task Shared_SpansTheHigherRate_WhicheverFileHasIt(int rateA, int rateB, double nyquist)
    {
        var axis = FreqAxis.Shared(rateA, rateB, 0.2, 0.7, log: true);
        await Assert.That(axis).IsEqualTo(new FreqAxis(0.2, 0.7, true, nyquist));
    }

    [Test]
    [Arguments(0, 1, false)]
    [Arguments(0, 1, true)]
    [Arguments(0.0013, 0.83, false)] // zoomed to 62.4 Hz .. 39.84 kHz
    [Arguments(0.0013, 0.83, true)]
    public async Task ForRate_KeepsEveryFrequencyAtTheSameHeight(double f0, double f1, bool log)
    {
        // 44.1 kHz on a 96 kHz axis: no whole multiple between the two.
        var shared = new FreqAxis(f0, f1, log, 48_000);
        var file = shared.ForRate(44_100);

        await Assert.That(file.Nyquist).IsEqualTo(22_050);
        foreach (var hz in (double[])[100, 1_000, 7_350, 20_000])
            await Assert.That(file.PosOf(hz / 22_050)).IsCloseTo(shared.PosOf(hz / 48_000), 1e-12).Because($"{hz} Hz");
    }

    [Test]
    public async Task ForRate_AFileThatHasNotLoaded_KeepsTheSharedAxis()
    {
        var shared = new FreqAxis(0.2, 0.7, true, 48_000);
        await Assert.That(shared.ForRate(0)).IsEqualTo(shared);
    }

    [Test]
    public async Task BelowNyquist_A48kFileOnA192kAxis_FillsTheBottomQuarter()
    {
        var (axis, height) = new FreqAxis(0, 1, false, 96_000).ForRate(48_000).BelowNyquist();
        await Assert.That(height).IsEqualTo(0.25);
        await Assert.That(axis).IsEqualTo(new FreqAxis(0, 1, false, 24_000));
    }

    [Test]
    [Arguments(0, 1, false)]
    [Arguments(0, 1, true)]
    [Arguments(0.0013, 0.83, false)]
    [Arguments(0.0013, 0.83, true)]
    public async Task BelowNyquist_KeepsEachFrequencyWhereTheFullAxisPutsIt(double f0, double f1, bool log)
    {
        var full = new FreqAxis(f0, f1, log, 48_000).ForRate(44_100);
        var (axis, height) = full.BelowNyquist();

        // The file's own top edge is the top of what it fills, and short of the pane's.
        await Assert.That(axis.PosOf(1)).IsEqualTo(1);
        await Assert.That(height).IsBetween(0.01, 0.99);
        foreach (var hz in (double[])[100, 1_000, 7_350, 20_000])
            await Assert.That(axis.PosOf(hz / 22_050) * height).IsCloseTo(full.PosOf(hz / 22_050), 1e-12).Because($"{hz} Hz");
    }

    [Test]
    [Arguments(0.6, 0.9, false)]
    [Arguments(0.6, 0.9, true)]
    [Arguments(0.25, 0.9, false)] // starts exactly at the file's 24 kHz
    [Arguments(0.25, 0.9, true)]
    public async Task BelowNyquist_AWindowAboveTheFile_FillsNothing(double f0, double f1, bool log)
    {
        var (_, height) = new FreqAxis(f0, f1, log, 96_000).ForRate(48_000).BelowNyquist();
        await Assert.That(height).IsEqualTo(0);
    }

    [Test]
    [Arguments(0, 1, false)]
    [Arguments(0, 1, true)]
    [Arguments(0.25, 0.75, false)]
    [Arguments(0.25, 0.75, true)]
    public async Task BelowNyquist_TheHigherRateFile_KeepsTheWholeAxis(double f0, double f1, bool log)
    {
        var shared = new FreqAxis(f0, f1, log, 96_000);
        var (axis, height) = shared.ForRate(192_000).BelowNyquist();
        await Assert.That(axis).IsEqualTo(shared);
        await Assert.That(height).IsEqualTo(1);
    }
}
