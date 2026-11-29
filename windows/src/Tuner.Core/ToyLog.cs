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

    /// <summary>Goes up with every line, so the window knows when to redraw.</summary>
    public int Revision { get; private set; }

    public string Text => string.Join("\n", _lines);

    public void Add(string text)
    {
        // The same stamp the iPhone's log has: "HH:mm:ss.SSS", two spaces.
        _lines.Add(DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + "  " + text);
        if (_lines.Count > Limit)
            _lines.RemoveRange(0, _lines.Count - Limit);
        Revision++;
    }
}
