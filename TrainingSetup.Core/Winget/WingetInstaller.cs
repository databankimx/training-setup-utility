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
    /// <exception cref="Databank.Models.DatabankException">
    /// winget is missing, or the install exits with a failure code.
    /// </exception>
    public async Task InstallAsync(string packageId, SetupErrorCode failureCode, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);

        if (await IsInstalledAsync(packageId, cancellationToken))
        {
            return;
        }

        var request = new ProcessRequest(
            "winget",
            new[]
            {
                "install", "--id", packageId, "--exact", "--source", "winget", "--silent",
                "--accept-package-agreements", "--accept-source-agreements"
            });

        var result = await RunWingetAsync(request, cancellationToken);

        if (result.ExitCode != 0 && result.ExitCode != AlreadyInstalledExitCode)
        {
            throw SetupExceptionFactory.Create(
                failureCode,
                $"winget install {packageId} failed with exit code {result.ExitCode}.");
        }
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
            throw SetupExceptionFactory.Create(SetupErrorCode.WingetUnavailable, "winget was not found on this computer.", ex);
        }
    }
    #endregion
}
