#region Using Directives
using System.Text.Json;
using System.Text.Json.Serialization;
#endregion

namespace TrainingSetup.Core.Models;

/// <summary>
/// One entry in the steps section of setup.json. Each step type uses its own subset of these fields, and the rest are left at their defaults.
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
    /// The step type, such as <c>npm</c>, <c>npm-run</c>, <c>command</c>, or <c>write-file</c>.
    /// </summary>
    [JsonPropertyName("type")]
    public string Type { get; init; } = string.Empty;

    /// <summary>
    /// The folder the step runs in, relative to the repository.
    /// </summary>
    [JsonPropertyName("folder")]
    public string? Folder { get; init; }

    /// <summary>
    /// The install names that must succeed before this step runs.
    /// </summary>
    [JsonPropertyName("requires")]
    public List<string> Requires { get; init; } = [];

    /// <summary>
    /// The npm subcommand for <c>npm</c> steps, such as <c>ci</c>.
    /// </summary>
    [JsonPropertyName("command")]
    public string? Command { get; init; }

    /// <summary>
    /// The npm script for <c>npm-run</c> steps.
    /// </summary>
    [JsonPropertyName("script")]
    public string? Script { get; init; }

    /// <summary>
    /// Whether this step runs the course tests. It runs only when the Run tests box is ticked.
    /// </summary>
    [JsonPropertyName("runTests")]
    public bool RunTests { get; init; }

    /// <summary>
    /// The program to start, for <c>command</c> steps.
    /// </summary>
    [JsonPropertyName("exe")]
    public string? Exe { get; init; }

    /// <summary>
    /// The arguments for the program, for <c>command</c> steps.
    /// </summary>
    [JsonPropertyName("args")]
    public List<string> Args { get; init; } = [];

    /// <summary>
    /// A file, relative to the folder, that shows the step has already run. The step is skipped when it exists.
    /// </summary>
    [JsonPropertyName("check")]
    public string? Check { get; init; }

    /// <summary>
    /// Folders to put at the front of PATH while the step runs, for <c>command</c> steps.
    /// </summary>
    [JsonPropertyName("pathPrepend")]
    public List<string> PathPrepend { get; init; } = [];

    /// <summary>
    /// The file to write, for <c>write-file</c> steps.
    /// </summary>
    [JsonPropertyName("path")]
    public string? Path { get; init; }

    /// <summary>
    /// Whether a <c>write-file</c> step writes only when the file is missing.
    /// </summary>
    [JsonPropertyName("ifMissing")]
    public bool IfMissing { get; init; }

    /// <summary>
    /// The content to write, for <c>write-file</c> steps. It is kept as JSON and written out as formatted JSON.
    /// </summary>
    [JsonPropertyName("content")]
    public JsonElement? Content { get; init; }

    /// <summary>
    /// The requirements file for <c>python-venv</c> steps.
    /// </summary>
    [JsonPropertyName("requirements")]
    public string? Requirements { get; init; }

    /// <summary>
    /// The file or folder to copy from, for <c>copy</c> steps.
    /// </summary>
    [JsonPropertyName("source")]
    public string? Source { get; init; }

    /// <summary>
    /// The file or folder to copy to, for <c>copy</c> steps.
    /// </summary>
    [JsonPropertyName("dest")]
    public string? Dest { get; init; }

    /// <summary>
    /// Whether a <c>copy</c> step first backs up the file it would replace.
    /// </summary>
    [JsonPropertyName("backup")]
    public bool Backup { get; init; }

    /// <summary>
    /// The hash manifest to check, for <c>verify-hashes</c> steps.
    /// </summary>
    [JsonPropertyName("manifest")]
    public string? Manifest { get; init; }

    /// <summary>
    /// The solution to restore, for <c>msbuild-restore</c> steps.
    /// </summary>
    [JsonPropertyName("solution")]
    public string? Solution { get; init; }

    /// <summary>
    /// The projects to build, for <c>dotnet-build</c> steps.
    /// </summary>
    [JsonPropertyName("projects")]
    public List<string> Projects { get; init; } = [];

    /// <summary>
    /// The environment variable to check, for <c>check-variable</c> steps.
    /// </summary>
    [JsonPropertyName("variable")]
    public string? Variable { get; init; }

    /// <summary>
    /// The message to show when the variable is not set, for <c>check-variable</c> steps.
    /// </summary>
    [JsonPropertyName("message")]
    public string? Message { get; init; }
    #endregion
}
