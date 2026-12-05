namespace Tuner.Core;

/// <summary>Why Bluetooth can't be used right now.</summary>
public enum RadioTrouble
{
    /// <summary>Bluetooth is switched off.</summary>
    Off,
    /// <summary>The PC has no Bluetooth, or none that can connect to Bluetooth LE devices.</summary>
    Missing,
    /// <summary>Windows won't let this app use it.</summary>
    Denied,
    /// <summary>Something else. The detail says what.</summary>
    Error,
}

/// <summary>
/// One thing the radio has to report. <see cref="Toy.HandleEvent"/> takes them.
///
/// Everything about one connection carries that connection's number, so a
/// late word from a connection already given up on changes nothing.
/// </summary>
public abstract record RadioEvent
{
    private RadioEvent() { }

    /// <summary>Looking for a toy.</summary>
    public sealed record Scanning : RadioEvent;

    public sealed record Unavailable(RadioTrouble Reason, string Detail) : RadioEvent;

    /// <summary>Anything that belongs to one connection.</summary>
    public abstract record OfConnection(int Conn) : RadioEvent;

    /// <summary>A toy was seen. The radio is now connecting to it.</summary>
    public sealed record Found(int Conn, string Name) : OfConnection(Conn);

    /// <summary>Connected, with the UUIDs of the services the toy offers.</summary>
    public sealed record Connected(int Conn, IReadOnlyList<string> Services) : OfConnection(Conn);

    /// <summary>The characteristic to write to has been found, in this service. Writes work from here on.</summary>
    public sealed record Using(int Conn, string Service) : OfConnection(Conn);

    /// <summary>Replies are coming, or, with an <paramref name="Error"/>, are not. Either way it is time to ask the toy what it is.</summary>
    public sealed record Listening(int Conn, string? Error) : OfConnection(Conn);

    /// <summary>The toy said something. Replies can arrive in pieces.</summary>
    public sealed record Notified(int Conn, byte[] Data) : OfConnection(Conn);

    public sealed record WriteFailed(int Conn, byte[] Data, string Error) : OfConnection(Conn);

    /// <summary>The connection is over, however it got there. <paramref name="Text"/> is the log line.</summary>
    public sealed record Ended(int Conn, string Text) : OfConnection(Conn);
}

/// <summary>
/// Bluetooth itself: finding a toy, connecting, carrying bytes both ways.
/// WindowsRadio in the app is the real one; <see cref="DemoRadio"/> pretends.
///
/// From <see cref="Start"/> on, a radio loops by itself: look for a toy,
/// connect to the first one seen, carry bytes until that connection ends, look
/// again. Everything, events included, happens on the window's thread.
/// </summary>
public interface IRadio
{
    event Action<RadioEvent>? Event;

    void Start();

    /// <summary>Queues <paramref name="data"/> for the toy on connection <paramref name="conn"/>. Returns at once; a write that fails comes back as a <see cref="RadioEvent.WriteFailed"/>.</summary>
    void Write(int conn, byte[] data);

    /// <summary>
    /// Ends connection <paramref name="conn"/> now, without waiting for the
    /// toy or Windows: <see cref="Toy"/> calls it when the toy says it is
    /// turning off. Its <see cref="RadioEvent.Ended"/> follows, and then the
    /// radio looks for a toy again.
    /// </summary>
    void Disconnect(int conn);

    /// <summary>Writes what is still queued (a Stop, usually), disconnects, and stops. Gives up after <paramref name="patience"/>.</summary>
    Task CloseAsync(TimeSpan patience);
}
