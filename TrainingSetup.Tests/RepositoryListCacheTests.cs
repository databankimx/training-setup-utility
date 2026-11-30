#region Using Directives
using NUnit.Framework;
using TrainingSetup.Core.Caching;
using TrainingSetup.Core.GitHub;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// Tests for <see cref="RepositoryListCache"/>, using a temporary folder for each test.
/// </summary>
[TestFixture]
public class RepositoryListCacheTests
{
    #region Constants
    // A fixed save time, so the age checks are predictable.
    private static readonly DateTimeOffset SavedAt = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);
    #endregion

    #region Fields
    // The temporary folder for the current test.
    private string _directory = string.Empty;
    #endregion

    #region Setup and Teardown
    /// <summary>
    /// Creates a fresh temporary folder before each test.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        _directory = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            "TrainingSetupTests",
            Guid.NewGuid().ToString("N"));
    }

    /// <summary>
    /// Deletes the temporary folder after each test.
    /// </summary>
    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
    #endregion

    #region Tests
    /// <summary>
    /// Verifies that a list saved an hour ago is loaded with its repositories.
    /// </summary>
    [Test]
    public void TryLoad_ReturnsFreshList()
    {
        var cache = new RepositoryListCache(CachePath());
        cache.Save(new[] { new GitHubRepository("training-typescript", false, false, false, "main") }, SavedAt);

        var loaded = cache.TryLoad(SavedAt.AddHours(1));

        Assert.That(loaded, Is.Not.Null);
        Assert.That(loaded!.Repositories.Single().Name, Is.EqualTo("training-typescript"));
        Assert.That(loaded.SavedAt, Is.EqualTo(SavedAt));
    }

    /// <summary>
    /// Verifies that a list older than 24 hours is not returned.
    /// </summary>
    [Test]
    public void TryLoad_IgnoresStaleList()
    {
        var cache = new RepositoryListCache(CachePath());
        cache.Save(new[] { new GitHubRepository("training-typescript", false, false, false, "main") }, SavedAt);

        Assert.That(cache.TryLoad(SavedAt.AddHours(25)), Is.Null);
    }

    /// <summary>
    /// Verifies that a list saved before default branches were stored is ignored, so it is fetched again.
    /// </summary>
    [Test]
    public void TryLoad_ListWithoutDefaultBranch_IsIgnored()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(
            CachePath(),
            "{\"SavedAt\":\"2026-11-28T12:00:00+00:00\",\"Repositories\":[{\"Name\":\"training-typescript\",\"IsPrivate\":false,\"IsArchived\":false,\"IsTemplate\":false}]}");
        var cache = new RepositoryListCache(CachePath());

        Assert.That(cache.TryLoad(SavedAt.AddHours(1)), Is.Null);
    }

    /// <summary>
    /// Verifies that a missing cache file gives no list rather than an error.
    /// </summary>
    [Test]
    public void TryLoad_ReturnsNullWhenMissing()
    {
        var cache = new RepositoryListCache(CachePath());

        Assert.That(cache.TryLoad(SavedAt), Is.Null);
    }

    /// <summary>
    /// Verifies that an unreadable cache file is treated as missing.
    /// </summary>
    [Test]
    public void TryLoad_ReturnsNullWhenFileIsNotJson()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(CachePath(), "not json");
        var cache = new RepositoryListCache(CachePath());

        Assert.That(cache.TryLoad(SavedAt), Is.Null);
    }
    #endregion

    #region Private Methods
    // The cache file path inside this test's temporary folder.
    private string CachePath() => System.IO.Path.Combine(_directory, "repositories.json");
    #endregion
}
