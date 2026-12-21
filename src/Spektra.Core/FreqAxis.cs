namespace Spektra.Core;

/// The frequency axis of a spectrogram surface: the visible window [F0,F1] in
/// Nyquist fractions, whether it is logarithmic, and the Nyquist frequency in Hz
/// those fractions are of. One file's window stays in [0,1]; in Compare it
/// passes 1 for the lower-rate file, where the shared window shows frequencies
/// that file cannot hold. Bundles the four values that always travel together
/// through the drawing code and owns the mapping between Nyquist fraction and
/// vertical position in both directions.
public readonly record struct FreqAxis(double F0, double F1, bool Log, double Nyquist)
{
    public const double LogMinHz = 20.0;

    // Lowest normalized frequency shown on a log axis (keeps log() finite).
    private double LogFloor => Math.Min(Nyquist > 0 ? LogMinHz / Nyquist : 0.001, F1 * 0.5);

    /// Normalized vertical position (0 = bottom/low, 1 = top/high) for a Nyquist
    /// fraction q within the visible [F0,F1] window. Linear or logarithmic.
    public double PosOf(double q)
    {
        if (F1 <= F0) return 0;
        if (!Log) return (q - F0) / (F1 - F0);
        var qmin = LogFloor;
        var a = Math.Log(Math.Max(F0, qmin));
        var b = Math.Log(Math.Max(F1, qmin * 1.0001));
        return (Math.Log(Math.Max(q, qmin)) - a) / (b - a);
    }

    /// Inverse of PosOf: the Nyquist fraction at vertical position p (0 = bottom).
    public double FreqAt(double p)
    {
        if (!Log) return F0 + p * (F1 - F0);
        var qmin = LogFloor;
        var a = Math.Log(Math.Max(F0, qmin));
        var b = Math.Log(Math.Max(F1, qmin * 1.0001));
        return Math.Exp(a + p * (b - a));
    }

    /// The axis two files share in Compare, so one height means one frequency in
    /// both. It spans the HIGHER of the two sample rates: the other file has
    /// nothing up there and stays blank. Spanning the lower one cut the higher
    /// file off, and a 192 kHz file beside a 48 kHz one looked like a 48 kHz file
    /// itself (issue #30). A rate of 0 is a file that has not loaded yet.
    public static FreqAxis Shared(int rateA, int rateB, double f0, double f1, bool log) =>
        new(f0, f1, log, Math.Max(rateA, rateB) / 2.0);

    /// The same window in Hz, in the Nyquist fractions of a file with its own
    /// sample rate: past 1 where the window reaches above that file's Nyquist.
    public FreqAxis ForRate(int sampleRate)
    {
        if (sampleRate <= 0) return this;
        var nyquist = sampleRate / 2.0;
        return new FreqAxis(F0 * Nyquist / nyquist, F1 * Nyquist / nyquist, Log, nyquist);
    }

    /// The part of this window the file has data for, and the share of the pane's
    /// height it fills, measured from the bottom. A file has nothing above its
    /// Nyquist (fraction 1), and that must stay blank, not be filled by
    /// stretching what lies below it.
    public (FreqAxis Axis, double Height) BelowNyquist() =>
        F1 <= 1 ? (this, 1)
        : F0 >= 1 ? (this, 0)
        : (this with { F1 = 1 }, PosOf(1));
}
