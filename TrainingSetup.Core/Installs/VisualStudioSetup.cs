#region Using Directives
using System.Diagnostics;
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

    // The winget package for the C++ Build Tools, which the script installs when no Visual Studio is present.
    public const string BuildToolsWingetId = "Microsoft.VisualStudio.BuildTools";

    // The C++ toolset component (the VC++ compiler and linker). Its absence is why link.exe is missing.
    private const string CppToolset = "Microsoft.VisualStudio.Component.VC.Tools.x86.x64";

    // The C++ workload that Visual Studio offers as Desktop development with C++. Build Tools use VCTools instead, which Visual Studio
    // Community does not know. Adding this with --includeRecommended also brings in the Windows SDK, which the linker needs for kernel32.lib.
    private const string NativeDesktopWorkload = "Microsoft.VisualStudio.Workload.NativeDesktop";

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

    // How long to wait for the C++ toolset to appear after setup.exe returns, and how often to check for it.
    // setup.exe returns before its work is finished, so its exit code cannot be the only check.
    private readonly TimeSpan _toolsetTimeout;
    private readonly TimeSpan _pollInterval;

    // Reports whether Visual Studio is open. The installer refuses to change an instance while it is, and exits with 8006.
    private readonly Func<bool> _visualStudioRunning;
    #endregion

    #region Constructors
    /// <summary>
    /// Initializes a new instance of the <see cref="VisualStudioSetup"/> class.
    /// </summary>
    /// <param name="runner">Runs the programs.</param>
    /// <param name="winget">Installs Visual Studio Community with winget.</param>
    /// <param name="installerFolder">The Visual Studio Installer folder. Null uses the default folder under Program Files (x86).</param>
    /// <param name="toolsetTimeout">How long to wait for the C++ toolset to appear after the installer runs. Null uses an hour.</param>
    /// <param name="pollInterval">How often the toolset is checked while waiting. Null uses 15 seconds.</param>
    /// <param name="visualStudioRunning">Reports whether Visual Studio is open. Null checks for devenv.exe.</param>
    public VisualStudioSetup(
        IProcessRunner runner,
        WingetInstaller winget,
        string? installerFolder = null,
        TimeSpan? toolsetTimeout = null,
        TimeSpan? pollInterval = null,
        Func<bool>? visualStudioRunning = null)
    {
        ArgumentNullException.ThrowIfNull(runner);
        ArgumentNullException.ThrowIfNull(winget);
        _runner = runner;
        _winget = winget;
        _installerFolder = installerFolder
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft Visual Studio", "Installer");
        _toolsetTimeout = toolsetTimeout ?? TimeSpan.FromHours(1);
        _pollInterval = pollInterval ?? TimeSpan.FromSeconds(15);
        _visualStudioRunning = visualStudioRunning ?? new Func<bool>(IsVisualStudioRunning);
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
                new ProcessRequest(SetupExe(), new[] { "update", "--installPath", chosen.InstallationPath, "--quiet", "--norestart" }),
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

        // setup.exe rejects --wait on modify and update ("Option 'wait' is unknown"), so it is left out here.
        modifyArguments.AddRange(new[] { "--includeRecommended", "--quiet", "--norestart" });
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
    /// Makes sure the C++ toolset (the VC++ compiler and linker) is present, as the script did. When it is missing and a Visual Studio
    /// instance exists, the toolset is added to it. Otherwise the Build Tools are installed with winget, with the VCTools workload.
    /// </summary>
    /// <param name="item">The buildTools install.</param>
    /// <param name="reporter">Receives the outcome.</param>
    /// <param name="cancellationToken">Cancels the run.</param>
    public async Task ConfirmBuildToolsAsync(InstallItem item, ISetupReporter reporter, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(reporter);

        var name = item.DisplayName ?? item.Name;
        if (await HasWorkloadAsync(CppToolset, cancellationToken))
        {
            reporter.Outcome(name, "ok", "C++ toolset present");
            return;
        }

        var instances = await GetInstancesAsync(cancellationToken);
        if (instances.Count > 0)
        {
            if (_visualStudioRunning())
            {
                throw SetupExceptionFactory.Create(SetupErrorCode.InstallFailed, "Visual Studio is open. Close it, then run this setup again. The installer won't change Visual Studio while it's running.");
            }

            var arguments = new List<string> { "modify", "--installPath", instances[0].InstallationPath };
            if (instances[0].ChannelId.Length > 0)
            {
                // The Microsoft docs say modify needs the channel alongside the install path, so it is passed when vswhere reports it.
                arguments.AddRange(new[] { "--channelId", instances[0].ChannelId });
            }

            arguments.AddRange(new[] { "--add", NativeDesktopWorkload, "--includeRecommended", "--quiet", "--norestart" });
            var modify = await _runner.RunAsync(
                new ProcessRequest(SetupExe(), arguments),
                null,
                cancellationToken);
            if (!IsSuccess(modify.ExitCode))
            {
                // The installer's own output starts with the error, such as the argument it rejected. Its end is usually the help text, so the start goes into the message.
                var output = modify.Output.Trim();
                var head = output.Length > 800 ? output[..800] : output;
                var detail = head.Length > 0 ? " Its output began: " + head : string.Empty;
                throw SetupExceptionFactory.Create(
                    SetupErrorCode.InstallFailed,
                    $"Visual Studio Installer exited with code {modify.ExitCode} while adding the C++ toolset to {instances[0].InstallationPath}.{detail}");
            }

            // setup.exe returns before its work is finished, so the toolset is checked until it appears or the time limit passes.
            var started = DateTime.UtcNow;
            while (!await HasWorkloadAsync(CppToolset, cancellationToken))
            {
                if (DateTime.UtcNow - started > _toolsetTimeout)
                {
                    throw SetupExceptionFactory.Create(
                        SetupErrorCode.InstallFailed,
                        $"The C++ toolset did not appear in {instances[0].InstallationPath} within {_toolsetTimeout.TotalMinutes:0} minutes. Check the Visual Studio Installer, then run this setup again.");
                }

                await Task.Delay(_pollInterval, cancellationToken);
            }

            reporter.Outcome(name, "ok", "C++ toolset added to Visual Studio");
            return;
        }

        await _winget.InstallAsync(
            BuildToolsWingetId,
            SetupErrorCode.InstallFailed,
            cancellationToken,
            "--quiet --wait --norestart --add Microsoft.VisualStudio.Workload.VCTools --includeRecommended");
        reporter.Outcome(name, "ok", "Visual Studio Build Tools installed");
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
                    Text(element, "installationVersion"),
                    Text(element, "channelId")))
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

    // Whether a Visual Studio process is open. Each process is released as soon as it is checked.
    private static bool IsVisualStudioRunning()
    {
        var processes = Process.GetProcessesByName("devenv");
        foreach (var process in processes)
        {
            process.Dispose();
        }

        return processes.Length > 0;
    }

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
    /// <param name="ChannelId">The channel the instance was installed from, such as <c>VisualStudio.18.Release</c>, or empty when vswhere does not report one.</param>
    public sealed record VisualStudioInstance(string ProductId, string InstallationPath, string InstallationVersion, string ChannelId = "");
    #endregion
}
