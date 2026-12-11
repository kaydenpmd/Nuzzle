using Microsoft.UI.Dispatching;
using Tuner.Core;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Radios;
using Windows.Foundation;
using Windows.Security.Cryptography;

namespace Tuner.Bluetooth;

/// <summary>
/// Bluetooth itself, on Windows' own Bluetooth LE API (Windows.Devices.Bluetooth):
/// finding a toy, connecting to it, carrying bytes both ways. On the iPhone
/// this is Core Bluetooth's half of Toy.swift, the two delegate extensions.
///
/// WRITTEN BLIND. This file compiled as it was written on Nov 29, 2026, and
/// has never been near a toy; CLAUDE.md says what that means. The calls are
/// the ones Buttplug and the Python library bleak make for the same job, in
/// the same order (bleak's backends/winrt/scanner.py and client.py were read
/// for it on Nov 28, 2026).
///
/// Everything here runs on the window's thread. It is created there, its
/// async methods come back there after every await, and what Windows raises
/// on its own threads (an advertisement, a notification, a lost connection)
/// is passed over with the dispatcher before it touches anything. So there
/// are no locks, and <see cref="Event"/> is always raised on the window's
/// thread, which is what <see cref="Toy"/> expects. The one exception is
/// giving Windows' Bluetooth objects back, which happens on another thread
/// (<see cref="ReleaseAsync"/> says why).
///
/// From <see cref="Start"/> to <see cref="CloseAsync"/> it loops by itself:
/// look for a toy, connect to the first one seen, carry bytes until that
/// connection ends, look again.
/// </summary>
public sealed class WindowsRadio : IRadio
{
    /// <summary>
    /// How long a toy gets to connect and show its services. Core Bluetooth's
    /// connect never times out on its own, so Toy.swift has the same limit.
    /// </summary>
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(15);
    /// <summary>Between tries while Bluetooth is off or missing.</summary>
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(3);
    /// <summary>
    /// A write without a response is queued by Windows and returns at once.
    /// One that takes this long means the toy has gone and nobody has noticed yet.
    /// </summary>
    private static readonly TimeSpan WriteTimeout = TimeSpan.FromSeconds(5);
    /// <summary>
    /// This many failed writes in a row end the connection, so a toy that has
    /// stopped taking commands gets a clean new start.
    /// </summary>
    private const int WriteFailures = 5;
    /// <summary>
    /// Between tries of a write that failed while the app closes, so that a
    /// failure lasting a moment doesn't use up the five tries at once.
    /// </summary>
    private static readonly TimeSpan CloseRetryDelay = TimeSpan.FromMilliseconds(100);
    /// <summary>
    /// How long the radio waits for Windows to take a connection back before
    /// it looks for a toy again. On Nov 29, 2026, it took less than 0.2 seconds
    /// each time it finished.
    /// </summary>
    private static readonly TimeSpan ReleaseTimeout = TimeSpan.FromSeconds(5);

    private readonly DispatcherQueue _dispatcher;
    private readonly Action<string, Exception>? _report;
    private readonly Action<string>? _note;
    private readonly Outbox _outbox = new();
    private readonly TaskCompletionSource _closing = NewSignal();
    private TaskCompletionSource _wake = NewSignal();
    private Task _running = Task.CompletedTask;
    private bool _started;
    /// <summary>Counts connections, so every event can say which one it is about.</summary>
    private int _conn;
    /// <summary>The connection that can be written to right now, if any.</summary>
    private int? _active;

    /// <param name="report">
    /// Is given every exception caught here, with a word on what was being
    /// done, on the window's thread. <see cref="Event"/> carries only the
    /// exception's message, which is all the window shows. This is how the
    /// rest of it (its type, where it was thrown) reaches the log file.
    /// </param>
    /// <param name="note">
    /// Is given a line for the log file, on the window's thread, for what the
    /// radio and Windows do that no event says.
    /// </param>
    public WindowsRadio(DispatcherQueue dispatcher, Action<string, Exception>? report = null, Action<string>? note = null)
    {
        _dispatcher = dispatcher;
        _report = report;
        _note = note;
    }

    public event Action<RadioEvent>? Event;

    public void Start()
    {
        if (_started)
            return;
        _started = true;
        _running = RunAsync();
    }

