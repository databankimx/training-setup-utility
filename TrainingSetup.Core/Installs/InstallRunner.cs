#region Using Directives
using System.ComponentModel;
using System.Text.RegularExpressions;
using Databank.Models;
using TrainingSetup.Core.Errors;
using TrainingSetup.Core.Processes;
using TrainingSetup.Core.Reporting;
using TrainingSetup.Core.Winget;
#endregion

namespace TrainingSetup.Core.Installs;

/// <summary>
/// Runs the install pass: winget installs and MSYS2 installs (run elevated) and VS Code extensions (run as the standard user).
/// </summary>
public sealed class InstallRunner
{
    #region Constants
    // A plain MSYS2 package name, such as mingw-w64-ucrt-x86_64-gcc. The names are passed to bash, so nothing else is allowed.
    private static readonly Regex PackageName = new("^[a-z0-9][a-z0-9+._-]*$", RegexOptions.CultureInvariant);
    #endregion

    #region Fields
    // Runs code.
    private readonly IProcessRunner _runner;

    // Installs packages with winget.
    private readonly WingetInstaller _winget;
    #endregion

    #region Constructors
    /// <summary>
    /// Initializes a new instance of the <see cref="InstallRunner"/> class.
    /// </summary>
    /// <param name="runner">Runs winget, bash, and code.</param>
    public InstallRunner(IProcessRunner runner)
    {
        ArgumentNullException.ThrowIfNull(runner);
        _runner = runner;
        _winget = new WingetInstaller(runner);
    }
    #endregion

    #region Public Methods
    /// <summary>
    /// Installs each item in order. A failed install is reported, and the pass goes on with the next one.
    /// </summary>
    /// <param name="items">The items to install.</param>
    /// <param name="reporter">Receives the progress.</param>
    /// <param name="cancellationToken">Cancels the pass.</param>
    /// <returns>The failure messages. An empty list means every install succeeded.</returns>
    public async Task<IReadOnlyList<string>> RunAsync(
        IReadOnlyList<InstallItem> items,
        ISetupReporter reporter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(reporter);

        var failures = new List<string>();
        foreach (var item in items)
        {
            if (item.Kind == InstallKind.Unsupported)
            {
                reporter.Outcome(item.Name, "warning", "Not supported by this app yet. Install it by hand.");
                continue;
            }

            reporter.Step($"Installing {item.Name}");
            try
            {
                if (item.Kind == InstallKind.Msys2)
                {
                    await InstallMsys2Async(item, cancellationToken);
                }
                else
                {
                    await _winget.InstallAsync(item.WingetId!, SetupErrorCode.InstallFailed, cancellationToken);
                }

                reporter.Outcome(item.Name, "ok", "Installed, or already present");
            }
            catch (DatabankException ex)
            {
                reporter.Outcome(item.Name, "failed", ex.Message);
                failures.Add(ex.Message);
            }

            RefreshPath();
        }

        return failures;
    }

    /// <summary>
    /// Installs VS Code extensions. A failed extension is a warning, as in the scripts.
    /// </summary>
    /// <param name="extensions">The extension IDs to install.</param>
    /// <param name="reporter">Receives the progress.</param>
    /// <param name="cancellationToken">Cancels the installs.</param>
    public async Task InstallExtensionsAsync(
        IReadOnlyList<string> extensions,
        ISetupReporter reporter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(extensions);
        ArgumentNullException.ThrowIfNull(reporter);

        // VS Code may have been installed during this run, so pick up the PATH that winget changed.
        RefreshPath();

        foreach (var extension in extensions)
        {
            reporter.Step($"Installing VS Code extension {extension}");
            try
            {
                var result = await _runner.RunAsync(
                    // code is a .cmd script, which a direct start cannot find, so the call goes through cmd.exe.
                    new ProcessRequest("cmd.exe", new[] { "/c", "code", "--install-extension", extension }),
                    null,
                    cancellationToken);

                if (result.ExitCode == 0)
                {
                    reporter.Outcome(extension, "ok", "Installed");
                }
                else
                {
                    reporter.Outcome(extension, "warning", $"code exited with {result.ExitCode}. {result.Output.Trim()}");
                }
            }
            catch (Win32Exception)
            {
                reporter.Outcome(extension, "warning", "The VS Code command (code) was not found. Install the extension from VS Code.");
            }
        }
    }
    #endregion

    #region Private Methods
    // Installs MSYS2 with winget, then installs its packages with pacman inside its own bash.
    // pacman -Sy refreshes the package list first, because a fresh MSYS2 has none.
    private async Task InstallMsys2Async(InstallItem item, CancellationToken cancellationToken)
    {
        await _winget.InstallAsync(item.WingetId!, SetupErrorCode.InstallFailed, cancellationToken);

        var bash = Path.Combine(item.Root!, "usr", "bin", "bash.exe");
        if (!File.Exists(bash))
        {
            throw SetupExceptionFactory.Create(SetupErrorCode.InstallFailed, $"MSYS2 was not found at {item.Root}.");
        }

        var packages = item.Packages ?? [];
        if (packages.Count == 0)
        {
            return;
        }

        var invalid = packages.FirstOrDefault(package => !PackageName.IsMatch(package));
        if (invalid is not null)
        {
            throw SetupExceptionFactory.Create(SetupErrorCode.SetupJsonInvalid, $"'{invalid}' is not a valid MSYS2 package name.");
        }

        var command = "pacman -Sy --needed --noconfirm " + string.Join(" ", packages);
        var result = await _runner.RunAsync(new ProcessRequest(bash, new[] { "-lc", command }), null, cancellationToken);
        if (result.ExitCode != 0)
        {
            throw SetupExceptionFactory.Create(
                SetupErrorCode.InstallFailed,
                $"pacman exited with {result.ExitCode} while installing the MSYS2 packages.");
        }
    }

    // Rebuilds PATH from the machine and user values, so programs installed during this run can be found.
    private static void RefreshPath()
    {
        var machine = Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.Machine);
        var user = Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.User);
        Environment.SetEnvironmentVariable("Path", string.Join(";", new[] { machine, user }.Where(part => !string.IsNullOrEmpty(part))));
    }
    #endregion
}
