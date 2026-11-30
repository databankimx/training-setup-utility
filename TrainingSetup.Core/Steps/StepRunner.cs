#region Using Directives
using System.ComponentModel;
using System.Security.Cryptography;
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
/// <c>command</c>, <c>write-file</c>, <c>npm</c>, <c>npm-run</c>, <c>python-venv</c>, <c>msbuild-restore</c>, <c>dotnet-build</c>, <c>verify-hashes</c>, <c>copy</c>, and <c>check-variable</c> steps run so far. Other step types are reported as warnings until their runners are added.
/// </remarks>
public sealed class StepRunner
{
    #region Constants
    // Writes a file's JSON content with indentation, so it reads well in an editor.
    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    #endregion

    #region Fields
    // Runs the programs of the steps.
    private readonly IProcessRunner _runner;

    // Finds npm.cmd. Tests replace it, so they do not depend on Node.js being installed on the test machine.
    private readonly Func<string?> _npmLocator;

    // Finds python.exe. Tests replace it, for the same reason.
    private readonly Func<string?> _pythonLocator;

    // Finds MSBuild.exe from Visual Studio 2022.
    private readonly Func<string?> _msbuildLocator;

    // Finds dotnet.exe.
    private readonly Func<string?> _dotnetLocator;

    // Finds the JDK folder, which is set as JAVA_HOME for every program in the run.
    private readonly Func<string?> _jdkLocator;
    #endregion

    #region Constructors
    /// <summary>
    /// Initializes a new instance of the <see cref="StepRunner"/> class.
    /// </summary>
    /// <param name="runner">Runs the programs of the steps.</param>
    /// <param name="npmLocator">Returns the full path of npm.cmd, or null when it is not found. Null uses the default search.</param>
    /// <param name="pythonLocator">Returns the full path of python.exe, or null when it is not found. Null uses the default search.</param>
    /// <param name="msbuildLocator">Returns the full path of MSBuild.exe from Visual Studio 2022, or null. Null uses the default search.</param>
    /// <param name="dotnetLocator">Returns the full path of dotnet.exe, or null. Null uses the default search.</param>
    public StepRunner(
        IProcessRunner runner,
        Func<string?>? npmLocator = null,
        Func<string?>? pythonLocator = null,
        Func<string?>? msbuildLocator = null,
        Func<string?>? dotnetLocator = null,
        Func<string?>? jdkLocator = null)
    {
        ArgumentNullException.ThrowIfNull(runner);
        _runner = runner;
        _npmLocator = npmLocator ?? FindNpm;
        _pythonLocator = pythonLocator ?? FindPython;
        _msbuildLocator = msbuildLocator ?? FindMsBuild;
        _dotnetLocator = dotnetLocator ?? FindDotnet;
        _jdkLocator = jdkLocator ?? FindJdk;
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
    /// <param name="runTests">Whether the Run tests box is ticked. Steps marked runTests run only when it is.</param>
    /// <returns>The failure messages. An empty list means no step failed.</returns>
    public async Task<IReadOnlyList<string>> RunAsync(
        IReadOnlyList<SetupStep> steps,
        string repoFolder,
        IReadOnlyCollection<string> satisfiedInstalls,
        ISetupReporter reporter,
        CancellationToken cancellationToken = default,
        bool runTests = false)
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

            if (step.RunTests && !runTests)
            {
                reporter.Outcome(step.Name, "skipped", "tests not selected");
                continue;
            }

            reporter.Step(step.Name);
            try
            {
                var (status, detail) = step.Type switch
                {
                    "command" => await RunCommandAsync(step, repoFolder, reporter, cancellationToken),
                    "write-file" => WriteFile(step, repoFolder),
                    "npm" => await RunNpmStepAsync(step, repoFolder, reporter, cancellationToken),
                    "npm-run" => await RunNpmRunStepAsync(step, repoFolder, reporter, cancellationToken),
                    "python-venv" => await RunPythonVenvStepAsync(step, repoFolder, reporter, cancellationToken),
                    "msbuild-restore" => await RunMsBuildRestoreAsync(step, repoFolder, reporter, cancellationToken),
                    "dotnet-build" => await RunDotnetBuildAsync(step, repoFolder, reporter, cancellationToken),
                    "verify-hashes" => VerifyHashes(step, repoFolder),
                    "copy" => CopyFile(step, repoFolder),
                    "check-variable" => CheckVariable(step),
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
        // The check is relative to the step's folder, but may climb out of it as long as it stays inside the tutorial folder.
        if (step.Check is not null && File.Exists(ResolveInside(repoFolder, Path.Combine(step.Folder ?? ".", step.Check))))
        {
            return ("skipped", "already done");
        }

        return await RunProcessAsync(
            step.Exe,
            step.Args,
            folder,
            step.PathPrepend,
            step.Exe,
            $"{step.Exe} {string.Join(" ", step.Args)}",
            reporter,
            cancellationToken);
    }

    // Runs an npm step, such as npm ci, in its folder.
    private async Task<(string Status, string Detail)> RunNpmStepAsync(
        SetupStep step,
        string repoFolder,
        ISetupReporter reporter,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(step.Command))
        {
            return ("failed", "the step has no command");
        }

        var arguments = step.Command.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        return await RunNpmAsync(step, arguments, repoFolder, reporter, cancellationToken);
    }

    // Runs an npm-run step, such as npm run test, in its folder.
    private async Task<(string Status, string Detail)> RunNpmRunStepAsync(
        SetupStep step,
        string repoFolder,
        ISetupReporter reporter,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(step.Script))
        {
            return ("failed", "the step has no script");
        }

        return await RunNpmAsync(step, ["run", step.Script], repoFolder, reporter, cancellationToken);
    }

