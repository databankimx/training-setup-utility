#region Using Directives
using System.ComponentModel;
using System.Text.Json;
using Databank.Models;
using TrainingSetup.Core.Errors;
using TrainingSetup.Core.Models;
using TrainingSetup.Core.Processes;
using TrainingSetup.Core.Reporting;
#endregion

namespace TrainingSetup.Core.Steps;

/// <summary>
/// Runs the steps section of a repository's setup.json, as the standard user, in order.
/// </summary>
/// <remarks>
/// Only <c>command</c> and <c>write-file</c> steps run so far. Other step types are reported as warnings until their runners are added.
/// </remarks>
public sealed class StepRunner
{
    #region Constants
    // Writes a file's JSON content with indentation, so it reads well in an editor.
    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };
    #endregion

    #region Fields
    // Runs the programs of command steps.
    private readonly IProcessRunner _runner;
    #endregion

    #region Constructors
    /// <summary>
    /// Initializes a new instance of the <see cref="StepRunner"/> class.
    /// </summary>
    /// <param name="runner">Runs the programs of command steps.</param>
    public StepRunner(IProcessRunner runner)
    {
        ArgumentNullException.ThrowIfNull(runner);
        _runner = runner;
    }
    #endregion

    #region Public Methods
    /// <summary>
    /// Runs each step in order. A step whose requirements are not met is skipped. A failed step is reported, and the run goes on.
    /// </summary>
    /// <param name="steps">The steps from setup.json.</param>
    /// <param name="repoFolder">The tutorial's folder. Every step path must stay inside it.</param>
    /// <param name="satisfiedInstalls">The installs that were selected and supported, which satisfy a step's requires.</param>
    /// <param name="reporter">Receives the progress.</param>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <returns>The failure messages. An empty list means no step failed.</returns>
    public async Task<IReadOnlyList<string>> RunAsync(
        IReadOnlyList<SetupStep> steps,
        string repoFolder,
        IReadOnlyCollection<string> satisfiedInstalls,
        ISetupReporter reporter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentException.ThrowIfNullOrWhiteSpace(repoFolder);
        ArgumentNullException.ThrowIfNull(satisfiedInstalls);
        ArgumentNullException.ThrowIfNull(reporter);

        var failures = new List<string>();
        foreach (var step in steps)
        {
            var missing = step.Requires
                .Where(required => !satisfiedInstalls.Contains(required, StringComparer.OrdinalIgnoreCase))
                .ToList();

            if (missing.Count > 0)
            {
                reporter.Outcome(step.Name, "skipped", $"needs {string.Join(", ", missing)}");
                continue;
            }

            reporter.Step(step.Name);
            try
            {
                var (status, detail) = step.Type switch
                {
                    "command" => await RunCommandAsync(step, repoFolder, reporter, cancellationToken),
                    "write-file" => WriteFile(step, repoFolder),
                    _ => ("warning", $"step type '{step.Type}' is not supported by this app yet"),
                };

                reporter.Outcome(step.Name, status, detail);
                if (status == "failed")
                {
                    failures.Add($"{step.Name}: {detail}");
                }
            }
            catch (Exception ex) when (ex is DatabankException or IOException or UnauthorizedAccessException or Win32Exception)
            {
                reporter.Outcome(step.Name, "failed", ex.Message);
                failures.Add($"{step.Name}: {ex.Message}");
            }
        }

        return failures;
    }
    #endregion

    #region Private Methods
    // Runs a command step: its program, in its folder, with its PATH folders at the front. Output goes to the window as detail lines.
    private async Task<(string Status, string Detail)> RunCommandAsync(
        SetupStep step,
        string repoFolder,
        ISetupReporter reporter,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(step.Exe))
        {
            return ("failed", "the step has no exe");
        }

        var folder = ResolveInside(repoFolder, step.Folder ?? ".");
        if (step.Check is not null && File.Exists(ResolveInside(folder, step.Check)))
        {
            return ("skipped", "already done");
        }

        reporter.Detail($"running {step.Exe} {string.Join(" ", step.Args)} in {folder}");

        var path = string.Join(";", step.PathPrepend.Append(Environment.GetEnvironmentVariable("Path") ?? string.Empty));
        var environment = new Dictionary<string, string> { ["Path"] = path };
        var gate = new object();
        var result = await _runner.RunAsync(
            new ProcessRequest(ResolveProgram(step.Exe, step.PathPrepend), step.Args, folder, environment),
            line =>
            {
                lock (gate)
                {
                    reporter.Detail(line);
                }
            },
            cancellationToken);

        return result.ExitCode == 0
            ? ("ok", "done")
            : ("failed", $"{step.Exe} exited with {result.ExitCode}");
    }

    // Windows looks up a program's name with this app's own PATH, not the PATH given to the program, so a program that is only
    // in a pathPrepend folder (such as MSYS2's cmake) is not found by name. This finds it in those folders first and returns its full path.
    private static string ResolveProgram(string exe, IReadOnlyList<string> pathPrepend)
    {
        if (Path.IsPathRooted(exe) || exe.Contains('\\') || exe.Contains('/'))
        {
            return exe;
        }

        foreach (var folder in pathPrepend)
        {
            foreach (var candidate in new[] { exe, exe + ".exe", exe + ".cmd" })
            {
                var full = Path.Combine(folder, candidate);
                if (File.Exists(full))
                {
                    return full;
                }
            }
        }

        return exe;
    }

    // Writes a write-file step's content as formatted JSON. With ifMissing, an existing file is left alone.
    private static (string Status, string Detail) WriteFile(SetupStep step, string repoFolder)
    {
        if (string.IsNullOrWhiteSpace(step.Path))
        {
            return ("failed", "the step has no path");
        }

        if (step.Content is null)
        {
            return ("failed", "the step has no content");
        }

        var target = ResolveInside(repoFolder, step.Path);
        if (step.IfMissing && File.Exists(target))
        {
            return ("skipped", "already exists");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllText(target, JsonSerializer.Serialize(step.Content.Value, WriteOptions));
        return ("ok", $"wrote {step.Path}");
    }

    // Returns the full path of a relative path, and refuses any path that leaves the repository folder.
    private static string ResolveInside(string root, string relative)
    {
        var fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(Path.Combine(fullRoot, relative));
        if (!full.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase) && !string.Equals(full + Path.DirectorySeparatorChar, fullRoot, StringComparison.OrdinalIgnoreCase))
        {
            throw SetupExceptionFactory.Create(SetupErrorCode.StepFailed, $"'{relative}' is outside the tutorial folder.");
        }

        return full.TrimEnd(Path.DirectorySeparatorChar);
    }
    #endregion
}
