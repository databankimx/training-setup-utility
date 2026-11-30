#region Using Directives
using System.Text.Json;
#endregion

namespace TrainingSetup.Core.Reporting;

/// <summary>
/// One line of a setup report. The elevated install process writes these to a file, and the window replays them.
/// </summary>
/// <param name="Kind">The kind of line: stage, step, detail, or outcome.</param>
/// <param name="Text">The text of a stage, step, or detail line. Null for an outcome.</param>
/// <param name="Name">The outcome's name. Null for other kinds.</param>
/// <param name="Status">The outcome's status. Null for other kinds.</param>
/// <param name="Detail">The outcome's detail. Null for other kinds.</param>
public sealed record ReportLine(string Kind, string? Text = null, string? Name = null, string? Status = null, string? Detail = null)
{
    /// <summary>
    /// Writes the line as one line of JSON.
    /// </summary>
    /// <returns>The JSON text, with no line breaks.</returns>
    public string ToJson() => JsonSerializer.Serialize(this);

    /// <summary>
    /// Reads a line written by <see cref="ToJson"/>.
    /// </summary>
    /// <param name="json">One line of JSON.</param>
    /// <returns>The line, or null when the text is not a report line.</returns>
    public static ReportLine? FromJson(string json) => JsonSerializer.Deserialize<ReportLine>(json);
}
