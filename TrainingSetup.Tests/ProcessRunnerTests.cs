#region Using Directives
using System.ComponentModel;
using NUnit.Framework;
using TrainingSetup.Core.Processes;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// Tests for <see cref="ProcessRunner"/>. These start real programs, so they run on Windows only.
/// </summary>
[TestFixture]
public class ProcessRunnerTests
{
    #region Tests
    /// <summary>
    /// Verifies that output is captured and each line is sent to the callback.
    /// </summary>
    [Test]
    public async Task RunAsync_CapturesOutputAndStreamsLines()
    {
        var runner = new ProcessRunner();
        var streamed = new List<string>();

        var result = await runner.RunAsync(
            new ProcessRequest("cmd.exe", new[] { "/c", "echo hello" }),
            streamed.Add);

        Assert.That(result.ExitCode, Is.EqualTo(0));
        Assert.That(result.Output, Does.Contain("hello"));
        Assert.That(streamed, Does.Contain("hello"));
    }

    /// <summary>
    /// Verifies that the program's exit code is returned.
    /// </summary>
    [Test]
    public async Task RunAsync_ReturnsExitCode()
    {
        var runner = new ProcessRunner();

        var result = await runner.RunAsync(new ProcessRequest("cmd.exe", new[] { "/c", "exit 3" }));

        Assert.That(result.ExitCode, Is.EqualTo(3));
    }

    /// <summary>
    /// Verifies that a program that is not installed throws a Win32 exception.
    /// </summary>
    [Test]
    public void RunAsync_MissingProgram_ThrowsWin32Exception()
    {
        var runner = new ProcessRunner();

        Assert.ThrowsAsync<Win32Exception>(
            () => runner.RunAsync(new ProcessRequest("definitely-not-a-real-program.exe", Array.Empty<string>())));
    }
    #endregion
}
