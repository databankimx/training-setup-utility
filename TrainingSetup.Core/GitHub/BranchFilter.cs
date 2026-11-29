#region Using Directives
#endregion

namespace TrainingSetup.Core.GitHub;

/// <summary>
/// Decides which branches the learner can choose from. Only main and dev are offered, so feature branches stay out of the list.
/// </summary>
public static class BranchFilter
{
    #region Constants
    // The only branches the learner can choose. Feature branches and bot branches are never offered.
    private static readonly string[] AllowedBranches = ["main", "dev"];
    #endregion

    #region Public Methods
    /// <summary>
    /// Returns the branches the learner can choose, in the order they were given.
    /// </summary>
    /// <param name="branches">The branch names GitHub returned.</param>
    /// <returns>The branch names that can be chosen.</returns>
    public static IReadOnlyList<string> Selectable(IEnumerable<string> branches) =>
        branches.Where(IsSelectable).ToList();

    /// <summary>
    /// Checks whether the learner can choose a branch.
    /// </summary>
    /// <param name="branch">The branch name.</param>
    /// <returns><see langword="true"/> when the branch can be chosen; otherwise <see langword="false"/>.</returns>
    public static bool IsSelectable(string branch) =>
        AllowedBranches.Contains(branch, StringComparer.OrdinalIgnoreCase);
    #endregion
}
