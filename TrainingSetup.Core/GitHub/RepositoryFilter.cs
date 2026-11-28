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
    #endregion

    #region Public Methods
    /// <summary>
    /// Returns <see langword="true"/> when a repository can appear as a tutorial: it is public, not archived,
    /// not a template, and not this utility.
    /// </summary>
    /// <param name="repository">The repository to check.</param>
    /// <returns><see langword="true"/> if the repository can be listed.</returns>
    public static bool IsTutorialCandidate(GitHubRepository repository)
    {
        ArgumentNullException.ThrowIfNull(repository);

        return !repository.IsPrivate
            && !repository.IsArchived
            && !repository.IsTemplate
            && !string.Equals(repository.Name, UtilityRepositoryName, StringComparison.OrdinalIgnoreCase);
    }
    #endregion
}
