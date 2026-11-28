#region Using Directives
using Databank.Models;
using NUnit.Framework;
using TrainingSetup.Core.Errors;
using TrainingSetup.Core.Git;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// Tests for <see cref="RepositorySyncPlanner"/>.
/// </summary>
[TestFixture]
public class RepositorySyncPlannerTests
{
    #region Constants
    // The clone URL from setup.json in these tests.
    private const string Origin = "https://github.com/databankimx/training-typescript.git";
    #endregion

    #region Tests
    /// <summary>
    /// Verifies that a missing folder is cloned.
    /// </summary>
    [Test]
    public void Plan_MissingFolder_Clones()
    {
        var state = new RepositoryState(false, false, null, null, false, false);

        Assert.That(RepositorySyncPlanner.Plan(state, Origin, "main"), Is.EqualTo(RepositorySyncAction.Clone));
    }

    /// <summary>
    /// Verifies that a clean clone on the selected branch is fast-forwarded.
    /// </summary>
    [Test]
    public void Plan_CleanCloneOnSelectedBranch_FastForwards()
    {
        var state = new RepositoryState(true, true, Origin, "main", false, false);

        Assert.That(RepositorySyncPlanner.Plan(state, Origin, "main"), Is.EqualTo(RepositorySyncAction.FastForward));
    }

    /// <summary>
    /// Verifies that a clean clone on another branch switches to the selected branch.
    /// </summary>
    [Test]
    public void Plan_CleanCloneOnOtherBranch_SwitchesBranch()
    {
        var state = new RepositoryState(true, true, Origin, "dev", false, false);

        Assert.That(RepositorySyncPlanner.Plan(state, Origin, "main"), Is.EqualTo(RepositorySyncAction.SwitchBranch));
    }

    /// <summary>
    /// Verifies that the origin is compared ignoring case, a trailing slash, and a trailing .git.
    /// </summary>
    [Test]
    public void Plan_OriginDiffersOnlyInFormatting_IsAccepted()
    {
        var state = new RepositoryState(true, true, "HTTPS://github.com/databankimx/training-typescript/", "main", false, false);

        Assert.That(RepositorySyncPlanner.Plan(state, Origin, "main"), Is.EqualTo(RepositorySyncAction.FastForward));
    }

    /// <summary>
    /// Verifies that an existing folder that is not a repository stops setup.
    /// </summary>
    [Test]
    public void Plan_FolderIsNotARepository_Throws()
    {
        var state = new RepositoryState(true, false, null, null, false, false);

        AssertConflict(state);
    }

    /// <summary>
    /// Verifies that a clone with a different origin stops setup.
    /// </summary>
    [Test]
    public void Plan_DifferentOrigin_Throws()
    {
        var state = new RepositoryState(true, true, "https://github.com/someone/else.git", "main", false, false);

        AssertConflict(state);
    }

    /// <summary>
    /// Verifies that a detached HEAD stops setup.
    /// </summary>
    [Test]
    public void Plan_DetachedHead_Throws()
    {
        var state = new RepositoryState(true, true, Origin, null, false, false);

        AssertConflict(state);
    }

    /// <summary>
    /// Verifies that uncommitted changes stop setup.
    /// </summary>
    [Test]
    public void Plan_UncommittedChanges_Throws()
    {
        var state = new RepositoryState(true, true, Origin, "main", true, false);

        AssertConflict(state);
    }

    /// <summary>
    /// Verifies that local commits that are not on origin stop setup.
    /// </summary>
    [Test]
    public void Plan_LocalCommits_Throws()
    {
        var state = new RepositoryState(true, true, Origin, "main", false, true);

        AssertConflict(state);
    }
    #endregion

    #region Private Methods
    // Checks that planning this state throws a repository-state conflict.
    private static void AssertConflict(RepositoryState state)
    {
        var exception = Assert.Throws<DatabankException>(() => RepositorySyncPlanner.Plan(state, Origin, "main"));

        Assert.That(exception!.Data[SetupExceptionFactory.DataKey], Is.EqualTo("RepositoryStateConflict"));
    }
    #endregion
}