    public void Write(int conn, byte[] data)
    {
        if (conn != _active)
            return;
        _outbox.Add(data);
        _wake.TrySetResult();
    }

    /// <summary>
    /// Never called: this radio finds Lovense toys only, which <see cref="Toy"/>
    /// drives with <see cref="Write"/>. It reports no
    /// <see cref="RadioEvent.Described"/> toy, so no values come this way.
    /// </summary>
    public void Output(int conn, int feature, int value, int milliseconds)
    {
    }

    public void Disconnect(int conn)
    {
        if (conn != _active)
            return;
        _note?.Invoke("ending connection " + conn);
        _active = null;
        _wake.TrySetResult();
    }

    public async Task CloseAsync(TimeSpan patience)
    {
        _closing.TrySetResult();
        _wake.TrySetResult();
        await Task.WhenAny(_running, Task.Delay(patience));
    }

    private bool Closing => _closing.Task.IsCompleted;

    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    private void Post(RadioEvent radioEvent) => Event?.Invoke(radioEvent);

    /// <summary>Waits, but not through a close.</summary>
    private Task PauseAsync(TimeSpan time) => Task.WhenAny(_closing.Task, Task.Delay(time));

    private async Task RunAsync()
    {
        while (!Closing)
        {
            try
            {
                var found = await ScanAsync();
                if (found is not { } toy || Closing)
                    break;
                await ServeAsync(toy.Address, toy.Name);
            }
            catch (Exception ex)
            {
                // Nothing above is meant to get here. If something does, say
                // so where the log can show it, and carry on.
                _report?.Invoke("searching and connecting", ex);
                Post(new RadioEvent.Unavailable(RadioTrouble.Error, Describe(ex)));
                await PauseAsync(RetryDelay);
            }
        }
    }

    // -- Looking for a toy

    /// <summary>Looks until a Lovense toy shows up. Null when the app is closing.</summary>
    private async Task<(ulong Address, string Name)?> ScanAsync()
    {
        // What the window was last told, so that it is told once and not
        // every three seconds.
        RadioTrouble? toldTrouble = null;
        var toldScanning = false;

        while (!Closing)
        {
            var trouble = await CheckBluetoothAsync();
            if (trouble is { } problem)
            {
                if (toldTrouble != problem.Reason)
                {
                    Post(new RadioEvent.Unavailable(problem.Reason, problem.Detail));
                    toldTrouble = problem.Reason;
                    toldScanning = false;
                }
                await PauseAsync(RetryDelay);
                continue;
            }

            var found = new TaskCompletionSource<(ulong Address, string Name)>(TaskCreationOptions.RunContinuationsAsynchronously);
            var stopped = new TaskCompletionSource<BluetoothError>(TaskCreationOptions.RunContinuationsAsynchronously);
            // No filter on services: third-generation toys advertise one of
            // about forty service UUIDs. The name is the simpler thing to
            // match. Active, because the name is often in the scan response
            // and a passive scan never asks for one.
            var watcher = new BluetoothLEAdvertisementWatcher { ScanningMode = BluetoothLEScanningMode.Active };
            watcher.Received += (_, args) =>
            {
                var name = args.Advertisement.LocalName;
                if (Lovense.IsLovenseName(name))
                    found.TrySetResult((args.BluetoothAddress, name));
            };
            watcher.Stopped += (_, args) => stopped.TrySetResult(args.Error);

            try
            {
                watcher.Start();
            }
            catch (Exception ex)
            {
                _report?.Invoke("starting the search", ex);
                if (toldTrouble != RadioTrouble.Error)
                {
                    Post(new RadioEvent.Unavailable(RadioTrouble.Error, Describe(ex)));
                    toldTrouble = RadioTrouble.Error;
                    toldScanning = false;
                }
                await PauseAsync(RetryDelay);
                continue;
            }

            if (!toldScanning)
            {
                Post(new RadioEvent.Scanning());
                toldScanning = true;
                toldTrouble = null;
            }

            await Task.WhenAny(found.Task, stopped.Task, _closing.Task);
            var sawOne = found.Task.IsCompletedSuccessfully;
            var stoppedByItself = !sawOne && !Closing && stopped.Task.IsCompletedSuccessfully;
            try
            {
                watcher.Stop();
            }
            catch (Exception)
            {
                // Already stopped, or Bluetooth has gone. Either way it isn't scanning.
            }

            if (Closing)
                return null;
            if (sawOne)
                return found.Task.Result;

            if (stoppedByItself)
            {
                // The scan ended without being asked to: Bluetooth switched
                // off under it, usually, which the check at the top of the
                // loop reports. Anything else is said here.
                var error = stopped.Task.Result;
                if (error is not (BluetoothError.Success or BluetoothError.RadioNotAvailable) && toldTrouble is null)
                {
                    var reason = error is BluetoothError.DisabledByPolicy or BluetoothError.DisabledByUser or BluetoothError.ConsentRequired
                        ? RadioTrouble.Denied
                        : error is BluetoothError.NotSupported or BluetoothError.TransportNotSupported
                            ? RadioTrouble.Missing
                            : RadioTrouble.Error;
                    Post(new RadioEvent.Unavailable(reason, "Windows stopped the search: " + error));
                    toldTrouble = reason;
                    toldScanning = false;
                }
                await PauseAsync(RetryDelay);
            }
        }
        return null;
    }