    // Runs npm with the given arguments. npm and node may have been installed in this run, so npm is looked up by its full path,
    // and its folder is put first on PATH so that it finds node.
    private async Task<(string Status, string Detail)> RunNpmAsync(
        SetupStep step,
        List<string> arguments,
        string repoFolder,
        ISetupReporter reporter,
        CancellationToken cancellationToken)
    {
        var npm = _npmLocator();
        if (npm is null)
        {
            return ("failed", "npm was not found. Node.js must be installed, and this app may need to be closed and reopened to see it.");
        }

        var folder = ResolveInside(repoFolder, step.Folder ?? ".");
        return await RunProcessAsync(
            npm,
            arguments,
            folder,
            new[] { Path.GetDirectoryName(npm)! },
            "npm",
            $"npm {string.Join(" ", arguments)}",
            reporter,
            cancellationToken);
    }

    // Runs a python-venv step: creates the virtual environment when it is missing, then installs the requirements file into it.
    // Python may have been installed in this run, so it is looked up by its full path.
    private async Task<(string Status, string Detail)> RunPythonVenvStepAsync(
        SetupStep step,
        string repoFolder,
        ISetupReporter reporter,
        CancellationToken cancellationToken)
    {
        var python = _pythonLocator();
        if (python is null)
        {
            return ("failed", "Python was not found. Python 3.12 must be installed, and this app may need to be closed and reopened to see it.");
        }

        var folder = ResolveInside(repoFolder, step.Folder ?? ".");
        var venv = ResolveInside(folder, step.Path ?? ".venv");
        var venvFolder = Path.Combine(venv, "Scripts");
        var venvPython = Path.Combine(venvFolder, "python.exe");
        var venvExisted = File.Exists(venvPython);

        if (!venvExisted)
        {
            var (createStatus, createDetail) = await RunProcessAsync(
                python,
                ["-m", "venv", venv],
                folder,
                new[] { Path.GetDirectoryName(python)! },
                "python",
                $"python -m venv {venv}",
                reporter,
                cancellationToken);
            if (createStatus == "failed")
            {
                return (createStatus, createDetail);
            }
        }

        var requirements = step.Requirements is null ? null : ResolveInside(folder, step.Requirements);
        if (requirements is null || !File.Exists(requirements))
        {
            return venvExisted ? ("skipped", "already exists") : ("ok", $"created {step.Path ?? ".venv"}");
        }

        return await RunProcessAsync(
            venvPython,
            ["-m", "pip", "install", "-r", requirements],
            folder,
            new[] { venvFolder },
            "pip",
            $"pip install -r {requirements}",
            reporter,
            cancellationToken);
    }

    // Restores the NuGet packages of a solution with MSBuild from Visual Studio, so .NET Framework projects restore too.
    private async Task<(string Status, string Detail)> RunMsBuildRestoreAsync(
        SetupStep step,
        string repoFolder,
        ISetupReporter reporter,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(step.Solution))
        {
            return ("failed", "the step has no solution");
        }

