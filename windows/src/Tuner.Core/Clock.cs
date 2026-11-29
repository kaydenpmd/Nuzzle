using System.Diagnostics;

namespace Tuner.Core;

/// <summary>
/// Seconds, as a double, on a clock that only goes forward. Injected wherever
/// time matters so tests can move it by hand, as Issun's IClock is.
/// </summary>
public interface IClock
{
    double Now { get; }
}

/// <summary>
/// Time since the PC started, which a change to the PC's date can't move.
/// Issun's SystemClock is the wall clock because it stamps a log; this one
/// only measures intervals.
/// </summary>
public sealed class SystemClock : IClock
{
    public static readonly SystemClock Instance = new();

    public double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
}

/// <summary>
/// A clock tests can advance. It counts whole milliseconds, so that stepping
/// it 0.05 s twenty times lands on exactly the second and not a hair short.
/// The Python model's tests use the same clock (checks/tests/test_model.py).
/// </summary>
public sealed class ManualClock(double start = 1000.0) : IClock
{
    private long _milliseconds = (long)Math.Round(start * 1000);

    public double Now => _milliseconds / 1000.0;

    public long Milliseconds => _milliseconds;

    public void Advance(double seconds) => _milliseconds += (long)Math.Round(seconds * 1000);
}
