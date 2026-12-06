using System.Text;

namespace Tuner.Core;

public enum Link
{
    BluetoothOff,
    NotAllowed,
    Unsupported,
    Searching,
    /// <summary>The toy's name is in <see cref="Toy.BluetoothName"/>.</summary>
    Connecting,
    Ready,
}

/// <summary>
/// One Lovense toy: keeping it at the levels the window asks for.
///
/// This is the logic of ios/App/Toy.swift in C#: what is sent, when, and what
/// is made of each reply. Core Bluetooth's half of that file (scanning,
/// connecting, finding the two characteristics) is a class of its own here,
/// WindowsRadio, which reports to <see cref="HandleEvent"/>.
///
/// Everything in this class runs on one thread, the window's. Nothing here
/// touches Bluetooth or the clock directly: bytes go out through the write
/// function given to the constructor, a connection to let go goes to its
/// disconnect function, and the time comes from an <see cref="IClock"/>, so
/// the tests run all of it with neither.
///
/// checks/model/toy.py is the same class in Python, method for method. It is
/// what the expected values in the tests were worked out with.
/// </summary>
public sealed class Toy
{
    /// <summary>Seconds between pump runs: ten a second.</summary>
    public const double PumpInterval = 0.1;
    public const double BatteryInterval = 60.0;
    /// <summary>
    /// How soon the battery is asked again when the toy's first answer is 0.
    /// The owner's Edge 2 answered 0 first each time it had been switched off
    /// and on, and a real reading a minute later (29 Nov 2026).
    /// </summary>
    public const double BatteryRetryInterval = 5.0;
    /// <summary><c>DeviceType;</c> is asked up to five times half a second apart, the same schedule Buttplug uses.</summary>
    public const double IdentifyInterval = 0.5;
    public const int IdentifyTries = 5;
    /// <summary>A reply is a few dozen characters at most. Anything this long without a semicolon is noise.</summary>
    public const int IncomingLimit = 200;
    /// <summary>
    /// A timer due within a nanosecond is due. Its times are sums of tenths of
    /// a second, which a binary fraction only comes close to, and without this
    /// a beat can land a whole tick late.
    /// </summary>
    public const double Slack = 1e-9;

    private readonly Action<int, byte[]> _write;
    private readonly Action<int>? _disconnect;
    private readonly IClock _clock;

    private readonly int[] _base = [0, 0];
    private VibePattern _pattern = VibePattern.Steady;
    private double _patternStart;
    private double _period = 2.0;

    /// <summary>Which of the radio's connections this is. Null means no toy.</summary>
    private int? _conn;
    /// <summary>True once the radio has found the characteristic to write to.</summary>
    private bool _attached;
    /// <summary>Replies can arrive split across notifications, so they collect here until a semicolon closes one.</summary>
    private string _incoming = "";
    /// <summary>The level last written to each motor. Null means "unknown, send it".</summary>
    private readonly int?[] _sent = [null, null];
    private int _identifyTries;
    // When each timer next fires, on the clock. Null means it isn't running.
    private double? _identifyAt;
    private double? _pumpAt;
    private double? _batteryAt;

    /// <param name="write">Takes a connection's number and the bytes for it. <see cref="IRadio.Write"/> is one.</param>
    /// <param name="disconnect">Takes the number of a connection to let go at once. <see cref="IRadio.Disconnect"/> is one.</param>
    public Toy(Action<int, byte[]> write, IClock clock, ToyLog? log = null, Action<int>? disconnect = null)
    {
        _write = write;
        _disconnect = disconnect;
        _clock = clock;
        Log = log ?? new ToyLog();
        _patternStart = clock.Now;
    }

    /// <summary>A toy driven through <paramref name="radio"/>, its writes and its disconnects both: what the app and the demo use.</summary>
    public Toy(IRadio radio, IClock clock, ToyLog? log = null)
        : this(radio.Write, clock, log, radio.Disconnect)
    {
    }

    public ToyLog Log { get; }

    // -- What the window reads

    public Link Link { get; private set; } = Link.Searching;

    public string BluetoothName { get; private set; } = "";

    /// <summary>The toy's own model code, e.g. "P" for an Edge. Empty until it answers.</summary>
    public string Model { get; private set; } = "";

    public string Firmware { get; private set; } = "";

    public int? Battery { get; private set; }

    /// <summary>
    /// What Bluetooth said was wrong, when it was something <see cref="Link"/>
    /// has no case for. Windows only; the window shows it under the status.
    /// </summary>
    public string Problem { get; private set; } = "";

    /// <summary>
    /// What the sliders ask for, 0...20 per motor, before any pattern. Always
    /// two entries; a one-motor toy uses the first.
    /// </summary>
    public IReadOnlyList<int> Base => _base;

    public bool Linked { get; set; } = true;

    /// <summary>
    /// Seconds per pattern cycle. The pattern keeps its place in the cycle
    /// and goes on at the new speed. Without this, moving the Cycle slider
    /// jumped it to another place in the cycle at every step.
    /// </summary>
    public double Period
    {
        get => _period;
        set
        {
            if (value == _period)
                return;
            var now = _clock.Now;
            _patternStart = now - (now - _patternStart) * value / _period;
            _period = value;
        }
    }

