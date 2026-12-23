using System.Globalization;

namespace Tuner.Core;

/// <summary>
/// One part of a toy, as Buttplug's device config gives it: its kind, by
/// Buttplug's name for it, and the lowest and highest values it takes. A
/// rotation whose lowest value is below 0 turns either way.
/// </summary>
public readonly record struct Feature(string Kind, int Low, int High)
{
    public bool TurnsEitherWay => Kind == "rotate" && Low < 0;

    public bool IsSwitch => Features.SwitchKinds.Contains(Kind) && Low == 0 && High == 1;
}

/// <summary>What a <see cref="Control"/> is. The Python model writes each in lower case.</summary>
public enum ControlRole
{
    /// <summary>The Linked motors switch.</summary>
    Linked,
    /// <summary>A part's slider.</summary>
    Level,
    /// <summary>A part that is on or off.</summary>
    Switch,
    /// <summary>The switch that turns a rotation the other way.</summary>
    Reverse,
    /// <summary>The Stroke section's sliders.</summary>
    Speed,
    Top,
    Bottom,
}

/// <summary>
/// One control on the window. <see cref="Feature"/> is the index of the part
/// it drives in the toy's features, -1 for Linked motors. The one slider for
/// linked motors has the index of the motor with the most steps. A slider goes
/// from 0 to <see cref="Steps"/> in steps of <see cref="Step"/>, and shows its
/// position plus <see cref="Offset"/>, followed by <see cref="Unit"/>.
/// </summary>
public sealed record Control(ControlRole Role, int Feature, string Title, int Steps = 1, int Step = 1, int Offset = 0, string Unit = "")
{
    public bool IsSlider => Role is ControlRole.Level or ControlRole.Speed or ControlRole.Top or ControlRole.Bottom;

    /// <summary>The three sliders of the Stroke section.</summary>
    public bool IsStroke => Role is ControlRole.Speed or ControlRole.Top or ControlRole.Bottom;
}

/// <summary>
/// What a toy can do, and the controls the window gives each part of it.
///
/// A toy's features are Buttplug's: each is one thing the toy does, such as
/// vibrate or rotate, or one reading it gives, such as its battery, in the
/// order Buttplug's device config lists them. <see cref="Lovense.Features"/>
/// gives the list for the toys this app drives, and a described toy brings
/// its own.
///
/// This is checks/model/features.py in C#, name for name, and
/// ios/App/Features.swift is the same in Swift. The parity tests hold the
/// three to the same answers.
/// </summary>
public static class Features
{
    /// <summary>Parts that are on or off, when their range is 0 to 1. They get a switch.</summary>
    public static readonly string[] SwitchKinds = ["temperature", "led", "spray"];

    /// <summary>
    /// Parts that move to a position. A toy with one gets the Stroke section,
    /// which drives the first hw_position_with_duration, or the first position
    /// when it has none. Every toy in Buttplug's config that has a position has
    /// a hw_position_with_duration too (Oct 3, 2026).
    /// </summary>
    public static readonly string[] StrokeKinds = ["hw_position_with_duration", "position"];

    /// <summary>
    /// What each part is called in the window. A number follows when a toy has
    /// more than one of a kind. The iPhone's titles are in Features.swift.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> Titles = new Dictionary<string, string>
    {
        ["vibrate"] = "Vibration",
        ["rotate"] = "Rotation",
        ["oscillate"] = "Oscillation",
        ["constrict"] = "Air pump",
        ["temperature"] = "Heat",
        ["led"] = "Light",
        ["spray"] = "Spray",
    };

    public const string LinkedTitle = "Linked motors";
    public const string ReverseTitle = "Reverse rotation";
    public const string SpeedTitle = "Speed";
    public const string TopTitle = "Top";
    public const string BottomTitle = "Bottom";

    /// <summary>The longest a slider is, in steps. A part with a longer range gets 100 steps, shown as a percentage.</summary>
    public const int MostSteps = 100;

    /// <summary>The units a slider's value can have. Each platform writes them its own way (<see cref="Text"/>).</summary>
    public const string Percent = "%";
    public const string Celsius = "°C";
    public const string PerMinute = "per minute";

    /// <summary>The Speed slider, in strokes per minute. 0 is not stroking. One stroke is there and back, two moves.</summary>
    public const int MostSpeed = 120;
    public const int SpeedStep = 5;

    /// <summary>
    /// The value a part rests at: 0, or for heat set in degrees, its lowest
    /// temperature. A rotation that turns either way rests at 0.
    /// </summary>
    public static int Lowest(Feature feature) => Math.Max(feature.Low, 0);

    public static int Span(Feature feature) => feature.High - Lowest(feature);

    /// <summary>How many steps the part's slider has.</summary>
    public static int Steps(Feature feature) => Math.Min(Span(feature), MostSteps);

    /// <summary>
    /// <paramref name="position"/> out of <paramref name="narrow"/>, as a
    /// position out of <paramref name="wide"/>, rounded to the nearest whole
    /// number with halves going up. Whole numbers only, so the three languages
    /// can't disagree. Anything below 1 gives 0.
    /// </summary>
    public static int Scale(int position, int wide, int narrow)
    {
        if (position <= 0 || wide <= 0 || narrow <= 0)
            return 0;
        return (int)((2L * position * wide + narrow) / (2L * narrow));
    }

    /// <summary>What the toy is sent for a slider or switch at <paramref name="position"/>.</summary>
    public static int Value(Feature feature, int position, bool reversed = false)
    {
        position = Math.Max(0, Math.Min(Steps(feature), position));
        var whole = Span(feature);
        var sent = Lowest(feature) + (whole <= MostSteps ? position : Scale(position, whole, MostSteps));
        return reversed ? -sent : sent;
    }

