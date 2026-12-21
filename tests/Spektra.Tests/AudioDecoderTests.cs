using Spektra.Core;

namespace Spektra.Tests;

public class AudioDecoderTests
{
    private static readonly string Fixtures = Path.Combine(AppContext.BaseDirectory, "fixtures");
    private static AudioDecoder Decoder() => new(FfmpegLocator.Locate([])!.FfmpegPath);

    [Test]
    public async Task Wav_DecodesExactSampleCount()
    {
        var total = Decoder()
            .DecodeMonoChunks(Path.Combine(Fixtures, "sine-1khz.wav"), CancellationToken.None)
            .Sum(c => (long)c.Length);
        await Assert.That(total).IsEqualTo(44100L * 3);
    }

    [Test]
    public async Task Flac_DecodesExactSampleCount_AndSaneAmplitude()
    {
        var chunks = Decoder()
            .DecodeMonoChunks(Path.Combine(Fixtures, "sine-1khz.flac"), CancellationToken.None)
            .ToList();
        await Assert.That(chunks.Sum(c => (long)c.Length)).IsEqualTo(44100L * 3);
        var peak = chunks.SelectMany(c => c).Max(MathF.Abs);
        await Assert.That(peak).IsBetween(0.85f, 0.95f); // fixture generated at volume 0.9
    }

    [Test]
    public async Task Mp3_DecodesApproximateSampleCount()
    {
        var total = Decoder()
            .DecodeMonoChunks(Path.Combine(Fixtures, "sine-1khz.mp3"), CancellationToken.None)
            .Sum(c => (long)c.Length);
        await Assert.That(total).IsBetween(44100L * 3 - 3000, 44100L * 3 + 3000); // mp3 encoder padding
    }

    [Test]
    public async Task Stereo_MixesDownToMonoSampleCount()
    {
        var total = Decoder()
            .DecodeMonoChunks(Path.Combine(Fixtures, "sine-1khz-stereo.wav"), CancellationToken.None)
            .Sum(c => (long)c.Length);
        await Assert.That(total).IsEqualTo(44100L * 3); // -ac 1: mono sample count, not 2x
    }

