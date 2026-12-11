using System.Text;

namespace Tuner.Core;

/// <summary>Which toy <see cref="DemoRadio"/> pretends to be.</summary>
public enum DemoToy { Edge, Hush }

/// <summary>
/// A pretend toy, for <c>Nuzzle.exe --demo</c>: the window with something to
/// show and nothing real on the other end. No Bluetooth is touched.
///
/// It behaves like an Edge (or, with <c>--demo-toy hush</c>, a one-motor
/// Hush): seen a second and a half after the start, it answers DeviceType and
/// Battery. It answers the rest as the owner's Edge 2 did on 29 Nov 2026: each
/// command comes back with a second semicolon, and <c>PowerOff;</c> gets
/// <c>POWEROFF;</c>. The pretend Hush answers the same way, which no real
/// Hush has been seen to do. When <see cref="Toy"/> lets that connection go,
/// the pretend toy is found again three seconds later.
///
/// It keeps no thread or timer of its own. Whoever owns it calls
/// <see cref="Tick"/>, as they do for <see cref="Toy.Tick"/>, and anything
/// that has come due is reported then. That makes it exact under a
/// <see cref="ManualClock"/>, which is how the tests run a whole session.
/// </summary>
public sealed class DemoRadio : IRadio
{
    public const string EdgeService = "50300001-0023-4bd4-bbd5-a6920e4c5653";

    private static readonly string[] Services =
    [
        "00001800-0000-1000-8000-00805f9b34fb",
        "0000180a-0000-1000-8000-00805f9b34fb",
        EdgeService,
    ];

    private readonly IClock _clock;
    private readonly string _name;
    private readonly string _identity;
    private readonly List<(double Due, RadioEvent Event)> _pending = [];
    private int _conn;
    private bool _started;
    private bool _closed;

    public DemoRadio(IClock clock, DemoToy toy = DemoToy.Edge)
    {
        _clock = clock;
        var hush = toy == DemoToy.Hush;
        _name = hush ? "LVS-Hush11" : "LVS-Edge36";
        _identity = hush ? "Z:11:0082059AD3BD;" : "P:36:0082059AD3BD;";
    }

    public event Action<RadioEvent>? Event;

    /// <summary>Every command the pretend toy has been sent, in order.</summary>
    public List<string> Written { get; } = [];

    public void Start()
    {
        if (_started)
            return;
        _started = true;
        Later(0, new RadioEvent.Scanning());
        Appear(1.5);
    }

    private void Appear(double after)
    {
        var conn = ++_conn;
        Later(after, new RadioEvent.Found(conn, _name));
        Later(after + 0.6, new RadioEvent.Connected(conn, Services));
        Later(after + 0.6, new RadioEvent.Using(conn, EdgeService));
        Later(after + 0.7, new RadioEvent.Listening(conn, null));
    }

    public void Write(int conn, byte[] data)
    {
        if (_closed || conn != _conn)
            return;
        var command = Encoding.UTF8.GetString(data);
        Written.Add(command);
        switch (command)
        {
            case Lovense.DeviceType:
                Say(conn, _identity);
                break;
            case Lovense.Battery:
                Say(conn, "85;");
                break;
            case Lovense.PowerOff:
                Say(conn, "POWEROFF;");
                break;
            default:
                Say(conn, command + ";");
                break;
        }
    }

    public void Disconnect(int conn)
    {
        if (_closed || conn != _conn)
            return;
        Later(0, new RadioEvent.Ended(conn, "Disconnected"));
        Later(0, new RadioEvent.Scanning());
        Appear(3.3);
    }

    private void Say(int conn, string reply) =>
        Later(0.05, new RadioEvent.Notified(conn, Encoding.UTF8.GetBytes(reply)));

    private void Later(double seconds, RadioEvent radioEvent) =>
        _pending.Add((_clock.Now + seconds, radioEvent));

    /// <summary>Reports everything that has come due, oldest first.</summary>
    public void Tick()
    {
        if (_closed)
            return;
        var now = _clock.Now;
        while (true)
        {
            var next = -1;
            for (var index = 0; index < _pending.Count; index++)
            {
                if (_pending[index].Due <= now + Toy.Slack && (next < 0 || _pending[index].Due < _pending[next].Due))
                    next = index;
            }
            if (next < 0)
                return;
            var due = _pending[next].Event;
            _pending.RemoveAt(next);
            // What is said here may queue more (a reply to a write made in the
            // handler), which the loop picks up when its time comes.
            Event?.Invoke(due);
        }
    }

    public Task CloseAsync(TimeSpan patience)
    {
        _closed = true;
        _pending.Clear();
        return Task.CompletedTask;
    }
}
