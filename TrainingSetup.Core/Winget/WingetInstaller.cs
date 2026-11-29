#region Using Directives
using System.ComponentModel;
using TrainingSetup.Core.Errors;
using TrainingSetup.Core.Processes;
#endregion

namespace TrainingSetup.Core.Winget;

/// <summary>
/// Installs packages with the Windows Package Manager (winget).
/// </summary>
public sealed class WingetInstaller
{
    #region Constants
    // The exit code winget returns when a package is already installed and nothing newer is available (0x8A15002B).
    // Nothing is wrong in that case, so the install counts as a success.
    private const int AlreadyInstalledExitCode = -1978335189;

    // The exit code of an install that succeeded but needs a restart (3010). The script counts it as a success, so this does too.
    private const int RestartRequiredExitCode = 3010;
    #endregion

    #region Fields
    // Runs winget.
    private readonly IProcessRunner _runner;
    #endregion

    #region Constructors
    /// <summary>
    /// Initializes a new instance of the <see cref="WingetInstaller"/> class.
    /// </summary>
    /// <param name="runner">Runs the winget program.</param>
    public WingetInstaller(IProcessRunner runner)
    {
        ArgumentNullException.ThrowIfNull(runner);
        _runner = runner;
    }
    #endregion

    #region Public Methods
    /// <summary>
    /// Installs a package from the winget source, accepting the agreements without prompting.
    /// </summary>
    /// <param name="packageId">The exact winget package ID, such as <c>Git.Git</c>.</param>
    /// <param name="failureCode">The setup error code to report if the install fails.</param>
    /// <param name="cancellationToken">Cancels the install.</param>
    /// <param name="installerOverride">Arguments for the package's own installer, passed with winget's --override. Null passes none.</param>
    /// <returns>True when this call installed the package. False when it was already present.</returns>
    /// <exception cref="Databank.Models.DatabankException">
    /// winget is missing, or the install exits with a failure code.
    /// </exception>
    public async Task<bool> InstallAsync(
        string packageId,
        SetupErrorCode failureCode,
        CancellationToken cancellationToken = default,
        string? installerOverride = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);

        if (await IsInstalledAsync(packageId, cancellationToken))
        {
            return false;
        }

        var arguments = new List<string>
        {
            "install", "--id", packageId, "--exact", "--source", "winget", "--silent",
            "--accept-package-agreements", "--accept-source-agreements"
        };

        if (installerOverride is not null)
        {
            arguments.Add("--override");
            arguments.Add(installerOverride);
        }

        var request = new ProcessRequest("winget", arguments);

        var result = await RunWingetAsync(request, cancellationToken);

        if (result.ExitCode is not (0 or RestartRequiredExitCode or AlreadyInstalledExitCode))
        {
            throw SetupExceptionFactory.Create(
                failureCode,
                $"winget install {packageId} failed with exit code {result.ExitCode}.");
        }

        // winget reports a package it found already in place with its own exit code.
        return result.ExitCode != AlreadyInstalledExitCode;
    }
    #endregion

    #region Private Methods
    // Returns true when winget lists the package, which means it is already installed.
    private async Task<bool> IsInstalledAsync(string packageId, CancellationToken cancellationToken)
    {
        var result = await RunWingetAsync(
            new ProcessRequest("winget", new[] { "list", "--id", packageId, "--exact", "--source", "winget" }),
            cancellationToken);
        return result.ExitCode == 0;
    }

    // Runs winget. A missing winget is reported as WingetUnavailable.
    private async Task<ProcessResult> RunWingetAsync(ProcessRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return await _runner.RunAsync(request, null, cancellationToken);
        }
        catch (Win32Exception ex)
        {
            // The Windows reason is kept in the message, because "not found" is not always the cause.
            throw SetupExceptionFactory.Create(
                SetupErrorCode.WingetUnavailable,
                $"winget could not be started: {ex.Message} (Windows error {ex.NativeErrorCode}).",
                ex);
        }
    }
    #endregion
}
