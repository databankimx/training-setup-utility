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
        var step = new SetupStep { Name = "Download files", Type = "download" };
        var reporter = new CollectingReporter();

        var failures = await new StepRunner(new FakeProcessRunner()).RunAsync(new[] { step }, _repo, Array.Empty<string>(), reporter);

        Assert.Multiple(() =>
        {
            Assert.That(failures, Is.Empty);
            Assert.That(reporter.Outcomes, Is.EqualTo(new[] { "Download files:warning:step type 'download' is not supported by this app yet" }));
        });
    }

    /// <summary>
    /// Verifies that an npm step runs npm with its command in its folder, with npm's folder at the front of PATH.
    /// </summary>
    [Test]
    public async Task RunAsync_NpmStep_RunsNpmCommandInFolder()
    {
        var runner = new FakeProcessRunner();
        runner.Reply("ci", 0);
        var reporter = new CollectingReporter();

        var failures = await new StepRunner(runner, () => FakeNpm).RunAsync(new[] { NpmStep() }, _repo, new[] { "node" }, reporter);

        var request = runner.Requests.Single();
        Assert.Multiple(() =>
        {
            Assert.That(failures, Is.Empty);
            Assert.That(request.FileName, Is.EqualTo(FakeNpm));
            Assert.That(request.Arguments, Is.EqualTo(new[] { "ci" }));
            Assert.That(request.WorkingDirectory, Is.EqualTo(Path.GetFullPath(Path.Combine(_repo, "lesson-runner"))));
            Assert.That(request.Environment!["Path"], Does.StartWith(@"C:\fake\nodejs;"));
            Assert.That(reporter.Outcomes, Is.EqualTo(new[] { "Lesson runner packages:ok:done" }));
        });
    }

    /// <summary>
    /// Verifies that a failing npm step is reported as a failure.
    /// </summary>
    [Test]
    public async Task RunAsync_NpmCommandExitsWithError_ReportsFailure()
    {
        var runner = new FakeProcessRunner();
        runner.Reply("ci", 1);

        var failures = await new StepRunner(runner, () => FakeNpm).RunAsync(new[] { NpmStep() }, _repo, new[] { "node" }, new CollectingReporter());

        Assert.That(failures, Has.Count.EqualTo(1));
        Assert.That(failures[0], Does.Contain("npm exited with 1"));
    }

    /// <summary>
    /// Verifies that an npm step is reported as a failure, and no program is run, when npm cannot be found.
    /// </summary>
    [Test]
    public async Task RunAsync_NpmNotFound_ReportsFailure()
    {
        var runner = new FakeProcessRunner();

        var failures = await new StepRunner(runner, () => null).RunAsync(new[] { NpmStep() }, _repo, new[] { "node" }, new CollectingReporter());

        Assert.Multiple(() =>
        {
            Assert.That(failures, Has.Count.EqualTo(1));
            Assert.That(failures[0], Does.Contain("npm was not found"));
            Assert.That(runner.Requests, Is.Empty);
        });
    }

    /// <summary>
    /// Verifies that an npm-run step runs its script when the Run tests box is ticked.
    /// </summary>
    [Test]
    public async Task RunAsync_NpmRunTestsSelected_RunsScript()
    {
        var runner = new FakeProcessRunner();
        runner.Reply("run test", 0);
        var reporter = new CollectingReporter();

        var failures = await new StepRunner(runner, () => FakeNpm).RunAsync(
            new[] { TestStep() }, _repo, new[] { "node" }, reporter, runTests: true);

        Assert.Multiple(() =>
        {
            Assert.That(failures, Is.Empty);
            Assert.That(runner.Requests.Single().Arguments, Is.EqualTo(new[] { "run", "test" }));
            Assert.That(reporter.Outcomes, Is.EqualTo(new[] { "Lesson runner tests:ok:done" }));
        });
    }

    /// <summary>
    /// Verifies that a test step is skipped, and its script not run, when the Run tests box is not ticked.
    /// </summary>
    [Test]
    public async Task RunAsync_NpmRunTestsNotSelected_IsSkipped()
    {
        var runner = new FakeProcessRunner();
        var reporter = new CollectingReporter();

        var failures = await new StepRunner(runner, () => FakeNpm).RunAsync(
            new[] { TestStep() }, _repo, new[] { "node" }, reporter, runTests: false);

        Assert.Multiple(() =>
        {
            Assert.That(failures, Is.Empty);
            Assert.That(runner.Requests, Is.Empty);
            Assert.That(reporter.Outcomes, Is.EqualTo(new[] { "Lesson runner tests:skipped:tests not selected" }));
        });
    }

    /// <summary>
    /// Verifies that a failing test script is reported as a failure.
    /// </summary>
    [Test]
    public async Task RunAsync_NpmRunScriptFails_ReportsFailure()
    {
        var runner = new FakeProcessRunner();
        runner.Reply("run test", 1);

        var failures = await new StepRunner(runner, () => FakeNpm).RunAsync(
            new[] { TestStep() }, _repo, new[] { "node" }, new CollectingReporter(), runTests: true);

        Assert.That(failures, Has.Count.EqualTo(1));
        Assert.That(failures[0], Does.Contain("npm exited with 1"));
    }

    /// <summary>
    /// Verifies that an msbuild-restore step runs MSBuild with /t:Restore on the solution, in the tutorial folder.
    /// </summary>
    [Test]
    public async Task RunAsync_MsBuildRestoreStep_RunsRestoreOnSolution()
    {
        var solution = Path.GetFullPath(Path.Combine(_repo, "DataBank.DeveloperTraining.sln"));
        File.WriteAllText(solution, string.Empty);
        var runner = new FakeProcessRunner();
        runner.Reply($"{solution} /t:Restore /nologo /v:minimal", 0);
        var reporter = new CollectingReporter();

        var failures = await new StepRunner(runner, msbuildLocator: () => FakeMsBuild)
            .RunAsync(new[] { MsBuildRestoreStep() }, _repo, Array.Empty<string>(), reporter);

        var request = runner.Requests.Single();
        Assert.Multiple(() =>
        {
            Assert.That(failures, Is.Empty);
            Assert.That(request.FileName, Is.EqualTo(FakeMsBuild));
            Assert.That(request.Arguments, Is.EqualTo(new[] { solution, "/t:Restore", "/nologo", "/v:minimal" }));
            Assert.That(reporter.Outcomes, Is.EqualTo(new[] { "Restore the solution:ok:restored DataBank.DeveloperTraining.sln" }));
        });
    }

    /// <summary>
    /// Verifies that a restore that cannot find packages on a private feed is a warning that names them, so the run goes on.
    /// </summary>
    [Test]
    public async Task RunAsync_MsBuildRestoreMissingFeedPackages_IsWarningNotFailure()
    {
        var solution = Path.GetFullPath(Path.Combine(_repo, "DataBank.DeveloperTraining.sln"));
        File.WriteAllText(solution, string.Empty);
        var runner = new FakeProcessRunner();
        runner.Reply(
            $"{solution} /t:Restore /nologo /v:minimal",
            1,
            "error NU1101: Unable to find package Hyland.Unity. No packages exist with this id\nerror NU1101: Unable to find package Hyland.Unity.v25. No packages exist");
        var reporter = new CollectingReporter();

        var failures = await new StepRunner(runner, msbuildLocator: () => FakeMsBuild)
            .RunAsync(new[] { MsBuildRestoreStep() }, _repo, Array.Empty<string>(), reporter);

        Assert.Multiple(() =>
        {
            Assert.That(failures, Is.Empty);
            Assert.That(reporter.Outcomes.Single(), Does.StartWith("Restore the solution:warning:restore couldn't find these NuGet packages: Hyland.Unity, Hyland.Unity.v25."));
        });
    }

    /// <summary>
    /// Verifies that a restore that fails for any other reason is a failure.
    /// </summary>
    [Test]
    public async Task RunAsync_MsBuildRestoreOtherError_IsFailure()
    {
        var solution = Path.GetFullPath(Path.Combine(_repo, "DataBank.DeveloperTraining.sln"));
        File.WriteAllText(solution, string.Empty);
        var runner = new FakeProcessRunner();
        runner.Reply($"{solution} /t:Restore /nologo /v:minimal", 1, "error MSB4019: The imported project was not found.");

        var failures = await new StepRunner(runner, msbuildLocator: () => FakeMsBuild)
            .RunAsync(new[] { MsBuildRestoreStep() }, _repo, Array.Empty<string>(), new CollectingReporter());

        Assert.That(failures.Single(), Does.Contain("msbuild exited with 1"));
    }

    /// <summary>
    /// Verifies that a check file above the step's folder, but still inside the tutorial, counts as already done.
    /// </summary>
    [Test]
    public async Task RunAsync_CheckFileAboveStepFolderInsideRepo_IsSkipped()
    {
        var checkFile = Path.Combine(_repo, "resources", "natives", "jcef.dll");
        Directory.CreateDirectory(Path.GetDirectoryName(checkFile)!);
        File.WriteAllText(checkFile, string.Empty);
        var step = new SetupStep
        {
            Name = "Fetch the natives",
            Type = "command",
            Folder = "lesson-runner",
            Check = "..\\resources\\natives\\jcef.dll",
            Exe = "java",
            Args = ["--fetch-natives"],
        };
        var runner = new FakeProcessRunner();
        var reporter = new CollectingReporter();

        var failures = await new StepRunner(runner, jdkLocator: () => null).RunAsync(new[] { step }, _repo, Array.Empty<string>(), reporter);

        Assert.Multiple(() =>
        {
            Assert.That(failures, Is.Empty);
            Assert.That(runner.Requests, Is.Empty);
            Assert.That(reporter.Outcomes, Is.EqualTo(new[] { "Fetch the natives:skipped:already done" }));
        });
    }

    /// <summary>
    /// Verifies that an installed JDK is set as JAVA_HOME for the program, with its bin folder at the front of PATH.
    /// </summary>
    [Test]
    public async Task RunAsync_JdkFound_SetsJavaHomeAndPutsItsBinFirst()
    {
        var runner = new FakeProcessRunner();
        runner.Reply("ci", 0);
        const string jdk = @"C:\fake\jdk-25";

        await new StepRunner(runner, npmLocator: () => FakeNpm, jdkLocator: () => jdk)
            .RunAsync(new[] { NpmStep() }, _repo, new[] { "node" }, new CollectingReporter());

        var environment = runner.Requests.Single().Environment!;
        Assert.Multiple(() =>
        {
            Assert.That(environment["JAVA_HOME"], Is.EqualTo(jdk));
            Assert.That(environment["Path"], Does.StartWith(@"C:\fake\nodejs;C:\fake\jdk-25\bin;"));
        });
    }

    /// <summary>
    /// Verifies that a verify-hashes step passes when every file matches the approved hash and no other file is in the folder.
    /// </summary>
    [Test]
    public async Task RunAsync_VerifyHashesMatches_IsOk()
    {
        var folder = WriteHelloFile("native.dll", "hello");
        var reporter = new CollectingReporter();

        var failures = await new StepRunner(new FakeProcessRunner(), jdkLocator: () => null).RunAsync(
            new[] { VerifyHashesStep("resources\\natives\\natives.sha256") }, _repo, Array.Empty<string>(), reporter);

        Assert.Multiple(() =>
        {
            Assert.That(failures, Is.Empty);
            Assert.That(reporter.Outcomes.Single(), Does.StartWith("Verify the natives:ok:1 file(s) match"));
            Assert.That(File.Exists(Path.Combine(folder, "natives.sha256")), Is.True);
        });
    }

    /// <summary>
    /// Verifies that a file that changed after it was approved is a failure, and is named.
    /// </summary>
    [Test]
    public async Task RunAsync_VerifyHashesChangedFile_ReportsFailure()
    {
        WriteHelloFile("native.dll", "changed");

        var failures = await new StepRunner(new FakeProcessRunner(), jdkLocator: () => null).RunAsync(
            new[] { VerifyHashesStep("resources\\natives\\natives.sha256") }, _repo, Array.Empty<string>(), new CollectingReporter());

        Assert.That(failures.Single(), Does.Contain("changed: native.dll"));
    }

    /// <summary>
    /// Verifies that a command whose program is a relative path with folders, such as .venv\Scripts\python.exe, runs the file inside the step's folder.
    /// </summary>
    [Test]
    public async Task RunAsync_CommandWithRelativeVenvProgram_RunsFileInsideStepFolder()
    {
        var runner = new FakeProcessRunner();
        runner.Reply("-m pip", 0);
        var step = new SetupStep
        {
            Name = "Lesson libraries",
            Type = "command",
            Exe = ".venv\\Scripts\\python.exe",
            Args = ["-m", "pip"],
        };

        await new StepRunner(runner, jdkLocator: () => null).RunAsync(new[] { step }, _repo, Array.Empty<string>(), new CollectingReporter());

        Assert.That(runner.Requests.Single().FileName, Is.EqualTo(Path.GetFullPath(Path.Combine(_repo, ".venv", "Scripts", "python.exe"))));
    }

    /// <summary>
    /// Verifies that a copy step copies the file to its destination, creating the destination's folder.
    /// </summary>
    [Test]
    public async Task RunAsync_CopyStep_CopiesFileAndCreatesFolder()
    {
        WriteRepoFile(Path.Combine("resources", "vscode", "settings.json"), "{}");
        var step = new SetupStep { Name = "VS Code settings", Type = "copy", Source = "resources\\vscode\\settings.json", Dest = ".vscode\\settings.json" };
        var reporter = new CollectingReporter();

        var failures = await new StepRunner(new FakeProcessRunner(), jdkLocator: () => null).RunAsync(new[] { step }, _repo, Array.Empty<string>(), reporter);

        Assert.Multiple(() =>
        {
            Assert.That(failures, Is.Empty);
            Assert.That(File.ReadAllText(Path.Combine(_repo, ".vscode", "settings.json")), Is.EqualTo("{}"));
            Assert.That(reporter.Outcomes.Single(), Does.StartWith("VS Code settings:ok:"));
        });
    }

    /// <summary>
    /// Verifies that a copy with backup keeps the old destination as a timestamped backup when it differs from the source.
    /// </summary>
    [Test]
    public async Task RunAsync_CopyStepWithBackup_KeepsOldDestinationWhenDifferent()
    {
        WriteRepoFile(Path.Combine("resources", "vscode", "settings.json"), "new");
        WriteRepoFile(Path.Combine(".vscode", "settings.json"), "old");
        var step = new SetupStep { Name = "VS Code settings", Type = "copy", Source = "resources\\vscode\\settings.json", Dest = ".vscode\\settings.json", Backup = true };

        await new StepRunner(new FakeProcessRunner(), jdkLocator: () => null).RunAsync(new[] { step }, _repo, Array.Empty<string>(), new CollectingReporter());

        var backup = Directory.GetFiles(Path.Combine(_repo, ".vscode"), "settings.json.backup-*").Single();
        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllText(backup), Is.EqualTo("old"));
            Assert.That(File.ReadAllText(Path.Combine(_repo, ".vscode", "settings.json")), Is.EqualTo("new"));
        });
    }

    /// <summary>
    /// Verifies that a copy with backup makes no backup when the destination already matches the source.
    /// </summary>
    [Test]
    public async Task RunAsync_CopyStepWithBackup_NoBackupWhenSame()
    {
        WriteRepoFile(Path.Combine("resources", "vscode", "settings.json"), "same");
        WriteRepoFile(Path.Combine(".vscode", "settings.json"), "same");
        var step = new SetupStep { Name = "VS Code settings", Type = "copy", Source = "resources\\vscode\\settings.json", Dest = ".vscode\\settings.json", Backup = true };

        await new StepRunner(new FakeProcessRunner(), jdkLocator: () => null).RunAsync(new[] { step }, _repo, Array.Empty<string>(), new CollectingReporter());

        Assert.That(Directory.GetFiles(Path.Combine(_repo, ".vscode"), "settings.json.backup-*"), Is.Empty);
    }

    /// <summary>
    /// Verifies that a copy step whose source is missing fails and names the source.
    /// </summary>
    [Test]
    public async Task RunAsync_CopyStepMissingSource_Fails()
    {
        var step = new SetupStep { Name = "VS Code settings", Type = "copy", Source = "resources\\vscode\\settings.json", Dest = ".vscode\\settings.json" };

        var failures = await new StepRunner(new FakeProcessRunner(), jdkLocator: () => null).RunAsync(new[] { step }, _repo, Array.Empty<string>(), new CollectingReporter());

        Assert.That(failures.Single(), Does.Contain("is missing"));
    }

    /// <summary>
    /// Verifies that a check-variable step warns with its message when the variable is not set, and that the warning is not a failure.
    /// </summary>
    [Test]
    public async Task RunAsync_CheckVariableUnset_WarnsWithMessage()
    {
        var variable = "TRAINING_TEST_UNSET_" + Guid.NewGuid().ToString("N");
        var step = new SetupStep { Name = "GitHub token", Type = "check-variable", Variable = variable, Message = "custom message" };
        var reporter = new CollectingReporter();

        var failures = await new StepRunner(new FakeProcessRunner(), jdkLocator: () => null).RunAsync(new[] { step }, _repo, Array.Empty<string>(), reporter);

        Assert.Multiple(() =>
        {
            Assert.That(failures, Is.Empty);
            Assert.That(reporter.Outcomes.Single(), Is.EqualTo("GitHub token:warning:custom message"));
        });
    }

    /// <summary>
    /// Verifies that a check-variable step is ok when the variable is set for this process.
    /// </summary>
    [Test]
    public async Task RunAsync_CheckVariableSet_IsOk()
    {
        var variable = "TRAINING_TEST_SET_" + Guid.NewGuid().ToString("N");
        Environment.SetEnvironmentVariable(variable, "x", EnvironmentVariableTarget.Process);
        try
        {
            var step = new SetupStep { Name = "GitHub token", Type = "check-variable", Variable = variable };
            var reporter = new CollectingReporter();

            await new StepRunner(new FakeProcessRunner(), jdkLocator: () => null).RunAsync(new[] { step }, _repo, Array.Empty<string>(), reporter);

            Assert.That(reporter.Outcomes.Single(), Is.EqualTo("GitHub token:ok:" + variable + " is set"));
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null, EnvironmentVariableTarget.Process);
        }
    }

    /// <summary>
    /// Verifies that a dotnet-build step builds each named project, found by its folder name.
    /// </summary>
    [Test]
    public async Task RunAsync_DotnetBuildStep_BuildsEachProject()
    {
        var lessonRunner = CreateProject("LessonRunner");
        var wpf = CreateProject("LessonRunner.Wpf");
        var runner = new FakeProcessRunner();
        runner.Reply($"build {lessonRunner} --nologo -v minimal", 0);
        runner.Reply($"build {wpf} --nologo -v minimal", 0);
        var reporter = new CollectingReporter();

        var failures = await new StepRunner(runner, dotnetLocator: () => FakeDotnet)
            .RunAsync(new[] { DotnetBuildStep("LessonRunner", "LessonRunner.Wpf") }, _repo, Array.Empty<string>(), reporter);

        Assert.Multiple(() =>
        {
            Assert.That(failures, Is.Empty);
            Assert.That(runner.Requests, Has.Count.EqualTo(2));
            Assert.That(runner.Requests[0].FileName, Is.EqualTo(FakeDotnet));
            Assert.That(runner.Requests[0].Arguments, Is.EqualTo(new[] { "build", lessonRunner, "--nologo", "-v", "minimal" }));
            Assert.That(reporter.Outcomes, Is.EqualTo(new[] { "Build LessonRunner and LessonRunner.Wpf:ok:built 2 project(s)" }));
        });
    }

    /// <summary>
    /// Verifies that a dotnet-build step stops at the first project that fails, and reports it.
    /// </summary>
    [Test]
    public async Task RunAsync_DotnetBuildProjectFails_StopsAtThatProject()
    {
        var lessonRunner = CreateProject("LessonRunner");
        CreateProject("LessonRunner.Wpf");
        var runner = new FakeProcessRunner();
        runner.Reply($"build {lessonRunner} --nologo -v minimal", 1);

        var failures = await new StepRunner(runner, dotnetLocator: () => FakeDotnet)
            .RunAsync(new[] { DotnetBuildStep("LessonRunner", "LessonRunner.Wpf") }, _repo, Array.Empty<string>(), new CollectingReporter());

        Assert.Multiple(() =>
        {
            Assert.That(failures, Has.Count.EqualTo(1));
            Assert.That(failures[0], Does.Contain("dotnet exited with 1"));
            Assert.That(runner.Requests, Has.Count.EqualTo(1));
        });
    }

    /// <summary>
    /// Verifies that a python-venv step creates the virtual environment, then installs the requirements file into it.
    /// </summary>
    [Test]
    public async Task RunAsync_PythonVenvStep_CreatesVenvAndInstallsRequirements()
    {
        var venv = Path.GetFullPath(Path.Combine(_repo, ".venv"));
        var requirements = Path.GetFullPath(Path.Combine(_repo, "requirements.txt"));
        File.WriteAllText(requirements, "pytest\n");
        var runner = new FakeProcessRunner();
        runner.Reply($"-m venv {venv}", 0);
        runner.Reply($"-m pip install -r {requirements}", 0);
        var reporter = new CollectingReporter();

        var failures = await new StepRunner(runner, pythonLocator: () => FakePython)
            .RunAsync(new[] { PythonVenvStep() }, _repo, new[] { "python" }, reporter);

        var requests = runner.Requests;
        Assert.Multiple(() =>
        {
            Assert.That(failures, Is.Empty);
            Assert.That(requests, Has.Count.EqualTo(2));
            Assert.That(requests[0].FileName, Is.EqualTo(FakePython));
            Assert.That(requests[0].Arguments, Is.EqualTo(new[] { "-m", "venv", venv }));
            Assert.That(requests[1].FileName, Is.EqualTo(Path.Combine(venv, "Scripts", "python.exe")));
            Assert.That(requests[1].Arguments, Is.EqualTo(new[] { "-m", "pip", "install", "-r", requirements }));
            Assert.That(reporter.Outcomes, Is.EqualTo(new[] { "Repository Python environment:ok:done" }));
        });
    }

    /// <summary>
    /// Verifies that a python-venv step with an existing virtual environment and no requirements file is skipped.
    /// </summary>
    [Test]
    public async Task RunAsync_PythonVenvExistsWithoutRequirements_IsSkipped()
    {
        var python = Path.Combine(_repo, ".venv", "Scripts", "python.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(python)!);
        File.WriteAllText(python, string.Empty);
        var runner = new FakeProcessRunner();
        var reporter = new CollectingReporter();

        var failures = await new StepRunner(runner, pythonLocator: () => FakePython)
            .RunAsync(new[] { PythonVenvStep() }, _repo, new[] { "python" }, reporter);

        Assert.Multiple(() =>
        {
            Assert.That(failures, Is.Empty);
            Assert.That(runner.Requests, Is.Empty);
            Assert.That(reporter.Outcomes, Is.EqualTo(new[] { "Repository Python environment:skipped:already exists" }));
        });
    }

    /// <summary>
    /// Verifies that an existing virtual environment is not recreated, and that the requirements are still installed into it.
    /// </summary>
    [Test]
    public async Task RunAsync_PythonVenvExists_InstallsRequirementsOnly()
    {
        var venv = Path.GetFullPath(Path.Combine(_repo, ".venv"));
        var venvPython = Path.Combine(venv, "Scripts", "python.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(venvPython)!);
        File.WriteAllText(venvPython, string.Empty);
        var requirements = Path.GetFullPath(Path.Combine(_repo, "requirements.txt"));
        File.WriteAllText(requirements, "pytest\n");
        var runner = new FakeProcessRunner();
        runner.Reply($"-m pip install -r {requirements}", 0);

        var failures = await new StepRunner(runner, pythonLocator: () => FakePython)
            .RunAsync(new[] { PythonVenvStep() }, _repo, new[] { "python" }, new CollectingReporter());

        Assert.Multiple(() =>
        {
            Assert.That(failures, Is.Empty);
            Assert.That(runner.Requests.Single().Arguments, Is.EqualTo(new[] { "-m", "pip", "install", "-r", requirements }));
        });
    }

    /// <summary>
    /// Verifies that a python-venv step is reported as a failure, and no program is run, when Python cannot be found.
    /// </summary>
    [Test]
    public async Task RunAsync_PythonNotFound_ReportsFailure()
    {
        var runner = new FakeProcessRunner();

        var failures = await new StepRunner(runner, pythonLocator: () => null)
            .RunAsync(new[] { PythonVenvStep() }, _repo, new[] { "python" }, new CollectingReporter());

        Assert.Multiple(() =>
        {
            Assert.That(failures, Has.Count.EqualTo(1));
            Assert.That(failures[0], Does.Contain("Python was not found"));
            Assert.That(runner.Requests, Is.Empty);
        });
    }
    #endregion

    #region Test Data
    // The npm.cmd the npm tests use. It does not need to exist, because the fake runner does not start it.
    private const string FakeNpm = @"C:\fake\nodejs\npm.cmd";

    // Writes a file at a path relative to the tutorial folder, creating its folders.
    private void WriteRepoFile(string relative, string content)
    {
        var full = Path.Combine(_repo, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, content);
    }

    // Writes a file into resources\natives in the tutorial folder, with its approved hash in natives.sha256 beside it (the SHA-256 of "hello").
    // Returns the folder.
    private string WriteHelloFile(string name, string content)
    {
        var folder = Path.Combine(_repo, "resources", "natives");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, name), content);
        File.WriteAllText(Path.Combine(folder, "natives.sha256"), "2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824  " + name + "\n");
        return folder;
    }

    // A verify-hashes step that checks the manifest at the given path.
    private static SetupStep VerifyHashesStep(string manifest) => new()
    {
        Name = "Verify the natives",
        Type = "verify-hashes",
        Manifest = manifest,
    };

    // The MSBuild.exe and dotnet.exe the build tests use. They do not need to exist, for the same reason.
    private const string FakeMsBuild = @"C:\fake\vs2022\MSBuild.exe";
    private const string FakeDotnet = @"C:\fake\dotnet\dotnet.exe";

    // Creates <name>\<name>.csproj in the tutorial folder, and returns its full path.
    private string CreateProject(string name)
    {
        var folder = Path.Combine(_repo, name);
        Directory.CreateDirectory(folder);
        var project = Path.GetFullPath(Path.Combine(folder, name + ".csproj"));
        File.WriteAllText(project, "<Project />");
        return project;
    }

    // An msbuild-restore step for the solution, which requires no install.
    private static SetupStep MsBuildRestoreStep() => new()
    {
        Name = "Restore the solution",
        Type = "msbuild-restore",
        Solution = "DataBank.DeveloperTraining.sln",
    };

    // A dotnet-build step for the named projects in the tutorial folder.
    private static SetupStep DotnetBuildStep(params string[] projects) => new()
    {
        Name = "Build LessonRunner and LessonRunner.Wpf",
        Type = "dotnet-build",
        Folder = ".",
        Projects = projects.ToList(),
    };

    // The python.exe the python-venv tests use. It does not need to exist, for the same reason.
    private const string FakePython = @"C:\fake\python312\python.exe";

    // A python-venv step that creates .venv in the tutorial folder and installs requirements.txt, and requires python.
    private static SetupStep PythonVenvStep() => new()
    {
        Name = "Repository Python environment",
        Type = "python-venv",
        Folder = ".",
        Path = ".venv",
        Requirements = "requirements.txt",
        Requires = ["python"],
    };

    // An npm ci step in lesson-runner, which requires node.
    private static SetupStep NpmStep() => new()
    {
        Name = "Lesson runner packages",
        Type = "npm",
        Folder = "lesson-runner",
        Command = "ci",
        Requires = ["node"],
    };

    // An npm run test step in lesson-runner, marked runTests.
    private static SetupStep TestStep() => new()
    {
        Name = "Lesson runner tests",
        Type = "npm-run",
        Folder = "lesson-runner",
        Script = "test",
        RunTests = true,
        Requires = ["node"],
    };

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
