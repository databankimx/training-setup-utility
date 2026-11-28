namespace TrainingSetup.Core.GitHub;

/// <summary>
/// Decides which repositories appear in the tutorial list.
/// </summary>
public static class RepositoryFilter
{
    #region Constants
    /// <summary>
    /// The name of this utility's own repository, which is never listed as a tutorial.
    /// </summary>
    public const string UtilityRepositoryName = "training-setup-utility";

    /// <summary>
    /// The prefix every tutorial repository name starts with. Other repositories, such as <c>.github</c>, are not tutorials.
    /// </summary>
    public const string TutorialPrefix = "training-";
    #endregion

    #region Public Methods
    /// <summary>
    /// Returns <see langword="true"/> when a repository can appear as a tutorial: it is public, not archived,
    /// not a template, not this utility, and its name starts with <c>training-</c>.
    /// </summary>
    /// <param name="repository">The repository to check.</param>
    /// <returns><see langword="true"/> if the repository can be listed.</returns>
    public static bool IsTutorialCandidate(GitHubRepository repository)
    {
        ArgumentNullException.ThrowIfNull(repository);

        return !repository.IsPrivate
            && !repository.IsArchived
            && !repository.IsTemplate
            && repository.Name.StartsWith(TutorialPrefix, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(repository.Name, UtilityRepositoryName, StringComparison.OrdinalIgnoreCase);
    }
    #endregion
}
