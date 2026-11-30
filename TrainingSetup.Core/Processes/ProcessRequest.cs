namespace TrainingSetup.Core.Processes;

/// <summary>
/// A program to run, with its arguments, working folder, and environment.
/// </summary>
/// <param name="FileName">The program to run, such as <c>git</c>.</param>
/// <param name="Arguments">The arguments, one entry each. They are passed without extra quoting.</param>
/// <param name="WorkingDirectory">The folder to run in, or <see langword="null"/> for the current folder.</param>
/// <param name="Environment">Environment variables to add or replace, or <see langword="null"/> for none.</param>
public sealed record ProcessRequest(
    string FileName,
    IReadOnlyList<string> Arguments,
    string? WorkingDirectory = null,
    IReadOnlyDictionary<string, string>? Environment = null);
