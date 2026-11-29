#region Using Directives
using System.Text.Json;
using System.Text.RegularExpressions;
using Databank.Models;
using TrainingSetup.Core.Errors;
using TrainingSetup.Core.Processes;
using TrainingSetup.Core.Reporting;
using TrainingSetup.Core.Winget;
#endregion

namespace TrainingSetup.Core.Installs;

/// <summary>
/// Installs and checks Visual Studio the way the old setup script did. Professional or Enterprise is used when either is installed,
/// and Community is installed only when neither is. An instance older than the pinned version is updated, and workloads it is
/// missing are added with the Visual Studio Installer.
/// </summary>
public sealed class VisualStudioSetup
{
    #region Constants
    // The winget package for the current Visual Studio Community. It is the release the tutorials require, not a version-specific ID.
    public const string CommunityWingetId = "Microsoft.VisualStudio.Community";

    // The exit code of a Visual Studio Installer run that needs a restart. The script counts it as a success.
    private const int RestartRequiredExitCode = 3010;

    // A workload or component ID, such as Microsoft.VisualStudio.Workload.ManagedDesktop. The IDs are passed to the installer.
    private static readonly Regex WorkloadId = new("^[A-Za-z0-9][A-Za-z0-9.]*$", RegexOptions.CultureInvariant);
    #endregion

    #region Fields
    // Runs vswhere, the Visual Studio Installer, and winget.
    private readonly IProcessRunner _runner;

    // Installs Visual Studio Community when no Visual Studio is present.
    private readonly WingetInstaller _winget;

    // The folder that holds vswhere.exe and setup.exe, which is the Visual Studio Installer folder.
    private readonly string _installerFolder;
    #endregion

    #region Constructors
    /// <summary>
    /// Initializes a new instance of the <see cref="VisualStudioSetup"/> class.
    /// </summary>
    /// <param name="runner">Runs the programs.</param>
    /// <param name="winget">Installs Visual Studio Community with winget.</param>
    /// <param name="installerFolder">The Visual Studio Installer folder. Null uses the default folder under Program Files (x86).</param>
    public VisualStudioSetup(IProcessRunner runner, WingetInstaller winget, string? installerFolder = null)
    {
        ArgumentNullException.ThrowIfNull(runner);
        ArgumentNullException.ThrowIfNull(winget);
        _runner = runner;
        _winget = winget;
        _installerFolder = installerFolder
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft Visual Studio", "Installer");
    }
    #endregion

