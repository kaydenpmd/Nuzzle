using System.Security.Principal;
using Tuner.Platform;

namespace Tuner.Startup;

/// <summary>
/// One Nuzzle per signed-in user. Two copies would both send levels to the
/// toy, and closing one would stop the toy while the other still showed it
/// running.
///
/// A second launch sets a named event and ends. The first copy waits on that
/// event and brings its window forward.
///
/// This is Issun's Startup/SingleInstance.cs, kept in step by hand, without
/// the part that asks a running copy to quit, which only its installer needs.
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    private readonly Mutex _mutex;
    private readonly EventWaitHandle _showRequest;
    private RegisteredWaitHandle? _wait;

    private SingleInstance(Mutex mutex, EventWaitHandle showRequest)
    {
        _mutex = mutex;
        _showRequest = showRequest;
    }

    /// <summary>Becomes the one copy or, when another already is, asks it to show its window and returns null.</summary>
    /// <param name="scope">"Nuzzle", or "Nuzzle-demo" so that a demo can run beside the real one.</param>
    public static SingleInstance? TryAcquire(string scope)
    {
        // Local\ is this logon session. The SID separates two users switched
        // into the same session.
        var user = WindowsIdentity.GetCurrent().User?.Value ?? Environment.UserName;
        var name = $@"Local\{scope}-{user}";

        // The event is made or opened before the mutex is tested, so a second
        // launch that arrives while the first is still starting finds it
        // there. A signal set before the first copy waits stays set until it
        // does.
        var showRequest = new EventWaitHandle(false, EventResetMode.AutoReset, name + "-show");
        var mutex = new Mutex(initiallyOwned: true, name, out var createdNew);
        if (createdNew)
            return new SingleInstance(mutex, showRequest);

        // Windows lets only the program in front pass focus on, and this
        // launch is in front. Without this the first copy's window would
        // flash in the taskbar and stay where it is.
        Native.AllowSetForegroundWindow(Native.ASFW_ANY);
        showRequest.Set();
        mutex.Dispose();
        showRequest.Dispose();
        return null;
    }

    /// <summary>Calls <paramref name="onShowRequested"/> on a thread-pool thread each time another launch asks.</summary>
    public void Listen(Action onShowRequested) =>
        _wait ??= ThreadPool.RegisterWaitForSingleObject(_showRequest, (_, _) => onShowRequested(), null, Timeout.Infinite, executeOnlyOnce: false);

    /// <summary>The next launch becomes the one copy. Called on the thread that made this one, which the mutex belongs to.</summary>
    public void Dispose()
    {
        _wait?.Unregister(null);
        _mutex.ReleaseMutex();
        _mutex.Dispose();
        _showRequest.Dispose();
    }
}
