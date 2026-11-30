#region Using Directives
using System.ComponentModel;
using NUnit.Framework;
using TrainingSetup.Core.Errors;
using TrainingSetup.Core.Winget;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// Tests for <see cref="WingetInstaller"/>, using a fake process runner instead of winget.
/// </summary>
[TestFixture]
public class WingetInstallerTests
{
    #region Constants
    // The winget arguments that check whether Git is installed.
    private const string GitListArguments = "list --id Git.Git --exact --source winget";

    // The exit code winget returns when a package is already installed and nothing newer is available.
    private const int AlreadyInstalledExitCode = -1978335189;

    // The winget arguments used for every install.
    private const string GitInstallArguments =
        "install --id Git.Git --exact --source winget --silent --accept-package-agreements --accept-source-agreements";
    #endregion

    #region Tests
    /// <summary>
    /// Verifies that a successful install returns without throwing.
    /// </summary>
    [Test]
    public async Task InstallAsync_Success_Completes()
    {
        var runner = NotInstalled();
        var installer = new WingetInstaller(runner);

        await installer.InstallAsync("Git.Git", SetupErrorCode.GitInstallFailed);

        Assert.That(runner.Requests, Has.Count.EqualTo(2));
        Assert.That(runner.Requests[1].Arguments, Is.EqualTo(GitInstallArguments.Split(' ')));
    }

    /// <summary>
    /// Verifies that a package that is already installed is not installed again.
    /// </summary>
    [Test]
    public async Task InstallAsync_AlreadyInstalled_SkipsInstall()
    {
        var runner = new FakeProcessRunner();
        runner.Reply(GitListArguments, 0);
        var installer = new WingetInstaller(runner);

        await installer.InstallAsync("Git.Git", SetupErrorCode.GitInstallFailed);

        Assert.That(runner.Requests.Single().Arguments, Is.EqualTo(GitListArguments.Split(' ')));
    }

    /// <summary>
    /// Verifies that winget's "already installed, nothing newer" result counts as success.
    /// </summary>
    [Test]
    public async Task InstallAsync_InstallReportsNothingToDo_Succeeds()
    {
        var runner = NotInstalled();
        runner.Reply(GitInstallArguments, AlreadyInstalledExitCode);
        var installer = new WingetInstaller(runner);

        await installer.InstallAsync("Git.Git", SetupErrorCode.GitInstallFailed);

        Assert.That(runner.Requests, Has.Count.EqualTo(2));
    }

    /// <summary>
    /// Verifies that a failed install throws the code the caller asked for.
    /// </summary>
    [Test]
    public void InstallAsync_NonZeroExit_ThrowsGivenCode()
    {
        var runner = new FakeProcessRunner();
        runner.Reply(GitListArguments, 1);
        runner.Reply(GitInstallArguments, 1603);
        var installer = new WingetInstaller(runner);

        var exception = Assert.ThrowsAsync<Databank.Models.DatabankException>(
            () => installer.InstallAsync("Git.Git", SetupErrorCode.GitInstallFailed));

        Assert.That(exception!.Data[SetupExceptionFactory.DataKey], Is.EqualTo("GitInstallFailed"));
        Assert.That(exception.Message, Does.Contain("1603"));
    }

    /// <summary>
    /// Verifies that a missing winget is reported as winget being unavailable.
    /// </summary>
    [Test]
    public void InstallAsync_WingetMissing_ThrowsWingetUnavailable()
    {
        var runner = new FakeProcessRunner();
        runner.Fail(GitListArguments, new Win32Exception(2));
        var installer = new WingetInstaller(runner);

        var exception = Assert.ThrowsAsync<Databank.Models.DatabankException>(
            () => installer.InstallAsync("Git.Git", SetupErrorCode.GitInstallFailed));

        Assert.That(exception!.Data[SetupExceptionFactory.DataKey], Is.EqualTo("WingetUnavailable"));
    }
    #endregion

    #region Private Methods
    // A fake runner where winget list reports the package is not installed.
    private static FakeProcessRunner NotInstalled()
    {
        var runner = new FakeProcessRunner();
        runner.Reply(GitListArguments, 1);
        return runner;
    }
    #endregion
}
