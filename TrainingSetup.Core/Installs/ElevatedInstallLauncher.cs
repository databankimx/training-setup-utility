#region Using Directives
using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using TrainingSetup.Core.Errors;
using TrainingSetup.Core.Reporting;
#endregion

namespace TrainingSetup.Core.Installs;

/// <summary>
/// Starts the install pass in an elevated copy of the app, and replays its progress into the window.
/// </summary>
public static class ElevatedInstallLauncher
{
    #region Constants
    // The native error code Windows gives when the learner refuses the elevation prompt.
    private const int ElevationRefusedNativeCode = 1223;

    // How often the window reads the progress file.
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(300);
    #endregion

    #region Public Methods
    /// <summary>
    /// Returns the program to start for the install pass. Under dotnet.exe, the app's own DLL is the first argument.
    /// </summary>
    /// <returns>The file name and the arguments that come before the install arguments.</returns>
    public static (string FileName, IReadOnlyList<string> LeadingArguments) CurrentProgram()
    {
        var path = Environment.ProcessPath ?? throw new InvalidOperationException("The program path is not known.");
        if (string.Equals(Path.GetFileNameWithoutExtension(path), "dotnet", StringComparison.OrdinalIgnoreCase))
        {
            var dll = Assembly.GetEntryAssembly()?.Location ?? throw new InvalidOperationException("The app's DLL is not known.");
            return (path, new[] { dll });
        }

        return (path, Array.Empty<string>());
    }

    /// <summary>
    /// Runs the install pass in an elevated process, and replays its progress until it exits.
    /// </summary>
    /// <param name="fileName">The program to start.</param>
    /// <param name="leadingArguments">The arguments that come before the install arguments.</param>
    /// <param name="setupJsonPath">The setup.json of the tutorial.</param>
    /// <param name="reportPath">The file the elevated process writes its progress to.</param>
    /// <param name="installs">The names of the installs the learner selected.</param>
    /// <param name="reporter">Receives the progress.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>The exit code of the install pass. Zero means every install succeeded.</returns>
    /// <exception cref="Databank.Models.DatabankException">
    /// The learner refused the elevation prompt, or the install process could not start.
    /// </exception>
    public static async Task<int> RunAsync(
        string fileName,
        IReadOnlyList<string> leadingArguments,
        string setupJsonPath,
        string reportPath,
        IEnumerable<string> installs,
        ISetupReporter reporter,
        CancellationToken cancellationToken = default)
    {
        var startInfo = new ProcessStartInfo(fileName)
        {
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden,
        };

        foreach (var argument in leadingArguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        startInfo.ArgumentList.Add("--install");
        startInfo.ArgumentList.Add(setupJsonPath);
        startInfo.ArgumentList.Add(reportPath);
        startInfo.ArgumentList.Add(string.Join(",", installs));

        Process process;
        try
        {
            process = Process.Start(startInfo)
                ?? throw SetupExceptionFactory.Create(SetupErrorCode.InstallFailed, "The install process did not start.");
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ElevationRefusedNativeCode)
        {
            throw SetupExceptionFactory.Create(
                SetupErrorCode.ElevationDenied,
                "Administrator permission was refused, so the installs did not run.",
                ex);
        }
        catch (Win32Exception ex)
        {
            throw SetupExceptionFactory.Create(SetupErrorCode.InstallFailed, "The install process could not start.", ex);
        }

        using (process)
        {
            var replay = new ReportReplay(reportPath, reporter);
            while (!process.HasExited)
            {
                replay.Replay();
                await Task.Delay(PollInterval, cancellationToken);
            }

            await process.WaitForExitAsync(cancellationToken);
            replay.Replay();
            return process.ExitCode;
        }
    }
    #endregion
}
