namespace TrainingSetup.Core.Git;

/// <summary>
/// What is known about the local copy of a tutorial repository before a sync.
/// </summary>
/// <param name="FolderExists">Whether the target folder exists.</param>
/// <param name="IsGitRepository">Whether the folder is a Git repository.</param>
/// <param name="OriginUrl">The origin URL, or <see langword="null"/> when there is none.</param>
/// <param name="CurrentBranch">The checked-out branch, or <see langword="null"/> for a detached HEAD.</param>
/// <param name="HasUncommittedChanges">Whether the working tree has uncommitted changes.</param>
/// <param name="HasLocalCommits">Whether the branch has commits that are not on origin.</param>
public sealed record RepositoryState(
    bool FolderExists,
    bool IsGitRepository,
    string? OriginUrl,
    string? CurrentBranch,
    bool HasUncommittedChanges,
    bool HasLocalCommits);
