#region Using Directives
using NUnit.Framework;
using TrainingSetup.Core.Agreement;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// Tests for <see cref="AgreementStore"/>.
/// </summary>
[TestFixture]
public class AgreementStoreTests
{
    #region Fields
    private string _folder = string.Empty;
    #endregion

    #region Setup
    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), "agreement-tests-" + Guid.NewGuid().ToString("N"));
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }
    #endregion

    #region Tests
    /// <summary>
    /// Verifies that nothing is accepted before the learner has agreed.
    /// </summary>
    [Test]
    public void IsAccepted_NoRecord_ReturnsFalse()
    {
        var store = new AgreementStore(_folder);

        Assert.That(store.IsAccepted(AgreementStore.HashText("text")), Is.False);
    }

    /// <summary>
    /// Verifies that an accepted text stays accepted, as the learner is not asked again.
    /// </summary>
    [Test]
    public void Accept_ThenSameText_IsAccepted()
    {
        var store = new AgreementStore(_folder);
        var hash = AgreementStore.HashText("text");

        store.Accept(hash, DateTimeOffset.Now);

        Assert.That(new AgreementStore(_folder).IsAccepted(hash), Is.True);
    }

    /// <summary>
    /// Verifies that changed text needs a new acceptance.
    /// </summary>
    [Test]
    public void Accept_ThenChangedText_IsNotAccepted()
    {
        var store = new AgreementStore(_folder);
        store.Accept(AgreementStore.HashText("text"), DateTimeOffset.Now);

        Assert.That(store.IsAccepted(AgreementStore.HashText("changed text")), Is.False);
    }

    /// <summary>
    /// Verifies that an unreadable record counts as not accepted, rather than stopping the utility.
    /// </summary>
    [Test]
    public void IsAccepted_CorruptRecord_ReturnsFalse()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "agreement.json"), "not json");

        Assert.That(new AgreementStore(_folder).IsAccepted(AgreementStore.HashText("text")), Is.False);
    }

    /// <summary>
    /// Verifies that the same text always gives the same hash.
    /// </summary>
    [Test]
    public void HashText_SameText_SameHash()
    {
        Assert.That(AgreementStore.HashText("text"), Is.EqualTo(AgreementStore.HashText("text")));
    }
    #endregion
}
