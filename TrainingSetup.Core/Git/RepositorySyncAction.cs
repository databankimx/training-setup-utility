namespace TrainingSetup.Core.Git;

/// <summary>
/// The sync step to take for a tutorial repository.
/// </summary>
public enum RepositorySyncAction
{
    /// <summary>
    /// The folder is missing, so the repository is cloned.
    /// </summary>
    Clone,

    /// <summary>
    /// The clone is clean and on the selected branch, so it is fast-forwarded from origin.
    /// </summary>
    FastForward,

    /// <summary>
    /// The clone is clean but on another branch, so the selected branch is checked out.
    /// </summary>
    SwitchBranch
}