    private async Task<(RadioTrouble Reason, string Detail)?> CheckBluetoothAsync()
    {
        try
        {
            var adapter = await BluetoothAdapter.GetDefaultAsync();
            if (adapter is null)
                return (RadioTrouble.Missing, "No Bluetooth adapter found");
            if (!adapter.IsCentralRoleSupported)
                return (RadioTrouble.Missing, "This PC's Bluetooth can't connect to Bluetooth LE devices");
            var radio = await adapter.GetRadioAsync();
            if (radio is null || radio.State != RadioState.On)
                return (RadioTrouble.Off, "Bluetooth is turned off");
            return null;
        }
        catch (Exception ex)
        {
            _report?.Invoke("checking Bluetooth", ex);
            return (RadioTrouble.Error, Describe(ex));
        }
    }

    // -- One connection

    /// <summary>One connection, from "found" to "ended".</summary>
    private async Task ServeAsync(ulong address, string name)
    {
        var link = new Connection(++_conn);
        Post(new RadioEvent.Found(link.Conn, name));
        var lastWords = "Disconnected";
        try
        {
            var setUp = SetUpAsync(link, address);
            var first = await Task.WhenAny(setUp, Task.Delay(ConnectTimeout), _closing.Task);
            if (first != setUp)
            {
                // Still going, and no longer wanted. It notices the next time
                // Windows answers it, and gives back what it was holding.
                link.Abandoned = true;
                Forget(setUp);
                lastWords = Closing
                    ? "Closed"
                    : "No answer from " + name + " after " + ((int)ConnectTimeout.TotalSeconds) + " seconds";
            }
            else
            {
                await setUp;
                lastWords = await CarryAsync(link);
            }
        }
        catch (GiveUp reason)
        {
            lastWords = reason.Message;
        }
        catch (Exception ex)
        {
            _report?.Invoke(link.Tx is null ? "connecting" : "the connection", ex);
            lastWords = (link.Tx is null ? "Couldn't connect: " : "Disconnected: ") + Describe(ex);
        }
        finally
        {
            link.Abandoned = true;
            if (_active == link.Conn)
                _active = null;
            _outbox.Clear();
            try
            {
                // The window is told first, so that what it shows never waits
                // on Windows.
                Post(new RadioEvent.Ended(link.Conn, lastWords));
            }
            finally
            {
                await ReleaseAsync(link);
            }
        }
    }

    /// <summary>
    /// Gives Windows back what a connection held, on the thread pool, and
    /// waits no longer than <see cref="ReleaseTimeout"/>. Closing Windows'
    /// Bluetooth objects can wait on Windows' Bluetooth service for good, and
    /// on the window's thread that froze the window twice on Nov 29, 2026
    /// (HISTORY.md, Dec 4, 2026).
    /// </summary>
    private async Task ReleaseAsync(Connection link)
    {
        _note?.Invoke("releasing connection " + link.Conn);
        var release = Task.Run(link.HangUp);
        if (await Task.WhenAny(release, Task.Delay(ReleaseTimeout)) == release)
        {
            _note?.Invoke("released connection " + link.Conn);
            return;
        }
        _report?.Invoke("releasing connection " + link.Conn,
            new TimeoutException("Windows hadn't taken the connection back after " + (int)ReleaseTimeout.TotalSeconds + " seconds. It was " + link.Step + ". The radio has gone back to looking for a toy."));
        _ = NoteLateAsync();

        // If it ever finishes, the log says so.
        async Task NoteLateAsync()
        {
            await release;
            _note?.Invoke("released connection " + link.Conn + ", late");
        }
    }

