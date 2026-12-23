namespace Tuner.Core;

public enum ThemeChoice { System, Light, Dark }

/// <summary>Which moment of the pretend toy's session --screenshot shows.</summary>
public enum DemoPhase
{
    /// <summary>Connected and answering, with nothing running: the window as a toy first shows up in it.</summary>
    Ready,
    /// <summary>Before the pretend toy is found.</summary>
    Searching,
    /// <summary>Bluetooth turned off, for the window's InfoBar.</summary>
    BluetoothOff,
    /// <summary>
    /// Every slider three fifths of the way along, Top at 90 and Bottom at 10,
    /// every switch on, and Wave chosen, so every control shows.
    /// </summary>
    Running,
}

/// <summary>
/// The command line, parsed. Issun's Startup/StartupOptions.cs, with Tuner's
/// options. An argument it doesn't know is a problem, not something to pass
/// over: a mistyped --screenshot would otherwise open the window and start
/// looking for a real toy.
///
///   Nuzzle.exe                         the real thing
///   Nuzzle.exe --demo                  a pretend Edge; no Bluetooth is touched
///   Nuzzle.exe --demo --demo-toy hush  a pretend one-motor toy; nora, max, keon and vibsiren are pretend toys with other features
///   Nuzzle.exe --screenshot a.png [--theme light|dark] [--demo-phase searching|bluetooth-off|ready|running] [--expanded] [--demo-toy hush]
///                                      renders the window's content with the pretend toy to a PNG, and exits;
///                                      nothing appears on screen
/// </summary>
public sealed record StartupOptions
{
    /// <summary>--demo: the pretend toy. No Bluetooth is touched.</summary>
    public bool Demo { get; init; }

    /// <summary>--demo-toy edge|hush|nora|max|keon|vibsiren: which toy the pretend one is.</summary>
    public DemoToy DemoToy { get; init; } = DemoToy.Edge;

    /// <summary>--screenshot &lt;png&gt;: render the window's content offscreen to this file and exit. Always with the pretend toy.</summary>
    public string? ScreenshotPath { get; init; }

    /// <summary>--theme light|dark|system: a theme in place of Windows' own mode. For screenshots of both.</summary>
    public ThemeChoice Theme { get; init; } = ThemeChoice.System;

    /// <summary>--demo-phase searching|bluetooth-off|ready|running: the moment a screenshot shows.</summary>
    public DemoPhase DemoPhase { get; init; } = DemoPhase.Ready;

    /// <summary>--expanded: a screenshot with the log open.</summary>
    public bool Expanded { get; init; }

    public IReadOnlyList<string> Problems { get; init; } = [];

    public static StartupOptions Parse(IReadOnlyList<string> args)
    {
        var options = new StartupOptions();
        var problems = new List<string>();

        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            string? Next()
            {
                if (i + 1 < args.Count && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
                    return args[++i];
                problems.Add(arg + " needs a value");
                return null;
            }

            switch (arg.ToLowerInvariant())
            {
                case "--demo":
                    options = options with { Demo = true };
                    break;
                case "--demo-toy":
                    switch (Next()?.ToLowerInvariant())
                    {
                        case "edge": options = options with { DemoToy = DemoToy.Edge }; break;
                        case "hush": options = options with { DemoToy = DemoToy.Hush }; break;
                        case "nora": options = options with { DemoToy = DemoToy.Nora }; break;
                        case "max": options = options with { DemoToy = DemoToy.Max }; break;
                        case "keon": options = options with { DemoToy = DemoToy.Keon }; break;
                        case "vibsiren": options = options with { DemoToy = DemoToy.VibSiren }; break;
                        case null: break;
                        case var other: problems.Add("--demo-toy takes edge, hush, nora, max, keon or vibsiren, not " + other); break;
                    }
                    break;
                case "--screenshot":
                    if (Next() is { } png)
                        options = options with { ScreenshotPath = png };
                    break;
                case "--theme":
                    switch (Next()?.ToLowerInvariant())
                    {
                        case "light": options = options with { Theme = ThemeChoice.Light }; break;
                        case "dark": options = options with { Theme = ThemeChoice.Dark }; break;
                        case "system": options = options with { Theme = ThemeChoice.System }; break;
                        case null: break;
                        case var other: problems.Add("--theme takes light, dark or system, not " + other); break;
                    }
                    break;
                case "--demo-phase":
                    switch (Next()?.ToLowerInvariant())
                    {
                        case "searching": options = options with { DemoPhase = DemoPhase.Searching }; break;
                        case "bluetooth-off": options = options with { DemoPhase = DemoPhase.BluetoothOff }; break;
                        case "ready": options = options with { DemoPhase = DemoPhase.Ready }; break;
                        case "running": options = options with { DemoPhase = DemoPhase.Running }; break;
                        case null: break;
                        case var other: problems.Add("--demo-phase takes searching, bluetooth-off, ready or running, not " + other); break;
                    }
                    break;
                case "--expanded":
                    options = options with { Expanded = true };
                    break;
                default:
                    problems.Add("unknown argument " + arg);
                    break;
            }
        }

        return options with { Problems = problems };
    }
}
