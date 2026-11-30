#region Using Directives
using System.Text.Json.Serialization;
#endregion

namespace TrainingSetup.Core.Models;

/// <summary>
/// One entry in the installs section of setup.json.
/// </summary>
public sealed class InstallSettings
{
    #region Properties
    /// <summary>
    /// Whether this install is selected.
    /// </summary>
    [JsonPropertyName("install")]
    public bool Install { get; init; }

    /// <summary>
    /// Whether this install is required. Required installs are always installed, and the learner cannot untick them.
    /// </summary>
    [JsonPropertyName("required")]
    public bool Required { get; init; }

    /// <summary>
    /// What this install is for, shown to the learner beside its checkbox.
    /// </summary>
    [JsonPropertyName("description")]
    public string Description { get; init; } = string.Empty;

    /// <summary>
    /// The winget package ID used to install this tool, when it has one.
    /// </summary>
    [JsonPropertyName("winget")]
    public string? Winget { get; init; }

    /// <summary>
    /// The major version this repository requires, when it pins one.
    /// </summary>
    [JsonPropertyName("pinned")]
    public string? Pinned { get; init; }

    /// <summary>
    /// Whether the pinned version may be exceeded.
    /// </summary>
    [JsonPropertyName("orNewer")]
    public bool OrNewer { get; init; }

    /// <summary>
    /// The extension IDs to install, for installs that take extensions (such as VS Code).
    /// </summary>
    [JsonPropertyName("extensions")]
    public List<string> Extensions { get; init; } = [];

    /// <summary>
    /// The folder MSYS2 is installed to, for the msys2 install.
    /// </summary>
    [JsonPropertyName("root")]
    public string? Root { get; init; }

    /// <summary>
    /// The MSYS2 packages to install with pacman, for the msys2 install.
    /// </summary>
    [JsonPropertyName("packages")]
    public List<string> Packages { get; init; } = [];

    /// <summary>
    /// The Visual Studio workload IDs to install, for the visualStudio install, such as <c>Microsoft.VisualStudio.Workload.ManagedDesktop</c>.
    /// </summary>
    [JsonPropertyName("workloads")]
    public List<string> Workloads { get; init; } = [];

    /// <summary>
    /// The download address of the install's archive, for the maven install.
    /// </summary>
    [JsonPropertyName("url")]
    public string? Url { get; init; }
    #endregion
}
