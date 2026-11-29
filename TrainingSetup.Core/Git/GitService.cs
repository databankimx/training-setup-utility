#region Using Directives
using System.ComponentModel;
using TrainingSetup.Core.Errors;
using TrainingSetup.Core.Processes;
#endregion

namespace TrainingSetup.Core.Git;

/// <summary>
/// Reads and changes tutorial repositories by running git. Every call is non-interactive, so Git never waits for a password prompt.
/// </summary>
public sealed class GitService
{
    #region Constants
    // Stops Git from asking for a password that nothing in the window could answer.
    private static readonly IReadOnlyDictionary<string, string> NonInteractive =
        new Dictionary<string, string> { ["GIT_TERMINAL_PROMPT"] = "0" };

    // The longest git output included in an error message. The full output goes to the log.
    private const int MaxErrorTextLength = 500;
    #endregion

    #region Fields
    // Runs git.
    private readonly IProcessRunner _runner;
    #endregion

    #region Constructors
    /// <summary>
    /// Initializes a new instance of the <see cref="GitService"/> class.
    /// </summary>
    /// <param name="runner">Runs the git program.</param>
    public GitService(IProcessRunner runner)
    {
        ArgumentNullException.ThrowIfNull(runner);
        _runner = runner;
    }
    #endregion

    #region Public Methods
    /// <summary>
    /// Reads the state of a tutorial folder, for the sync planner.
    /// </summary>
    /// <param name="folder">The full path of the tutorial folder.</param>
    /// <param name="cancellationToken">Cancels the git calls.</param>
    /// <returns>The state of the folder.</returns>
    public async Task<RepositoryState> ReadStateAsync(string folder, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);

        if (!Directory.Exists(folder))
        {
            return new RepositoryState(false, false, null, null, false, false);
        }

        // A folder inside another repository reports that repository's top level, so compare paths.
        var topLevel = await RunGitAsync(folder, cancellationToken, "rev-parse", "--show-toplevel");
        if (topLevel.ExitCode != 0 || !SamePath(topLevel.Output.Trim(), folder))
        {
            return new RepositoryState(true, false, null, null, false, false);
        }

        var origin = await RunGitAsync(folder, cancellationToken, "remote", "get-url", "origin");
        var originUrl = origin.ExitCode == 0 ? origin.Output.Trim() : null;

        var branch = await RunGitAsync(folder, cancellationToken, "rev-parse", "--abbrev-ref", "HEAD");
        var branchName = branch.ExitCode == 0 ? branch.Output.Trim() : null;
        if (branchName == "HEAD")
        {
            branchName = null;
        }

        var status = await RunGitAsync(folder, cancellationToken, "status", "--porcelain");
        var hasChanges = status.ExitCode != 0 || !string.IsNullOrWhiteSpace(status.Output);

        var hasLocalCommits = false;
        if (branchName is not null)
        {
            // A missing origin branch makes this command fail. Setup checks that the branch exists on origin before it syncs,
            // so a failure here is not counted as local commits.
            var ahead = await RunGitAsync(folder, cancellationToken, "rev-list", "--count", $"origin/{branchName}..HEAD");
            hasLocalCommits = ahead.ExitCode == 0 && int.TryParse(ahead.Output.Trim(), out var count) && count > 0;
        }

