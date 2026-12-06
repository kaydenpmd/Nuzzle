using System.Globalization;

namespace Tuner.Core;

/// <summary>
/// A rolling record of what was sent and received. When something doesn't
/// work, this is the first thing to read.
/// </summary>
public sealed class ToyLog
{
    public const int Limit = 200;

    private readonly List<string> _lines = [];

    public IReadOnlyList<string> Lines => _lines;

    public string Text => string.Join("\n", _lines);

    /// <summary>
    /// Each line as it is added, stamped. The window's log box and the log
    /// file take the toy's lines from here.
    /// </summary>
    public event Action<string>? Added;

    public void Add(string text)
    {
        // The same stamp the iPhone's log has: "HH:mm:ss.SSS", two spaces.
        var line = DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + "  " + text;
        _lines.Add(line);
        if (_lines.Count > Limit)
            _lines.RemoveRange(0, _lines.Count - Limit);
        Added?.Invoke(line);
    }
}
