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
    /// Not supported by the app yet. Setup reports it, and the learner installs it by hand.
    /// </summary>
    Unsupported
}
