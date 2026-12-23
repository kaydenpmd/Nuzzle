using System.Globalization;
using System.Text;

namespace Tuner.Core.Tests;

/// <summary>
/// Plays a session script to a <see cref="Toy"/> and writes down what
/// happened. This is <c>play</c> in checks/sessions.py, line for line; that
/// file says how to read a script. If one changes, change the other.
/// </summary>
internal static class SessionRunner
{
    public const string EdgeService = "50300001-0023-4bd4-bbd5-a6920e4c5653";

    public static readonly string[] Services =
    [
        "00001800-0000-1000-8000-00805f9b34fb",
        "0000180a-0000-1000-8000-00805f9b34fb",
        EdgeService,
    ];

    public const double Start = 1000.0;
    public const double TickSeconds = 0.05;

    public static List<string> Play(string[] script)
    {
        var clock = new ManualClock(Start);
        var startMilliseconds = clock.Milliseconds;
        var transcript = new List<string>();
        string Elapsed() => Number(clock.Milliseconds - startMilliseconds);
        var toy = new Toy(
            (conn, data) => transcript.Add(Elapsed() + " " + Number(conn) + " " + Encoding.UTF8.GetString(data)),
            clock,
            disconnect: conn => transcript.Add(Elapsed() + " " + Number(conn) + " disconnect"),
            output: (conn, feature, value, milliseconds) => transcript.Add(
                Elapsed() + " " + Number(conn) + " output " + Number(feature) + " " + Number(value) + " " + Number(milliseconds)));

        void Step(double seconds)
        {
            clock.Advance(seconds);
            toy.Tick();
        }

        foreach (var line in script)
        {
            var (op, rest) = Cut(line);
            switch (op)
            {
                case "scanning":
                    toy.HandleEvent(new RadioEvent.Scanning());
                    break;
                case "unavailable":
                {
                    var (reason, detail) = Cut(rest);
                    toy.HandleEvent(new RadioEvent.Unavailable(Enum.Parse<RadioTrouble>(reason, ignoreCase: true), detail));
                    break;
                }
                case "found":
                {
                    var (conn, name) = Cut(rest);
                    toy.HandleEvent(new RadioEvent.Found(Int(conn), name));
                    break;
                }
                case "connected":
                    toy.HandleEvent(new RadioEvent.Connected(Int(rest), Services));
                    break;
                case "using":
                    toy.HandleEvent(new RadioEvent.Using(Int(rest), EdgeService));
                    break;
                case "listening":
                {
                    var (conn, error) = Cut(rest);
                    toy.HandleEvent(new RadioEvent.Listening(Int(conn), error.Length > 0 ? error : null));
                    break;
                }
                case "notified":
                {
                    var (conn, text) = Cut(rest);
                    toy.HandleEvent(new RadioEvent.Notified(Int(conn), Encoding.UTF8.GetBytes(text)));
                    break;
                }
                case "write_failed":
                {
                    var (conn, more) = Cut(rest);
                    var (command, error) = Cut(more);
                    toy.HandleEvent(new RadioEvent.WriteFailed(Int(conn), Encoding.UTF8.GetBytes(command), error));
                    break;
                }
                case "ended":
                {
                    var (conn, text) = Cut(rest);
                    toy.HandleEvent(new RadioEvent.Ended(Int(conn), text));
                    break;
                }
                case "described":
                {
                    var (conn, more) = Cut(rest);
                    var (spec, name) = Cut(more);
                    toy.HandleEvent(new RadioEvent.Described(Int(conn), name, Features.Parse(spec)));
                    break;
                }
                case "battery":
                {
                    var (conn, level) = Cut(rest);
                    toy.HandleEvent(new RadioEvent.Battery(Int(conn), Int(level)));
                    break;
                }
                case "level":
                {
                    var (feature, position) = Cut(rest);
                    toy.SetLevel(Int(position), Int(feature));
                    break;
                }
                case "linked":
                    toy.Linked = rest == "on";
                    break;
                case "move":
                {
                    var (place, position) = Cut(rest);
                    toy.SetPosition(toy.Controls[Int(place)], Int(position));
                    break;
                }
                case "reverse":
                {
                    var (feature, on) = Cut(rest);
                    toy.SetReversed(on == "on", Int(feature));
                    break;
                }
                case "speed":
                    toy.SetSpeed(Int(rest));
                    break;
                case "top":
                    toy.SetTop(Int(rest));
                    break;
                case "bottom":
                    toy.SetBottom(Int(rest));
                    break;
                case "pattern":
                    toy.Pattern = Enum.Parse<VibePattern>(rest, ignoreCase: true);
                    break;
                case "period":
                    toy.Period = double.Parse(rest, CultureInfo.InvariantCulture);
                    break;
                case "stop":
                    toy.Stop();
                    break;
                case "power_off":
                    toy.PowerOff();
                    break;
                case "send":
                    toy.Send(rest);
                    break;
                case "step":
                    Step(double.Parse(rest, CultureInfo.InvariantCulture));
                    break;
                case "run":
                {
                    var ticks = (int)Math.Round(double.Parse(rest, CultureInfo.InvariantCulture) / TickSeconds);
                    for (var tick = 0; tick < ticks; tick++)
                        Step(TickSeconds);
                    break;
                }
                case "state":
                    transcript.Add(StateLine(toy));
                    break;
                case "controls":
                    transcript.Add("= " + string.Join(", ", toy.Controls.Select(c => c.Title + " " + Number(toy.Position(c)) + " of " + Number(c.Steps))));
                    break;
                default:
                    throw new ArgumentException("unknown script line: " + line);
            }
        }

        foreach (var said in toy.Log.Lines)
            transcript.Add("| " + Said(said));
        return transcript;
    }

    /// <summary>A log line without its time.</summary>
    public static string Said(string logLine) => logLine[(logLine.IndexOf("  ", StringComparison.Ordinal) + 2)..];

    public static string StateLine(Toy toy) =>
        "= link=" + LowerFirst(toy.Link.ToString())
        + " name=" + toy.BluetoothName
        + " model=" + toy.Model
        + " firmware=" + toy.Firmware
        + " battery=" + (toy.Battery is { } battery ? Number(battery) : "-")
        + " features=" + Features.Spec(toy.Features)
        + " base=" + string.Join(",", toy.Base.Select(position => Number(position)))
        + " reversed=" + string.Join(",", Enumerable.Range(0, toy.Reversed.Count).Where(index => toy.Reversed[index]).Select(index => Number(index)))
        + " running=" + (toy.IsRunning ? "yes" : "no")
        + " linked=" + (toy.Linked ? "yes" : "no")
        + " speed=" + Number(toy.Speed)
        + " top=" + Number(toy.Top)
        + " bottom=" + Number(toy.Bottom)
        + " pattern=" + LowerFirst(toy.Pattern.ToString())
        + " period=" + toy.Period.ToString("0.0", CultureInfo.InvariantCulture)
        + " display=" + toy.DisplayName
        + " turns_off=" + (toy.CanPowerOff ? "yes" : "no")
        + " problem=" + toy.Problem;

    /// <summary>"deviceType" for "DeviceType": how the Python model spells the same names.</summary>
    public static string LowerFirst(string text) =>
        text.Length == 0 ? text : char.ToLowerInvariant(text[0]) + text[1..];

    private static (string Head, string Tail) Cut(string text)
    {
        var space = text.IndexOf(' ');
        return space < 0 ? (text, "") : (text[..space], text[(space + 1)..]);
    }

    private static int Int(string text) => int.Parse(text, CultureInfo.InvariantCulture);

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
}
