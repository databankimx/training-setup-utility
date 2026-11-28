#region Using Directives
using System.Text.Json.Serialization;
#endregion

namespace TrainingSetup.Core.Models;

/// <summary>
/// The launch section of setup.json.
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
    /// The file to launch, relative to <see cref="Folder"/>, when the kind takes one.
    /// </summary>
    [JsonPropertyName("main")]
    public string? Main { get; init; }
    #endregion
}
