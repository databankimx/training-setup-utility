#region Using Directives
#endregion

namespace TrainingSetup.Core.Reporting;

/// <summary>
/// Receives the progress of a setup run, so the window can show stages, steps, and outcomes as they happen.
/// </summary>
public interface ISetupReporter
{
    /// <summary>
    /// Starts a stage of the run, such as the Git check or the repository sync.
    /// </summary>
    /// <param name="title">The stage title.</param>
    void Stage(string title);

    /// <summary>
    /// Reports a step that is starting.
    /// </summary>
    /// <param name="text">What the step is doing.</param>
    void Step(string text);

    /// <summary>
    /// Reports detail that is shown only in verbose mode. It is always written to the log file.
    /// </summary>
    /// <param name="text">The detail line.</param>
    void Detail(string text);

    /// <summary>
    /// Reports the result of a step. The status is one of <c>ok</c>, <c>skipped</c>, <c>warning</c>, or <c>failed</c>.
    /// </summary>
    /// <param name="name">The name of the step.</param>
    /// <param name="status">The result of the step.</param>
    /// <param name="detail">More about the result. May be empty.</param>
    void Outcome(string name, string status, string detail);
}
