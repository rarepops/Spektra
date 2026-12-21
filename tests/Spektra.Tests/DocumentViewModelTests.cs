using Spektra.App;
using Spektra.Core;
using TUnit.Core.Executors;

namespace Spektra.Tests;

/// Loads a fixture through DocumentViewModel as a tab does, with no Avalonia
/// platform. None is needed: the redraws the load posts to Dispatcher.UIThread
/// queue up and never run here, which only skips repaints nobody is watching.
///
/// The executor gives each test one thread that the view model's awaits come
/// back to, as they come back to the UI thread in the app. A background job's
/// result and the rest of its continuation then land together, so once a poll
/// here sees the result, everything that job does after it has run too.
[TestExecutor<DedicatedThreadExecutor>]
public sealed class DocumentViewModelTests
{
    private static readonly FfmpegPaths Ff = FfmpegLocator.Locate([])!;
    private static readonly string Sine = Path.Combine(AppContext.BaseDirectory, "fixtures", "sine-1khz.wav");

    /// Every text the status bar showed, in order.
    private static List<string> StatusHistory(DocumentViewModel vm)
    {
        var statuses = new List<string>();
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(vm.StatusText)) statuses.Add(vm.StatusText);
        };
        return statuses;
    }

    /// The overview's last word on the status bar.
    private static bool OverviewDone(List<string> statuses) =>
        statuses.Exists(s => s.StartsWith("Done in", StringComparison.Ordinal));

    /// A load of this 3 s fixture settles in well under a second; the bound
    /// only keeps a broken one from hanging the run, and a timeout says how
    /// far the load got, because it has happened once without a trace.
    private static async Task Until(Func<bool> settled, DocumentViewModel vm, List<string> statuses)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (!settled())
        {
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException($"the load did not settle within 30 s ({Progress(vm, statuses)})");
            await Task.Delay(10);
        }
    }

    /// How far a load got: whether the integrity result landed, every text
    /// the status bar showed, and the error banner if one appeared.
    private static string Progress(DocumentViewModel vm, List<string> statuses) =>
        $"integrity {(vm.Integrity is null ? "not landed" : "landed")}; "
        + $"status bar: {(statuses.Count == 0 ? "nothing" : string.Join(" | ", statuses))}; "
        + $"error banner: {vm.ErrorText ?? "none"}";

    [Test]
    public async Task Load_EndsOnTheOverviewStatus_WhicheverJobFinishesLast()
    {
        var vm = new DocumentViewModel(Ff, Sine) { PrefetchChannels = false };
        var statuses = StatusHistory(vm);

        await vm.LoadOverviewAsync();
        await Until(() => vm.Integrity is not null && OverviewDone(statuses), vm, statuses);

        // Which job finishes first changes from run to run, so the automatic
        // check keeps off the status bar at both ends; the banner carries its
        // result.
        await Assert.That(statuses).DoesNotContain("Checking integrity…");
        await Assert.That(statuses).DoesNotContain(vm.Integrity!.Summary);
        await Assert.That(vm.StatusText).StartsWith("Done in");
    }

    [Test]
    public async Task UserStartedCheck_StillAnnounces()
    {
        var vm = new DocumentViewModel(Ff, Sine) { PrefetchChannels = false, AutoIntegrityCheck = false };
        var statuses = StatusHistory(vm);
        await vm.LoadOverviewAsync();
        await Until(() => OverviewDone(statuses), vm, statuses);
        statuses.Clear();

        await vm.RunIntegrityCheckAsync();

        var summary = vm.Integrity?.Summary;
        await Assert.That(summary).IsNotNull();
        await Assert.That(string.Join(" | ", statuses)).IsEqualTo($"Checking integrity… | {summary}");
        await Assert.That(vm.StatusText).IsEqualTo(summary);
    }

    [Test]
    public async Task UserStartedCheck_DuringDecode_StillAnnounces()
    {
        var vm = new DocumentViewModel(Ff, Sine) { PrefetchChannels = false, AutoIntegrityCheck = false };
        var statuses = StatusHistory(vm);

        // LoadOverviewAsync returns once the decode has started, and the
        // decode's continuation queues behind this test on its thread, so
        // until this test awaits again the overview is still decoding. Ctrl+I
        // comes in before that await.
        await vm.LoadOverviewAsync();
        var duringDecode = vm.StatusText;
        var check = vm.ToggleIntegrityAsync();
        await Assert.That(duringDecode).IsEqualTo("Analyzing…");

        await check;
        await Until(() => OverviewDone(statuses), vm, statuses);

        // Ctrl+I announced itself, then gave its result, whenever the
        // overview finished around it.
        var summary = vm.Integrity?.Summary;
        await Assert.That(summary).IsNotNull();
        await Assert.That(string.Join(" | ", statuses.Where(s => s == "Checking integrity…" || s == summary)))
            .IsEqualTo($"Checking integrity… | {summary}");
    }

    [Test]
    public async Task Load_AnFfprobeThatCannotStart_EndsInTheErrorBanner()
    {
        var vm = new DocumentViewModel(Ff with { FfprobePath = TestAudio.Missing.FfprobePath }, Sine);

        await vm.LoadOverviewAsync();

        await Assert.That(vm.ErrorText!).StartsWith("Could not start ffprobe: ");
    }

    [Test]
    public async Task Load_AnFfmpegThatCannotStart_EndsInTheErrorBanner_WithNoWordOnTheFile()
    {
        var vm = new DocumentViewModel(Ff with { FfmpegPath = TestAudio.Missing.FfmpegPath }, Sine);
        var statuses = StatusHistory(vm);

        await vm.LoadOverviewAsync();
        // The decode ends in the banner. The automatic check ends on the status
        // bar, or in a result it has no grounds for.
        await Until(() => vm.HasError && (vm.Integrity is not null || statuses.Exists(CouldNotStart)), vm, statuses);

        await Assert.That(vm.ErrorText!).StartsWith("Could not start ffmpeg: ");
        await Assert.That(vm.Integrity).IsNull();
    }

    [Test]
    public async Task UserStartedCheck_AnFfmpegThatCannotStart_SaysSo_AndLeavesNoResult()
    {
        var vm = new DocumentViewModel(Ff with { FfmpegPath = TestAudio.Missing.FfmpegPath }, Sine)
        { AutoIntegrityCheck = false };
        var statuses = StatusHistory(vm);
        await vm.LoadOverviewAsync();
        await Until(() => vm.HasError, vm, statuses);

        await vm.RunIntegrityCheckAsync();

        await Assert.That(statuses).Contains("Checking integrity…");
        await Assert.That(vm.StatusText).StartsWith("Could not start ffmpeg: ");
        await Assert.That(vm.StatusIsError).IsTrue();
        await Assert.That(vm.Integrity).IsNull();
    }

    private static bool CouldNotStart(string status) =>
        status.StartsWith("Could not start ffmpeg: ", StringComparison.Ordinal);
}