    [Test]
    public async Task PreCancelled_ThrowsWithoutSpawningFfmpeg()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.That(() => new AudioDecoder(@"C:\nope\ffmpeg.exe")
            .DecodeMonoChunks(@"C:\nope\file.wav", cts.Token)
            .ToList()).Throws<OperationCanceledException>();
    }

    [Test]
    public async Task CancelledMidStream_AbortsPromptly_KillingFfmpeg()
    {
        // The other cancellation tests pre-cancel; this exercises the mid-run
        // kill path (the token is checked at the top of each read loop and the
        // ffmpeg child is killed). Cancelling after the first chunk must throw
        // on the next pull rather than decode the file to the end.
        using var cts = new CancellationTokenSource();
        using var chunks = Decoder()
            .DecodeMonoChunks(Path.Combine(Fixtures, "sine-1khz.wav"), cts.Token).GetEnumerator();

        await Assert.That(chunks.MoveNext()).IsTrue(); // first chunk out, ffmpeg live
        cts.Cancel();

        await Assert.That(() => chunks.MoveNext()).Throws<OperationCanceledException>();
    }

    [Test]
    public async Task NonAudio_ThrowsWithStderr()
    {
        var ex = Assert.Throws<AudioDecodeException>(() =>
        {
            Decoder().DecodeMonoChunks(Path.Combine(Fixtures, "notaudio.txt"), CancellationToken.None).ToList();
        });
        await Assert.That(string.IsNullOrWhiteSpace(ex.StderrTail)).IsFalse();
        await Assert.That(ex.LaunchFailed).IsFalse(); // ffmpeg ran, so this is about the file
    }

    [Test]
    public async Task AnFfmpegThatIsNotThere_SaysItCouldNotStart()
    {
        var ex = DecodeWith(TestAudio.Missing.FfmpegPath);
        await Assert.That(ex.Message).StartsWith("Could not start ffmpeg: ");
        await Assert.That(ex.LaunchFailed).IsTrue();
    }

    [Test]
    public async Task AnFfmpegThatIsNotAProgram_IsNamedInTheReason()
    {
        if (!OperatingSystem.IsWindows()) return; // Windows' reason holds a %1 for the name
        var dir = Directory.CreateTempSubdirectory("spektra-bad-ffmpeg").FullName;
        try
        {
            var bad = Path.Combine(dir, "ffmpeg.exe");
            File.WriteAllText(bad, "not a program");
            var ex = DecodeWith(bad);
            await Assert.That(ex.Message).StartsWith("Could not start ffmpeg: ");
            await Assert.That(ex.Message).DoesNotContain("%1");
            await Assert.That(ex.LaunchFailed).IsTrue();
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    /// What decoding a healthy fixture with this ffmpeg throws.
    private static AudioDecodeException DecodeWith(string ffmpegPath) =>
        Assert.Throws<AudioDecodeException>(() =>
        {
            new AudioDecoder(ffmpegPath)
                .DecodeMonoChunks(Path.Combine(Fixtures, "sine-1khz.wav"), CancellationToken.None).ToList();
        });

    private static int DominantBin(IEnumerable<float[]> chunks)
    {
        var engine = new SpectrogramEngine(new SpectrogramSettings());
        var col = engine.Columns(chunks, 0, CancellationToken.None).Skip(5).First();
        var p = 0;
        for (var k = 1; k < col.Length; k++) if (col[k] > col[p]) p = k;
        return p;
    }

    [Test]
    public async Task Segment_DecodesOnlyRequestedSpan()
    {
        var total = Decoder()
            .DecodeMonoChunks(Path.Combine(Fixtures, "sine-1khz.wav"), CancellationToken.None,
                new DecodeOptions(Start: TimeSpan.FromSeconds(1), Duration: TimeSpan.FromSeconds(1)))
            .Sum(c => (long)c.Length);
        await Assert.That(total).IsBetween(43900, 44300);
    }

    [Test]
    public async Task SampleRate_Override_ShiftsDominantBin()
    {
        // 1 kHz tone, window 2048. Native 44100 → bin ≈ 1000*2048/44100 ≈ 46.
        // Forced to 22050 → bin ≈ 1000*2048/22050 ≈ 93.
        var bin = DominantBin(Decoder().DecodeMonoChunks(
            Path.Combine(Fixtures, "sine-1khz.wav"), CancellationToken.None,
            new DecodeOptions(SampleRate: 22050)));
        await Assert.That(bin).IsBetween(92, 94);
    }

    [Test]
    public async Task Channel1_DecodesLeft1kHz()
    {
        var bin = DominantBin(Decoder().DecodeMonoChunks(
            Path.Combine(Fixtures, "sine-dual-channel.wav"), CancellationToken.None,
            new DecodeOptions(Channel: 0)));
        await Assert.That(bin).IsBetween(46, 47); // 1000 Hz / (44100 / 2048) ≈ 46.4
    }

    [Test]
    public async Task Channel2_DecodesRight3kHz()
    {
        var bin = DominantBin(Decoder().DecodeMonoChunks(
            Path.Combine(Fixtures, "sine-dual-channel.wav"), CancellationToken.None,
            new DecodeOptions(Channel: 1)));
        await Assert.That(bin).IsBetween(139, 140); // 3000 Hz ≈ bin 139.3
    }

    [Test]
    public async Task Mixdown_ContainsBothChannels()
    {
        var engine = new SpectrogramEngine(new SpectrogramSettings());
        var col = engine.Columns(
            Decoder().DecodeMonoChunks(
                Path.Combine(Fixtures, "sine-dual-channel.wav"), CancellationToken.None),
            0, CancellationToken.None).Skip(5).First();
        await Assert.That(col[46] > -12f).IsTrue();  // 1 kHz present
        await Assert.That(col[139] > -12f).IsTrue(); // 3 kHz present
    }

    [Test]
    public async Task Difference_OfIdenticalChannels_IsSilence()
    {
        // Mono content in a stereo file, the case the Difference view exists
        // to expose: whatever the two channels share cancels, and these two
        // share everything.
        var peak = Decoder().DecodeMonoChunks(
                Path.Combine(Fixtures, "sine-1khz-stereo.wav"), CancellationToken.None,
                new DecodeOptions(Channel: DecodeOptions.Difference))
            .SelectMany(c => c).Max(MathF.Abs);
        await Assert.That(peak).IsLessThan(1e-4f);
    }

    [Test]
    public async Task Difference_KeepsWhatTheChannelsDoNotShare()
    {
        // 1 kHz left, 3 kHz right: nothing is shared, so the tones survive.
        // Without this, a Difference that returned silence for everything
        // would pass the test above.
        var bin = DominantBin(Decoder().DecodeMonoChunks(
            Path.Combine(Fixtures, "sine-dual-channel.wav"), CancellationToken.None,
            new DecodeOptions(Channel: DecodeOptions.Difference)));
        await Assert.That(bin is (>= 46 and <= 47) or (>= 139 and <= 140)).IsTrue();
    }
}
