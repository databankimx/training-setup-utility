#region Using Directives
using TrainingSetup.Core.Caching;
#endregion

namespace TrainingSetup.Core.GitHub;

/// <summary>
/// The tutorial list shown in the window, and when it was fetched.
/// </summary>
/// <param name="Repositories">The repositories that can be listed as tutorials.</param>
/// <param name="FetchedAt">When the list was fetched from GitHub.</param>
/// <param name="FromCache">Whether the list came from the saved copy rather than from GitHub.</param>
public sealed record TutorialList(IReadOnlyList<GitHubRepository> Repositories, DateTimeOffset FetchedAt, bool FromCache);

/// <summary>
/// Loads the tutorial list from the saved copy while it is fresh, and from GitHub otherwise.
/// </summary>
public sealed class TutorialListService
{
    #region Fields
    // Reads the repositories from GitHub.
    private readonly GitHubClient _client;

    // Saves and loads the repository list.
    private readonly RepositoryListCache _cache;

    // The organization whose repositories are listed.
    private readonly string _organization;
    #endregion

    #region Constructors
    /// <summary>
    /// Initializes a new instance of the <see cref="TutorialListService"/> class.
    /// </summary>
    /// <param name="client">Reads the repositories from GitHub.</param>
    /// <param name="cache">Saves and loads the repository list.</param>
    /// <param name="organization">The organization whose repositories are listed, such as <c>databankimx</c>.</param>
    public TutorialListService(GitHubClient client, RepositoryListCache cache, string organization)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(cache);
        ArgumentException.ThrowIfNullOrWhiteSpace(organization);

        _client = client;
        _cache = cache;
        _organization = organization;
    }
    #endregion

    #region Public Methods
    /// <summary>
    /// Returns the tutorial list. A fresh saved copy is used unless <paramref name="forceRefresh"/> is set.
    /// </summary>
    /// <param name="now">The current time, used to judge whether the saved copy is fresh.</param>
    /// <param name="forceRefresh">Whether to fetch from GitHub even when a fresh saved copy exists.</param>
    /// <param name="cancellationToken">Cancels the fetch.</param>
    /// <returns>The tutorial list.</returns>
    public async Task<TutorialList> LoadAsync(DateTimeOffset now, bool forceRefresh, CancellationToken cancellationToken = default)
    {
        if (!forceRefresh)
        {
            var cached = _cache.TryLoad(now);
            if (cached is not null)
            {
                return new TutorialList(Tutorials(cached.Repositories), cached.SavedAt, FromCache: true);
            }
        }

        // Every repository is saved, not only the tutorials, so a later change to the filter does not need a new fetch.
        var repositories = await _client.GetOrganizationRepositoriesAsync(_organization, cancellationToken);
        _cache.Save(repositories, now);
        return new TutorialList(Tutorials(repositories), now, FromCache: false);
    }
    #endregion

    #region Private Methods
    // Keeps only the repositories that can be listed as tutorials, sorted by name, ignoring case.
    private static IReadOnlyList<GitHubRepository> Tutorials(IEnumerable<GitHubRepository> repositories) =>
        repositories
            .Where(RepositoryFilter.IsTutorialCandidate)
            .OrderBy(repository => repository.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    #endregion
}
