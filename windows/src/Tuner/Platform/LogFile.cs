using System.Collections.Concurrent;
using System.Globalization;
using System.Security.AccessControl;
using System.Text;
using Tuner.Core;

namespace Tuner.Platform;

/// <summary>
/// Nuzzle's log on disk, %LOCALAPPDATA%\Nuzzle\nuzzle.log: every line the
/// window's Log section shows, and around them what the app and the window
/// did. After a run that went wrong it is what to read, and it is still there
/// when the window never opened or has gone.
///
/// A line can be queued from any thread. One background thread writes them,
/// so a slow disk never delays the timer that sends the toy its levels, and
/// each line is with Windows as soon as it is written. A crash or a freeze
/// loses nothing that was queued a moment before it.
///
/// Past 5 MB the file moves to nuzzle.log.old and a new one starts, as Issun's
/// log does. One old file is kept.
/// </summary>
internal sealed class LogFile
{
    private const long MaxBytes = 5 * 1024 * 1024;

    /// <summary>How long <see cref="Close"/> waits for the queue to be written.</summary>
    private static readonly TimeSpan ClosePatience = TimeSpan.FromSeconds(2);

    /// <summary>How soon, in seconds, the same error has to come again to be counted as a repeat.</summary>
    private const double RepeatWindow = 5;

    private readonly IClock _clock;
    private readonly BlockingCollection<string> _queue = new();
    private readonly Thread _writer;
    private readonly Lock _errorGate = new();
    private string? _lastError;
    private double _lastErrorAt;
    private int _repeats;

    /// <param name="filePath"><see cref="DefaultPath"/> in the app. A test gives its own.</param>
    /// <param name="clock">Times the repeats of an error. The stamps on the lines are the wall clock's.</param>
    public LogFile(string filePath, IClock clock)
    {
        FilePath = filePath;
        _clock = clock;
        _writer = new Thread(Run) { IsBackground = true, Name = "Tuner log" };
        _writer.Start();
    }

    public static string DefaultPath { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Nuzzle", "nuzzle.log");

    public string FilePath { get; }

    /// <summary>One line, stamped with the date and the time now.</summary>
    public void Write(string text) => Queue(Stamp(text));

    /// <summary>A line that already starts with its time of day, as the toy's log lines do. Only the date is added.</summary>
    public void WriteTimed(string line) =>
        Queue(DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " " + line);

    /// <summary>
    /// An error, with everything the exception says: its type, its message,
    /// what caused it and where it was thrown.
    ///
    /// The same error again within five seconds of the last time is counted
    /// and not written out again. The count is written at 1, 10, 100 and so
    /// on, so an error on every tick can't push the lines before it out of
    /// the file, and an error that comes back later is written out in full.
    /// False when it was such a repeat.
    /// </summary>
    public bool Error(string what, Exception? exception)
    {
        var details = exception?.ToString() ?? "";
        var key = what + details;
        var now = _clock.Now;
        int repeats;
        lock (_errorGate)
        {
            var again = now - _lastErrorAt < RepeatWindow && key == _lastError;
            _repeats = again ? _repeats + 1 : 0;
            _lastError = key;
            _lastErrorAt = now;
            repeats = _repeats;
        }
        if (repeats > 0)
        {
            if (IsPowerOfTen(repeats))
                Write("[error] repeat " + repeats.ToString(CultureInfo.InvariantCulture) + ": " + what);
            return false;
        }
        Write("[error] " + what);
        foreach (var line in details.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            Write("[error]   " + line.TrimEnd());
        return true;
    }

    /// <summary>Writes what is queued and closes the file, waiting two seconds at most. Lines after this are dropped.</summary>
    public void Close()
    {
        _queue.CompleteAdding();
        _writer.Join(ClosePatience);
    }

    private static string Stamp(string text) =>
        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture) + "  " + text;

    private static bool IsPowerOfTen(int number)
    {
        while (number % 10 == 0)
            number /= 10;
        return number == 1;
    }

    private void Queue(string line)
    {
        try
        {
            _queue.Add(line);
        }
        catch (InvalidOperationException)
        {
            // Closed. The process is on its way out.
        }
    }

    private void Run()
    {
        StreamWriter? file = null;
        var lost = 0;
        var reason = "";
        foreach (var line in _queue.GetConsumingEnumerable())
        {
            try
            {
                file ??= Open();
                if (lost > 0)
                {
                    var count = lost == 1 ? "1 line" : lost.ToString(CultureInfo.InvariantCulture) + " lines";
                    file.WriteLine(Stamp($"[log] {count} before this one couldn't be written to this file: {reason}"));
                    lost = 0;
                }
                file.WriteLine(line);
                // Full, whoever filled it. The next line opens the file
                // again, and Open moves a full one aside first.
                if (file.BaseStream.Length > MaxBytes)
                    Shut(ref file);
            }
            catch (Exception ex)
            {
                // There is nowhere else to report a file that can't be
                // written. This line is lost, and the next one tries the file
                // again and says how many were lost. Any exception, because
                // one that ended this thread would end the app. Issun's
                // LogFileWriter does the same.
                lost++;
                reason = ex.Message;
                Shut(ref file);
            }
        }
        Shut(ref file);
    }

    /// <summary>Opens the file to add to, moving a full one aside first.</summary>
    private StreamWriter Open()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var info = new FileInfo(FilePath);
        try
        {
            if (info is { Exists: true, Length: > MaxBytes })
                File.Move(FilePath, FilePath + ".old", overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Something else has the file open and won't let it be moved. It
            // is added to where it is, and each line tries the move again.
        }
        // Opened for appending and nothing else, so Windows puts every write
        // at the end of the file whoever else has added to it, and two copies
        // of Tuner share the log line by line. With an ordinary write handle
        // each writes where it last left off, over the other's lines. Two
        // writers lost half of 10,000 lines that way in a test on Nov 29, 2026.
        var stream = info.Create(FileMode.Append, FileSystemRights.AppendData, FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.None, null);
        // AutoFlush: a line is with Windows as soon as it is written, and in
        // one piece.
        return new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)) { AutoFlush = true };
    }

    private static void Shut(ref StreamWriter? file)
    {
        try
        {
            file?.Dispose();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Closing writes what the writer still held, which can fail as any write can.
        }
        file = null;
    }
}