    public VibePattern Pattern
    {
        get => _pattern;
        set
        {
            _pattern = value;
            _patternStart = _clock.Now;
        }
    }

    public int MotorCount => Lovense.MotorCount(Model);

    public bool IsRunning => _base[0] > 0 || _base[1] > 0;

    public string DisplayName
    {
        get
        {
            if (Lovense.FriendlyName(Model) is { } known)
                return "Lovense " + known;
            return BluetoothName.Length > 0 ? BluetoothName : "Toy";
        }
    }

    // -- What the window can ask for

    public void SetLevel(int level, int motor)
    {
        // Only a toy that is ready can be given a level. Without this, a
        // slider still being dragged at the moment the connection drops would
        // leave its level behind, and the toy would start by itself when it
        // came back.
        if (Link != Link.Ready)
            return;
        level = Lovense.Clamp(level);
        if (Linked || MotorCount == 1)
        {
            _base[0] = level;
            _base[1] = level;
        }
        else if (motor >= 0 && motor < _base.Length)
        {
            _base[motor] = level;
        }
    }

    /// <summary>Everything to zero, written now rather than on the next tick.</summary>
    public void Stop()
    {
        _base[0] = 0;
        _base[1] = 0;
        Pump();
    }

    public void PowerOff()
    {
        Stop();
        Send(Lovense.PowerOff);
    }

    // -- Keeping the toy at the asked-for levels

    /// <summary>
    /// Runs whatever is due. The window calls this many times a second; each
    /// timer inside keeps its own pace.
    /// </summary>
    public void Tick()
    {
        var now = _clock.Now;
        if (Due(_identifyAt, now))
        {
            _identifyAt = null;
            Identify();
        }
        if (Link != Link.Ready)
            return;
        if (Due(_batteryAt, now))
        {
            _batteryAt = Next(_batteryAt!.Value, BatteryInterval, now);
            Send(Lovense.Battery);
        }
        if (Due(_pumpAt, now))
        {
            _pumpAt = Next(_pumpAt!.Value, PumpInterval, now);
            Pump();
        }
    }

    /// <summary>
    /// Runs ten times a second while connected. Works out what each motor
    /// should be doing right now and writes only what changed, which is also
    /// what keeps a dragged slider from flooding the toy with commands.
    /// </summary>
    private void Pump()
    {
        if (Link != Link.Ready)
            return;
        var strength = _pattern.Strength(_clock.Now - _patternStart, Period);
        if (MotorCount == 1)
        {
            var want = VibePatterns.Level(_base[0], strength);
            if (_sent[0] != want && Send(Lovense.VibrateAll(want)))
                _sent[0] = want;
        }
        else
        {
            for (var motor = 0; motor < 2; motor++)
            {
                var want = VibePatterns.Level(_base[motor], strength);
                if (_sent[motor] != want && Send(Lovense.Vibrate(motor + 1, want)))
                    _sent[motor] = want;
            }
        }
    }

    public bool Send(string command)
    {
        if (_conn is not { } conn || !_attached)
            return false;
        _write(conn, Encoding.UTF8.GetBytes(command));
        Log.Add("→ " + command);
        return true;
    }

    // -- Finding and losing the toy

    /// <summary>
    /// Forgets the current toy. The sliders go to zero so that a reconnect
    /// never starts the toy on its own.
    /// </summary>
    private void Reset()
    {
        _conn = null;
        _attached = false;
        _identifyAt = null;
        _pumpAt = null;
        _batteryAt = null;
        _incoming = "";
        _sent[0] = null;
        _sent[1] = null;
        _identifyTries = 0;
        _base[0] = 0;
        _base[1] = 0;
        Battery = null;
        Model = "";
        Firmware = "";
        BluetoothName = "";
    }

    /// <summary>
    /// Asks the toy what it is, up to five times half a second apart. A toy
    /// that never answers is still usable.
    /// </summary>
    private void Identify()
    {
        if (Link == Link.Ready || _conn is null)
            return;
        if (_identifyTries >= IdentifyTries)
        {
            Model = Lovense.ModelFromBluetoothName(BluetoothName) ?? "";
            var guess = Model.Length > 0 ? "model " + Model : "a one-motor toy";
            Log.Add("No DeviceType answer. Treating it as " + guess);
            BecomeReady();
            return;
        }
        _identifyTries++;
        Send(Lovense.DeviceType);
        _identifyAt = _clock.Now + IdentifyInterval;
    }

    private void BecomeReady()
    {
        if (Link == Link.Ready)
            return;
        Link = Link.Ready;
        _sent[0] = null;
        _sent[1] = null;
        var now = _clock.Now;
        _pumpAt = now + PumpInterval;
        _batteryAt = now + BatteryInterval;
        Send(Lovense.Battery);
    }

