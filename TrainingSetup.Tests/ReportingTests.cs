#region Using Directives
using NUnit.Framework;
using TrainingSetup.Core.Reporting;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// Tests for the report protocol: <see cref="ReportLine"/>, <see cref="FileSetupReporter"/>, and <see cref="ReportReplay"/>.
/// </summary>
[TestFixture]
public class ReportingTests
{
    #region Fields
    // The folder for each test's report file. It is removed after each test.
    private string _folder = string.Empty;
    #endregion

    #region Setup and Teardown
    // Creates an empty folder for the test's report file.
    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), "TrainingSetupTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
    }

    // Removes the test's folder.
    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }
    #endregion

    #region Tests
    /// <summary>
    /// Verifies that a line survives the trip through JSON unchanged.
    /// </summary>
    [Test]
    public void ReportLine_RoundTrip_KeepsEveryField()
    {
        var line = new ReportLine("outcome", Name: "git", Status: "ok", Detail: "Installed");

        var copy = ReportLine.FromJson(line.ToJson());

        Assert.That(copy, Is.EqualTo(line));
    }

    /// <summary>
    /// Verifies that the reporter writes one line for each message, in order.
    /// </summary>
    [Test]
    public void FileSetupReporter_WritesOneLinePerMessage()
    {
        var path = Path.Combine(_folder, "report.jsonl");

        using (var reporter = new FileSetupReporter(path))
        {
            reporter.Stage("Installs");
            reporter.Step("Installing git");
            reporter.Outcome("git", "ok", "Installed");
        }

        var lines = File.ReadAllLines(path);
        Assert.That(lines, Has.Length.EqualTo(3));
        Assert.That(ReportLine.FromJson(lines[2])?.Kind, Is.EqualTo("outcome"));
    }

    /// <summary>
    /// Verifies that a replay passes only complete lines, and passes the rest on the next read.
    /// </summary>
    [Test]
    public void ReportReplay_PartialLine_IsReadOnlyOnceComplete()
    {
        var path = Path.Combine(_folder, "report.jsonl");
        File.WriteAllText(path, "{\"Kind\":\"stage\",\"Text\":\"A\"}\n{\"Kind\":\"step\",\"Text\":\"B\"}\n{\"Kind\":\"st");
        var recorder = new RecordingReporter();
        var replay = new ReportReplay(path, recorder);

        replay.Replay();
        Assert.That(recorder.Calls, Is.EqualTo(new[] { "stage:A", "step:B" }));

        File.AppendAllText(path, "age\",\"Text\":\"C\"}\n");
        replay.Replay();
        Assert.That(recorder.Calls, Is.EqualTo(new[] { "stage:A", "step:B", "stage:C" }));
    }

    /// <summary>
    /// Verifies that a file written by the reporter (which starts with a byte order mark) replays every line across two reads.
    /// </summary>
    [Test]
    public void ReportReplay_FileFromReporter_ReadsEveryLineAcrossReads()
    {
        var path = Path.Combine(_folder, "report.jsonl");
        using (var reporter = new FileSetupReporter(path))
        {
            reporter.Stage("Installs");
            reporter.Step("Installing git");
        }

        var recorder = new RecordingReporter();
        var replay = new ReportReplay(path, recorder);
        replay.Replay();

        using (var reporter = new FileSetupReporter(path))
        {
            reporter.Outcome("git", "ok", "Installed");
        }

        replay.Replay();

        Assert.That(recorder.Calls, Is.EqualTo(new[] { "stage:Installs", "step:Installing git", "outcome:git:ok" }));
    }

    /// <summary>
    /// Verifies that a replay of a file that does not exist yet passes nothing.
    /// </summary>
    [Test]
    public void ReportReplay_MissingFile_PassesNothing()
    {
        var recorder = new RecordingReporter();

        new ReportReplay(Path.Combine(_folder, "missing.jsonl"), recorder).Replay();

        Assert.That(recorder.Calls, Is.Empty);
    }
    #endregion

    #region Nested Types
    // Records each call as a text entry, so the tests can compare them.
    private sealed class RecordingReporter : ISetupReporter
    {
        // The calls made so far, as kind:text entries.
        public List<string> Calls { get; } = new();

        public void Stage(string title) => Calls.Add("stage:" + title);

        public void Step(string text) => Calls.Add("step:" + text);

        public void Detail(string text) => Calls.Add("detail:" + text);

        public void Outcome(string name, string status, string detail) => Calls.Add($"outcome:{name}:{status}");
    }
    #endregion
}
