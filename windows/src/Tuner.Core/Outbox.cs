using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace Tuner.Core;

/// <summary>
/// What is waiting to be written to the toy, oldest first.
///
/// A level that hasn't gone out yet is replaced by the newer one for the same
/// motor, so a slow link falls behind by one write and no more. Windows only:
/// Core Bluetooth keeps its own queue on the iPhone.
/// </summary>
public sealed class Outbox
{
    private readonly List<byte[]> _queue = [];

    public int Count => _queue.Count;

    public void Add(byte[] data)
    {
        var motor = MotorOf(data);
        if (motor is not null)
        {
            for (var index = 0; index < _queue.Count; index++)
            {
                if (MotorOf(_queue[index]) == motor)
                {
                    _queue[index] = data;
                    return;
                }
            }
        }
        _queue.Add(data);
    }

    public bool TryTake([NotNullWhen(true)] out byte[]? data)
    {
        if (_queue.Count == 0)
        {
            data = null;
            return false;
        }
        data = _queue[0];
        _queue.RemoveAt(0);
        return true;
    }

    public void Clear() => _queue.Clear();

    /// <summary>"Vibrate1" for "Vibrate1:12;". Null for anything that isn't a level.</summary>
    public static string? MotorOf(byte[] data)
    {
        var text = Encoding.ASCII.GetString(data);
        if (!text.StartsWith("Vibrate", StringComparison.Ordinal))
            return null;
        var colon = text.IndexOf(':');
        return colon < 0 ? text : text[..colon];
    }
}
