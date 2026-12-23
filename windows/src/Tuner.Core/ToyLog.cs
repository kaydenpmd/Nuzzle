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
    /// Raised with each line's words as it is added, without its time, once
    /// it is the last of <see cref="Lines"/>. The window's log box takes it
    /// from there. The log file writes the words with a stamp of its own.
    /// </summary>
    public event Action<string>? Added;

    public void Add(string text)
    {
        // "21:14:03", two spaces and the words, as Issun's log has them
        // (its Presentation/LogTail.cs). The file's lines have milliseconds.
        _lines.Add(DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + "  " + text);
        if (_lines.Count > Limit)
            _lines.RemoveRange(0, _lines.Count - Limit);
        Added?.Invoke(text);
    }
}