    /// <summary>Connects and gets the two characteristics ready.</summary>
    private async Task SetUpAsync(Connection link, ulong address)
    {
        var device = await BluetoothLEDevice.FromBluetoothAddressAsync(address);
        if (device is null)
        {
            link.ThrowIfAbandoned();
            throw new GiveUp("Couldn't connect: Windows lost sight of the toy");
        }
        link.Keep(device);

        TypedEventHandler<BluetoothLEDevice, object> onStatus = (sender, _) =>
        {
            var status = sender.ConnectionStatus;
            if (status == BluetoothConnectionStatus.Disconnected)
                link.Lost.TrySetResult();
            // How long Windows takes to notice a toy that has gone is one of
            // the things only a real toy can show.
            _dispatcher.TryEnqueue(() => _note?.Invoke("Windows says connection " + link.Conn + " is " + status));
        };
        device.ConnectionStatusChanged += onStatus;
        link.Undo.Add(() => device.ConnectionStatusChanged -= onStatus);

        // Windows has no "connect" call for Bluetooth LE. Asking for the
        // services is what makes the connection, and a session told to
        // maintain it is what keeps it between writes.
        var session = await GattSession.FromDeviceIdAsync(device.BluetoothDeviceId);
        if (session is not null)
        {
            link.Keep(session);
            link.Session = session;
            if (session.CanMaintainConnection)
                session.MaintainConnection = true;
        }
        link.ThrowIfAbandoned();

        var discovery = await device.GetGattServicesAsync(BluetoothCacheMode.Uncached);
        var services = discovery.Services?.ToList() ?? new List<GattDeviceService>();
        if (link.Abandoned)
        {
            Connection.DisposeLater([.. services]);
            throw new OperationCanceledException();
        }
        foreach (var service in services)
            link.Keep(service);
        if (discovery.Status != GattCommunicationStatus.Success)
            throw new GiveUp("Couldn't connect: " + Describe(discovery.Status, discovery.ProtocolError));

        Post(new RadioEvent.Connected(link.Conn, services.Select(service => service.Uuid.ToString()).ToArray()));
        if (services.Count == 0)
            throw new GiveUp("The toy offered no services");

        // In every Lovense service TX is the writable characteristic and RX
        // the notifying one, so they are picked by what they can do and never
        // by UUID. If none of the services is a known Lovense one, all of
        // them are looked inside: the write-and-notify pair is recognizable
        // on its own.
        var known = services.Where(service => Lovense.IsLovenseService(service.Uuid.ToString())).ToList();
        GattDeviceService? chosen = null;
        GattCharacteristic? tx = null;
        GattCharacteristic? rx = null;
        foreach (var service in known.Count > 0 ? known : services)
        {
            var inside = await service.GetCharacteristicsAsync(BluetoothCacheMode.Uncached);
            link.ThrowIfAbandoned();
            if (inside.Status != GattCommunicationStatus.Success || inside.Characteristics is null)
            {
                _note?.Invoke("couldn't read the characteristics of service " + Toy.ShortUuid(service.Uuid.ToString()) + ": " + Describe(inside.Status, inside.ProtocolError));
                continue;
            }
            var writable = inside.Characteristics.FirstOrDefault(
                c => Can(c, GattCharacteristicProperties.WriteWithoutResponse) || Can(c, GattCharacteristicProperties.Write));
            var notifying = inside.Characteristics.FirstOrDefault(c => Can(c, GattCharacteristicProperties.Notify));
            if (writable is not null && notifying is not null)
            {
                chosen = service;
                tx = writable;
                rx = notifying;
                break;
            }
        }
        if (chosen is null || tx is null || rx is null)
            throw new GiveUp("The toy has nothing this app can write to and listen on");

        // Lovense's characteristic takes both kinds of write. Buttplug writes
        // without a response, so this does too where the toy offers it.
        link.Tx = tx;
        link.WithResponse = !Can(tx, GattCharacteristicProperties.WriteWithoutResponse);
        _outbox.Clear();
        _active = link.Conn;
        Post(new RadioEvent.Using(link.Conn, chosen.Uuid.ToString()));

        TypedEventHandler<GattCharacteristic, GattValueChangedEventArgs> onValue = (_, args) =>
        {
            CryptographicBuffer.CopyToByteArray(args.CharacteristicValue, out var bytes);
            var data = bytes ?? Array.Empty<byte>();
            _dispatcher.TryEnqueue(() =>
            {
                if (!link.Abandoned)
                    Post(new RadioEvent.Notified(link.Conn, data));
            });
        };
        rx.ValueChanged += onValue;
        link.Undo.Add(() => rx.ValueChanged -= onValue);

        // A toy that can't be listened to is still usable: Toy falls back to
        // the Bluetooth name for the model. So this failing isn't the end.
        string? trouble = null;
        try
        {
            var status = await rx.WriteClientCharacteristicConfigurationDescriptorAsync(
                GattClientCharacteristicConfigurationDescriptorValue.Notify);
            if (status != GattCommunicationStatus.Success)
                trouble = Describe(status, null);
        }
        catch (Exception ex)
        {
            _report?.Invoke("asking the toy for its replies", ex);
            trouble = Describe(ex);
        }
        link.ThrowIfAbandoned();
        Post(new RadioEvent.Listening(link.Conn, trouble));
    }

