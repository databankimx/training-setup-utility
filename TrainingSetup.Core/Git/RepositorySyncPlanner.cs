#region Using Directives
using TrainingSetup.Core.Errors;
#endregion

namespace TrainingSetup.Core.Git;

/// <summary>
/// Applies the clone and update rules to the local state of a tutorial repository. It never changes anything itself.
/// </summary>
public static class RepositorySyncPlanner
{
    #region Public Methods
    /// <summary>
    /// Chooses the sync step for a repository, or throws when the local copy must be fixed first.
    /// </summary>
    /// <param name="state">What is known about the local copy.</param>
    /// <param name="expectedOriginUrl">The clone URL from setup.json.</param>
    /// <param name="branch">The branch the learner selected.</param>
    /// <returns>The sync step to take.</returns>
    /// <exception cref="Databank.Models.DatabankException">
    /// The local copy is not a clean clone of the expected repository on a branch, so setup must stop.
    /// </exception>
    public static RepositorySyncAction Plan(RepositoryState state, string expectedOriginUrl, string branch)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedOriginUrl);
        ArgumentException.ThrowIfNullOrWhiteSpace(branch);

        if (!state.FolderExists)
        {
            return RepositorySyncAction.Clone;
        }

        if (!state.IsGitRepository)
        {
            throw Conflict("The folder exists but is not a Git repository. Move or rename it, then try again.");
        }

        if (state.OriginUrl is null || !SameRepository(state.OriginUrl, expectedOriginUrl))
        {
            throw Conflict(
                $"The clone's origin is {state.OriginUrl ?? "missing"}, not {expectedOriginUrl}. It may be someone else's clone.");
        }

        if (state.CurrentBranch is null)
        {
            throw Conflict("The clone is in a detached HEAD state. Check out a branch, then try again.");
        }

        if (state.HasUncommittedChanges)
        {
            throw Conflict("The clone has uncommitted changes. Commit, stash, or move them, then try again.");
        }

        if (state.HasLocalCommits)
        {
            throw Conflict("The clone has local commits that are not on origin. Push or move them, then try again.");
        }

        return string.Equals(state.CurrentBranch, branch, StringComparison.Ordinal)
            ? RepositorySyncAction.FastForward
            : RepositorySyncAction.SwitchBranch;
    }
    #endregion

    #region Private Methods
    // Builds the exception for a local state that setup must not change.
    private static Databank.Models.DatabankException Conflict(string message) =>
        SetupExceptionFactory.Create(SetupErrorCode.RepositoryStateConflict, message);

    // Compares two clone URLs, ignoring case, a trailing slash, and a trailing .git.
    private static bool SameRepository(string left, string right) => Normalize(left) == Normalize(right);

    // Reduces a clone URL to a comparable form.
    private static string Normalize(string url)
    {
        var value = url.Trim().TrimEnd('/');
        if (value.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
        {
            value = value[..^4];
        }

        return value.ToLowerInvariant();
    }
    #endregion
}
