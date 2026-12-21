using Spektra.App;
using Spektra.Core;
using TUnit.Core.Executors;

namespace Spektra.Tests;

/// Runs a comparison tab's work with no Avalonia platform, on one thread, as
/// DocumentViewModelTests does and for the reasons it gives.
[TestExecutor<DedicatedThreadExecutor>]
public sealed class ComparisonViewModelTests
{
    private static readonly string Sine = Path.Combine(AppContext.BaseDirectory, "fixtures", "sine-1khz.wav");

    [Test]
    public async Task ComputeDiff_AFileThatDoesNotDecodeThere_SaysSo()
    {
        var vm = new ComparisonViewModel(TestAudio.Ff, Sine, Sine);
        await vm.LoadAsync();
        // B's part of the view starts 10 s into a 3 s file, so ffmpeg decodes nothing.
        vm.OffsetSeconds = 10;

        await vm.ComputeDiffAsync(64);

        // With no diff the view stays black, which it uses for "identical".
        await Assert.That(vm.Diff).IsNull();
        await Assert.That(vm.StatusText).StartsWith("Diff unavailable: ");
        await Assert.That(vm.StatusIsError).IsTrue();
        vm.Cancel();
    }
}
