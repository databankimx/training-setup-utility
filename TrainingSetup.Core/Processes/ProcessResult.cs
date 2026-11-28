namespace TrainingSetup.Core.Processes;

/// <summary>
/// The outcome of a finished program.
/// </summary>
/// <param name="ExitCode">The exit code the program returned.</param>
/// <param name="Output">Every output line, standard output and standard error together, in the order received.</param>
public sealed record ProcessResult(int ExitCode, string Output);
