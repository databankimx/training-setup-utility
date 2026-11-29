#region Using Directives
using Databank.Models;
using NUnit.Framework;
using TrainingSetup.Core.Errors;
using TrainingSetup.Core.Git;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// Tests for the identity and verification calls in <see cref="GitService"/>.
/// </summary>
[TestFixture]
public class GitCheckoutTests
{
    #region Constants
    // A tutorial folder used as the working directory in the requests.
    private const string Folder = @"C:\Development\training\training-git";
    #endregion

    #region Tests
    /// <summary>
    /// Verifies that the global user name and email are read, without the trailing newline.
    /// </summary>
    [Test]
    public async Task GetGlobalIdentity_ReturnsNameAndEmail()
    {
        var runner = new FakeProcessRunner();
        runner.Reply("config --global user.name", 0, "Scott McLean\n");
        runner.Reply("config --global user.email", 0, "smclean@databankimx.com\n");
        var git = new GitService(runner);

        var identity = await git.GetGlobalIdentityAsync();

        Assert.That(identity.Name, Is.EqualTo("Scott McLean"));
        Assert.That(identity.Email, Is.EqualTo("smclean@databankimx.com"));
    }

    /// <summary>
    /// Verifies that a global value that is not set is reported as null.
    /// </summary>
    [Test]
    public async Task GetGlobalIdentity_NotSet_ReturnsNull()
    {
        var runner = new FakeProcessRunner();
        runner.Reply("config --global user.name", 1);
        runner.Reply("config --global user.email", 1);
        var git = new GitService(runner);

        var identity = await git.GetGlobalIdentityAsync();

        Assert.That(identity.Name, Is.Null);
        Assert.That(identity.Email, Is.Null);
    }

    /// <summary>
    /// Verifies that the name and email are written to the repository's local config.
    /// </summary>
    [Test]
    public async Task SetLocalIdentity_WritesNameAndEmailToTheRepository()
    {
        var runner = new FakeProcessRunner();
        var git = new GitService(runner);

        await git.SetLocalIdentityAsync(Folder, "Scott McLean", "smclean@databankimx.com");

        var commands = runner.Requests.Select(request => string.Join(" ", request.Arguments)).ToList();
        Assert.That(commands, Does.Contain("config user.name Scott McLean"));
        Assert.That(commands, Does.Contain("config user.email smclean@databankimx.com"));
        Assert.That(runner.Requests.All(request => request.WorkingDirectory == Folder), Is.True);
    }

    /// <summary>
    /// Verifies that a checkout at the tip of origin with no changes passes.
    /// </summary>
    [Test]
    public async Task VerifyCheckout_AtOriginAndClean_Passes()
    {
        var runner = new FakeProcessRunner();
        runner.Reply("rev-parse HEAD", 0, "abc123\n");
        runner.Reply("rev-parse origin/main", 0, "abc123\n");
        runner.Reply("status --porcelain", 0, string.Empty);
        var git = new GitService(runner);

        await git.VerifyCheckoutAsync(Folder, "main");
    }

    /// <summary>
    /// Verifies that a checkout behind origin is reported as a repository state conflict.
    /// </summary>
    [Test]
    public void VerifyCheckout_NotAtOrigin_ReportsRepositoryStateConflict()
    {
        var runner = new FakeProcessRunner();
        runner.Reply("rev-parse HEAD", 0, "abc123\n");
        runner.Reply("rev-parse origin/main", 0, "def456\n");
        var git = new GitService(runner);

        var exception = Assert.ThrowsAsync<DatabankException>(async () => await git.VerifyCheckoutAsync(Folder, "main"));

        Assert.That(exception!.Data[SetupExceptionFactory.DataKey], Is.EqualTo("RepositoryStateConflict"));
    }

    /// <summary>
    /// Verifies that a checkout with uncommitted changes is reported as a repository state conflict.
    /// </summary>
    [Test]
    public void VerifyCheckout_UncommittedChanges_ReportsRepositoryStateConflict()
    {
        var runner = new FakeProcessRunner();
        runner.Reply("rev-parse HEAD", 0, "abc123\n");
        runner.Reply("rev-parse origin/main", 0, "abc123\n");
        runner.Reply("status --porcelain", 0, " M setup.json\n");
        var git = new GitService(runner);

        var exception = Assert.ThrowsAsync<DatabankException>(async () => await git.VerifyCheckoutAsync(Folder, "main"));

        Assert.That(exception!.Data[SetupExceptionFactory.DataKey], Is.EqualTo("RepositoryStateConflict"));
    }
    #endregion
}