    /// <summary>
    /// Writes what is queued, in order, one write at a time, until the
    /// connection goes or the app closes. Returns the log line for the end.
    /// </summary>
    private async Task<string> CarryAsync(Connection link)
    {
        var failures = 0;
        while (true)
        {
            // Windows says the toy has gone, or Disconnect let it go.
            if (link.Lost.Task.IsCompleted || _active != link.Conn)
                return "Disconnected";

            if (_outbox.TryTake(out var data))
            {
                try
                {
                    var option = link.WithResponse ? GattWriteOption.WriteWithResponse : GattWriteOption.WriteWithoutResponse;
                    var write = link.Tx!.WriteValueWithResultAsync(CryptographicBuffer.CreateFromByteArray(data), option).AsTask();
                    var first = await Task.WhenAny(write, Task.Delay(WriteTimeout));
                    if (first != write)
                    {
                        Forget(write);
                        return "Disconnected: the toy stopped answering";
                    }
                    var result = await write;
                    if (result.Status != GattCommunicationStatus.Success)
                        throw new IOException(Describe(result.Status, result.ProtocolError));
                    failures = 0;
                }
                catch (Exception ex)
                {
                    _report?.Invoke("a write to the toy", ex);
                    if (link.Lost.Task.IsCompleted)
                        return "Disconnected";
                    failures++;
                    if (failures >= WriteFailures)
                        return "Disconnected: the toy isn't taking commands (" + Describe(ex) + ")";
                    Post(new RadioEvent.WriteFailed(link.Conn, data, Describe(ex)));
                    // On a close the pump has stopped, so nothing else would
                    // send this again. It is usually the Stop.
                    if (Closing)
                    {
                        _outbox.PutBack(data);
                        await Task.Delay(CloseRetryDelay);
                    }
                }
                continue;
            }

            // On a close, what is queued (a Stop, usually) has gone out by now.
            if (Closing)
                return "Closed";

            // Nothing can slip in between the checks above and this line:
            // everything that sets the signal runs on this same thread.
            _wake = NewSignal();
            await Task.WhenAny(_wake.Task, link.Lost.Task, _closing.Task);
        }
    }

    private static bool Can(GattCharacteristic characteristic, GattCharacteristicProperties property) =>
        (characteristic.CharacteristicProperties & property) == property;

    /// <summary>Collects an abandoned task's outcome so nothing complains about it later.</summary>
    private static void Forget(Task task) =>
        task.ContinueWith(static done => _ = done.Exception, TaskScheduler.Default);

    private static string Describe(Exception ex) =>
        string.IsNullOrWhiteSpace(ex.Message) ? ex.GetType().Name : ex.Message.Trim().ReplaceLineEndings(" ");

    private static string Describe(GattCommunicationStatus status, byte? protocolError) => status switch
    {
        GattCommunicationStatus.Unreachable => "the toy can't be reached",
        GattCommunicationStatus.AccessDenied => "Windows denied access to the toy",
        GattCommunicationStatus.ProtocolError => protocolError is { } code
            ? "the toy refused (error " + code + ")"
            : "the toy refused",
        _ => status.ToString(),
    };

