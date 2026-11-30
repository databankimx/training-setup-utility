#region Using Directives
using System.Net;
using Databank.Models;
using NUnit.Framework;
using TrainingSetup.Core.Errors;
using TrainingSetup.Core.GitHub;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// Tests for <see cref="GitHubClient"/>, using canned responses instead of the network.
/// </summary>
[TestFixture]
public class GitHubClientTests
{
    #region Constants
    // The first page of the databankimx repository list.
    private const string RepoListUrl = "https://api.github.com/orgs/databankimx/repos?type=public&per_page=100";
    // The second page of the repository list, as GitHub links to it.
    private const string SecondPageUrl = "https://api.github.com/organizations/1/repos?page=2";
    #endregion

    #region Tests
    /// <summary>
    /// Verifies that every page is read by following the next link in the Link header.
    /// </summary>
    [Test]
    public async Task GetOrganizationRepositoriesAsync_FollowsNextLinks()
    {
        var handler = new FakeHandler();
        handler.Add(
            RepoListUrl,
            HttpStatusCode.OK,
            "[" + RepoJson("a") + "]",
            ("Link", $"<{SecondPageUrl}>; rel=\"next\", <{SecondPageUrl}>; rel=\"last\""));
        handler.Add(SecondPageUrl, HttpStatusCode.OK, "[" + RepoJson("b") + "," + RepoJson("c") + "]");
        var client = new GitHubClient(new HttpClient(handler));

        var repositories = await client.GetOrganizationRepositoriesAsync("databankimx");

        Assert.That(repositories.Select(r => r.Name), Is.EqualTo(new[] { "a", "b", "c" }));
    }

    /// <summary>
    /// Verifies that the repository flags from the response are carried into the model.
    /// </summary>
    [Test]
    public async Task GetOrganizationRepositoriesAsync_MapsFlags()
    {
        var handler = new FakeHandler();
        handler.Add(RepoListUrl, HttpStatusCode.OK, "[" + RepoJson("x", isPrivate: true, isArchived: true, isTemplate: true) + "]");
        var client = new GitHubClient(new HttpClient(handler));

        var repository = (await client.GetOrganizationRepositoriesAsync("databankimx")).Single();

        Assert.That(repository.IsPrivate, Is.True);
        Assert.That(repository.IsArchived, Is.True);
        Assert.That(repository.IsTemplate, Is.True);
    }

    /// <summary>
    /// Verifies that the default branch from the response is carried into the model.
    /// </summary>
    [Test]
    public async Task GetOrganizationRepositoriesAsync_MapsDefaultBranch()
    {
        var handler = new FakeHandler();
        handler.Add(RepoListUrl, HttpStatusCode.OK, "[" + RepoJson("x", defaultBranch: "trunk") + "]");
        var client = new GitHubClient(new HttpClient(handler));

        var repository = (await client.GetOrganizationRepositoriesAsync("databankimx")).Single();

        Assert.That(repository.DefaultBranch, Is.EqualTo("trunk"));
    }

    /// <summary>
    /// Verifies that setup.json is read from the raw file address for the chosen branch.
    /// </summary>
    [Test]
    public async Task GetSetupJsonAsync_ReturnsFileText()
    {
        var handler = new FakeHandler();
        handler.Add(
            "https://raw.githubusercontent.com/databankimx/training-typescript/main/setup.json",
            HttpStatusCode.OK,
            "{ \"schemaVersion\": 2 }");
        var client = new GitHubClient(new HttpClient(handler));

        var text = await client.GetSetupJsonAsync("databankimx", "training-typescript", "main");

        Assert.That(text, Is.EqualTo("{ \"schemaVersion\": 2 }"));
    }

    /// <summary>
    /// Verifies that a missing setup.json is reported with the invalid-JSON code.
    /// </summary>
    [Test]
    public void GetSetupJsonAsync_ReportsMissingFile()
    {
        var client = new GitHubClient(new HttpClient(new FakeHandler()));

        var exception = Assert.ThrowsAsync<DatabankException>(
            () => client.GetSetupJsonAsync("databankimx", "training-example", "main"));

        Assert.That(exception!.Data[SetupExceptionFactory.DataKey], Is.EqualTo("SetupJsonInvalid"));
    }

    /// <summary>
    /// Verifies that a 403 with no requests remaining is reported as a rate limit.
    /// </summary>
    [Test]
    public void GetOrganizationRepositoriesAsync_ReportsRateLimit()
    {
        var handler = new FakeHandler();
        handler.Add(RepoListUrl, HttpStatusCode.Forbidden, "{}", ("X-RateLimit-Remaining", "0"));
        var client = new GitHubClient(new HttpClient(handler));

        var exception = Assert.ThrowsAsync<DatabankException>(
            () => client.GetOrganizationRepositoriesAsync("databankimx"));

        Assert.That(exception!.Data[SetupExceptionFactory.DataKey], Is.EqualTo("GitHubRateLimited"));
    }

    /// <summary>
    /// Verifies that branch names are read from the branch list.
    /// </summary>
    [Test]
    public async Task GetBranchNamesAsync_ReturnsNames()
    {
        var handler = new FakeHandler();
        handler.Add(
            "https://api.github.com/repos/databankimx/training-typescript/branches?per_page=100",
            HttpStatusCode.OK,
            "[{\"name\":\"main\"},{\"name\":\"dev\"}]");
        var client = new GitHubClient(new HttpClient(handler));

        var names = await client.GetBranchNamesAsync("databankimx", "training-typescript");

        Assert.That(names, Is.EqualTo(new[] { "main", "dev" }));
    }
    #endregion

    #region Private Methods
    // Builds one repository object in the shape the GitHub API returns.
    private static string RepoJson(string name, bool isPrivate = false, bool isArchived = false, bool isTemplate = false, string defaultBranch = "main")
    {
        return "{\"name\":\"" + name + "\",\"private\":" + Lower(isPrivate)
            + ",\"archived\":" + Lower(isArchived) + ",\"is_template\":" + Lower(isTemplate)
            + ",\"default_branch\":\"" + defaultBranch + "\"}";
    }

    // Writes a boolean as the lowercase JSON literal.
    private static string Lower(bool value) => value ? "true" : "false";
    #endregion

    #region Nested Types
    // Returns canned responses keyed by request URL. Unknown URLs get a 404.
    private sealed class FakeHandler : HttpMessageHandler
    {
        // Canned responses keyed by URL.
        private readonly Dictionary<string, HttpResponseMessage> _responses = new(StringComparer.Ordinal);

        /// <summary>
        /// Adds a canned response for one URL.
        /// </summary>
        /// <param name="url">The full request URL.</param>
        /// <param name="status">The status code to return.</param>
        /// <param name="body">The response body.</param>
        /// <param name="headers">Optional response headers.</param>
        public void Add(string url, HttpStatusCode status, string body, params (string Name, string Value)[] headers)
        {
            var response = new HttpResponseMessage(status) { Content = new StringContent(body) };
            foreach (var (name, value) in headers)
            {
                response.Headers.TryAddWithoutValidation(name, value);
            }

            _responses[url] = response;
        }

        /// <inheritdoc />
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.ToString();
            var response = _responses.TryGetValue(url, out var found)
                ? found
                : new HttpResponseMessage(HttpStatusCode.NotFound);
            return Task.FromResult(response);
        }
    }
    #endregion
}
