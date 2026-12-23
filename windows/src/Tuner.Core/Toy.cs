using System.Text;
using Parts = Tuner.Core.Features;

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
/// One toy: keeping it at the levels the window asks for.
///
/// A toy comes one of two ways. A Lovense toy is found by Bluetooth and asked
/// what it is, and <see cref="Lovense"/> says what it can do and writes its
/// commands. A described toy comes with a list of its features from the radio
/// (<see cref="RadioEvent.Described"/>), and its values go back to the radio
/// as numbers (<see cref="IRadio.Output"/>). The demo's pretend Nora, Max, Keon
/// and VibSiren are described toys.
///
/// This is the logic of ios/App/Toy.swift in C#: what is sent, when, and what
/// is made of each reply. Core Bluetooth's half of that file (scanning,
/// connecting, finding the two characteristics) is a class of its own here,
/// WindowsRadio, which reports to <see cref="HandleEvent"/>.
///
/// Everything in this class runs on one thread, the window's. Nothing here
/// touches Bluetooth or the clock directly: bytes go out through the write
/// function given to the constructor, a described toy's values through its
/// output function, a connection to let go goes to its disconnect function,
/// and the time comes from an <see cref="IClock"/>, so the tests run all of it
/// with neither.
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
    /// The Edge 2 answered 0 first each time it had been switched off
    /// and on, and a real reading a minute later (Nov 29, 2026).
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
    private readonly Action<int, int, int, int>? _output;
    private readonly IClock _clock;

    private Feature[] _features = [];
    private IReadOnlyList<Control> _controls = [];
    private int[] _base = [];
    private bool[] _reversed = [];
    private bool _linked = true;
    private VibePattern _pattern = VibePattern.Steady;
    private double _patternStart;
    private double _period = 2.0;

    /// <summary>Which of the radio's connections this is. Null means no toy.</summary>
    private int? _conn;
    /// <summary>True once the radio has found the characteristic to write to.</summary>
    private bool _attached;
    /// <summary>True when the radio said what the toy can do, rather than <see cref="Lovense"/>.</summary>
    private bool _described;
    /// <summary>The parts the pump keeps at a level.</summary>
    private int[] _leveled = [];
    /// <summary>The vibration motors among them, which Linked motors and the patterns move.</summary>
    private int[] _motors = [];
    /// <summary>The part the Stroke section drives, if the toy has one.</summary>
    private int? _stroke;
    /// <summary>Replies can arrive split across notifications, so they collect here until a semicolon closes one.</summary>
    private string _incoming = "";
    /// <summary>The value last sent to each part. Null means "unknown, send it".</summary>
    private int?[] _sent = [];
    /// <summary>When the move under way ends, and whether it went to the top.</summary>
    private double? _strokeEnd;
    private bool _strokeUp;
    private int _identifyTries;
    // When each timer next fires, on the clock. Null means it isn't running.
    private double? _identifyAt;
    private double? _pumpAt;
    private double? _batteryAt;

    /// <param name="write">Takes a connection's number and the bytes for it. <see cref="IRadio.Write"/> is one.</param>
    /// <param name="disconnect">Takes the number of a connection to let go at once. <see cref="IRadio.Disconnect"/> is one.</param>
    /// <param name="output">Takes a connection's number, a part, its value and how many milliseconds a move takes. <see cref="IRadio.Output"/> is one.</param>
    public Toy(Action<int, byte[]> write, IClock clock, ToyLog? log = null, Action<int>? disconnect = null, Action<int, int, int, int>? output = null)
    {
        _write = write;
        _disconnect = disconnect;
        _output = output;
        _clock = clock;
        Log = log ?? new ToyLog();
        _patternStart = clock.Now;
    }

    /// <summary>A toy driven through <paramref name="radio"/>, its writes, values and disconnects all: what the app and the demo use.</summary>
    public Toy(IRadio radio, IClock clock, ToyLog? log = null)
        : this(radio.Write, clock, log, radio.Disconnect, radio.Output)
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

    /// <summary>The name a described toy goes by. Empty for a Lovense toy.</summary>
    public string Name { get; private set; } = "";

    /// <summary>What the toy can do. Empty until it is known.</summary>
    public IReadOnlyList<Feature> Features => _features;

    /// <summary>The controls the window gives those features (<see cref="Parts.Controls"/>). A new list whenever the features or <see cref="Linked"/> change.</summary>
    public IReadOnlyList<Control> Controls => _controls;

    /// <summary>
    /// Where each part's control is, one entry per feature: a slider's
    /// position, or 1 and 0 for a switch. Before any pattern.
    /// </summary>
    public IReadOnlyList<int> Base => _base;

    /// <summary>Which rotations go the other way, one entry per feature.</summary>
    public IReadOnlyList<bool> Reversed => _reversed;

    /// <summary>
    /// The Linked motors switch. Turning it on or off changes the controls and
    /// nothing in the toy.
    /// </summary>
    public bool Linked
    {
        get => _linked;
        set
        {
            if (value == _linked)
                return;
            _linked = value;
            _controls = Parts.Controls(_features, value);
        }
    }

    /// <summary>Strokes per minute. 0 is not stroking.</summary>
    public int Speed { get; private set; }

    /// <summary>Where strokes turn, as percentages of the stroker's range.</summary>
    public int Top { get; private set; } = 100;

    public int Bottom { get; private set; }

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

    public bool IsRunning => Speed > 0 || Array.Exists(_base, level => level > 0);

    /// <summary>Patterns move the vibration motors and nothing else.</summary>
    public bool HasPatterns => _motors.Length > 0;

    /// <summary>Only a Lovense toy can be told to turn off.</summary>
    public bool CanPowerOff => Link == Link.Ready && !_described;

    public string DisplayName
    {
        get
        {
            if (Name.Length > 0)
                return Name;
            if (Lovense.FriendlyName(Model) is { } known)
                return "Lovense " + known;
            return BluetoothName.Length > 0 ? BluetoothName : "Toy";
        }
    }

    // -- What the window can ask for

    /// <summary>
    /// Where a control stands: a slider's position, or 1 for a switch that is
    /// on and 0 for one that is off.
    /// </summary>
    public int Position(Control control) => control.Role switch
    {
        ControlRole.Linked => Linked ? 1 : 0,
        ControlRole.Reverse => _reversed[control.Feature] ? 1 : 0,
        ControlRole.Speed => Speed,
        ControlRole.Top => Top,
        ControlRole.Bottom => Bottom,
        _ when Linked && Array.IndexOf(_motors, control.Feature) >= 0 => LinkedLevel(control.Feature),
        _ => _base[control.Feature],
    };

    /// <summary>
    /// Where the one slider for linked motors stands, in the steps of motor
    /// <paramref name="index"/>: at that motor's level while the others are at
    /// the same share of their ranges, as moving the slider leaves them. After
    /// <see cref="Linked"/> is turned on they may not be, and until the slider
    /// is moved it stands at the strongest motor's level.
    /// </summary>
    private int LinkedLevel(int index)
    {
        var most = Parts.Steps(_features[index]);
        return Array.TrueForAll(_motors, motor => _base[motor] == Parts.Scale(_base[index], Parts.Steps(_features[motor]), most))
            ? _base[index]
            : _motors.Max(motor => Parts.Scale(_base[motor], most, Parts.Steps(_features[motor])));
    }

    /// <summary>Moves a control: a slider to <paramref name="position"/>, a switch on for 1 and off for 0.</summary>
    public void SetPosition(Control control, int position)
    {
        switch (control.Role)
        {
            case ControlRole.Linked:
                Linked = position > 0;
                break;
            case ControlRole.Reverse:
                SetReversed(position > 0, control.Feature);
                break;
            case ControlRole.Speed:
                SetSpeed(position);
                break;
            case ControlRole.Top:
                SetTop(position);
                break;
            case ControlRole.Bottom:
                SetBottom(position);
                break;
            default:
                SetLevel(position, control.Feature);
                break;
        }
    }

    /// <summary>
    /// Moves the slider or switch of part <paramref name="index"/>. With
    /// <see cref="Linked"/> on, a vibration motor takes the others with it,
    /// each to the same share of its own range.
    /// </summary>
    public void SetLevel(int position, int index)
    {
        // Only a toy that is ready can be given a level. Without this, a
        // slider still being dragged at the moment the connection drops would
        // leave its level behind, and the toy would start by itself when it
        // came back.
        if (Link != Link.Ready || Array.IndexOf(_leveled, index) < 0)
            return;
        var feature = _features[index];
        var most = Parts.Steps(feature);
        position = Math.Max(0, Math.Min(most, position));
        if (Array.IndexOf(_motors, index) >= 0 && Linked)
        {
            // A two-way binding can send back the position its slider already
            // shows. That is no move, so motors at different levels stay there.
            if (position == LinkedLevel(index))
                return;
            foreach (var other in _motors)
                _base[other] = Parts.Scale(position, Parts.Steps(_features[other]), most);
        }
        else
        {
            _base[index] = position;
        }
    }

    public void SetReversed(bool on, int index)
    {
        if (Link == Link.Ready && Array.IndexOf(_leveled, index) >= 0 && _features[index].TurnsEitherWay)
            _reversed[index] = on;
    }

    public void SetSpeed(int strokes)
    {
        if (Link == Link.Ready && _stroke is not null)
            Speed = Math.Max(0, Math.Min(Parts.MostSpeed, strokes));
    }

    /// <summary>Top stays above Bottom.</summary>
    public void SetTop(int percent)
    {
        if (Link == Link.Ready && _stroke is not null)
            Top = Math.Max(Bottom + 1, Math.Min(100, percent));
    }

    /// <summary>Bottom stays below Top.</summary>
    public void SetBottom(int percent)
    {
        if (Link == Link.Ready && _stroke is not null)
            Bottom = Math.Max(0, Math.Min(Top - 1, percent));
    }

    /// <summary>
    /// Every level to zero, every switch off and any stroking over, all
    /// written now rather than on the next tick.
    /// </summary>
    public void Stop()
    {
        Array.Clear(_base);
        Speed = 0;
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
    /// Runs ten times a second while connected. Works out what each part
    /// should be doing right now and sends only what changed, which is also
    /// what keeps a dragged slider from flooding the toy with commands. A
    /// pattern moves the vibration motors and nothing else.
    /// </summary>
    private void Pump()
    {
        if (Link != Link.Ready)
            return;
        var now = _clock.Now;
        var strength = _pattern.Strength(now - _patternStart, Period);
        foreach (var index in _leveled)
        {
            var feature = _features[index];
            var want = Parts.Value(feature, _base[index], _reversed[index]);
            if (Array.IndexOf(_motors, index) >= 0)
                want = VibePatterns.Level(want, strength);
            if (_sent[index] != want && SendValue(index, want, 0))
                _sent[index] = want;
        }
        StrokeOn(now);
    }

    /// <summary>
    /// Sends a stroker its next move when the one under way ends: to Top, then
    /// to Bottom, and so on, each taking half a stroke. A move ends when it
    /// was planned to, so the strokes keep their speed though the pump runs
    /// only ten times a second. A new Speed, Top or Bottom starts with the
    /// next move. With Speed at 0 no more moves go out, and the move under way
    /// finishes.
    /// </summary>
    private void StrokeOn(double now)
    {
        if (_stroke is not { } stroke || Speed <= 0)
        {
            _strokeEnd = null;
            return;
        }
        if (_strokeEnd is { } planned && !Due(planned, now))
            return;
        var move = 30.0 / Speed;
        var end = _strokeEnd is { } last ? Next(last, move, now) : now + move;
        var up = !_strokeUp;
        var target = Parts.PercentValue(_features[stroke], up ? Top : Bottom);
        if (SendValue(stroke, target, (int)Math.Round((end - now) * 1000, MidpointRounding.AwayFromZero)))
        {
            _strokeUp = up;
            _strokeEnd = end;
        }
    }

    /// <summary>
    /// Sends part <paramref name="index"/> a value: as a number to the radio
    /// for a described toy, or as a Lovense command.
    /// </summary>
    private bool SendValue(int index, int value, int milliseconds)
    {
        if (_described)
        {
            if (_conn is not { } conn || _output is null)
                return false;
            _output(conn, index, value, milliseconds);
            var took = milliseconds > 0 ? " in " + Parts.Number(milliseconds) + " ms" : "";
            Log.Add("→ Feature " + Parts.Number(index) + ": " + _features[index].Kind + " " + Parts.Number(value) + took);
            return true;
        }
        // A Lovense toy's parts are its motors and nothing else.
        return Send(_motors.Length == 1 ? Lovense.VibrateAll(value) : Lovense.Vibrate(Array.IndexOf(_motors, index) + 1, value));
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
        _described = false;
        _identifyAt = null;
        _pumpAt = null;
        _batteryAt = null;
        _incoming = "";
        _identifyTries = 0;
        Know([]);
        Battery = null;
        Model = "";
        Firmware = "";
        BluetoothName = "";
        Name = "";
    }

    /// <summary>Takes the toy's features. Every control starts again from zero.</summary>
    private void Know(IReadOnlyList<Feature> features)
    {
        _features = [.. features];
        _controls = Parts.Controls(_features, Linked);
        _base = new int[_features.Length];
        _reversed = new bool[_features.Length];
        _sent = new int?[_features.Length];
        Speed = 0;
        _strokeEnd = null;
        _strokeUp = false;
        _leveled = [.. Parts.Controls(_features, linked: false).Where(control => control.Role is ControlRole.Level or ControlRole.Switch).Select(control => control.Feature)];
        _motors = [.. _leveled.Where(index => _features[index].Kind == "vibrate")];
        _stroke = Parts.StrokeFeature(_features);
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
            Know(Lovense.Features(Model));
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
        _sent = new int?[_features.Length];
        var now = _clock.Now;
        _pumpAt = now + PumpInterval;
        if (!_described)
        {
            _batteryAt = now + BatteryInterval;
            Send(Lovense.Battery);
        }
    }

    private void Handle(string message)
    {
        Log.Add("← " + message);
        var reply = Lovense.Parse(message);
        switch (reply.Kind)
        {
            case ReplyKind.DeviceType:
                // A toy that turns out to be another model than the one
                // guessed from its name starts again from zero.
                if (Model != reply.Model)
                {
                    Model = reply.Model;
                    Know(Lovense.Features(Model));
                }
                Firmware = reply.Firmware;
                BecomeReady();
                break;
            case ReplyKind.Battery:
                BatteryReading(reply.Level ?? 0);
                break;
            case ReplyKind.PowerOff:
                // The toy is turning off. Windows hadn't noticed one 8.75
                // seconds after the app's own PowerOff; (Nov 29, 2026), so
                // the connection ends here.
                Abandon("Turned off");
                break;
        }
    }

    private void BatteryReading(int level)
    {
        if (level == 0 && Battery is null)
        {
            // Not measured yet, so not shown. A Lovense toy is asked again
            // soon. A described toy's radio decides when it asks.
            if (!_described)
                _batteryAt = _clock.Now + BatteryRetryInterval;
        }
        else
        {
            Battery = level;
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
            case RadioEvent.Described described:
                if (Link == Link.Ready)
                    break;
                _described = true;
                Name = described.Name;
                Know(described.Features);
                Log.Add(described.Name + ": " + Parts.Described(described.Features));
                BecomeReady();
                break;
            case RadioEvent.Battery battery:
                Log.Add("← Battery " + Parts.Number(battery.Level));
                BatteryReading(battery.Level);
                break;
            case RadioEvent.WriteFailed failed:
                Log.Add("Couldn't send " + Encoding.UTF8.GetString(failed.Data) + " (" + failed.Error + ")");
                // Whatever the toy is doing now, it isn't known any more. The
                // next pump sends every level again.
                _sent = new int?[_features.Length];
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
