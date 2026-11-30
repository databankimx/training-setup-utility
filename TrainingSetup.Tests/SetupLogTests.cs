#region Using Directives
using Databank.Extensions;
using NUnit.Framework;
using Serilog;
using TrainingSetup.Core.Logging;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// Tests for <see cref="SetupLog"/>, using a temporary serilog.json and logs folder for each test.
/// </summary>
[TestFixture]
public class SetupLogTests
{
    #region Constants
    // A serilog.json with one File sink. Each run replaces its path with the run's own log file.
    private const string SettingsJson =
        "{\"Serilog\":{\"MinimumLevel\":\"Information\",\"WriteTo\":[{\"Name\":\"File\",\"Args\":{\"path\":\"ignored.txt\"}}]}}";
    #endregion

    #region Fields
    // The temporary folder for the current test.
    private string _root = string.Empty;
    #endregion

    #region Setup and Teardown
    /// <summary>
    /// Creates a temporary folder with a serilog.json before each test.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        _root = Path.Combine(Path.GetTempPath(), "TrainingSetupTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        File.WriteAllText(SettingsPath(), SettingsJson);
    }

    /// <summary>
    /// Closes the logger and deletes the temporary folder after each test.
    /// </summary>
    [TearDown]
    public void TearDown()
    {
        Log.CloseAndFlush();

        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
    #endregion

    #region Tests
    /// <summary>
    /// Verifies that the run's file is named for the repository and the start time, and placed in the logs folder.
    /// </summary>
    [Test]
    public void Start_NamesFileForRepositoryAndStartTime()
    {
        var logsDirectory = Path.Combine(_root, "logs");
        var startedAt = new DateTimeOffset(2026, 11, 28, 9, 15, 0, TimeSpan.FromHours(-6));

        var path = SetupLog.Start(SettingsPath(), logsDirectory, "training-typescript", startedAt);

        Assert.That(Path.GetFileName(path), Is.EqualTo("setup-utility-training-typescript-20261128-091500.log"));
        Assert.That(Path.GetDirectoryName(path), Is.EqualTo(logsDirectory));
    }

    /// <summary>
    /// Verifies that each message reaches both the run's file and the output pane callback.
    /// </summary>
    [Test]
    public void Start_SendsMessagesToFileAndOutputPane()
    {
        var lines = new List<string>();
        var path = SetupLog.Start(
            SettingsPath(),
            Path.Combine(_root, "logs"),
            "training-typescript",
            DateTimeOffset.UtcNow,
            lines.Add);

        "Cloning the tutorial".Info();
        SetupLog.Stop();

        Assert.That(lines, Does.Contain("Cloning the tutorial"));
        Assert.That(File.ReadAllText(path), Does.Contain("Cloning the tutorial"));
    }
    #endregion

    #region Private Methods
    // The serilog.json path inside this test's temporary folder.
    private string SettingsPath() => Path.Combine(_root, "serilog.json");
    #endregion
}
