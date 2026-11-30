#region Using Directives
using System.IO;
using System.Threading.Tasks;
using TrainingSetup.Core.Installs;
using TrainingSetup.Core.Parsing;
using TrainingSetup.Core.Processes;
using TrainingSetup.Core.Reporting;
#endregion

namespace TrainingSetup.App;

/// <summary>
/// The headless install pass. The window starts this copy of the app elevated, with --install, and it writes its progress
/// to a report file that the window replays. It shows no window.
/// </summary>
public static class InstallMode
{
    #region Public Methods
    /// <summary>
    /// Runs the selected installs from a tutorial's setup.json and writes the progress to the report file.
    /// </summary>
    /// <param name="setupJsonPath">The setup.json of the tutorial.</param>
    /// <param name="reportPath">The file to write the progress to.</param>
    /// <param name="selectedInstalls">The names of the selected installs, separated by commas.</param>
    /// <returns>The process exit code: 0 when every install succeeded, 1 when one failed, 2 when the pass could not run.</returns>
    public static int Run(string setupJsonPath, string reportPath, string selectedInstalls) =>
        // Runs on the thread pool, so the awaits inside never need the window's thread.
        Task.Run(() => RunPassAsync(setupJsonPath, reportPath, selectedInstalls)).GetAwaiter().GetResult();
    #endregion

    #region Private Methods
    // Parses the setup.json, runs the selected installs, and reports the result.
    private static async Task<int> RunPassAsync(string setupJsonPath, string reportPath, string selectedInstalls)
    {
        using var reporter = new FileSetupReporter(reportPath);
        try
        {
            var config = SetupConfigParser.Parse(await File.ReadAllTextAsync(setupJsonPath));
            var selected = selectedInstalls
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var items = InstallPlanner.Plan(config)
                .Where(item => selected.Contains(item.Name))
                .ToList();

            var failures = await new InstallRunner(new ProcessRunner()).RunAsync(items, reporter);
            return failures.Count == 0 ? 0 : 1;
        }
        catch (Exception ex)
        {
            reporter.Outcome("Installs", "failed", ex.Message);
            return 2;
        }
    }
    #endregion
}
