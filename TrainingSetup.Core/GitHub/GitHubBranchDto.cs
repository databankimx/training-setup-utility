#region Using Directives
using System.Text.Json.Serialization;
#endregion

namespace TrainingSetup.Core.GitHub;

/// <summary>
/// The fields read from one branch in a GitHub API branch list response.
/// </summary>
internal sealed class GitHubBranchDto
{
    /// <summary>
    /// The branch name.
    /// </summary>
    [JsonPropertyName("name")]
    public string Name { get; init; } = string.Empty;
}
