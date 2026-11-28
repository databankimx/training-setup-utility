#region Using Directives
using NUnit.Framework;
using TrainingSetup.Core.GitHub;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// Tests for <see cref="RepositoryFilter"/>.
/// </summary>
[TestFixture]
public class RepositoryFilterTests
{
    #region Tests
    /// <summary>
    /// Verifies that a public, active, non-template tutorial is listed.
    /// </summary>
    [Test]
    public void IsTutorialCandidate_AcceptsPublicActiveRepository()
    {
        var repository = new GitHubRepository("training-typescript", IsPrivate: false, IsArchived: false, IsTemplate: false, DefaultBranch: "main");

        Assert.That(RepositoryFilter.IsTutorialCandidate(repository), Is.True);
    }

    /// <summary>
    /// Verifies that private, archived, and template repositories are excluded.
    /// </summary>
    [TestCase(true, false, false)]
    [TestCase(false, true, false)]
    [TestCase(false, false, true)]
    public void IsTutorialCandidate_RejectsPrivateArchivedOrTemplate(bool isPrivate, bool isArchived, bool isTemplate)
    {
        var repository = new GitHubRepository("training-example", isPrivate, isArchived, isTemplate, "main");

        Assert.That(RepositoryFilter.IsTutorialCandidate(repository), Is.False);
    }

    /// <summary>
    /// Verifies that this utility's own repository is never listed, regardless of case.
    /// </summary>
    [Test]
    public void IsTutorialCandidate_RejectsUtilityRepository()
    {
        var repository = new GitHubRepository("Training-Setup-Utility", IsPrivate: false, IsArchived: false, IsTemplate: false, DefaultBranch: "main");

        Assert.That(RepositoryFilter.IsTutorialCandidate(repository), Is.False);
    }
    #endregion
}
