#region Using Directives
using TrainingSetup.Core.Reporting;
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
    /// When the selected branch is missing on origin, the default branch is used if the learner agrees.
    /// </summary>
    /// <param name="url">The clone URL from setup.json.</param>
    /// <param name="branch">The branch the learner selected.</param>
    /// <param name="folder">The full path of the tutorial folder.</param>
    /// <param name="defaultBranch">The repository's default branch, offered when the selected branch is missing. Null offers nothing.</param>
    /// <param name="confirmDefaultBranch">
    /// Asks the learner whether to use the default branch instead. It receives the default branch name and returns
    /// <see langword="true"/> to use it. Null means the learner is not asked.
    /// </param>
    /// <param name="reporter">Receives the steps of the sync. Null reports nothing.</param>
    /// <param name="cancellationToken">Cancels the sync.</param>
    /// <returns>The branch that the folder was synced to.</returns>
    /// <exception cref="Databank.Models.DatabankException">
    /// The branch is missing on origin and the default branch was not used, the local copy must be fixed first, or a git command failed.
    /// </exception>
    public async Task<string> SyncAsync(
        string url,
        string branch,
        string folder,
        string? defaultBranch = null,
        Func<string, Task<bool>>? confirmDefaultBranch = null,
        ISetupReporter? reporter = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        ArgumentException.ThrowIfNullOrWhiteSpace(branch);
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);

        reporter?.Step($"Checking branch '{branch}' on origin");
        var selected = branch;
        if (!await _git.RemoteBranchExistsAsync(url, branch, cancellationToken))
        {
            var canOfferDefault = defaultBranch is not null
                && confirmDefaultBranch is not null
                && defaultBranch != branch
                && await _git.RemoteBranchExistsAsync(url, defaultBranch, cancellationToken);

            if (!canOfferDefault || !await confirmDefaultBranch!(defaultBranch!))
            {
                throw GitService.BranchNotFoundError(branch);
            }

            reporter?.Step($"Branch '{branch}' is not on origin. Using the default branch '{defaultBranch}'");
            selected = defaultBranch!;
        }

        // Check the folder before fetching, so a clone that is not ours is never fetched into.
        var state = await _git.ReadStateAsync(folder, cancellationToken);
        reporter?.Detail($"Folder: git repository {state.IsGitRepository}, branch {state.CurrentBranch ?? "none"}");
        RepositorySyncPlanner.Plan(state, url, selected);

        if (state.IsGitRepository)
        {
            // Fetch, then read again, so the local-commit check uses what origin has now.
            reporter?.Step("Fetching from origin");
            await _git.FetchAsync(folder, cancellationToken);
            state = await _git.ReadStateAsync(folder, cancellationToken);
        }

        switch (RepositorySyncPlanner.Plan(state, url, selected))
        {
            case RepositorySyncAction.Clone:
                reporter?.Step($"Cloning branch '{selected}' into {folder}");
                await _git.CloneAsync(url, selected, folder, cancellationToken);
                break;
            case RepositorySyncAction.FastForward:
                reporter?.Step($"Updating branch '{selected}' to match origin");
                await _git.FastForwardAsync(folder, selected, cancellationToken);
                break;
            case RepositorySyncAction.SwitchBranch:
                reporter?.Step($"Switching to branch '{selected}'");
                await _git.SwitchBranchAsync(folder, selected, cancellationToken);
                break;
        }

        return selected;
    }
    #endregion
}
