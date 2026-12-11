namespace Tuner.Core;

/// <summary>
/// A shape laid over the slider levels as time passes.
///
/// The sliders say how strong; the pattern says what fraction of that to send
/// right now. Patterns are driven from the PC ten times a second (see
/// <see cref="Toy.Tick"/>), so they run for as long as the app is open and the
/// PC is awake.
///
/// This is ios/App/VibePattern.swift in C#.
/// </summary>
public enum VibePattern
{
    Steady,
    Pulse,
    Wave,
    Climb,
}

public static class VibePatterns
{
    /// <summary>In the order the window offers them.</summary>
    public static readonly VibePattern[] All =
        [VibePattern.Steady, VibePattern.Pulse, VibePattern.Wave, VibePattern.Climb];

    public static string Title(this VibePattern pattern) => pattern switch
    {
        VibePattern.Steady => "Steady",
        VibePattern.Pulse => "Pulse",
        VibePattern.Wave => "Wave",
        VibePattern.Climb => "Climb",
        _ => pattern.ToString(),
    };

    /// <summary>
    /// The fraction of the slider level to send, 0...1, <paramref name="time"/>
    /// seconds into a pattern whose cycle lasts <paramref name="period"/> seconds.
    /// </summary>
    public static double Strength(this VibePattern pattern, double time, double period)
    {
        // Written as "not greater than" so that a NaN lands here too.
        if (pattern == VibePattern.Steady || !(period > 0) || !(time >= 0))
            return 1.0;
        var phase = (time / period) % 1.0;  // 0..<1
        switch (pattern)
        {
            case VibePattern.Pulse:
                // On for the first half of the cycle, off for the second.
                return phase < 0.5 ? 1.0 : 0.0;
            case VibePattern.Wave:
                // Swells from nothing to full and back, smoothly.
                return 0.5 - 0.5 * Math.Cos(2 * Math.PI * phase);
            default:
                // Climb: builds from nothing to full, then drops and starts over.
                return phase;
        }
    }

    /// <summary>
    /// The whole-number value to send for a motor whose slider asks for
    /// <paramref name="baseLevel"/>, under a pattern at <paramref name="strength"/>.
    /// Halves round away from zero, as Swift's <c>rounded()</c> does: a slider
    /// at 5 at half strength sends 3.
    /// </summary>
    public static int Level(int baseLevel, double strength) =>
        (int)Math.Round(baseLevel * strength, MidpointRounding.AwayFromZero);
}
