#region Using Directives
using System.Text.Json;
using TrainingSetup.Core.GitHub;
#endregion

namespace TrainingSetup.Core.Caching;

/// <summary>
/// A repository list read back from the cache, with the time it was saved.
/// </summary>
/// <param name="SavedAt">When the list was saved.</param>
/// <param name="Repositories">The cached repositories.</param>
public sealed record CachedRepositoryList(DateTimeOffset SavedAt, IReadOnlyList<GitHubRepository> Repositories);

/// <summary>
/// Stores the tutorial repository list on disk, so the app can open without network access and stay within GitHub's rate limit.
/// </summary>
public sealed class RepositoryListCache
{
    #region Constants
    /// <summary>
    /// How long a saved list is used before it should be fetched again.
    /// </summary>
    public static readonly TimeSpan DefaultMaxAge = TimeSpan.FromHours(24);
    #endregion

    #region Fields
    // Options for the cache file.
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    #endregion

    #region Constructors
    /// <summary>
    /// Initializes a new instance of the <see cref="RepositoryListCache"/> class.
    /// </summary>
    /// <param name="path">The full path of the cache file.</param>
    public RepositoryListCache(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        Path = path;
    }
    #endregion

    #region Properties
    /// <summary>
    /// The full path of the cache file.
    /// </summary>
    public string Path { get; }
    #endregion

    #region Public Methods
    /// <summary>
    /// Saves the repository list and the time it was saved. The file is written to a temporary name first,
    /// so an interrupted save never leaves a partly written cache.
    /// </summary>
    /// <param name="repositories">The repositories to save.</param>
    /// <param name="savedAt">The time the list was fetched.</param>
    public void Save(IEnumerable<GitHubRepository> repositories, DateTimeOffset savedAt)
    {
        ArgumentNullException.ThrowIfNull(repositories);

        var file = new CacheFile(savedAt, repositories.ToList());
        var directory = System.IO.Path.GetDirectoryName(Path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temporaryPath = Path + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(file, JsonOptions));
        File.Move(temporaryPath, Path, overwrite: true);
    }

    /// <summary>
    /// Loads the cached list if it exists, is readable, and is no older than <paramref name="maxAge"/>.
    /// </summary>
    /// <param name="now">The current time.</param>
    /// <param name="maxAge">How old the list may be. Uses <see cref="DefaultMaxAge"/> when omitted.</param>
    /// <returns>The cached list, or <see langword="null"/> when there is nothing usable.</returns>
    public CachedRepositoryList? TryLoad(DateTimeOffset now, TimeSpan? maxAge = null)
    {
        try
        {
            if (!File.Exists(Path))
            {
                return null;
            }

            var file = JsonSerializer.Deserialize<CacheFile>(File.ReadAllText(Path), JsonOptions);
            // A list saved before default branches were stored has none, so it is fetched again.
            if (file is null
                || now - file.SavedAt > (maxAge ?? DefaultMaxAge)
                || file.Repositories.Any(repository => string.IsNullOrEmpty(repository.DefaultBranch)))
            {
                return null;
            }

            return new CachedRepositoryList(file.SavedAt, file.Repositories);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // The cache is only a convenience, so an unreadable file is treated as missing.
            return null;
        }
    }
    #endregion

    #region Nested Types
    /// <summary>
    /// The shape of the cache file: the save time and the repository list.
    /// </summary>
    internal sealed record CacheFile(DateTimeOffset SavedAt, List<GitHubRepository> Repositories);
    #endregion
}
