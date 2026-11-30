#region Using Directives
using System.Text.Json.Serialization;
#endregion

namespace TrainingSetup.Core.Models;

/// <summary>
/// The contents of a tutorial repository's setup.json file.
/// </summary>
public sealed class SetupConfig
{
    #region Properties
    /// <summary>
    /// The schema version of the file. This app supports version 3.
    /// </summary>
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; init; }

    /// <summary>
    /// The tutorial's display name.
    /// </summary>
    [JsonPropertyName("name")]
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// The folder name the repository is cloned into.
    /// </summary>
    [JsonPropertyName("folder")]
    public string Folder { get; init; } = string.Empty;

    /// <summary>
    /// The HTTPS clone URL of the repository.
    /// </summary>
    [JsonPropertyName("repoUrl")]
    public string RepoUrl { get; init; } = string.Empty;

    /// <summary>
    /// The branch the learner should use by default.
    /// </summary>
    [JsonPropertyName("branch")]
    public string Branch { get; init; } = string.Empty;

    /// <summary>
    /// The default base directory, when the file sets one.
    /// </summary>
    [JsonPropertyName("baseDirectory")]
    public string? BaseDirectory { get; init; }

    /// <summary>
    /// Whether the course tests run during setup.
    /// </summary>
    [JsonPropertyName("runTests")]
    public bool RunTests { get; init; }

    /// <summary>
    /// The install entries, keyed by install name (for example, <c>git</c> or <c>node</c>).
    /// </summary>
    [JsonPropertyName("installs")]
    public Dictionary<string, InstallSettings> Installs { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The setup steps, run in order.
    /// </summary>
    [JsonPropertyName("steps")]
    public List<SetupStep> Steps { get; init; } = [];

    /// <summary>
    /// How the tutorial runner is launched, or <see langword="null"/> when the file has no launch section.
    /// </summary>
    [JsonPropertyName("launch")]
    public LaunchSettings? Launch { get; init; }
    #endregion
}
