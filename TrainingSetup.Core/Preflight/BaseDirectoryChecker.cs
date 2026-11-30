#region Using Directives
using System.Globalization;
#endregion

namespace TrainingSetup.Core.Preflight;

/// <summary>
/// Checks the base directory the learner chose, before setup starts.
/// </summary>
public static class BaseDirectoryChecker
{
    #region Constants
    // Paths longer than this get a warning when Windows long paths are off. Folders such as node_modules add length below the base.
    private const int LongPathWarningLength = 150;

    // The number of bytes in one gigabyte, used when describing disk space.
    private const double BytesPerGigabyte = 1024d * 1024d * 1024d;
    #endregion

    #region Public Methods
    /// <summary>
    /// Checks a base directory and reports the problems that stop setup, and the ones it can continue past.
    /// </summary>
    /// <param name="path">The base directory the learner chose.</param>
    /// <param name="isLocalFixedDrive">Whether the drive is a local fixed disk.</param>
    /// <param name="freeBytes">The free space on the drive, in bytes.</param>
    /// <param name="requiredBytes">The free space setup needs, in bytes.</param>
    /// <param name="longPathsEnabled">Whether Windows long paths are enabled.</param>
    /// <returns>The errors and warnings found.</returns>
    public static BaseDirectoryReport Check(
        string path,
        bool isLocalFixedDrive,
        long freeBytes,
        long requiredBytes,
        bool longPathsEnabled)
    {
        var errors = new List<string>();
        var warnings = new List<string>();

        if (string.IsNullOrWhiteSpace(path))
        {
            errors.Add("Choose a base directory.");
            return new BaseDirectoryReport(errors, warnings);
        }

        if (!Path.IsPathFullyQualified(path))
        {
            errors.Add("The base directory must be a full path, such as C:\\Development\\training.");
        }

        if (!isLocalFixedDrive)
        {
            errors.Add("The base directory must be on a local fixed drive. Network and removable drives are not supported.");
        }

        if (freeBytes < requiredBytes)
        {
            errors.Add(
                $"The drive needs {Gigabytes(requiredBytes)} GB free, but only {Gigabytes(freeBytes)} GB is available.");
        }

        if (!longPathsEnabled && path.Length > LongPathWarningLength)
        {
            warnings.Add(
                "This path is long, and Windows long paths are not enabled. Folders such as node_modules may fail. Enable LongPathsEnabled, or choose a shorter folder.");
        }

        if (path.Any(c => c > 127))
        {
            warnings.Add("This path contains non-ASCII characters. Some tools handle these paths poorly.");
        }

        if (path.Contains("OneDrive", StringComparison.OrdinalIgnoreCase))
        {
            warnings.Add("This path is inside OneDrive. Sync can lock or move the files that setup creates.");
        }

        return new BaseDirectoryReport(errors, warnings);
    }
    #endregion

    #region Private Methods
    // Formats a byte count as gigabytes with one decimal place.
    private static string Gigabytes(long bytes) =>
        (bytes / BytesPerGigabyte).ToString("0.0", CultureInfo.InvariantCulture);
    #endregion
}
