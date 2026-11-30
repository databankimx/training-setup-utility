#region Using Directives
using NUnit.Framework;
using TrainingSetup.Core.Launch;
using TrainingSetup.Core.Models;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// Tests for <see cref="TutorialLaunch"/>.
/// </summary>
[TestFixture]
public class TutorialLaunchTests
{
    #region Constants
    private const string Repository = @"C:\Development\training\training-example";
    #endregion

    #region Tests
    /// <summary>
    /// Verifies that a tutorial with no launch kind has no lesson runner to start.
    /// </summary>
    [Test]
    public void RunnerRequest_NoKind_ReturnsNull()
    {
        Assert.That(TutorialLaunch.RunnerRequest(new LaunchSettings(), Repository), Is.Null);
    }

    /// <summary>
    /// Verifies that an Electron runner without a main file runs from its own folder, with the folder's package.json.
    /// </summary>
    [Test]
    public void RunnerRequest_ElectronWithoutMain_RunsFromFolder()
    {
        var launch = new LaunchSettings { Kind = "electron", Folder = "lesson-runner" };

        var request = TutorialLaunch.RunnerRequest(launch, Repository)!;

        Assert.That(request.FileName, Is.EqualTo(Path.Combine(Repository, "lesson-runner", "node_modules", "electron", "dist", "electron.exe")));
        Assert.That(request.Arguments, Is.EqualTo(new[] { "." }));
        Assert.That(request.WorkingDirectory, Is.EqualTo(Path.Combine(Repository, "lesson-runner")));
    }

    /// <summary>
    /// Verifies that an Electron runner with a main file passes that file, found from the repository root.
    /// </summary>
    [Test]
    public void RunnerRequest_ElectronWithMain_PassesMainFromRepositoryRoot()
    {
        var launch = new LaunchSettings { Kind = "electron", Folder = ".", Main = "lesson-runner/dist/main.js" };

        var request = TutorialLaunch.RunnerRequest(launch, Repository)!;

        Assert.That(request.FileName, Is.EqualTo(Path.Combine(Repository, "node_modules", "electron", "dist", "electron.exe")));
        Assert.That(request.Arguments, Is.EqualTo(new[] { Path.Combine(Repository, "lesson-runner", "dist", "main.js") }));
        Assert.That(request.WorkingDirectory, Is.EqualTo(Repository));
    }

    /// <summary>
    /// Verifies that an exe runner finds its file from the repository root and runs in the given folder.
    /// </summary>
    [Test]
    public void RunnerRequest_Exe_FileFromRepositoryRootAndFolderAsWorkingDirectory()
    {
        var launch = new LaunchSettings { Kind = "exe", Folder = "lesson-runner", File = @"lesson-runner\run.bat" };

        var request = TutorialLaunch.RunnerRequest(launch, Repository)!;

        Assert.That(request.FileName, Is.EqualTo(Path.Combine(Repository, "lesson-runner", "run.bat")));
        Assert.That(request.Arguments, Is.Empty);
        Assert.That(request.WorkingDirectory, Is.EqualTo(Path.Combine(Repository, "lesson-runner")));
    }

    /// <summary>
    /// Verifies that a command runner passes its arguments and runs in its folder, and that a program name without a folder is left for the PATH.
    /// </summary>
    [Test]
    public void RunnerRequest_Command_RunsProgramWithArgumentsInFolder()
    {
        var launch = new LaunchSettings
        {
            Kind = "command",
            Folder = "lesson-runner",
            Exe = "cmd.exe",
            Args = new[] { "/c", "npm", "run", "tauri", "dev" },
        };

        var request = TutorialLaunch.RunnerRequest(launch, Repository)!;

        Assert.That(request.FileName, Is.EqualTo("cmd.exe"));
        Assert.That(request.Arguments, Is.EqualTo(new[] { "/c", "npm", "run", "tauri", "dev" }));
        Assert.That(request.WorkingDirectory, Is.EqualTo(Path.Combine(Repository, "lesson-runner")));
    }

