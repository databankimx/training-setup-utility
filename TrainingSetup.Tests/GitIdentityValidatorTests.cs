#region Using Directives
using NUnit.Framework;
using TrainingSetup.Core.Git;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// Tests for <see cref="GitIdentityValidator"/>.
/// </summary>
[TestFixture]
public class GitIdentityValidatorTests
{
    #region Tests
    /// <summary>
    /// Verifies that a name and a well-formed email pass with no errors.
    /// </summary>
    [Test]
    public void Validate_ValidIdentity_HasNoErrors()
    {
        Assert.That(GitIdentityValidator.Validate("Jane Learner", "jane@example.com"), Is.Empty);
    }

    /// <summary>
    /// Verifies that a missing or blank name is reported.
    /// </summary>
    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Validate_MissingName_IsAnError(string? name)
    {
        var errors = GitIdentityValidator.Validate(name, "jane@example.com");

        Assert.That(errors.Single(), Does.Contain("user name"));
    }

    /// <summary>
    /// Verifies that a missing email and a malformed email are each reported.
    /// </summary>
    [TestCase(null, "Enter a Git email address.")]
    [TestCase("jane@example", "not valid")]
    [TestCase("jane example@example.com", "not valid")]
    public void Validate_BadEmail_IsAnError(string? email, string expectedText)
    {
        var errors = GitIdentityValidator.Validate("Jane Learner", email);

        Assert.That(errors.Single(), Does.Contain(expectedText));
    }
    #endregion
}
