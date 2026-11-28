#region Using Directives
using System.Text.Json.Serialization;
#endregion

namespace TrainingSetup.Core.Models;

/// <summary>
/// One entry in the steps section of setup.json.
/// </summary>
public sealed class SetupStep
{
    #region Properties
    /// <summary>
    /// The step's display name.
    /// </summary>
    [JsonPropertyName("name")]
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// The step type, such as <c>npm</c> or <c>python-venv</c>.
    /// </summary>
    [JsonPropertyName("type")]
    public string Type { get; init; } = string.Empty;

    /// <summary>
    /// The folder the step runs in, relative to the repository.
    /// </summary>
    [JsonPropertyName("folder")]
    public string? Folder { get; init; }

    /// <summary>
    /// The command for step types that take one.
    /// </summary>
    [JsonPropertyName("command")]
    public string? Command { get; init; }

    /// <summary>
    /// The npm script for <c>npm-run</c> steps.
    /// </summary>
    [JsonPropertyName("script")]
    public string? Script { get; init; }

    /// <summary>
    /// Whether this step runs the course tests.
    /// </summary>
    [JsonPropertyName("runTests")]
    public bool RunTests { get; init; }

    /// <summary>
    /// The install names that must succeed before this step runs.
    /// </summary>
    [JsonPropertyName("requires")]
    public List<string> Requires { get; init; } = [];
    #endregion
}
