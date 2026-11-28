#region Using Directives
using NUnit.Framework;
using TrainingSetup.Core.Errors;
using TrainingSetup.Core.Git;
using TrainingSetup.Core.Reporting;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// Tests for <see cref="RepositorySyncService"/>, using a fake process runner instead of git.
/// </summary>
[TestFixture]
public class RepositorySyncServiceTests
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
    /// Verifies that a missing folder is cloned on the selected branch.
    /// </summary>
    [Test]
    public async Task SyncAsync_MissingFolder_Clones()
    {
        var runner = new FakeProcessRunner();
        runner.Reply($"ls-remote --heads {Origin} refs/heads/main", 0, "abc123\trefs/heads/main\n");
        var sync = new RepositorySyncService(new GitService(runner));
        var folder = Path.Combine(_root, "missing");

        await sync.SyncAsync(Origin, "main", folder);

        Assert.That(Commands(runner).Last(), Is.EqualTo($"clone --branch main {Origin} {folder}"));
    }

    /// <summary>
    /// Verifies that a clean clone is fetched before it is fast-forwarded.
    /// </summary>
    [Test]
    public async Task SyncAsync_CleanCloneOnBranch_FetchesThenFastForwards()
    {
        var runner = CleanClone();
        var sync = new RepositorySyncService(new GitService(runner));

        await sync.SyncAsync(Origin, "main", _folder);

        var commands = Commands(runner);
        Assert.That(commands, Does.Contain("fetch origin --prune"));
        Assert.That(commands.IndexOf("fetch origin --prune"), Is.LessThan(commands.IndexOf("merge --ff-only origin/main")));
        Assert.That(commands.Last(), Is.EqualTo("merge --ff-only origin/main"));
    }

    /// <summary>
    /// Verifies that a branch missing from origin stops the sync before anything in the folder changes.
    /// </summary>
    [Test]
    public void SyncAsync_BranchMissingOnOrigin_ThrowsBranchNotFound()
    {
        var runner = new FakeProcessRunner();
        var sync = new RepositorySyncService(new GitService(runner));

        var exception = Assert.ThrowsAsync<Databank.Models.DatabankException>(
            () => sync.SyncAsync(Origin, "nope", _folder));

        Assert.That(exception!.Data[SetupExceptionFactory.DataKey], Is.EqualTo("BranchNotFound"));
        Assert.That(runner.Requests, Has.Count.EqualTo(1));
    }

    /// <summary>
    /// Verifies that a clone with a different origin stops the sync before it is fetched.
    /// </summary>
    [Test]
    public void SyncAsync_DifferentOrigin_ThrowsConflictBeforeFetching()
    {
        var runner = CleanClone();
        runner.Reply("remote get-url origin", 0, "https://github.com/someone/else.git\n");
        var sync = new RepositorySyncService(new GitService(runner));

        var exception = Assert.ThrowsAsync<Databank.Models.DatabankException>(
            () => sync.SyncAsync(Origin, "main", _folder));

        Assert.That(exception!.Data[SetupExceptionFactory.DataKey], Is.EqualTo("RepositoryStateConflict"));
        Assert.That(Commands(runner), Does.Not.Contain("fetch origin --prune"));
    }

    /// <summary>
    /// Verifies that when the learner accepts the default branch, the folder is synced to it and the answer is reported.
    /// </summary>
    [Test]
    public async Task SyncAsync_BranchMissing_LearnerAcceptsDefault_SyncsDefaultBranch()
    {
        var runner = CleanClone();
        runner.Reply("ls-remote --heads " + Origin + " refs/heads/nope", 0, string.Empty);
        var sync = new RepositorySyncService(new GitService(runner));
        string? asked = null;

        var used = await sync.SyncAsync(
            Origin,
            "nope",
            _folder,
            "main",
            name =>
            {
                asked = name;
                return Task.FromResult(true);
            });

        Assert.That(asked, Is.EqualTo("main"));
        Assert.That(used, Is.EqualTo("main"));
        Assert.That(Commands(runner), Does.Contain("merge --ff-only origin/main"));
    }

    /// <summary>
    /// Verifies that when the learner declines the default branch, the missing branch is still reported and nothing is fetched.
    /// </summary>
    [Test]
    public void SyncAsync_BranchMissing_LearnerDeclines_ThrowsBranchNotFound()
    {
        var runner = CleanClone();
        runner.Reply("ls-remote --heads " + Origin + " refs/heads/nope", 0, string.Empty);
        var sync = new RepositorySyncService(new GitService(runner));

        var exception = Assert.ThrowsAsync<Databank.Models.DatabankException>(
            () => sync.SyncAsync(
                Origin,
                "nope",
                _folder,
                "main",
                _ => Task.FromResult(false)));

        Assert.That(exception!.Data[SetupExceptionFactory.DataKey], Is.EqualTo("BranchNotFound"));
        Assert.That(Commands(runner), Does.Not.Contain("fetch origin --prune"));
    }

    /// <summary>
    /// Verifies that the sync reports the clone step to the reporter.
    /// </summary>
    [Test]
    public async Task SyncAsync_MissingFolder_ReportsCloneStep()
    {
        var runner = new FakeProcessRunner();
        runner.Reply($"ls-remote --heads {Origin} refs/heads/main", 0, "abc123\trefs/heads/main\n");
        var sync = new RepositorySyncService(new GitService(runner));
        var reporter = new RecordingReporter();
        var folder = Path.Combine(_root, "missing");

        await sync.SyncAsync(Origin, "main", folder, reporter: reporter);

        Assert.That(reporter.Steps, Does.Contain($"Cloning branch 'main' into {folder}"));
    }
    #endregion

    #region Private Methods
    // Records the steps the sync reports, so the tests can check them.
    private sealed class RecordingReporter : ISetupReporter
    {
        // The step texts, in the order they were reported.
        public List<string> Steps { get; } = new();

        // Ignores stages, which these tests do not check.
        public void Stage(string title)
        {
        }

        // Records a step.
        public void Step(string text) => Steps.Add(text);

        // Ignores detail lines, which these tests do not check.
        public void Detail(string text)
        {
        }

        // Ignores outcomes, which these tests do not check.
        public void Outcome(string name, string status, string detail)
        {
        }
    }

    // Turns each recorded request into the single string the Reply calls match on.
    private static List<string> Commands(FakeProcessRunner runner) =>
        runner.Requests.Select(request => string.Join(" ", request.Arguments)).ToList();

    // A fake runner that answers as a clean clone of the test repository on main, with main present on origin.
    private FakeProcessRunner CleanClone()
    {
        var runner = new FakeProcessRunner();
        runner.Reply($"ls-remote --heads {Origin} refs/heads/main", 0, "abc123\trefs/heads/main\n");
        runner.Reply("rev-parse --show-toplevel", 0, _folder.Replace('\\', '/') + "\n");
        runner.Reply("remote get-url origin", 0, Origin + "\n");
        runner.Reply("rev-parse --abbrev-ref HEAD", 0, "main\n");
        runner.Reply("status --porcelain", 0, string.Empty);
        runner.Reply("rev-list --count origin/main..HEAD", 0, "0\n");
        return runner;
    }
    #endregion
}