    /// <summary>A connection that isn't worth keeping. The message is the log line.</summary>
    private sealed class GiveUp(string message) : Exception(message);

    /// <summary>What one connection holds, so that it can all be given back together.</summary>
    private sealed class Connection(int conn)
    {
        private readonly List<IDisposable> _held = [];
        private volatile string _step = "still waiting to start";

        public int Conn { get; } = conn;

        /// <summary>What <see cref="HangUp"/> is doing, for the log when it takes too long.</summary>
        public string Step => _step;

        public GattSession? Session { get; set; }

        /// <summary>
        /// Set once nobody is waiting for this connection any more. Whatever
        /// is still setting it up stops at its next step.
        /// </summary>
        public bool Abandoned { get; set; }

        public GattCharacteristic? Tx { get; set; }

        public bool WithResponse { get; set; }

        /// <summary>Completes when Windows says the toy has gone.</summary>
        public TaskCompletionSource Lost { get; } = NewSignal();

        /// <summary>Event handlers to take off again.</summary>
        public List<Action> Undo { get; } = [];

        /// <summary>
        /// Takes charge of something that must be disposed. If the connection
        /// has already been abandoned it is disposed straight away, on
        /// another thread.
        /// </summary>
        public void Keep(IDisposable resource)
        {
            if (Abandoned)
            {
                DisposeLater([resource]);
                throw new OperationCanceledException();
            }
            _held.Add(resource);
        }

        /// <summary>
        /// Disposes on the thread pool, never on the window's thread, for the
        /// reason <see cref="ReleaseAsync"/> gives. For what arrives after the
        /// connection was given up, when nothing waits for it.
        /// </summary>
        public static void DisposeLater(IReadOnlyList<IDisposable> resources) =>
            Task.Run(() =>
            {
                foreach (var resource in resources)
                    TryDispose(resource);
            });

        private static void TryDispose(IDisposable resource)
        {
            try
            {
                resource.Dispose();
            }
            catch (Exception)
            {
                // Gone already.
            }
        }

        public void ThrowIfAbandoned()
        {
            if (Abandoned)
                throw new OperationCanceledException();
        }

        /// <summary>
        /// Lets go of everything: the event handlers, the session's hold on
        /// the connection, then the services, the session and the device,
        /// newest first. Disposing the device and its services is how a
        /// Bluetooth LE connection is closed on Windows. Blocks, so
        /// <see cref="ReleaseAsync"/> runs it on the thread pool.
        /// </summary>
        public void HangUp()
        {
            _step = "taking the event handlers off";
            foreach (var undo in Undo)
            {
                try
                {
                    undo();
                }
                catch (Exception)
                {
                    // The object behind the event has gone already.
                }
            }
            Undo.Clear();

            // Microsoft's page for MaintainConnection: "If
            // GattSession.MaintainConnection is set to true, then the system
            // waits indefinitely for a connection, and it will connect when
            // the device is available" (read on Dec 4, 2026). A toy Windows has
            // reconnected doesn't advertise, so the radio would never find it
            // again while a session it hasn't closed still asks for that.
            if (Session is { } session)
            {
                _step = "turning off MaintainConnection";
                try
                {
                    session.MaintainConnection = false;
                }
                catch (Exception)
                {
                    // Gone already.
                }
            }

            // bleak's disconnect(), which an app calls itself, waits a tenth
            // of a second and then closes the services, the session and the
            // device in this order. Its comment: "HACK: sometimes
            // GattDeviceService.Close() hangs forever, so we add a delay to
            // give the Windows Bluetooth stack some time to "settle" before
            // closing the services" (bleak 3.1.0, backends/winrt/client.py,
            // read on Dec 4, 2026). When the device goes away instead, bleak
            // closes the device and the session at once and leaves the
            // services for that later disconnect(). Tuner has one way for both.
            _step = "waiting a tenth of a second before closing the services";
            Thread.Sleep(100);
            foreach (var resource in Enumerable.Reverse(_held))
            {
                _step = "disposing the " + resource.GetType().Name;
                TryDispose(resource);
            }
            _held.Clear();
            _step = "done";
        }
    }
}
