#region Using Directives
using System.Net;
using NUnit.Framework;
using TrainingSetup.Core.Caching;
using TrainingSetup.Core.GitHub;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// Tests for <see cref="TutorialListService"/>, using a temporary cache and canned or failing HTTP responses.
/// </summary>
[TestFixture]
public class TutorialListServiceTests
{
    #region Constants
    // The organization used in these tests.
    private const string Organization = "databankimx";

    // A fixed time, so the cache age checks are predictable.
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    // One tutorial and one template. Only the tutorial may be listed.
    private const string RepositoriesJson =
        "[{\"name\":\"training-typescript\",\"private\":false,\"archived\":false,\"is_template\":false,\"default_branch\":\"main\"},"
        + "{\"name\":\"training-practice\",\"private\":false,\"archived\":false,\"is_template\":true,\"default_branch\":\"main\"}]";
    #endregion

    #region Fields
    // The temporary folder for the current test.
    private string _directory = string.Empty;
    #endregion

    #region Setup and Teardown
    /// <summary>
    /// Creates a temporary folder before each test.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), "TrainingSetupTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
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
    /// Verifies that a fresh saved list is returned, filtered, without using the network.
    /// </summary>
    [Test]
    public async Task LoadAsync_FreshCache_ReturnsFilteredListWithoutNetwork()
    {
        var cache = new RepositoryListCache(CachePath());
        cache.Save(
            new[]
            {
                new GitHubRepository("training-typescript", false, false, false, "main"),
                new GitHubRepository("training-practice", false, false, true, "main")
            },
            Now);
        var service = new TutorialListService(new GitHubClient(new HttpClient(new FailingHandler())), cache, Organization);

        var list = await service.LoadAsync(Now.AddHours(1), forceRefresh: false);

        Assert.That(list.FromCache, Is.True);
        Assert.That(list.Repositories.Select(repository => repository.Name), Is.EqualTo(new[] { "training-typescript" }));
    }

    /// <summary>
    /// Verifies that a missing cache is filled from GitHub, and that the saved copy keeps every repository.
    /// </summary>
    [Test]
    public async Task LoadAsync_NoCache_FetchesFiltersAndSavesEverything()
    {
        var cache = new RepositoryListCache(CachePath());
        var service = new TutorialListService(new GitHubClient(new HttpClient(new JsonHandler(RepositoriesJson))), cache, Organization);

        var list = await service.LoadAsync(Now, forceRefresh: false);

        Assert.That(list.FromCache, Is.False);
        Assert.That(list.Repositories.Select(repository => repository.Name), Is.EqualTo(new[] { "training-typescript" }));
        Assert.That(cache.TryLoad(Now)!.Repositories, Has.Count.EqualTo(2));
    }

    /// <summary>
    /// Verifies that the tutorials are listed in alphabetical order by name, ignoring case.
    /// </summary>
    [Test]
    public async Task LoadAsync_ListsTutorialsAlphabetically()
    {
        var cache = new RepositoryListCache(CachePath());
        cache.Save(
            new[]
            {
                new GitHubRepository("training-zeta", false, false, false, "main"),
                new GitHubRepository("Training-Alpha", false, false, false, "main"),
                new GitHubRepository("training-middle", false, false, false, "main")
            },
            Now);
        var service = new TutorialListService(new GitHubClient(new HttpClient(new FailingHandler())), cache, Organization);

        var list = await service.LoadAsync(Now, forceRefresh: false);

        Assert.That(
            list.Repositories.Select(repository => repository.Name),
            Is.EqualTo(new[] { "Training-Alpha", "training-middle", "training-zeta" }));
    }

    /// <summary>
    /// Verifies that a forced refresh fetches from GitHub even when a fresh saved copy exists.
    /// </summary>
    [Test]
    public async Task LoadAsync_ForceRefresh_IgnoresFreshCache()
    {
        var cache = new RepositoryListCache(CachePath());
        cache.Save(new[] { new GitHubRepository("old-name", false, false, false, "main") }, Now);
        var service = new TutorialListService(new GitHubClient(new HttpClient(new JsonHandler(RepositoriesJson))), cache, Organization);

        var list = await service.LoadAsync(Now.AddMinutes(5), forceRefresh: true);

        Assert.That(list.FromCache, Is.False);
        Assert.That(list.Repositories.Select(repository => repository.Name), Is.EqualTo(new[] { "training-typescript" }));
    }
    #endregion

    #region Private Methods
    // The cache file path inside this test's temporary folder.
    private string CachePath() => Path.Combine(_directory, "repositories.json");
    #endregion

    #region Nested Types
    // Fails the test if the network is used. It proves a fresh cache needs no request.
    private sealed class FailingHandler : HttpMessageHandler
    {
        // Throws for every request.
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("The network must not be used when the saved list is fresh.");
    }

    // Answers every request with the same JSON body.
    private sealed class JsonHandler : HttpMessageHandler
    {
        // The body returned for every request.
        private readonly string _body;

        // Stores the body to return.
        public JsonHandler(string body) => _body = body;

        // Returns the stored body with a 200 status.
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(_body) });
    }
    #endregion
}
