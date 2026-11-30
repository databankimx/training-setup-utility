#region Using Directives
using System.Text;
#endregion

namespace TrainingSetup.Core.Reporting;

/// <summary>
/// Writes setup progress to a file, one JSON line per message, so another process can replay it.
/// </summary>
public sealed class FileSetupReporter : ISetupReporter, IDisposable
{
    #region Fields
    // The file the lines are appended to. Flushed after each line, so the window sees progress as it happens.
    private readonly StreamWriter _writer;
    #endregion

    #region Constructors
    /// <summary>
    /// Initializes a new instance of the <see cref="FileSetupReporter"/> class.
    /// </summary>
    /// <param name="path">The file to append the progress to.</param>
    public FileSetupReporter(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _writer = new StreamWriter(path, append: true, Encoding.UTF8) { AutoFlush = true };
    }
    #endregion

    #region Public Methods
    /// <inheritdoc />
    public void Stage(string title) => Write(new ReportLine("stage", title));

    /// <inheritdoc />
    public void Step(string text) => Write(new ReportLine("step", text));

    /// <inheritdoc />
    public void Detail(string text) => Write(new ReportLine("detail", text));

    /// <inheritdoc />
    public void Outcome(string name, string status, string detail) =>
        Write(new ReportLine("outcome", Name: name, Status: status, Detail: detail));

    /// <inheritdoc />
    public void Dispose() => _writer.Dispose();
    #endregion

    #region Private Methods
    // Writes one line to the file.
    private void Write(ReportLine line) => _writer.WriteLine(line.ToJson());
    #endregion
}
