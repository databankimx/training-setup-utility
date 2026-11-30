#region Using Directives
using System.Net;
using System.Text.Json;
using TrainingSetup.Core.Errors;
#endregion

namespace TrainingSetup.Core.GitHub;

/// <summary>
/// Reads repository lists, branch names, and setup.json files from GitHub.
/// </summary>
public sealed class GitHubClient
{
    #region Constants
    // The base address of the GitHub REST API.
    private const string ApiBaseUrl = "https://api.github.com";
    // The base address for raw file downloads.
    private const string RawBaseUrl = "https://raw.githubusercontent.com";
    #endregion

    #region Fields
    // The HTTP client for every request. The caller owns its lifetime.
    private readonly HttpClient _httpClient;

    // Options for reading GitHub responses.
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    #endregion

    #region Constructors
    /// <summary>
    /// Initializes a new instance of the <see cref="GitHubClient"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client used for every request.</param>
    public GitHubClient(HttpClient httpClient)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        _httpClient = httpClient;
    }
    #endregion

    #region Public Methods
    /// <summary>
    /// Lists the public repositories of an organization, following every page of results.
    /// </summary>
    /// <param name="organization">The organization name, such as <c>databankimx</c>.</param>
    /// <param name="cancellationToken">Cancels the requests.</param>
    /// <returns>The repositories, in the order GitHub returns them.</returns>
    public async Task<IReadOnlyList<GitHubRepository>> GetOrganizationRepositoriesAsync(
        string organization,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(organization);

        var repositories = new List<GitHubRepository>();
        Uri? next = new Uri($"{ApiBaseUrl}/orgs/{organization}/repos?type=public&per_page=100");

        while (next is not null)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, next);
            using var response = await SendRawAsync(request, cancellationToken);
            EnsureSuccess(response, request);

            var page = await ReadJsonAsync<List<GitHubRepositoryDto>>(response, cancellationToken)
                ?? new List<GitHubRepositoryDto>();
            repositories.AddRange(page.Select(dto => dto.ToModel()));

            next = FindNextLink(response);
        }

        return repositories;
    }

    /// <summary>
    /// Lists the branch names of a repository.
    /// </summary>
    /// <param name="owner">The owner of the repository, such as <c>databankimx</c>.</param>
    /// <param name="repository">The repository name.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The branch names GitHub returns.</returns>
    public async Task<IReadOnlyList<string>> GetBranchNamesAsync(
        string owner,
        string repository,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        ArgumentException.ThrowIfNullOrWhiteSpace(repository);

        var uri = new Uri($"{ApiBaseUrl}/repos/{owner}/{repository}/branches?per_page=100");
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        using var response = await SendRawAsync(request, cancellationToken);
        EnsureSuccess(response, request);

        var branches = await ReadJsonAsync<List<GitHubBranchDto>>(response, cancellationToken)
            ?? new List<GitHubBranchDto>();
        return branches.Select(branch => branch.Name).ToList();
    }

    /// <summary>
    /// Downloads the setup.json file from a branch of a repository.
    /// </summary>
    /// <param name="owner">The owner of the repository, such as <c>databankimx</c>.</param>
    /// <param name="repository">The repository name.</param>
    /// <param name="branch">The branch to read.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The raw text of the file.</returns>
    /// <exception cref="Databank.Models.DatabankException">
    /// The file does not exist on that branch, or GitHub could not be reached.
    /// </exception>
    public async Task<string> GetSetupJsonAsync(
        string owner,
        string repository,
        string branch,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        ArgumentException.ThrowIfNullOrWhiteSpace(repository);
        ArgumentException.ThrowIfNullOrWhiteSpace(branch);

        var uri = new Uri($"{RawBaseUrl}/{owner}/{repository}/{branch}/setup.json");
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        using var response = await SendRawAsync(request, cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            throw SetupExceptionFactory.Create(
                SetupErrorCode.SetupJsonInvalid,
                $"setup.json was not found on branch '{branch}' of {owner}/{repository}.");
        }

        EnsureSuccess(response, request);
        return await response.Content.ReadAsStringAsync(cancellationToken);
    }

    #endregion

    #region Private Methods
    // Sends a request. Network failures become a setup error. HTTP status codes are left for the caller to check.
    private async Task<HttpResponseMessage> SendRawAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            return await _httpClient.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            throw SetupExceptionFactory.Create(
                SetupErrorCode.GitHubUnavailable,
                $"GitHub could not be reached at {request.RequestUri}.",
                ex);
        }
    }

    // Throws a setup error for any non-success response. Rate-limit responses get their own code.
    private static void EnsureSuccess(HttpResponseMessage response, HttpRequestMessage request)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        if (IsRateLimited(response))
        {
            throw SetupExceptionFactory.Create(
                SetupErrorCode.GitHubRateLimited,
                "GitHub's unauthenticated API limit has been reached. Try again later.");
        }

        throw SetupExceptionFactory.Create(
            SetupErrorCode.GitHubUnavailable,
            $"GitHub returned {(int)response.StatusCode} for {request.RequestUri}.");
    }

    // GitHub reports a rate limit as 429, or as 403 with no requests remaining.
    private static bool IsRateLimited(HttpResponseMessage response)
    {
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            return true;
        }

        return response.StatusCode == HttpStatusCode.Forbidden
            && response.Headers.TryGetValues("X-RateLimit-Remaining", out var values)
            && values.Contains("0");
    }

    // Reads the JSON body of a response. A body that cannot be read is reported as GitHub being unavailable.
    private static async Task<T?> ReadJsonAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);

        try
        {
            return await JsonSerializer.DeserializeAsync<T>(stream, JsonOptions, cancellationToken);
        }
        catch (JsonException ex)
        {
            throw SetupExceptionFactory.Create(
                SetupErrorCode.GitHubUnavailable,
                "GitHub returned a response that could not be read.",
                ex);
        }
    }

    // Returns the URL of the next page from the Link header, or null on the last page.
    private static Uri? FindNextLink(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Link", out var values))
        {
            return null;
        }

        foreach (var value in values)
        {
            foreach (var part in value.Split(','))
            {
                if (!part.Contains("rel=\"next\"", StringComparison.Ordinal))
                {
                    continue;
                }

                var start = part.IndexOf('<');
                var end = part.IndexOf('>');
                if (start >= 0 && end > start)
                {
                    return new Uri(part.Substring(start + 1, end - start - 1));
                }
            }
        }

        return null;
    }
    #endregion
}
