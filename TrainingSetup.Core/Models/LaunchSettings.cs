#region Using Directives
using System.Text.Json.Serialization;
#endregion

namespace TrainingSetup.Core.Models;

/// <summary>
/// The launch section of setup.json. Paths in <see cref="File"/>, <see cref="Main"/>, and <see cref="Solution"/> are relative to the
/// repository root, as are <see cref="Folder"/> and <see cref="Exe"/> when they include a folder.
/// </summary>
public sealed class LaunchSettings
{
    #region Properties
    /// <summary>
    /// The editor to open: <c>none</c>, <c>vscode</c>, or <c>visualstudio</c>.
    /// </summary>
    [JsonPropertyName("ide")]
    public string Ide { get; init; } = "none";

    /// <summary>
    /// The kind of launch: <c>none</c>, <c>electron</c>, <c>exe</c>, or <c>command</c>.
    /// </summary>
    [JsonPropertyName("kind")]
    public string Kind { get; init; } = "none";

    /// <summary>
    /// The folder the launch runs in, relative to the repository.
    /// </summary>
    [JsonPropertyName("folder")]
    public string? Folder { get; init; }

    /// <summary>
    /// The Electron entry file for the <c>electron</c> kind. When it is not set, Electron opens the folder's package.json.
    /// </summary>
    [JsonPropertyName("main")]
    public string? Main { get; init; }

    /// <summary>
    /// The program for the <c>exe</c> kind.
    /// </summary>
    [JsonPropertyName("file")]
    public string? File { get; init; }

    /// <summary>
    /// The program for the <c>command</c> kind.
    /// </summary>
    [JsonPropertyName("exe")]
    public string? Exe { get; init; }

    /// <summary>
    /// The arguments for the <c>command</c> kind.
    /// </summary>
    [JsonPropertyName("args")]
    public string[] Args { get; init; } = [];

    /// <summary>
    /// The Visual Studio solution to open when <see cref="Ide"/> is <c>visualstudio</c>.
    /// </summary>
    [JsonPropertyName("solution")]
    public string? Solution { get; init; }
    #endregion
}