    private void Handle(string message)
    {
        Log.Add("← " + message);
        var reply = Lovense.Parse(message);
        switch (reply.Kind)
        {
            case ReplyKind.DeviceType:
                if (Model != reply.Model)
                {
                    Model = reply.Model;
                    _sent[0] = null;
                    _sent[1] = null;
                }
                Firmware = reply.Firmware;
                BecomeReady();
                break;
            case ReplyKind.Battery:
                if (reply.Level == 0 && Battery is null)
                {
                    // Not measured yet, so not shown. Asked again soon.
                    _batteryAt = _clock.Now + BatteryRetryInterval;
                }
                else
                {
                    Battery = reply.Level;
                }
                break;
            case ReplyKind.PowerOff:
                // The toy is turning off. Windows hadn't noticed one 8.75
                // seconds after the app's own PowerOff; (29 Nov 2026), so
                // the connection ends here.
                Abandon("Turned off");
                break;
        }
    }

    /// <summary>
    /// Ends the connection from this side, as if it had dropped: says why in
    /// the log, forgets the toy, and tells the radio to let it go.
    /// Toy.swift's abandon does the same.
    /// </summary>
    private void Abandon(string reason)
    {
        var conn = _conn;
        Log.Add(reason);
        Reset();
        Link = Link.Searching;
        if (conn is { } gone)
            _disconnect?.Invoke(gone);
    }

    // -- What the radio reports

    public void HandleEvent(RadioEvent radioEvent)
    {
        switch (radioEvent)
        {
            case RadioEvent.Scanning:
                Problem = "";
                Link = Link.Searching;
                Log.Add("Searching");
                return;

            case RadioEvent.Unavailable unavailable:
                Reset();
                Problem = "";
                switch (unavailable.Reason)
                {
                    case RadioTrouble.Off:
                        Link = Link.BluetoothOff;
                        break;
                    case RadioTrouble.Denied:
                        Link = Link.NotAllowed;
                        break;
                    case RadioTrouble.Missing:
                        Link = Link.Unsupported;
                        break;
                    default:
                        Link = Link.Searching;
                        Problem = unavailable.Detail;
                        break;
                }
                Log.Add("Bluetooth isn't available: " + unavailable.Detail);
                return;

            case RadioEvent.Found found:
                if (_conn is not null)
                    return;
                _conn = found.Conn;
                BluetoothName = found.Name;
                Link = Link.Connecting;
                Log.Add("Found " + found.Name);
                return;
        }

        // Everything below belongs to one connection.
        if (radioEvent is not RadioEvent.OfConnection ofConnection || ofConnection.Conn != _conn)
            return;

        switch (radioEvent)
        {
            case RadioEvent.Connected connected:
                Log.Add("Connected");
                Log.Add("Services: " + string.Join(", ", connected.Services.Select(ShortUuid)));
                break;
            case RadioEvent.Using usingService:
                _attached = true;
                Log.Add("Using service " + ShortUuid(usingService.Service));
                break;
            case RadioEvent.Listening listening:
                if (!string.IsNullOrEmpty(listening.Error))
                    Log.Add("Couldn't listen for replies: " + listening.Error);
                _identifyTries = 0;
                Identify();
                break;
            case RadioEvent.Notified notified:
                Notified(notified.Data);
                break;
            case RadioEvent.WriteFailed failed:
                Log.Add("Couldn't send " + Encoding.UTF8.GetString(failed.Data) + " (" + failed.Error + ")");
                // Whatever the toy is doing now, it isn't known any more. The
                // next pump sends every level again.
                _sent[0] = null;
                _sent[1] = null;
                break;
            case RadioEvent.Ended ended:
                Log.Add(ended.Text);
                Reset();
                Link = Link.Searching;
                break;
        }
    }

    private void Notified(byte[] data)
    {
        _incoming += Encoding.UTF8.GetString(data);
        int end;
        while ((end = _incoming.IndexOf(';')) >= 0)
        {
            var message = _incoming[..end];
            _incoming = _incoming[(end + 1)..];
            // The Edge 2 answers each Vibrate command with the command and a
            // second semicolon ("Vibrate1:3;;"). Nothing between the two is a reply.
            if (message.Length > 0)
                Handle(message);
        }
        if (_incoming.Length > IncomingLimit)
            _incoming = "";
    }

    internal static bool Due(double? at, double now) => at is { } time && now >= time - Slack;

    /// <summary>
    /// When a repeating timer fires next. After a long stall (a sleeping PC)
    /// it starts over from now rather than firing once for every beat it missed.
    /// </summary>
    private static double Next(double due, double interval, double now)
    {
        due += interval;
        return due > now + Slack ? due : now + interval;
    }

    private const string BluetoothBaseTail = "-0000-1000-8000-00805F9B34FB";

    /// <summary>
    /// A UUID the way the iPhone's log prints it: upper case, and four digits
    /// for the standard short ones. Windows always gives the long form.
    /// </summary>
    public static string ShortUuid(string uuid)
    {
        uuid = uuid.ToUpperInvariant();
        if (uuid.Length == 36 && uuid.StartsWith("0000", StringComparison.Ordinal) && uuid.EndsWith(BluetoothBaseTail, StringComparison.Ordinal))
            return uuid.Substring(4, 4);
        return uuid;
    }
}
