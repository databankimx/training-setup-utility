#region Using Directives
#endregion

namespace TrainingSetup.Core.GitHub;

/// <summary>
/// Decides which branches the learner can choose from. Update branches made by bots are left out.
/// </summary>
public static class BranchFilter
{
    #region Constants
    // The branch name prefixes that are never offered. Dependabot opens its update branches under this prefix.
    private static readonly string[] ExcludedPrefixes = ["dependabot/"];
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
        !ExcludedPrefixes.Any(prefix => branch.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    #endregion
}