        var msbuild = _msbuildLocator();
        if (msbuild is null)
        {
            return ("failed", "MSBuild was not found. Visual Studio 2022 must be installed, and this app may need to be closed and reopened to see it.");
        }

        var folder = ResolveInside(repoFolder, step.Folder ?? ".");
        var solution = ResolveInside(folder, step.Solution);
        if (!File.Exists(solution))
        {
            return ("failed", $"{step.Solution} was not found.");
        }

        reporter.Detail($"running msbuild {step.Solution} /t:Restore in {folder}");
        var gate = new object();
        var result = await _runner.RunAsync(
            new ProcessRequest(msbuild, [solution, "/t:Restore", "/nologo", "/v:minimal"], folder),
            line =>
            {
                lock (gate)
                {
                    reporter.Detail(line);
                }
            },
            cancellationToken);

        if (result.ExitCode == 0)
        {
            return ("ok", $"restored {step.Solution}");
        }

        // NuGet names each package it couldn't find. Those usually come from a private feed (such as the DataBank feed) that isn't
        // configured, or that this account can't read. The script treats this as a warning and lists the packages, so the run goes on.
        var missing = System.Text.RegularExpressions.Regex.Matches(result.Output, @"Unable to find package (\S+?)\. ")
            .Select(match => match.Groups[1].Value)
            .Distinct()
            .ToList();
        if (missing.Count > 0)
        {
            return ("warning", $"restore couldn't find these NuGet packages: {string.Join(", ", missing)}. They usually come from a private feed that isn't configured or can't be read. Check the feed's NuGet source and your access, then run this setup again.");
        }

