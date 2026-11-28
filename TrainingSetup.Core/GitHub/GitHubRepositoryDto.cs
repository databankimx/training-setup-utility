#region Using Directives
using System.Text.Json.Serialization;
#endregion

namespace TrainingSetup.Core.GitHub;

/// <summary>
/// The fields read from one repository in a GitHub API list response.
/// </summary>
internal sealed class GitHubRepositoryDto
{
    /// <summary>
    /// The repository name, without the owner.
    /// </summary>
    [JsonPropertyName("name")]
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// Whether the repository is private.
    /// </summary>
    [JsonPropertyName("private")]
    public bool IsPrivate { get; init; }

    /// <summary>
    /// Whether the repository is archived.
    /// </summary>
    [JsonPropertyName("archived")]
    public bool IsArchived { get; init; }

    /// <summary>
    /// Whether the repository is marked as a template.
    /// </summary>
    [JsonPropertyName("is_template")]
    public bool IsTemplate { get; init; }

    /// <summary>
    /// The branch GitHub uses by default.
    /// </summary>
    [JsonPropertyName("default_branch")]
    public string DefaultBranch { get; init; } = string.Empty;

    /// <summary>
    /// Converts this response item to the model the app uses.
    /// </summary>
    /// <returns>The repository model.</returns>
    public GitHubRepository ToModel() => new(Name, IsPrivate, IsArchived, IsTemplate, DefaultBranch);
}
