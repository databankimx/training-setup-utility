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
    /// Verifies that Dependabot update branches are left out, and the other branches keep their order.
    /// </summary>
    [Test]
    public void Selectable_RemovesDependabotBranches()
    {
        var branches = new[]
        {
            "main",
            "dependabot/npm_and_yarn/lesson-runner/npm-minor-patch-8e9af38db8",
            "dev",
            "Dependabot/npm_and_yarn/lesson-runner/npm-minor-patch-fc2ad58da4"
        };

        var selectable = BranchFilter.Selectable(branches);

        Assert.That(selectable, Is.EqualTo(new[] { "main", "dev" }));
    }

    /// <summary>
    /// Verifies that a branch whose name only mentions dependabot, without the prefix, is still offered.
    /// </summary>
    [Test]
    public void IsSelectable_NameContainingDependabot_IsOffered()
    {
        Assert.That(BranchFilter.IsSelectable("fix-dependabot-config"), Is.True);
    }
    #endregion
}