        return ("failed", $"msbuild exited with {result.ExitCode}");
    }

    // Builds each project of a dotnet-build step with the SDK. The first project that fails ends the step.
    private async Task<(string Status, string Detail)> RunDotnetBuildAsync(
        SetupStep step,
        string repoFolder,
        ISetupReporter reporter,
        CancellationToken cancellationToken)
    {
        if (step.Projects.Count == 0)
        {
            return ("failed", "the step has no projects");
        }

        var dotnet = _dotnetLocator();
        if (dotnet is null)
        {
            return ("failed", "The .NET SDK was not found. Install it, and this app may need to be closed and reopened to see it.");
        }

        var folder = ResolveInside(repoFolder, step.Folder ?? ".");
        foreach (var project in step.Projects)
        {
            var projectFile = ResolveProjectFile(folder, project);
            if (projectFile is null)
            {
                return ("failed", $"no project file was found for {project}.");
            }

            var (status, detail) = await RunProcessAsync(
                dotnet,
                ["build", projectFile, "--nologo", "-v", "minimal"],
                folder,
                new[] { Path.GetDirectoryName(dotnet)! },
                "dotnet",
                $"dotnet build {project}",
                reporter,
                cancellationToken);
            if (status == "failed")
            {
                return (status, detail);
            }
        }

        return ("ok", $"built {step.Projects.Count} project(s)");
    }

    // Finds a project file named by a dotnet-build step: the file itself, a folder holding <name>.csproj, or the only .csproj in the folder.
    private static string? ResolveProjectFile(string folder, string project)
    {
        var full = ResolveInside(folder, project);
        if (File.Exists(full))
        {
            return full;
        }

        if (!Directory.Exists(full))
        {
            return null;
        }

        var named = Path.Combine(full, Path.GetFileName(full) + ".csproj");
        if (File.Exists(named))
        {
            return named;
        }

        var projects = Directory.GetFiles(full, "*.csproj");
        return projects.Length == 1 ? projects[0] : null;
    }

    // Finds MSBuild.exe in the newest Visual Studio. Each version has its own folder (2022, then 18 for 2026), so the folders are
    // tried newest first, and within each one the editions in order of preference.
    private static string? FindMsBuild()
    {
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft Visual Studio");
        if (!Directory.Exists(root))
        {
            return null;
        }

        var versions = Directory.GetDirectories(root)
            .OrderByDescending(folder => int.TryParse(Path.GetFileName(folder), out var number) ? number : 0);
        foreach (var version in versions)
        {
            foreach (var edition in new[] { "Enterprise", "Professional", "Community", "BuildTools" })
            {
                var candidate = Path.Combine(version, edition, "MSBuild", "Current", "Bin", "MSBuild.exe");
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    // Finds the Eclipse Temurin JDK 25 folder, newest first, as the Record the JDK step does. Null when none is installed.
    private static string? FindJdk()
    {
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Eclipse Adoptium");
        if (!Directory.Exists(root))
        {
            return null;
        }

        return Directory.GetDirectories(root, "jdk-25*")
            .OrderByDescending(folder => Path.GetFileName(folder), StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(folder => File.Exists(Path.Combine(folder, "bin", "java.exe")));
    }

    // Checks the files in a manifest's folder against the approved SHA-256 hashes, as the script did. A file that is missing or changed,
    // or a file in the folder that is not on the list, is a problem. A list that cannot be read is a problem too.
    private static (string Status, string Detail) VerifyHashes(SetupStep step, string repoFolder)
    {
        if (string.IsNullOrWhiteSpace(step.Manifest))
        {
            return ("failed", "the step has no manifest");
        }

        var manifest = ResolveInside(repoFolder, step.Manifest);
        if (!File.Exists(manifest))
        {
            return ("failed", $"No approved hash list at {step.Manifest}.");
        }

        var folder = Path.GetDirectoryName(manifest)!;
        var manifestName = Path.GetFileName(manifest);
        var approved = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in File.ReadAllLines(manifest))
        {
            if (line.Trim().Length == 0)
            {
                continue;
            }

            var parts = line.Split("  ", 2);
            if (parts.Length != 2)
            {
                return ("failed", $"Malformed line in {step.Manifest}: {line}");
            }

            approved[parts[1].Replace('\\', '/')] = parts[0].ToLowerInvariant();
        }

        var problems = new List<string>();
        foreach (var (relative, hash) in approved)
        {
            var path = Path.Combine(folder, relative.Replace('/', '\\'));
            if (!File.Exists(path))
            {
                problems.Add($"missing: {relative}");
                continue;
            }

            var actual = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
            if (actual != hash)
            {
                problems.Add($"changed: {relative}");
            }
        }

        foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(folder, file).Replace('\\', '/');
            if (relative != manifestName && !approved.ContainsKey(relative))
            {
                problems.Add($"not approved: {relative}");
            }
        }

        if (problems.Count == 0)
        {
            return ("ok", $"{approved.Count} file(s) match the approved hashes");
        }

        var shown = string.Join("; ", problems.Take(5));
        var more = problems.Count > 5 ? $" and {problems.Count - 5} more" : string.Empty;
        return ("failed", $"{problems.Count} problem(s): {shown}{more}.");
    }

    // Finds dotnet.exe in the PATH folders, and in the default .NET folder.
    private static string? FindDotnet() =>
        FindOnPath("dotnet.exe", new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet") });

    // Finds a file in the PATH folders, then in the extra folders.
    private static string? FindOnPath(string fileName, IEnumerable<string> extraFolders)
    {
        foreach (var folder in PathFolders().Concat(extraFolders).Where(entry => entry.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var candidate = Path.Combine(folder, fileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    // Starts a program and waits for it. Its output goes to the window as detail lines, and its exit code decides the result.
    private async Task<(string Status, string Detail)> RunProcessAsync(
        string program,
        List<string> arguments,
        string folder,
        IEnumerable<string> pathPrepend,
        string displayName,
        string commandLine,
        ISetupReporter reporter,
        CancellationToken cancellationToken)
    {
        reporter.Detail($"running {commandLine} in {folder}");

        // The JDK is set for every program in the run, as the script set JAVA_HOME, so Maven and java find it in every step.
        var folders = pathPrepend.ToList();
        var environment = new Dictionary<string, string>();
        var jdk = _jdkLocator();
        if (jdk is not null)
        {
            environment["JAVA_HOME"] = jdk;
            folders.Add(Path.Combine(jdk, "bin"));
        }

        environment["Path"] = string.Join(";", folders.Append(Environment.GetEnvironmentVariable("Path") ?? string.Empty));
        var gate = new object();
        var result = await _runner.RunAsync(
            new ProcessRequest(ResolveProgram(program, folders, folder), arguments, folder, environment),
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
            : ("failed", $"{displayName} exited with {result.ExitCode}");
    }

    // The folders on this process's PATH, the user PATH, and the machine PATH, so a program installed in this run can be found.
    private static IEnumerable<string> PathFolders()
    {
        foreach (var scope in new[] { EnvironmentVariableTarget.Process, EnvironmentVariableTarget.User, EnvironmentVariableTarget.Machine })
        {
            var value = Environment.GetEnvironmentVariable("Path", scope) ?? string.Empty;
            foreach (var entry in value.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                yield return Environment.ExpandEnvironmentVariables(entry.Trim().Trim('"'));
            }
        }
    }

    // Finds npm.cmd in the PATH folders, and in the default Node.js folder.
    private static string? FindNpm()
    {
        var folders = PathFolders().ToList();
        folders.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "nodejs"));

        foreach (var folder in folders.Where(entry => entry.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var candidate = Path.Combine(folder, "npm.cmd");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    // Finds python.exe: first the per-user Python 3.12 that winget installs, then the PATH folders. The WindowsApps folder holds
    // the Microsoft Store stubs, which are not real Python installs, so it is skipped.
    private static string? FindPython()
    {
        var preferred = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs", "Python", "Python312", "python.exe");
        if (File.Exists(preferred))
        {
            return preferred;
        }

        foreach (var folder in PathFolders().Where(entry => entry.Length > 0 && !entry.Contains("WindowsApps", StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var candidate = Path.Combine(folder, "python.exe");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    // Windows looks up a program's name with this app's own PATH, not the PATH given to the program, so a program that is only
    // in a pathPrepend folder (such as MSYS2's cmake) is not found by name. This finds it in those folders first and returns its full path.
    // A relative path with folders in it (such as .venv\Scripts\python.exe) is resolved against the step's folder here, because Windows
    // would otherwise resolve it against this app's own folder, not the step's working directory.
    private static string ResolveProgram(string exe, IEnumerable<string> pathPrepend, string folder)
    {
        if (Path.IsPathRooted(exe))
        {
            return exe;
        }

        if (exe.Contains('\\') || exe.Contains('/'))
        {
            return Path.GetFullPath(Path.Combine(folder, exe));
        }

        foreach (var prepend in pathPrepend)
        {
            foreach (var candidate in new[] { exe, exe + ".exe", exe + ".cmd" })
            {
                var full = Path.Combine(prepend, candidate);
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

    // Copies a file to its destination, as the script did. With backup set, a destination that differs from the source is first kept
    // as a copy named with a timestamp. The destination's folder is created when it is missing.
    private static (string Status, string Detail) CopyFile(SetupStep step, string repoFolder)
    {
        if (string.IsNullOrWhiteSpace(step.Source) || string.IsNullOrWhiteSpace(step.Dest))
        {
            return ("failed", "the step needs a source and a dest");
        }

        var source = ResolveInside(repoFolder, step.Source);
        var dest = ResolveInside(repoFolder, step.Dest);
        if (!File.Exists(source))
        {
            return ("failed", $"{step.Source} is missing.");
        }

        if (step.Backup && File.Exists(dest) && !SameContent(source, dest))
        {
            File.Copy(dest, dest + ".backup-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"), overwrite: false);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        File.Copy(source, dest, overwrite: true);
        return ("ok", dest);
    }

    // Whether two files have the same bytes.
    private static bool SameContent(string first, string second) =>
        SHA256.HashData(File.ReadAllBytes(first)).SequenceEqual(SHA256.HashData(File.ReadAllBytes(second)));

    // Warns when an environment variable is not set for the user or this process, as the script did. Nothing is changed.
    private static (string Status, string Detail) CheckVariable(SetupStep step)
    {
        if (string.IsNullOrWhiteSpace(step.Variable))
        {
            return ("failed", "the step has no variable");
        }

        var value = Environment.GetEnvironmentVariable(step.Variable, EnvironmentVariableTarget.User);
        if (string.IsNullOrEmpty(value))
        {
            value = Environment.GetEnvironmentVariable(step.Variable, EnvironmentVariableTarget.Process);
        }

        return string.IsNullOrEmpty(value)
            ? ("warning", step.Message ?? $"The environment variable {step.Variable} isn't set.")
            : ("ok", $"{step.Variable} is set");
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
