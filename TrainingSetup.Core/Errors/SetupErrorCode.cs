namespace TrainingSetup.Core.Errors;

/// <summary>
/// Specific failure reasons for the tutorial setup utility.
/// </summary>
/// <remarks>
/// Used by <see cref="SetupExceptionFactory"/>. These codes are not part of Databank.Exceptions.
/// </remarks>
public enum SetupErrorCode
{
    #region Values
    /// <summary>
    /// The repository's setup.json is missing, unreadable, or not valid JSON.
    /// </summary>
    SetupJsonInvalid,

    /// <summary>
    /// setup.json uses a schemaVersion this app does not support.
    /// </summary>
    SetupSchemaUnsupported,

    /// <summary>
    /// GitHub's unauthenticated API limit has been reached.
    /// </summary>
    GitHubRateLimited,

    /// <summary>
    /// GitHub could not be reached, usually because of a network, proxy, or TLS problem.
    /// </summary>
    GitHubUnavailable,

    /// <summary>
    /// The base directory is missing, not writable, on a network or removable drive, or otherwise unusable.
    /// </summary>
    BaseDirectoryInvalid,

    /// <summary>
    /// The drive does not have enough free space for setup.
    /// </summary>
    InsufficientDiskSpace,

    /// <summary>
    /// Git could not be installed with winget.
    /// </summary>
    GitInstallFailed,

    /// <summary>
    /// winget is missing, or policy blocks it.
    /// </summary>
    WingetUnavailable,

    /// <summary>
    /// The existing clone has uncommitted changes, local commits, a different origin, a detached HEAD, or is not a repository.
    /// </summary>
    RepositoryStateConflict,

    /// <summary>
    /// The selected branch does not exist on origin.
    /// The window offers the repository's default branch instead.
    /// </summary>
    BranchNotFound,

    /// <summary>
    /// The user declined the UAC prompt, or the account has no administrator rights.
    /// </summary>
    ElevationDenied,

    /// <summary>
    /// The administrator account differs from the signed-in account.
    /// </summary>
    ElevationAccountMismatch,

    /// <summary>
    /// An installer finished with an error.
    /// </summary>
    InstallFailed,

    /// <summary>
    /// A step in the repository's steps section failed.
    /// </summary>
    StepFailed,

    /// <summary>
    /// An installer needs a restart before setup can continue.
    /// </summary>
    RebootRequired,

    /// <summary>
    /// The PAT was rejected by the DataBank NuGet feed.
    /// </summary>
    NuGetAuthenticationFailed,

    /// <summary>
    /// NuGet.Config could not be created or updated.
    /// </summary>
    NuGetConfigWriteFailed,

    /// <summary>
    /// Another setup run is already active.
    /// </summary>
    RunAlreadyInProgress,

    /// <summary>
    /// The tutorial runner could not be started.
    /// </summary>
    LaunchFailed
    #endregion
}
