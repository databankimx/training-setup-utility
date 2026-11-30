#region Using Directives
using System.ComponentModel;
using NUnit.Framework;
using TrainingSetup.Core.Errors;
using TrainingSetup.Core.Preflight;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// Tests for <see cref="PreflightService"/>.
/// </summary>
[TestFixture]
public class PreflightServiceTests
{
    #region Tests
    /// <summary>
    /// Verifies that no failures are returned when winget runs, GitHub answers, and the base directory is writable.
    /// </summary>
    [Test]
    public async Task RunAsync_AllChecksPass_ReturnsNoFailures()
    {
        var runner = new FakeProcessRunner();
        runner.Reply("--version", 0, "v1.9.0");
        var service = new PreflightService(runner, (_, _) => Task.FromResult(true));

        var failures = await service.RunAsync(Path.GetTempPath());

        Assert.That(failures, Is.Empty);
    }

    /// <summary>
    /// Verifies that a missing winget is reported with the winget error code.
    /// </summary>
    [Test]
    public async Task RunAsync_WingetMissing_ReportsWingetUnavailable()
    {
        var runner = new FakeProcessRunner();
        runner.Fail("--version", new Win32Exception(2));
        var service = new PreflightService(runner, (_, _) => Task.FromResult(true));

        var failures = await service.RunAsync(Path.GetTempPath());

        Assert.That(failures.Select(failure => failure.Code), Does.Contain(SetupErrorCode.WingetUnavailable));
    }

    /// <summary>
    /// Verifies that GitHub being unreachable is reported with the GitHub error code.
    /// </summary>
    [Test]
    public async Task RunAsync_GitHubUnreachable_ReportsGitHubUnavailable()
    {
        var runner = new FakeProcessRunner();
        runner.Reply("--version", 0);
        var service = new PreflightService(runner, (_, _) => Task.FromResult(false));

        var failures = await service.RunAsync(Path.GetTempPath());

        Assert.That(failures.Select(failure => failure.Code), Does.Contain(SetupErrorCode.GitHubUnavailable));
    }

    /// <summary>
    /// Verifies that a base directory that does not exist yet is not a failure, because the run creates it.
    /// </summary>
    [Test]
    public async Task RunAsync_MissingBaseDirectory_IsNotAFailure()
    {
        var runner = new FakeProcessRunner();
        runner.Reply("--version", 0);
        var service = new PreflightService(runner, (_, _) => Task.FromResult(true));
        var missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

        var failures = await service.RunAsync(missing);

        Assert.That(failures, Is.Empty);
    }
    #endregion
}
