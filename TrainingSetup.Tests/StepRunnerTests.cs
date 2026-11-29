#region Using Directives
using System.Text.Json;
using NUnit.Framework;
using TrainingSetup.Core.Models;
using TrainingSetup.Core.Reporting;
using TrainingSetup.Core.Steps;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// Tests for <see cref="StepRunner"/>: command steps and write-file steps.
/// </summary>
[TestFixture]
public class StepRunnerTests
{
    #region Fields
    // The folder for each test. It is removed after each test.
    private string _folder = string.Empty;

    // The tutorial folder inside it.
    private string _repo = string.Empty;
    #endregion

    #region Setup and Teardown
    // Creates an empty tutorial folder for the test.
    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), "TrainingSetupTests", Guid.NewGuid().ToString("N"));
        _repo = Path.Combine(_folder, "repo");
        Directory.CreateDirectory(_repo);
    }

    // Removes the test's folder.
    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }
    #endregion

    #region Tests
    /// <summary>
    /// Verifies that a command step runs its program in its folder, with its PATH folders at the front.
    /// </summary>
    [Test]
    public async Task RunAsync_CommandStep_RunsInFolderWithPathPrepended()
    {
        // An empty folder stands in for MSYS2, so the program name is not resolved to a real cmake.exe on this machine.
        var emptyFolder = Path.Combine(_folder, "empty");
        var step = new SetupStep
        {
            Name = "Build runner",
            Type = "command",
            Folder = "lesson-runner",
            Exe = "cmake",
            Args = ["--build", "build"],
            Check = "build\\app.exe",
            PathPrepend = [emptyFolder],
            Requires = ["msys2"],
        };
        var runner = new FakeProcessRunner();
        runner.Reply("--build build", 0);
        var reporter = new CollectingReporter();

        var failures = await new StepRunner(runner).RunAsync(
            new[] { step },
            _repo,
            new[] { "msys2" },
            reporter);

        var request = runner.Requests.Single();
        Assert.Multiple(() =>
        {
            Assert.That(failures, Is.Empty);
            Assert.That(request.FileName, Is.EqualTo("cmake"));
            Assert.That(request.WorkingDirectory, Is.EqualTo(Path.GetFullPath(Path.Combine(_repo, "lesson-runner"))));
            Assert.That(request.Environment!["Path"], Does.StartWith(emptyFolder + ";"));
            Assert.That(reporter.Outcomes, Is.EqualTo(new[] { "Build runner:ok:done" }));
        });
    }

    /// <summary>
    /// Verifies that a program found only in a PATH folder is run by its full path, since Windows looks up names with the app's own PATH.
    /// </summary>
    [Test]
    public async Task RunAsync_ProgramOnlyInPathPrependFolder_RunsByFullPath()
    {
        var toolFolder = Path.Combine(_folder, "tools");
        Directory.CreateDirectory(toolFolder);
        File.WriteAllText(Path.Combine(toolFolder, "cmake.exe"), string.Empty);
        var step = new SetupStep
        {
            Name = "Build runner",
            Type = "command",
            Folder = "lesson-runner",
            Exe = "cmake",
            Args = ["--build", "build"],
            PathPrepend = [toolFolder],
            Requires = ["msys2"],
        };
        var runner = new FakeProcessRunner();

        await new StepRunner(runner).RunAsync(new[] { step }, _repo, new[] { "msys2" }, new CollectingReporter());

        Assert.That(runner.Requests.Single().FileName, Is.EqualTo(Path.Combine(toolFolder, "cmake.exe")));
    }

    /// <summary>
    /// Verifies that a command step is skipped, and its program not run, when its check file already exists.
    /// </summary>
    [Test]
    public async Task RunAsync_CommandStepCheckFileExists_IsSkipped()
    {
        var runner = new FakeProcessRunner();
        var checkFile = Path.Combine(_repo, "lesson-runner", "build", "app.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(checkFile)!);
        File.WriteAllText(checkFile, string.Empty);
        var reporter = new CollectingReporter();

        var failures = await new StepRunner(runner).RunAsync(new[] { CommandStep() }, _repo, new[] { "msys2" }, reporter);

        Assert.Multiple(() =>
        {
            Assert.That(failures, Is.Empty);
            Assert.That(runner.Requests, Is.Empty);
            Assert.That(reporter.Outcomes, Is.EqualTo(new[] { "Build runner:skipped:already done" }));
        });
    }

    /// <summary>
    /// Verifies that a step whose required install is not satisfied is skipped, and its program not run.
    /// </summary>
    [Test]
    public async Task RunAsync_RequiredInstallNotSatisfied_SkipsStep()
    {
        var runner = new FakeProcessRunner();
        var reporter = new CollectingReporter();

        var failures = await new StepRunner(runner).RunAsync(new[] { CommandStep() }, _repo, Array.Empty<string>(), reporter);

        Assert.Multiple(() =>
        {
            Assert.That(failures, Is.Empty);
            Assert.That(runner.Requests, Is.Empty);
            Assert.That(reporter.Outcomes, Is.EqualTo(new[] { "Build runner:skipped:needs msys2" }));
        });
    }

    /// <summary>
    /// Verifies that a command step that exits with an error is reported as a failure.
    /// </summary>
    [Test]
    public async Task RunAsync_CommandExitsWithError_ReportsFailure()
    {
        var runner = new FakeProcessRunner();
        runner.Reply("--build build", 1);

        var failures = await new StepRunner(runner).RunAsync(new[] { CommandStep() }, _repo, new[] { "msys2" }, new CollectingReporter());

        Assert.That(failures, Has.Count.EqualTo(1));
        Assert.That(failures[0], Does.Contain("cmake exited with 1"));
    }

    /// <summary>
    /// Verifies that a write-file step writes its content as formatted JSON.
    /// </summary>
    [Test]
    public async Task RunAsync_WriteFileStep_WritesFormattedJson()
    {
        var step = new SetupStep
        {
            Name = "Editor settings",
            Type = "write-file",
            Path = ".vscode\\c_cpp_properties.json",
            IfMissing = true,
            Content = JsonDocument.Parse("{\"version\":4}").RootElement,
        };

        var failures = await new StepRunner(new FakeProcessRunner()).RunAsync(new[] { step }, _repo, Array.Empty<string>(), new CollectingReporter());

        var written = File.ReadAllText(Path.Combine(_repo, ".vscode", "c_cpp_properties.json"));
        Assert.Multiple(() =>
        {
            Assert.That(failures, Is.Empty);
            Assert.That(written, Does.Contain("\"version\": 4"));
        });
    }

    /// <summary>
    /// Verifies that a write-file step with ifMissing leaves an existing file as it is.
    /// </summary>
    [Test]
    public async Task RunAsync_WriteFileStepIfMissingAndFileExists_KeepsFile()
    {
        var target = Path.Combine(_repo, ".vscode", "c_cpp_properties.json");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllText(target, "keep");
        var step = new SetupStep
        {
            Name = "Editor settings",
            Type = "write-file",
            Path = ".vscode\\c_cpp_properties.json",
            IfMissing = true,
            Content = JsonDocument.Parse("{\"version\":4}").RootElement,
        };
        var reporter = new CollectingReporter();

        await new StepRunner(new FakeProcessRunner()).RunAsync(new[] { step }, _repo, Array.Empty<string>(), reporter);

        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllText(target), Is.EqualTo("keep"));
            Assert.That(reporter.Outcomes, Is.EqualTo(new[] { "Editor settings:skipped:already exists" }));
        });
    }

    /// <summary>
    /// Verifies that a write-file step cannot write outside the tutorial folder.
    /// </summary>
    [Test]
    public async Task RunAsync_WriteFilePathOutsideRepo_IsRefused()
    {
        var step = new SetupStep
        {
            Name = "Escape",
            Type = "write-file",
            Path = "..\\outside.txt",
            Content = JsonDocument.Parse("{}").RootElement,
        };

        var failures = await new StepRunner(new FakeProcessRunner()).RunAsync(new[] { step }, _repo, Array.Empty<string>(), new CollectingReporter());

        Assert.Multiple(() =>
        {
            Assert.That(failures, Has.Count.EqualTo(1));
            Assert.That(failures[0], Does.Contain("outside the tutorial folder"));
            Assert.That(File.Exists(Path.Combine(_folder, "outside.txt")), Is.False);
        });
    }

    /// <summary>
    /// Verifies that a step type not supported yet is reported as a warning, and is not a failure.
    /// </summary>
    [Test]
    public async Task RunAsync_UnsupportedStepType_IsWarningNotFailure()
    {
        var step = new SetupStep { Name = "Packages", Type = "npm", Command = "ci" };
        var reporter = new CollectingReporter();

        var failures = await new StepRunner(new FakeProcessRunner()).RunAsync(new[] { step }, _repo, Array.Empty<string>(), reporter);

        Assert.Multiple(() =>
        {
            Assert.That(failures, Is.Empty);
            Assert.That(reporter.Outcomes, Is.EqualTo(new[] { "Packages:warning:step type 'npm' is not supported by this app yet" }));
        });
    }
    #endregion

    #region Test Data
    // A command step for the tests: cmake --build build, in lesson-runner, with MSYS2 first on PATH, and msys2 required.
    private static SetupStep CommandStep() => new()
    {
        Name = "Build runner",
        Type = "command",
        Folder = "lesson-runner",
        Exe = "cmake",
        Args = ["--build", "build"],
        Check = "build\\app.exe",
        PathPrepend = ["C:\\msys64\\ucrt64\\bin"],
        Requires = ["msys2"],
    };
    #endregion

    #region Nested Types
    // Records each outcome as name:status:detail, so the tests can compare them.
    private sealed class CollectingReporter : ISetupReporter
    {
        // The outcomes reported so far.
        public List<string> Outcomes { get; } = new();

        public void Stage(string title)
        {
        }

        public void Step(string text)
        {
        }

        public void Detail(string text)
        {
        }

        public void Outcome(string name, string status, string detail) => Outcomes.Add($"{name}:{status}:{detail}");
    }
    #endregion
}
