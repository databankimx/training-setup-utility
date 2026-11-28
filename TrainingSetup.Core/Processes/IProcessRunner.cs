namespace TrainingSetup.Core.Processes;

/// <summary>
/// Runs external programs. Implementations are replaced with fakes in tests.
/// </summary>
public interface IProcessRunner
{
    /// <summary>
    /// Runs a program and waits for it to finish.
    /// </summary>
    /// <param name="request">The program to run.</param>
    /// <param name="onOutputLine">Called for each output line as it arrives, or <see langword="null"/>. Calls can come from more than one thread.</param>
    /// <param name="cancellationToken">Stops the program when cancelled.</param>
    /// <returns>The exit code and the captured output.</returns>
    Task<ProcessResult> RunAsync(
        ProcessRequest request,
        Action<string>? onOutputLine = null,
        CancellationToken cancellationToken = default);
}
