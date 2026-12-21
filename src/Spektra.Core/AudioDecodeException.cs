namespace Spektra.Core;

public sealed class AudioDecodeException(string message, string? stderrTail = null)
    : Exception(message)
{
    public string? StderrTail { get; } = stderrTail;

    /// True when ffmpeg or ffprobe never ran (missing, blocked, out of memory).
    /// That says nothing about the file, so it must never read as a damaged one.
    public bool LaunchFailed { get; init; }

    /// The launch failure behind an exception: the exception itself, or one that a
    /// parallel loop wrapped. The loop holds one for every worker that hit it, and
    /// GetBaseException does not unwrap more than one, so a message built on that
    /// repeats the reason. Null for anything else.
    public static AudioDecodeException? LaunchFailureIn(Exception ex) =>
        (ex is AggregateException all ? all.Flatten().InnerExceptions : [ex])
            .OfType<AudioDecodeException>().FirstOrDefault(e => e.LaunchFailed);
}
