namespace TrainingSetup.Core.Preflight;

/// <summary>
/// The result of checking a base directory.
/// </summary>
/// <param name="Errors">Problems that stop setup until the learner fixes them.</param>
/// <param name="Warnings">Problems that setup can continue past.</param>
public sealed record BaseDirectoryReport(IReadOnlyList<string> Errors, IReadOnlyList<string> Warnings)
{
    /// <summary>
    /// Gets a value indicating whether the directory has no errors.
    /// </summary>
    public bool IsValid => Errors.Count == 0;
}
