#region Using Directives
using System.ComponentModel;
using NUnit.Framework;
using TrainingSetup.Core.Errors;
using TrainingSetup.Core.Git;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// Tests for <see cref="GitService"/>, using a fake process runner instead of git.
/// </summary>
[TestFixture]
public class GitServiceTests
{
    #region Constants
    // The clone URL used in these tests.
    private const string Origin = "https://github.com/databankimx/training-typescript.git";
    #endregion

    #region Fields
    // The temporary folder for the current test.
    private string _root = string.Empty;

    // The tutorial folder inside the temporary folder.
    private string _folder = string.Empty;
    #endregion

    #region Setup and Teardown
    /// <summary>
    /// Creates a temporary tutorial folder before each test.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        _root = Path.Combine(Path.GetTempPath(), "TrainingSetupTests", Guid.NewGuid().ToString("N"));
        _folder = Path.Combine(_root, "training-typescript");
        Directory.CreateDirectory(_folder);
    }

    /// <summary>
    /// Deletes the temporary folder after each test.
    /// </summary>
    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
    #endregion

    #region Tests
    /// <summary>
    /// Verifies that a missing folder is reported without running git.
    /// </summary>
    [Test]
    public async Task ReadStateAsync_MissingFolder_ReportsNoFolder()
    {
        var runner = new FakeProcessRunner();
        var git = new GitService(runner);

        var state = await git.ReadStateAsync(Path.Combine(_root, "missing"));

        Assert.That(state, Is.EqualTo(new RepositoryState(false, false, null, null, false, false)));
        Assert.That(runner.Requests, Is.Empty);
    }

    /// <summary>
    /// Verifies that a clean clone on main is read correctly, and that the top-level path may use forward slashes.
    /// </summary>
    [Test]
    public async Task ReadStateAsync_CleanClone_ReportsCleanState()
    {
        var runner = CleanClone();
        var git = new GitService(runner);

        var state = await git.ReadStateAsync(_folder);

        Assert.That(state, Is.EqualTo(new RepositoryState(true, true, Origin, "main", false, false)));
    }

    /// <summary>
    /// Verifies that a folder inside another repository is not treated as a repository of its own.
    /// </summary>
    [Test]
    public async Task ReadStateAsync_InsideAnotherRepository_IsNotARepository()
    {
        var runner = CleanClone();
        runner.Reply("rev-parse --show-toplevel", 0, _root + "\n");
        var git = new GitService(runner);

        var state = await git.ReadStateAsync(_folder);

        Assert.That(state.IsGitRepository, Is.False);
    }

    /// <summary>
    /// Verifies that a detached HEAD is reported as having no branch.
    /// </summary>
    [Test]
    public async Task ReadStateAsync_DetachedHead_HasNoBranch()
    {
        var runner = CleanClone();
        runner.Reply("rev-parse --abbrev-ref HEAD", 0, "HEAD\n");
        var git = new GitService(runner);

        var state = await git.ReadStateAsync(_folder);

        Assert.That(state.CurrentBranch, Is.Null);
    }

    /// <summary>
    /// Verifies that any status output counts as uncommitted changes.
    /// </summary>
    [Test]
    public async Task ReadStateAsync_ModifiedFile_HasUncommittedChanges()
    {
        var runner = CleanClone();
        runner.Reply("status --porcelain", 0, " M README.md\n");
        var git = new GitService(runner);

        var state = await git.ReadStateAsync(_folder);

        Assert.That(state.HasUncommittedChanges, Is.True);
    }

    /// <summary>
    /// Verifies that commits ahead of origin are reported as local commits.
    /// </summary>
    [Test]
    public async Task ReadStateAsync_CommitsAheadOfOrigin_HasLocalCommits()
    {
        var runner = CleanClone();
        runner.Reply("rev-list --count origin/main..HEAD", 0, "2\n");
        var git = new GitService(runner);

        var state = await git.ReadStateAsync(_folder);

        Assert.That(state.HasLocalCommits, Is.True);
    }

    /// <summary>
    /// Verifies that a missing origin branch is not counted as local commits, because setup checks for the branch before syncing.
    /// </summary>
    [Test]
    public async Task ReadStateAsync_MissingOriginBranch_NoLocalCommits()
    {
        var runner = CleanClone();
        runner.Reply("rev-list --count origin/main..HEAD", 128, "fatal: bad revision");
        var git = new GitService(runner);

        var state = await git.ReadStateAsync(_folder);

        Assert.That(state.HasLocalCommits, Is.False);
    }

    /// <summary>
    /// Verifies that a branch listed by ls-remote is reported as present.
    /// </summary>
    [Test]
    public async Task RemoteBranchExistsAsync_BranchListed_ReturnsTrue()
    {
        var runner = new FakeProcessRunner();
        runner.Reply($"ls-remote --heads {Origin} refs/heads/dev", 0, "abc123\trefs/heads/dev\n");
        var git = new GitService(runner);

        var exists = await git.RemoteBranchExistsAsync(Origin, "dev");

        Assert.That(exists, Is.True);
    }

    /// <summary>
    /// Verifies that an empty ls-remote result reports the branch as missing.
    /// </summary>
    [Test]
    public async Task RemoteBranchExistsAsync_BranchNotListed_ReturnsFalse()
    {
        var runner = new FakeProcessRunner();
        runner.Reply($"ls-remote --heads {Origin} refs/heads/nope", 0, string.Empty);
        var git = new GitService(runner);

        var exists = await git.RemoteBranchExistsAsync(Origin, "nope");

        Assert.That(exists, Is.False);
    }

    /// <summary>
    /// Verifies that a failed ls-remote throws a step-failed setup error that includes git's message.
    /// </summary>
    [Test]
    public void RemoteBranchExistsAsync_GitFails_ThrowsStepFailed()
    {
        var runner = new FakeProcessRunner();
        runner.Reply($"ls-remote --heads {Origin} refs/heads/dev", 128, "fatal: unable to access");
        var git = new GitService(runner);

        var exception = Assert.ThrowsAsync<Databank.Models.DatabankException>(
            () => git.RemoteBranchExistsAsync(Origin, "dev"));

        Assert.That(exception!.Data[SetupExceptionFactory.DataKey], Is.EqualTo("StepFailed"));
        Assert.That(exception.Message, Does.Contain("unable to access"));
    }

    /// <summary>
    /// Verifies that a branch missing from origin throws the branch-not-found code.
    /// </summary>
    [Test]
    public void EnsureRemoteBranchAsync_BranchMissing_ThrowsBranchNotFound()
    {
        var runner = new FakeProcessRunner();
        runner.Reply($"ls-remote --heads {Origin} refs/heads/nope", 0, string.Empty);
        var git = new GitService(runner);

        var exception = Assert.ThrowsAsync<Databank.Models.DatabankException>(
            () => git.EnsureRemoteBranchAsync(Origin, "nope"));

        Assert.That(exception!.Data[SetupExceptionFactory.DataKey], Is.EqualTo("BranchNotFound"));
    }

    /// <summary>
    /// Verifies that a branch present on origin passes the check without throwing.
    /// </summary>
    [Test]
    public async Task EnsureRemoteBranchAsync_BranchPresent_Completes()
    {
        var runner = new FakeProcessRunner();
        runner.Reply($"ls-remote --heads {Origin} refs/heads/dev", 0, "abc123\trefs/heads/dev\n");
        var git = new GitService(runner);

        await git.EnsureRemoteBranchAsync(Origin, "dev");

        Assert.That(runner.Requests, Has.Count.EqualTo(1));
    }

    /// <summary>
    /// Verifies that the clone command uses the branch, the URL, and the folder, with no interactive prompts.
    /// </summary>
    [Test]
    public async Task CloneAsync_UsesBranchUrlAndFolder()
    {
        var runner = new FakeProcessRunner();
        var git = new GitService(runner);

        await git.CloneAsync(Origin, "main", _folder);

        var request = runner.Requests.Single();
        Assert.That(request.Arguments, Is.EqualTo(new[] { "clone", "--branch", "main", Origin, _folder }));
        Assert.That(request.Environment!["GIT_TERMINAL_PROMPT"], Is.EqualTo("0"));
    }

    /// <summary>
    /// Verifies that a failed clone throws a step-failed setup error that includes git's message.
    /// </summary>
    [Test]
    public void CloneAsync_Failure_ThrowsStepFailed()
    {
        var runner = new FakeProcessRunner();
        runner.Reply($"clone --branch main {Origin} {_folder}", 128, "fatal: repository not found");
        var git = new GitService(runner);

        var exception = Assert.ThrowsAsync<Databank.Models.DatabankException>(
            () => git.CloneAsync(Origin, "main", _folder));

        Assert.That(exception!.Data[SetupExceptionFactory.DataKey], Is.EqualTo("StepFailed"));
        Assert.That(exception.Message, Does.Contain("repository not found"));
    }

    /// <summary>
    /// Verifies that a missing git program is reported as Git not being installed.
    /// </summary>
    [Test]
    public void ReadStateAsync_GitMissing_ThrowsGitInstallFailed()
    {
        var runner = new FakeProcessRunner();
        runner.Fail("rev-parse --show-toplevel", new Win32Exception(2));
        var git = new GitService(runner);

        var exception = Assert.ThrowsAsync<Databank.Models.DatabankException>(() => git.ReadStateAsync(_folder));

        Assert.That(exception!.Data[SetupExceptionFactory.DataKey], Is.EqualTo("GitInstallFailed"));
    }

    /// <summary>
    /// Verifies that git reporting its version counts as installed.
    /// </summary>
    [Test]
    public async Task IsInstalledAsync_GitRuns_ReturnsTrue()
    {
        var runner = new FakeProcessRunner();
        runner.Reply("--version", 0, "git version 2.47.0\n");
        var git = new GitService(runner);

        Assert.That(await git.IsInstalledAsync(), Is.True);
    }

    /// <summary>
    /// Verifies that a git program that cannot be found counts as not installed.
    /// </summary>
    [Test]
    public async Task IsInstalledAsync_GitMissing_ReturnsFalse()
    {
        var runner = new FakeProcessRunner();
        runner.Fail("--version", new Win32Exception(2));
        var git = new GitService(runner);

        Assert.That(await git.IsInstalledAsync(), Is.False);
    }

    /// <summary>
    /// Verifies that an existing local branch is checked out as it is.
    /// </summary>
    [Test]
    public async Task SwitchBranchAsync_ExistingLocalBranch_ChecksItOut()
    {
        var runner = new FakeProcessRunner();
        runner.Reply("show-ref --verify --quiet refs/heads/dev", 0);
        var git = new GitService(runner);

        await git.SwitchBranchAsync(_folder, "dev");

        Assert.That(runner.Requests.Last().Arguments, Is.EqualTo(new[] { "checkout", "dev" }));
    }

    /// <summary>
    /// Verifies that a branch missing locally is created to track origin.
    /// </summary>
    [Test]
    public async Task SwitchBranchAsync_NoLocalBranch_CreatesTrackingBranch()
    {
        var runner = new FakeProcessRunner();
        runner.Reply("show-ref --verify --quiet refs/heads/dev", 1);
        var git = new GitService(runner);

        await git.SwitchBranchAsync(_folder, "dev");

        Assert.That(
            runner.Requests.Last().Arguments,
            Is.EqualTo(new[] { "checkout", "-b", "dev", "--track", "origin/dev" }));
    }

    /// <summary>
    /// Verifies that a fast-forward update uses the fast-forward-only merge.
    /// </summary>
    [Test]
    public async Task FastForwardAsync_UsesFastForwardOnly()
    {
        var runner = new FakeProcessRunner();
        var git = new GitService(runner);

        await git.FastForwardAsync(_folder, "main");

        Assert.That(runner.Requests.Single().Arguments, Is.EqualTo(new[] { "merge", "--ff-only", "origin/main" }));
    }
    #endregion

    #region Private Methods
    // A fake runner that answers as a clean clone of the test repository on main.
    private FakeProcessRunner CleanClone()
    {
        var runner = new FakeProcessRunner();
        runner.Reply("rev-parse --show-toplevel", 0, _folder.Replace('\\', '/') + "\n");
        runner.Reply("remote get-url origin", 0, Origin + "\n");
        runner.Reply("rev-parse --abbrev-ref HEAD", 0, "main\n");
        runner.Reply("status --porcelain", 0, string.Empty);
        runner.Reply("rev-list --count origin/main..HEAD", 0, "0\n");
        return runner;
    }
    #endregion
}