    #region Public Methods
    /// <summary>
    /// Installs Visual Studio Community with the item's workloads when no Visual Studio is present. Otherwise checks the instance:
    /// it is updated when older than the pinned version, and its missing workloads are added. Outcomes go to the reporter.
    /// </summary>
    /// <param name="item">The visualStudio install.</param>
    /// <param name="reporter">Receives the outcomes.</param>
    /// <param name="cancellationToken">Cancels the run.</param>
    public async Task ConfirmAsync(InstallItem item, ISetupReporter reporter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(reporter);

        var workloads = item.Workloads ?? [];
        var instances = await GetInstancesAsync(cancellationToken);
        var chosen = instances.FirstOrDefault(instance => EditionOf(instance) is "Professional" or "Enterprise")
            ?? instances.FirstOrDefault(instance => EditionOf(instance) == "Community");

        if (chosen is null)
        {
            await _winget.InstallAsync(CommunityWingetId, SetupErrorCode.InstallFailed, cancellationToken, InstallOverride(workloads));

            var installed = (await GetInstancesAsync(cancellationToken)).FirstOrDefault(instance => EditionOf(instance) == "Community")
                ?? throw SetupExceptionFactory.Create(SetupErrorCode.InstallFailed, "Visual Studio Community was installed, but no instance was found.");
            reporter.Outcome("Visual Studio", "ok", $"installed Visual Studio Community {installed.InstallationVersion}");
            return;
        }

        var edition = EditionOf(chosen);
        var pinState = PinState(chosen.InstallationVersion, item.Pinned);
        if (pinState == PinStatus.Above)
        {
            reporter.Outcome("Visual Studio", "warning", $"Visual Studio {edition} {chosen.InstallationVersion} is newer than the pinned {item.Pinned}. It was not changed.");
        }

        if (pinState == PinStatus.Below)
        {
            var update = await _runner.RunAsync(
                new ProcessRequest(SetupExe(), new[] { "update", "--installPath", chosen.InstallationPath, "--quiet", "--wait", "--norestart" }),
                null,
                cancellationToken);
            if (!IsSuccess(update.ExitCode))
            {
                reporter.Outcome("Visual Studio", "warning", $"Visual Studio {edition} update exited with code {update.ExitCode}.");
            }
        }

        var missing = new List<string>();
        foreach (var workload in workloads)
        {
            if (!await HasWorkloadAsync(workload, cancellationToken))
            {
                missing.Add(workload);
            }
        }

        if (missing.Count == 0)
        {
            reporter.Outcome("Visual Studio", "ok", $"Visual Studio {edition} {chosen.InstallationVersion}");
            return;
        }

        var modifyArguments = new List<string> { "modify", "--installPath", chosen.InstallationPath };
        foreach (var workload in missing)
        {
            modifyArguments.Add("--add");
            modifyArguments.Add(workload);
        }

        modifyArguments.AddRange(new[] { "--includeRecommended", "--quiet", "--wait", "--norestart" });
        var modify = await _runner.RunAsync(new ProcessRequest(SetupExe(), modifyArguments), null, cancellationToken);
        if (IsSuccess(modify.ExitCode))
        {
            reporter.Outcome("Visual Studio", "ok", $"Visual Studio {edition}, workloads added");
        }
        else
        {
            reporter.Outcome("Visual Studio", "warning", $"Visual Studio Installer exited with code {modify.ExitCode} while adding workloads.");
        }
    }

    /// <summary>
    /// Builds the --override arguments for the Visual Studio Community installer. They are the script's arguments: quiet, wait,
    /// no restart, recommended components, and one --add for each workload.
    /// </summary>
    /// <param name="workloads">The workload IDs to add.</param>
    /// <returns>The override string for winget.</returns>
    public static string InstallOverride(IReadOnlyList<string> workloads)
    {
        ArgumentNullException.ThrowIfNull(workloads);

        var invalid = workloads.FirstOrDefault(workload => !WorkloadId.IsMatch(workload));
        if (invalid is not null)
        {
            throw SetupExceptionFactory.Create(SetupErrorCode.SetupJsonInvalid, $"'{invalid}' is not a valid Visual Studio workload ID.");
        }

        return "--quiet --wait --norestart --includeRecommended"
            + string.Concat(workloads.Select(workload => $" --add {workload}"));
    }

    /// <summary>
    /// Compares an installed version with a pinned version, the way the script did. Only the parts the pin names are compared, so a pin of
    /// <c>18</c> matches any 18.x, and a pin of <c>18.0.1</c> also compares the build.
    /// </summary>
    /// <param name="installedVersion">The installed version, such as <c>18.0.11234.1</c>.</param>
    /// <param name="pinned">The pinned version, or null when none is pinned.</param>
    /// <returns>Whether the installed version matches, is below, or is above the pin.</returns>
    public static PinStatus PinState(string installedVersion, string? pinned)
    {
        if (string.IsNullOrWhiteSpace(pinned))
        {
            return PinStatus.Match;
        }

        if (!Version.TryParse(installedVersion, out var installed))
        {
            return PinStatus.Below;
        }

        var have = new[] { installed.Major, installed.Minor, Math.Max(installed.Build, 0) };
        var pin = pinned.Split('.').Select(part => int.TryParse(part, out var number) ? number : 0).ToArray();

        for (var i = 0; i < Math.Min(pin.Length, 2); i++)
        {
            if (have[i] < pin[i])
            {
                return PinStatus.Below;
            }

            if (have[i] > pin[i])
            {
                return PinStatus.Above;
            }
        }

        if (pin.Length >= 3 && have[2] < pin[2])
        {
            return PinStatus.Below;
        }

        return PinStatus.Match;
    }

