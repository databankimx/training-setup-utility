#region Using Directives
using NUnit.Framework;
using TrainingSetup.Core.Preflight;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// Tests for <see cref="BaseDirectoryChecker"/>.
/// </summary>
[TestFixture]
public class BaseDirectoryCheckerTests
{
    #region Constants
    // Ten gigabytes, enough for these tests.
    private const long TenGigabytes = 10L * 1024 * 1024 * 1024;

    // Five gigabytes, the requirement used in these tests.
    private const long FiveGigabytes = 5L * 1024 * 1024 * 1024;
    #endregion

    #region Tests
    /// <summary>
    /// Verifies that a local path with enough free space passes with no errors or warnings.
    /// </summary>
    [Test]
    public void Check_ValidPath_HasNoProblems()
    {
        var report = BaseDirectoryChecker.Check(@"C:\Development\training", true, TenGigabytes, FiveGigabytes, false);

        Assert.That(report.IsValid, Is.True);
        Assert.That(report.Warnings, Is.Empty);
    }

    /// <summary>
    /// Verifies that a relative path is rejected.
    /// </summary>
    [Test]
    public void Check_RelativePath_IsAnError()
    {
        var report = BaseDirectoryChecker.Check(@"training", true, TenGigabytes, FiveGigabytes, false);

        Assert.That(report.Errors.Single(), Does.Contain("full path"));
    }

    /// <summary>
    /// Verifies that a network or removable drive is rejected.
    /// </summary>
    [Test]
    public void Check_NonLocalDrive_IsAnError()
    {
        var report = BaseDirectoryChecker.Check(@"Z:\training", false, TenGigabytes, FiveGigabytes, false);

        Assert.That(report.Errors.Single(), Does.Contain("local fixed drive"));
    }

    /// <summary>
    /// Verifies that too little free space is rejected, with both amounts in the message.
    /// </summary>
    [Test]
    public void Check_NotEnoughSpace_IsAnError()
    {
        var report = BaseDirectoryChecker.Check(@"C:\training", true, FiveGigabytes - 1, FiveGigabytes, false);

        Assert.That(report.Errors.Single(), Does.Contain("needs 5.0 GB"));
    }

    /// <summary>
    /// Verifies that a long path gets a warning when long paths are off.
    /// </summary>
    [Test]
    public void Check_LongPathWithoutLongPathSupport_IsAWarning()
    {
        var path = @"C:\" + new string('a', 200);

        var report = BaseDirectoryChecker.Check(path, true, TenGigabytes, FiveGigabytes, false);

        Assert.That(report.IsValid, Is.True);
        Assert.That(report.Warnings.Single(), Does.Contain("long paths"));
    }

    /// <summary>
    /// Verifies that a long path does not get a warning when long paths are enabled.
    /// </summary>
    [Test]
    public void Check_LongPathWithLongPathSupport_HasNoWarning()
    {
        var path = @"C:\" + new string('a', 200);

        var report = BaseDirectoryChecker.Check(path, true, TenGigabytes, FiveGigabytes, true);

        Assert.That(report.Warnings, Is.Empty);
    }

    /// <summary>
    /// Verifies that non-ASCII characters in the path get a warning.
    /// </summary>
    [Test]
    public void Check_NonAsciiPath_IsAWarning()
    {
        var report = BaseDirectoryChecker.Check(@"C:\Users\José\training", true, TenGigabytes, FiveGigabytes, false);

        Assert.That(report.Warnings.Single(), Does.Contain("non-ASCII"));
    }

    /// <summary>
    /// Verifies that a path inside OneDrive gets a warning.
    /// </summary>
    [Test]
    public void Check_OneDrivePath_IsAWarning()
    {
        var report = BaseDirectoryChecker.Check(@"C:\Users\me\OneDrive\training", true, TenGigabytes, FiveGigabytes, false);

        Assert.That(report.Warnings.Single(), Does.Contain("OneDrive"));
    }
    #endregion
}
