namespace TrainingSetup.Core.Installs;

/// <summary>
/// One install from setup.json, ready to run.
/// </summary>
/// <param name="Name">The install's name in setup.json.</param>
/// <param name="Kind">How the install is carried out.</param>
/// <param name="WingetId">The winget package ID, when the install is a winget install.</param>
/// <param name="Extensions">The VS Code extensions to install after this install, when it has any.</param>
public sealed record InstallItem(string Name, InstallKind Kind, string? WingetId, IReadOnlyList<string> Extensions);