        return new RepositoryState(true, true, originUrl, branchName, hasChanges, hasLocalCommits);
    }

    /// <summary>
    /// Checks whether git runs. A git program that cannot be found counts as not installed.
    /// </summary>
    /// <param name="cancellationToken">Cancels the check.</param>
    /// <returns><see langword="true"/> when git runs; otherwise <see langword="false"/>.</returns>
    public async Task<bool> IsInstalledAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await RunGitAsync(null, cancellationToken, "--version");
            return result.ExitCode == 0;
        }
        catch (Databank.Models.DatabankException)
        {
            return false;
        }
    }

    /// <summary>
    /// Checks whether a branch exists on the remote repository. This works before the repository is cloned.
    /// </summary>
    /// <param name="url">The clone URL.</param>
    /// <param name="branch">The branch to look for.</param>
    /// <param name="cancellationToken">Cancels the check.</param>
    /// <returns><see langword="true"/> when origin has the branch; otherwise <see langword="false"/>.</returns>
    /// <exception cref="Databank.Models.DatabankException">
    /// git could not reach the remote repository.
    /// </exception>
    public async Task<bool> RemoteBranchExistsAsync(string url, string branch, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        ArgumentException.ThrowIfNullOrWhiteSpace(branch);

        var result = await RunGitAsync(null, cancellationToken, "ls-remote", "--heads", url, $"refs/heads/{branch}");
        if (result.ExitCode != 0)
        {
            throw SetupExceptionFactory.Create(
                SetupErrorCode.StepFailed,
                $"git ls-remote failed with exit code {result.ExitCode}. {LastPartOf(result.Output)}");
        }

        return !string.IsNullOrWhiteSpace(result.Output);
    }

    /// <summary>
    /// Confirms that a branch exists on origin. Throws a branch-not-found setup error when it does not.
    /// </summary>
    /// <param name="url">The clone URL.</param>
    /// <param name="branch">The branch the learner selected.</param>
    /// <param name="cancellationToken">Cancels the check.</param>
    /// <exception cref="Databank.Models.DatabankException">
    /// origin does not have the branch, or git could not reach the remote repository.
    /// </exception>
    public async Task EnsureRemoteBranchAsync(string url, string branch, CancellationToken cancellationToken = default)
    {
        if (!await RemoteBranchExistsAsync(url, branch, cancellationToken))
        {
            throw BranchNotFoundError(branch);
        }
    }

    /// <summary>
    /// Creates the error for a branch that origin does not have. The message tells the learner to choose the default branch.
    /// </summary>
    /// <param name="branch">The branch that was not found.</param>
    /// <returns>The branch-not-found setup error.</returns>
    internal static Databank.Models.DatabankException BranchNotFoundError(string branch) =>
        SetupExceptionFactory.Create(
            SetupErrorCode.BranchNotFound,
            $"Branch '{branch}' was not found on origin. Choose the repository's default branch instead.");

    /// <summary>
    /// Clones a repository at a branch.
    /// </summary>
    /// <param name="url">The clone URL.</param>
    /// <param name="branch">The branch to check out.</param>
    /// <param name="folder">The folder to clone into. It must not exist yet.</param>
    /// <param name="cancellationToken">Cancels the clone.</param>
    public Task CloneAsync(string url, string branch, string folder, CancellationToken cancellationToken = default) =>
        RunCheckedAsync("clone", null, cancellationToken, "clone", "--branch", branch, url, folder);

    /// <summary>
    /// Fetches from origin and removes remote-tracking branches that no longer exist.
    /// </summary>
    /// <param name="folder">The tutorial folder.</param>
    /// <param name="cancellationToken">Cancels the fetch.</param>
    public Task FetchAsync(string folder, CancellationToken cancellationToken = default) =>
        RunCheckedAsync("fetch", folder, cancellationToken, "fetch", "origin", "--prune");

    /// <summary>
    /// Moves the current branch forward to origin's version, and only when that involves no merge.
    /// </summary>
    /// <param name="folder">The tutorial folder.</param>
    /// <param name="branch">The branch to update.</param>
    /// <param name="cancellationToken">Cancels the update.</param>
    public Task FastForwardAsync(string folder, string branch, CancellationToken cancellationToken = default) =>
        RunCheckedAsync("merge", folder, cancellationToken, "merge", "--ff-only", $"origin/{branch}");

    /// <summary>
    /// Checks out a branch. An existing local branch is reused as it is. Otherwise the branch is created to track origin.
    /// </summary>
    /// <param name="folder">The tutorial folder.</param>
    /// <param name="branch">The branch to check out.</param>
    /// <param name="cancellationToken">Cancels the checkout.</param>
    public async Task SwitchBranchAsync(string folder, string branch, CancellationToken cancellationToken = default)
    {
        var local = await RunGitAsync(folder, cancellationToken, "show-ref", "--verify", "--quiet", $"refs/heads/{branch}");
        if (local.ExitCode == 0)
        {
            await RunCheckedAsync("checkout", folder, cancellationToken, "checkout", branch);
            return;
        }

        await RunCheckedAsync(
            "checkout",
            folder,
            cancellationToken,
            "checkout", "-b", branch, "--track", $"origin/{branch}");
    }

    /// <summary>
    /// Reads the Git user name and email from the learner's global settings. A value that is not set is null.
    /// </summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The global user name and email.</returns>
    public async Task<(string? Name, string? Email)> GetGlobalIdentityAsync(CancellationToken cancellationToken = default)
    {
        var name = await RunGitAsync(null, cancellationToken, "config", "--global", "user.name");
        var email = await RunGitAsync(null, cancellationToken, "config", "--global", "user.email");
        return (ValueOf(name), ValueOf(email));
    }

    /// <summary>
    /// Writes the user name and email to the repository's local config, so commits made there carry this identity.
    /// </summary>
    /// <param name="folder">The tutorial folder.</param>
    /// <param name="name">The user name.</param>
    /// <param name="email">The email address.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    public async Task SetLocalIdentityAsync(string folder, string name, string email, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(email);

        await RunCheckedAsync("config", folder, cancellationToken, "config", "user.name", name.Trim());
        await RunCheckedAsync("config", folder, cancellationToken, "config", "user.email", email.Trim());
    }

    /// <summary>
    /// Checks that the checkout is at the tip of origin/branch and has no changes. Setup stops when either check fails.
    /// </summary>
    /// <param name="folder">The tutorial folder.</param>
    /// <param name="branch">The branch the folder should match.</param>
    /// <param name="cancellationToken">Cancels the checks.</param>
    /// <exception cref="Databank.Models.DatabankException">HEAD is not origin/branch, or the working tree has changes.</exception>
    public async Task VerifyCheckoutAsync(string folder, string branch, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        ArgumentException.ThrowIfNullOrWhiteSpace(branch);

        var head = await RunGitAsync(folder, cancellationToken, "rev-parse", "HEAD");
        var remote = await RunGitAsync(folder, cancellationToken, "rev-parse", $"origin/{branch}");
        if (head.ExitCode != 0 || remote.ExitCode != 0
            || !string.Equals(head.Output.Trim(), remote.Output.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            throw SetupExceptionFactory.Create(
                SetupErrorCode.RepositoryStateConflict,
                $"The folder is not at the tip of origin/{branch}, so setup stopped. Check the folder before trying again.");
        }

        var status = await RunGitAsync(folder, cancellationToken, "status", "--porcelain");
        if (status.ExitCode != 0 || !string.IsNullOrWhiteSpace(status.Output))
        {
            throw SetupExceptionFactory.Create(
                SetupErrorCode.RepositoryStateConflict,
                "The folder has uncommitted changes, so setup stopped. Commit or discard them before trying again.");
        }
    }
    #endregion

    #region Private Methods
    // Runs git and returns its result. A missing git program means Git is not installed yet.
    private async Task<ProcessResult> RunGitAsync(string? workingDirectory, CancellationToken cancellationToken, params string[] arguments)
    {
        try
        {
            return await _runner.RunAsync(new ProcessRequest("git", arguments, workingDirectory, NonInteractive), null, cancellationToken);
        }
        catch (Win32Exception ex)
        {
            throw SetupExceptionFactory.Create(SetupErrorCode.GitInstallFailed, "git was not found. Install Git, then try again.", ex);
        }
    }

    // Runs git and throws a setup error when it exits with a failure code.
    private async Task RunCheckedAsync(
        string operation,
        string? workingDirectory,
        CancellationToken cancellationToken,
        params string[] arguments)
    {
        var result = await RunGitAsync(workingDirectory, cancellationToken, arguments);
        if (result.ExitCode != 0)
        {
            throw SetupExceptionFactory.Create(
                SetupErrorCode.StepFailed,
                $"git {operation} failed with exit code {result.ExitCode}. {LastPartOf(result.Output)}");
        }
    }

    // Returns the trimmed output of a git call that succeeded and printed something, or null otherwise.
    private static string? ValueOf(ProcessResult result) =>
        result.ExitCode == 0 && !string.IsNullOrWhiteSpace(result.Output) ? result.Output.Trim() : null;

    // Returns the end of the output, where git puts its error message.
    private static string LastPartOf(string output)
    {
        var text = output.Trim();
        return text.Length <= MaxErrorTextLength ? text : text[^MaxErrorTextLength..];
    }

    // Compares two folder paths, ignoring case and the difference between / and \ separators.
    private static bool SamePath(string reported, string folder) =>
        string.Equals(NormalizePath(reported), NormalizePath(folder), StringComparison.OrdinalIgnoreCase);

    // Turns a path into a full path with backslash separators and no trailing separator.
    private static string NormalizePath(string path) => Path.GetFullPath(path.Replace('/', '\\')).TrimEnd('\\');
    #endregion
}
