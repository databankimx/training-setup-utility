namespace TrainingSetup.Core.GitHub;

/// <summary>
/// The fields of a GitHub repository that the setup list needs.
/// </summary>
/// <param name="Name">The repository name, without the owner.</param>
/// <param name="IsPrivate">Whether the repository is private.</param>
/// <param name="IsArchived">Whether the repository is archived.</param>
/// <param name="IsTemplate">Whether the repository is marked as a template.</param>
/// <param name="DefaultBranch">The branch GitHub uses by default, such as <c>main</c>.</param>
public sealed record GitHubRepository(string Name, bool IsPrivate, bool IsArchived, bool IsTemplate, string DefaultBranch);
