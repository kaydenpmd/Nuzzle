using System.Text;

namespace Tuner.Core.Tests;

/// <summary>
/// A <see cref="Toy"/> with a clock that moves when told to, and a record of
/// its writes, of the values it sent a described toy and of the connections
/// it let go. The Python model's tests have the same one
/// (checks/tests/test_model.py).
/// </summary>
internal sealed class Rig
{
    public const string Edge = "P:36:0082059AD3BD;";
    public const string Hush = "Z:11:0082059AD3BD;";

    public Rig()
    {
        Toy = new Toy((conn, data) => Written.Add((conn, Encoding.UTF8.GetString(data))), Clock, disconnect: Disconnected.Add,
            output: (conn, feature, value, milliseconds) => Outputs.Add((conn, feature, value, milliseconds)));
    }

    public ManualClock Clock { get; } = new();

    public List<(int Conn, string Command)> Written { get; } = [];

    public List<int> Disconnected { get; } = [];

    /// <summary>What a described toy was sent.</summary>
    public List<(int Conn, int Feature, int Value, int Milliseconds)> Outputs { get; } = [];

    public Toy Toy { get; }

    /// <summary>
    /// What was written since the last look, as one line: "Vibrate1:0; Vibrate2:0;".
    /// Empty when nothing was.
    /// </summary>
    public string Take()
    {
        var commands = string.Join(" ", Written.Select(w => w.Command));
        Written.Clear();
        return commands;
    }

    public void Notify(string text, int conn = 1) =>
        Toy.HandleEvent(new RadioEvent.Notified(conn, Encoding.UTF8.GetBytes(text)));

    /// <summary>Everything the radio reports up to the moment replies can arrive.</summary>
    public void Connect(string name = "LVS-Edge36", int conn = 1)
    {
        Toy.HandleEvent(new RadioEvent.Scanning());
        Toy.HandleEvent(new RadioEvent.Found(conn, name));
        Toy.HandleEvent(new RadioEvent.Connected(conn, SessionRunner.Services));
        Toy.HandleEvent(new RadioEvent.Using(conn, SessionRunner.EdgeService));
        Toy.HandleEvent(new RadioEvent.Listening(conn, null));
    }

    /// <summary>
    /// Connected, identified, and past the first pump, with nothing left in
    /// the record of writes.
    /// </summary>
    public void Ready(string identity = Edge, string name = "LVS-Edge36", int conn = 1)
    {
        Connect(name, conn);
        Notify(identity, conn);
        Step(0.1);
        Take();
    }

    /// <summary>
    /// One of the demo's pretend toys that bring their own features: found,
    /// ready and past its first pump, with nothing left in the record of
    /// values.
    /// </summary>
    public void Described(DemoToy toy)
    {
        var (name, spec) = DemoRadio.Pretend[toy];
        Toy.HandleEvent(new RadioEvent.Scanning());
        Toy.HandleEvent(new RadioEvent.Found(1, name));
        Toy.HandleEvent(new RadioEvent.Described(1, name, Features.Parse(spec)));
        Step(0.1);
        Outputs.Clear();
    }

    public void Step(double seconds)
    {
        Clock.Advance(seconds);
        Toy.Tick();
    }

    /// <summary>Lets time pass the way the app does: a tick every 50 ms.</summary>
    public void Run(double seconds, double tick = 0.05)
    {
        var steps = (int)Math.Round(seconds / tick);
        for (var step = 0; step < steps; step++)
            Step(tick);
    }

    /// <summary>The log without its times.</summary>
    public List<string> Said() => Toy.Log.Lines.Select(SessionRunner.Said).ToList();
}