    /// <summary>What a stroker is sent for a position given as a percentage of its range.</summary>
    public static int PercentValue(Feature feature, int percent)
    {
        percent = Math.Max(0, Math.Min(100, percent));
        return feature.Low + Scale(percent, feature.High - feature.Low, 100);
    }

    /// <summary>The index of the part the Stroke section drives, if the toy has one.</summary>
    public static int? StrokeFeature(IReadOnlyList<Feature> features)
    {
        foreach (var kind in StrokeKinds)
        {
            for (var index = 0; index < features.Count; index++)
            {
                if (features[index].Kind == kind)
                    return index;
            }
        }
        return null;
    }

    /// <summary>
    /// The controls a toy with these features gets, in the order the window
    /// shows them.
    ///
    /// Each part gets one control, in the order the toy lists them. Linked
    /// motors goes first, for two or more vibration motors. While it's on
    /// (<paramref name="linked"/>), the motors share one slider, in the first
    /// one's place and with the range of the motor with the most steps. A
    /// rotation that turns either way has Reverse rotation under it. A
    /// stroker's parts that move get the Stroke section's three sliders, last.
    /// A stroker that also oscillates, as the Solace Pro and the OSSM do,
    /// takes either a position or a speed for the same motion, so its
    /// oscillation gets no control of its own.
    /// </summary>
    public static IReadOnlyList<Control> Controls(IReadOnlyList<Feature> features, bool linked)
    {
        var stroke = StrokeFeature(features);
        bool Shown(Feature feature) =>
            Titles.ContainsKey(feature.Kind) && !(feature.Kind == "oscillate" && stroke is not null);
        Control Level(int index, string title)
        {
            var feature = features[index];
            var (offset, unit) = Span(feature) > MostSteps
                ? (0, Percent)
                : (Lowest(feature), feature.Kind == "temperature" ? Celsius : "");
            return new Control(ControlRole.Level, index, title, Steps(feature), 1, offset, unit);
        }

        var counts = new Dictionary<string, int>();
        foreach (var feature in features)
        {
            if (Shown(feature))
                counts[feature.Kind] = counts.GetValueOrDefault(feature.Kind) + 1;
        }

        var found = new List<Control>();
        int[] motors = [.. Enumerable.Range(0, features.Count).Where(index => features[index].Kind == "vibrate")];
        if (motors.Length >= 2)
            found.Add(new Control(ControlRole.Linked, -1, LinkedTitle));
        var seen = new Dictionary<string, int>();
        for (var index = 0; index < features.Count; index++)
        {
            var feature = features[index];
            if (!Shown(feature))
                continue;
            var title = Titles[feature.Kind];
            if (linked && motors.Length >= 2 && feature.Kind == "vibrate")
            {
                // The first of the motors that have the most steps.
                if (index == motors[0])
                    found.Add(Level(motors.MaxBy(motor => Steps(features[motor])), title));
                continue;
            }
            seen[feature.Kind] = seen.GetValueOrDefault(feature.Kind) + 1;
            var number = counts[feature.Kind] > 1 ? " " + Number(seen[feature.Kind]) : "";
            if (feature.IsSwitch)
            {
                found.Add(new Control(ControlRole.Switch, index, title + number));
                continue;
            }
            found.Add(Level(index, title + number));
            if (feature.TurnsEitherWay)
                found.Add(new Control(ControlRole.Reverse, index, ReverseTitle + number));
        }
        if (stroke is { } stroker)
        {
            found.Add(new Control(ControlRole.Speed, stroker, SpeedTitle, MostSpeed, SpeedStep, 0, PerMinute));
            found.Add(new Control(ControlRole.Top, stroker, TopTitle, 100, 1, 0, Percent));
            found.Add(new Control(ControlRole.Bottom, stroker, BottomTitle, 100, 1, 0, Percent));
        }
        return found;
    }

    /// <summary>
    /// A slider's value as the window shows it beside the slider: "12",
    /// "45%", "40 °C", "60 per minute". Microsoft puts a space between a
    /// number and its unit, and none before a percent sign.
    /// </summary>
    public static string Text(Control control, int position)
    {
        var shown = Number(position + control.Offset);
        return control.Unit switch
        {
            "" => shown,
            Percent => shown + "%",
            _ => shown + " " + control.Unit,
        };
    }

    /// <summary>A feature list as one line of text, "vibrate:0:20,battery:0:100", for the sessions' scripts and transcripts.</summary>
    public static string Spec(IEnumerable<Feature> features) =>
        string.Join(",", features.Select(f => f.Kind + ":" + Number(f.Low) + ":" + Number(f.High)));

    /// <summary>The other way: a line from <see cref="Spec"/> back into features.</summary>
    public static IReadOnlyList<Feature> Parse(string text) =>
        text.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Split(':'))
            .Select(part => new Feature(part[0], int.Parse(part[1], CultureInfo.InvariantCulture), int.Parse(part[2], CultureInfo.InvariantCulture)))
            .ToArray();

    /// <summary>The features as the log says them: "vibrate 0 to 20, battery 0 to 100".</summary>
    public static string Described(IEnumerable<Feature> features) =>
        string.Join(", ", features.Select(f => f.Kind + " " + Number(f.Low) + " to " + Number(f.High)));

    /// <summary>A number as the log and the sessions write it, whatever language Windows is in.</summary>
    internal static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