    /// <summary>
    /// Verifies that a command runner with a folder in its program path finds the program from the repository root.
    /// </summary>
    [Test]
    public void RunnerRequest_CommandWithPathToProgram_FindsItFromRepositoryRoot()
    {
        var launch = new LaunchSettings { Kind = "command", Folder = "lesson-runner", Exe = @"lesson-runner\tools\run.exe" };

        var request = TutorialLaunch.RunnerRequest(launch, Repository)!;

        Assert.That(request.FileName, Is.EqualTo(Path.Combine(Repository, "lesson-runner", "tools", "run.exe")));
    }

    /// <summary>
    /// Verifies that a launch kind this app does not run is reported, not ignored.
    /// </summary>
    [Test]
    public void RunnerRequest_UnknownKind_Throws()
    {
        var launch = new LaunchSettings { Kind = "web" };

        Assert.That(() => TutorialLaunch.RunnerRequest(launch, Repository),
            Throws.InvalidOperationException.With.Message.Contains("'web'"));
    }

    /// <summary>
    /// Verifies that a tutorial with no IDE has nothing to open.
    /// </summary>
    [Test]
    public void IdeRequest_NoIde_ReturnsNull()
    {
        Assert.That(TutorialLaunch.IdeRequest(new LaunchSettings(), Repository, null), Is.Null);
    }

    /// <summary>
    /// Verifies that Visual Studio Code opens the tutorial's folder.
    /// </summary>
    [Test]
    public void IdeRequest_VsCode_OpensRepositoryFolder()
    {
        var launch = new LaunchSettings { Ide = TutorialLaunch.VsCode };

        var request = TutorialLaunch.IdeRequest(launch, Repository, null)!;

        Assert.That(request.FileName, Is.EqualTo("code"));
        Assert.That(request.Arguments, Is.EqualTo(new[] { Repository }));
    }

    /// <summary>
    /// Verifies that Visual Studio runs devenv.exe with the solution named in setup.json.
    /// </summary>
    [Test]
    public void IdeRequest_VisualStudio_RunsDevenvWithSolution()
    {
        const string devenv = @"C:\Program Files\Microsoft Visual Studio\18\Community\Common7\IDE\devenv.exe";
        var launch = new LaunchSettings { Ide = TutorialLaunch.VisualStudio, Solution = "DataBank.DeveloperTraining.sln" };

        var request = TutorialLaunch.IdeRequest(launch, Repository, devenv)!;

        Assert.That(request.FileName, Is.EqualTo(devenv));
        Assert.That(request.Arguments, Is.EqualTo(new[] { Path.Combine(Repository, "DataBank.DeveloperTraining.sln") }));
    }

    /// <summary>
    /// Verifies that Visual Studio without a solution is reported, because there is nothing to open.
    /// </summary>
    [Test]
    public void IdeRequest_VisualStudioWithoutSolution_Throws()
    {
        var launch = new LaunchSettings { Ide = TutorialLaunch.VisualStudio };

        Assert.That(() => TutorialLaunch.IdeRequest(launch, Repository, @"C:\devenv.exe"),
            Throws.InvalidOperationException.With.Message.Contains("'solution'"));
    }

    /// <summary>
    /// Verifies that Visual Studio without devenv.exe is reported, rather than falling back to a file association.
    /// </summary>
    [Test]
    public void IdeRequest_VisualStudioWithoutDevenv_Throws()
    {
        var launch = new LaunchSettings { Ide = TutorialLaunch.VisualStudio, Solution = "DataBank.DeveloperTraining.sln" };

        Assert.That(() => TutorialLaunch.IdeRequest(launch, Repository, null),
            Throws.InvalidOperationException.With.Message.Contains("Visual Studio could not be found"));
    }
    #endregion
}
