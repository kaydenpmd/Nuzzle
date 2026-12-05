using System.Text;

namespace Tuner.Core.Tests;

/// <summary>
/// A <see cref="Toy"/> with a clock that moves when told to, and a record of
/// its writes and of the connections it let go. The Python model's tests have
/// the same one (checks/tests/test_model.py).
/// </summary>
internal sealed class Rig
{
    public const string Edge = "P:36:0082059AD3BD;";
    public const string Hush = "Z:11:0082059AD3BD;";

    public Rig()
    {
        Toy = new Toy((conn, data) => Written.Add((conn, Encoding.UTF8.GetString(data))), Clock, disconnect: Disconnected.Add);
    }

    public ManualClock Clock { get; } = new();

    public List<(int Conn, string Command)> Written { get; } = [];

    public List<int> Disconnected { get; } = [];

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
