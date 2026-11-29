namespace TrainingSetup.Core.Installs;

/// <summary>
/// How an install is carried out.
/// </summary>
public enum InstallKind
{
    /// <summary>
    /// Installed with winget, from its package ID.
    /// </summary>
    Winget,

    /// <summary>
    /// MSYS2: installed with winget, then its packages are installed with pacman.
    /// </summary>
    Msys2,

    /// <summary>
    /// Visual Studio: installed with winget, with the workloads the tutorial uses passed to the Visual Studio installer.
    /// </summary>
    VisualStudio,

    /// <summary>
    /// Not supported by the app yet. Setup reports it, and the learner installs it by hand.
    /// </summary>
    Unsupported
}
