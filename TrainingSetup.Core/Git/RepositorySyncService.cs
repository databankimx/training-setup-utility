#region Using Directives
#endregion

namespace TrainingSetup.Core.Git;

/// <summary>
/// Brings a tutorial folder in line with its branch on origin. It checks that the branch exists, reads the local state,
/// fetches when it is safe to, and then clones, fast-forwards, or switches branch as the planner decides.
/// </summary>
public sealed class RepositorySyncService
{
    #region Fields
    // Runs the git commands.
    private readonly GitService _git;
    #endregion

    #region Constructors
    /// <summary>
    /// Initializes a new instance of the <see cref="RepositorySyncService"/> class.
    /// </summary>
    /// <param name="git">Runs the git commands.</param>
    public RepositorySyncService(GitService git)
    {
        ArgumentNullException.ThrowIfNull(git);
        _git = git;
    }
    #endregion

    #region Public Methods
    /// <summary>
    /// Clones or updates a tutorial repository so the folder is on the selected branch and matches origin.
    /// </summary>
    /// <param name="url">The clone URL from setup.json.</param>
    /// <param name="branch">The branch the learner selected.</param>
    /// <param name="folder">The full path of the tutorial folder.</param>
    /// <param name="cancellationToken">Cancels the sync.</param>
    /// <exception cref="Databank.Models.DatabankException">
    /// The branch is missing on origin, the local copy must be fixed first, or a git command failed.
    /// </exception>
    public async Task SyncAsync(string url, string branch, string folder, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        ArgumentException.ThrowIfNullOrWhiteSpace(branch);
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);

        await _git.EnsureRemoteBranchAsync(url, branch, cancellationToken);

        // Check the folder before fetching, so a clone that is not ours is never fetched into.
        var state = await _git.ReadStateAsync(folder, cancellationToken);
        RepositorySyncPlanner.Plan(state, url, branch);

        if (state.IsGitRepository)
        {
            // Fetch, then read again, so the local-commit check uses what origin has now.
            await _git.FetchAsync(folder, cancellationToken);
            state = await _git.ReadStateAsync(folder, cancellationToken);
        }

        switch (RepositorySyncPlanner.Plan(state, url, branch))
        {
            case RepositorySyncAction.Clone:
                await _git.CloneAsync(url, branch, folder, cancellationToken);
                break;
            case RepositorySyncAction.FastForward:
                await _git.FastForwardAsync(folder, branch, cancellationToken);
                break;
            case RepositorySyncAction.SwitchBranch:
                await _git.SwitchBranchAsync(folder, branch, cancellationToken);
                break;
        }
    }
    #endregion
}
