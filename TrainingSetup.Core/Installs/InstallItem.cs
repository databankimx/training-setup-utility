namespace TrainingSetup.Core.Installs;

/// <summary>
/// One install from setup.json, ready to run.
/// </summary>
/// <param name="Name">The install's name in setup.json.</param>
/// <param name="Kind">How the install is carried out.</param>
/// <param name="WingetId">The winget package ID, when the install is a winget or MSYS2 install.</param>
/// <param name="Extensions">The VS Code extensions to install after this install, when it has any.</param>
/// <param name="Root">The folder MSYS2 is installed to, for an MSYS2 install.</param>
/// <param name="Packages">The MSYS2 packages to install with pacman, for an MSYS2 install.</param>
/// <param name="DisplayName">The name shown to the learner, such as "Notepad++". Null means the setup.json name is shown.</param>
public sealed record InstallItem(
    string Name,
    InstallKind Kind,
    string? WingetId,
    IReadOnlyList<string> Extensions,
    string? Root = null,
    IReadOnlyList<string>? Packages = null,
    string? DisplayName = null);
