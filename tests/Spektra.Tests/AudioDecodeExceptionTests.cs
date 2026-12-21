using Spektra.Core;

namespace Spektra.Tests;

public sealed class AudioDecodeExceptionTests
{
    private static readonly AudioDecodeException Launch = new("Could not start ffmpeg: no.") { LaunchFailed = true };
    private static readonly AudioDecodeException Decode = new("ffmpeg failed to decode this file.");

    [Test]
    public async Task LaunchFailureIn_FindsIt_AloneOrInWhatAParallelLoopThrows()
    {
        await Assert.That(AudioDecodeException.LaunchFailureIn(Launch)).IsSameReferenceAs(Launch);
        // One inner exception per worker, which is what GetBaseException does not unwrap.
        await Assert.That(AudioDecodeException.LaunchFailureIn(new AggregateException(Launch, Launch)))
            .IsSameReferenceAs(Launch);
        await Assert.That(AudioDecodeException.LaunchFailureIn(new AggregateException(Decode, new AggregateException(Launch))))
            .IsSameReferenceAs(Launch);
    }

    [Test]
    public async Task LaunchFailureIn_AnythingElse_IsNull()
    {
        await Assert.That(AudioDecodeException.LaunchFailureIn(Decode)).IsNull();
        await Assert.That(AudioDecodeException.LaunchFailureIn(new IOException("no"))).IsNull();
        await Assert.That(AudioDecodeException.LaunchFailureIn(
            new AggregateException(Decode, new InvalidOperationException("no")))).IsNull();
    }
}
