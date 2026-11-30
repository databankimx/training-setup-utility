#region Using Directives
using System.IO;
using System.Text;
using System.Text.Json;
#endregion

namespace TrainingSetup.Core.Reporting;

/// <summary>
/// Reads the lines a <see cref="FileSetupReporter"/> has written since the last read, and passes them to a reporter.
/// Only complete lines are read, so a line still being written is left for the next read.
/// </summary>
public sealed class ReportReplay
{
    #region Constants
    // The byte order mark that StreamWriter writes at the start of a new UTF-8 file.
    private static readonly byte[] Utf8Bom = [0xEF, 0xBB, 0xBF];

    // The byte that ends a line in UTF-8.
    private const byte NewLine = (byte)'\n';
    #endregion

    #region Fields
    // The progress file.
    private readonly string _path;

    // Receives the lines.
    private readonly ISetupReporter _reporter;

    // The byte offset of the first line that has not been read yet. It counts bytes, not characters, so it stays right for any text.
    private long _position;
    #endregion

    #region Constructors
    /// <summary>
    /// Initializes a new instance of the <see cref="ReportReplay"/> class.
    /// </summary>
    /// <param name="path">The progress file.</param>
    /// <param name="reporter">Receives the lines.</param>
    public ReportReplay(string path, ISetupReporter reporter)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(reporter);
        _path = path;
        _reporter = reporter;
    }
    #endregion

    #region Public Methods
    /// <summary>
    /// Passes every complete line written since the last call to the reporter. A line that is not a report line is skipped.
    /// </summary>
    public void Replay()
    {
        if (!File.Exists(_path))
        {
            return;
        }

        byte[] data;
        using (var stream = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            stream.Seek(_position, SeekOrigin.Begin);
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            data = buffer.ToArray();
        }

        var end = Array.LastIndexOf(data, NewLine);
        if (end < 0)
        {
            return;
        }

        // The byte order mark is at the very start of the file. It is skipped, and counted, once.
        var start = _position == 0 && StartsWithBom(data) ? Utf8Bom.Length : 0;
        var complete = Encoding.UTF8.GetString(data, start, end + 1 - start);
        _position += end + 1;

        foreach (var json in complete.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var line = ParseOrNull(json.TrimEnd('\r'));
            if (line is not null)
            {
                Apply(line);
            }
        }
    }
    #endregion

    #region Private Methods
    // True when the bytes start with the UTF-8 byte order mark.
    private static bool StartsWithBom(byte[] data) =>
        data.Length >= Utf8Bom.Length && data.AsSpan(0, Utf8Bom.Length).SequenceEqual(Utf8Bom);

    // Reads one line, or returns null when the text is not a report line.
    private static ReportLine? ParseOrNull(string json)
    {
        try
        {
            return ReportLine.FromJson(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // Passes one line to the matching reporter method.
    private void Apply(ReportLine line)
    {
        switch (line.Kind)
        {
            case "stage":
                _reporter.Stage(line.Text ?? string.Empty);
                break;
            case "step":
                _reporter.Step(line.Text ?? string.Empty);
                break;
            case "detail":
                _reporter.Detail(line.Text ?? string.Empty);
                break;
            case "outcome":
                _reporter.Outcome(line.Name ?? string.Empty, line.Status ?? string.Empty, line.Detail ?? string.Empty);
                break;
        }
    }
    #endregion
}
