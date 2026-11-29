#region Using Directives
using System.ComponentModel;
using TrainingSetup.Core.Errors;
using TrainingSetup.Core.Processes;
using TrainingSetup.Core.Reporting;
#endregion

namespace TrainingSetup.Core.Preflight;

/// <summary>
/// Checks that a setup run can start before anything is changed: winget runs, GitHub answers, and the base directory is writable.
/// </summary>
public sealed class PreflightService
{
    #region Constants
    // The address checked for network access. Every repository and every clone comes from GitHub.
    private const string GitHubAddress = "https://github.com/";

    // How long the network check waits before it reports GitHub as unreachable.
    private static readonly TimeSpan NetworkTimeout = TimeSpan.FromSeconds(10);
    #endregion

    #region Fields
    // Runs winget.
    private readonly IProcessRunner _runner;

    // Checks that an address answers. Tests replace it so they never touch the network.
    private readonly Func<string, CancellationToken, Task<bool>> _isReachable;
    #endregion

    #region Constructors
    /// <summary>
    /// Initializes a new instance of the <see cref="PreflightService"/> class.
    /// </summary>
    /// <param name="runner">Runs winget.</param>
    /// <param name="isReachable">Checks that an address answers. Null sends a real HTTPS request.</param>
    public PreflightService(IProcessRunner runner, Func<string, CancellationToken, Task<bool>>? isReachable = null)
    {
        ArgumentNullException.ThrowIfNull(runner);
        _runner = runner;
        _isReachable = isReachable ?? IsReachableOverHttpsAsync;
    }
    #endregion

    #region Public Methods
    /// <summary>
    /// Runs every check in order and reports each one. An empty list means the run can start.
    /// </summary>
    /// <param name="baseDirectory">The base directory the run will use.</param>
    /// <param name="reporter">Receives one outcome for each check. Null reports nothing.</param>
    /// <param name="cancellationToken">Cancels the checks.</param>
    /// <returns>The failed checks, in the order they ran.</returns>
    public async Task<IReadOnlyList<PreflightFailure>> RunAsync(
        string baseDirectory,
        ISetupReporter? reporter = null,
        CancellationToken cancellationToken = default)
    {
        var failures = new List<PreflightFailure>();
        var checks = new (string Name, Func<Task<PreflightFailure?>> Run)[]
        {
            ("winget", () => CheckWingetAsync(cancellationToken)),
            ("GitHub", () => CheckNetworkAsync(cancellationToken)),
            ("Base directory", () => Task.FromResult(CheckBaseDirectoryWritable(baseDirectory))),
        };

        foreach (var (name, run) in checks)
        {
            var failure = await run();
            if (failure is null)
            {
                reporter?.Outcome(name, "ok", "Available");
            }
            else
            {
                reporter?.Outcome(name, "failed", failure.Message);
                failures.Add(failure);
            }
        }

        return failures;
    }
    #endregion

    #region Private Methods
    // Runs winget --version. A missing winget is reported with the App Installer hint.
    private async Task<PreflightFailure?> CheckWingetAsync(CancellationToken cancellationToken)
    {
        const string hint = "Install App Installer from the Microsoft Store, or ask IT if it is blocked.";
        try
        {
            var result = await _runner.RunAsync(new ProcessRequest("winget", new[] { "--version" }), null, cancellationToken);
            return result.ExitCode == 0
                ? null
                : new PreflightFailure(SetupErrorCode.WingetUnavailable, $"winget --version failed with exit code {result.ExitCode}. {hint}");
        }
        catch (Win32Exception ex)
        {
            return new PreflightFailure(
                SetupErrorCode.WingetUnavailable,
                $"winget could not be started: {ex.Message} (Windows error {ex.NativeErrorCode}). {hint}");
        }
    }

    // Checks that GitHub answers, because the repository list and every clone depend on it.
    private async Task<PreflightFailure?> CheckNetworkAsync(CancellationToken cancellationToken)
    {
        var reachable = await _isReachable(GitHubAddress, cancellationToken);
        return reachable
            ? null
            : new PreflightFailure(SetupErrorCode.GitHubUnavailable, $"{GitHubAddress} cannot be reached. Check the network connection and any proxy settings.");
    }

    // Checks that the base directory takes files. A missing folder is not a failure, because the run creates it.
    private static PreflightFailure? CheckBaseDirectoryWritable(string baseDirectory)
    {
        if (!Directory.Exists(baseDirectory))
        {
            return null;
        }

        var probe = Path.Combine(baseDirectory, $".setup-write-test-{Guid.NewGuid():N}");
        try
        {
            File.WriteAllText(probe, string.Empty);
            File.Delete(probe);
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new PreflightFailure(SetupErrorCode.BaseDirectoryInvalid, $"The base directory is not writable: {ex.Message}");
        }
    }

    // Sends a HEAD request. Any answer counts as reachable. A failed connection or a timeout does not.
    private static async Task<bool> IsReachableOverHttpsAsync(string address, CancellationToken cancellationToken)
    {
        using var client = new HttpClient { Timeout = NetworkTimeout };
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Head, address);
            using var response = await client.SendAsync(request, cancellationToken);
            return true;
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }
    #endregion
}
