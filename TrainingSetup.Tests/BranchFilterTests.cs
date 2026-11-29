#region Using Directives
using NUnit.Framework;
using TrainingSetup.Core.GitHub;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// Tests for <see cref="BranchFilter"/>.
/// </summary>
[TestFixture]
public class BranchFilterTests
{
    #region Tests
    /// <summary>
    /// Verifies that only main and dev are offered, in the order GitHub returned them.
    /// </summary>
    [Test]
    public void Selectable_OffersOnlyMainAndDev()
    {
        var branches = new[]
        {
            "feature/new-lesson",
            "main",
            "dependabot/npm_and_yarn/lesson-runner/npm-minor-patch-8e9af38db8",
            "dev",
            "Dependabot/npm_and_yarn/lesson-runner/npm-minor-patch-fc2ad58da4"
        };

        var selectable = BranchFilter.Selectable(branches);

        Assert.That(selectable, Is.EqualTo(new[] { "main", "dev" }));
    }

    /// <summary>
    /// Verifies that any branch other than main and dev is not offered, even one with a name like them.
    /// </summary>
    [Test]
    public void IsSelectable_OtherBranches_AreNotOffered()
    {
        Assert.That(BranchFilter.IsSelectable("feature/main-fixes"), Is.False);
        Assert.That(BranchFilter.IsSelectable("development"), Is.False);
    }

    /// <summary>
    /// Verifies that main and dev are offered whatever their letter case.
    /// </summary>
    [Test]
    public void IsSelectable_MainAndDev_AreOfferedInAnyCase()
    {
        Assert.That(BranchFilter.IsSelectable("Main"), Is.True);
        Assert.That(BranchFilter.IsSelectable("DEV"), Is.True);
    }
    #endregion
}
