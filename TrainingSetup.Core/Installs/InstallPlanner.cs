#region Using Directives
using TrainingSetup.Core.Models;
#endregion

namespace TrainingSetup.Core.Installs;

/// <summary>
/// Turns the installs in setup.json into the items the install pass runs.
/// </summary>
public static class InstallPlanner
{
    #region Constants
    // winget IDs for installs whose setup.json entry has no winget value.
    private static readonly IReadOnlyDictionary<string, string> KnownWingetIds =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["vcRuntime"] = "Microsoft.VCRedist.2015+.x64",
            ["msys2"] = "MSYS2.MSYS2",
            ["visualStudio"] = VisualStudioSetup.CommunityWingetId,
        };

    // Product names shown to the learner, for the installs that have a clearer name than their setup.json key.
    private static readonly IReadOnlyDictionary<string, string> KnownDisplayNames =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["git"] = "Git",
            ["notepadPlusPlus"] = "Notepad++",
            ["powershell7"] = "PowerShell 7",
            ["vscode"] = "VS Code",
            ["msys2"] = "MSYS2",
            ["vcRuntime"] = "Visual C++ runtime",
            ["visualStudio"] = "Visual Studio",
            ["buildTools"] = "C++ build tools",
        };
    #endregion

    #region Public Methods
    /// <summary>
    /// Returns one item for each install that is selected or required, in name order.
    /// </summary>
    /// <param name="config">The parsed setup.json.</param>
    /// <returns>The items to run.</returns>
    public static IReadOnlyList<InstallItem> Plan(SetupConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        return config.Installs
            .Where(pair => pair.Value.Install || pair.Value.Required)
            .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .Select(pair => ToItem(pair.Key, pair.Value))
            .ToList();
    }
    #endregion

    #region Private Methods
    // Uses the setup.json winget ID, or the known one. An install with neither is unsupported. An install with a root is MSYS2.
    private static InstallItem ToItem(string name, InstallSettings settings)
    {
        // Maven has no winget package. Its archive comes from setup.json's url, and it is extracted to its root (C:\Tools by default), as the script did.
        if (string.Equals(name, "maven", StringComparison.OrdinalIgnoreCase))
        {
            return new InstallItem(name, InstallKind.Maven, null, settings.Extensions, settings.Root ?? @"C:\Tools", DisplayName: "Maven", Url: settings.Url);
        }

        var wingetId = !string.IsNullOrWhiteSpace(settings.Winget)
            ? settings.Winget
            : KnownWingetIds.GetValueOrDefault(name);

        var displayName = KnownDisplayNames.GetValueOrDefault(name, name);

        // The C++ build tools have no winget ID in setup.json. The script's Build Tools package is used, and the C++ toolset is checked first.
        if (string.Equals(name, "buildTools", StringComparison.OrdinalIgnoreCase))
        {
            return new InstallItem(name, InstallKind.BuildTools, VisualStudioSetup.BuildToolsWingetId, settings.Extensions, DisplayName: displayName);
        }

        if (wingetId is null)
        {
            return new InstallItem(name, InstallKind.Unsupported, null, settings.Extensions, DisplayName: displayName);
        }

        if (!string.IsNullOrWhiteSpace(settings.Root))
        {
            return new InstallItem(name, InstallKind.Msys2, wingetId, settings.Extensions, settings.Root, settings.Packages, displayName);
        }

        if (string.Equals(name, "visualStudio", StringComparison.OrdinalIgnoreCase))
        {
            return new InstallItem(name, InstallKind.VisualStudio, wingetId, settings.Extensions, DisplayName: displayName, Workloads: settings.Workloads, Pinned: settings.Pinned);
        }

        return new InstallItem(name, InstallKind.Winget, wingetId, settings.Extensions, DisplayName: displayName);
    }
    #endregion
}