    /// <summary>
    /// Reads the instances from vswhere's JSON output. Any text before or after the array is ignored.
    /// </summary>
    /// <param name="output">The output of <c>vswhere -products * -format json</c>.</param>
    /// <returns>The instances found. Empty when the output holds no array.</returns>
    public static IReadOnlyList<VisualStudioInstance> ParseInstances(string output)
    {
        var start = output.IndexOf('[');
        var end = output.LastIndexOf(']');
        if (start < 0 || end < start)
        {
            return [];
        }

        try
        {
            using var document = JsonDocument.Parse(output.Substring(start, end - start + 1));
            return document.RootElement.EnumerateArray()
                .Select(element => new VisualStudioInstance(
                    Text(element, "productId"),
                    Text(element, "installationPath"),
                    Text(element, "installationVersion")))
                .ToList();
        }
        catch (JsonException)
        {
            return [];
        }
    }
    #endregion

    #region Private Methods
    // The edition name at the end of the product ID, such as Community for Microsoft.VisualStudio.Product.Community.
    private static string EditionOf(VisualStudioInstance instance) => instance.ProductId.Split('.').Last();

    // Reads a string property, or an empty string when it is missing.
    private static string Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : string.Empty;

    // Whether a winget or installer exit code counts as success: 0, or a restart is required.
    private static bool IsSuccess(int exitCode) => exitCode is 0 or RestartRequiredExitCode;

    private string SetupExe() => Path.Combine(_installerFolder, "setup.exe");

    // Lists the Visual Studio instances with vswhere. A missing vswhere means no instances.
    private async Task<IReadOnlyList<VisualStudioInstance>> GetInstancesAsync(CancellationToken cancellationToken)
    {
        var vswhere = Path.Combine(_installerFolder, "vswhere.exe");
        if (!File.Exists(vswhere))
        {
            return [];
        }

        var result = await _runner.RunAsync(
            new ProcessRequest(vswhere, new[] { "-products", "*", "-format", "json" }),
            null,
            cancellationToken);
        return result.ExitCode == 0 ? ParseInstances(result.Output) : [];
    }

    // Whether any Visual Studio instance has the workload, as the script checked with vswhere -requires.
    private async Task<bool> HasWorkloadAsync(string workload, CancellationToken cancellationToken)
    {
        var vswhere = Path.Combine(_installerFolder, "vswhere.exe");
        if (!File.Exists(vswhere))
        {
            return false;
        }

        var result = await _runner.RunAsync(
            new ProcessRequest(vswhere, new[] { "-products", "*", "-requires", workload, "-property", "installationPath" }),
            null,
            cancellationToken);
        return !string.IsNullOrWhiteSpace(result.Output);
    }
    #endregion

    #region Nested Types
    /// <summary>
    /// How an installed version compares with the pinned version.
    /// </summary>
    public enum PinStatus
    {
        /// <summary>
        /// The installed version matches the pin, or no version is pinned.
        /// </summary>
        Match,

        /// <summary>
        /// The installed version is older than the pin.
        /// </summary>
        Below,

        /// <summary>
        /// The installed version is newer than the pin.
        /// </summary>
        Above
    }

    /// <summary>
    /// One Visual Studio instance, as vswhere reports it.
    /// </summary>
    /// <param name="ProductId">The product ID, such as <c>Microsoft.VisualStudio.Product.Community</c>.</param>
    /// <param name="InstallationPath">The folder the instance is installed in.</param>
    /// <param name="InstallationVersion">The installed version, such as <c>18.0.11234.1</c>.</param>
    public sealed record VisualStudioInstance(string ProductId, string InstallationPath, string InstallationVersion);
    #endregion
}
