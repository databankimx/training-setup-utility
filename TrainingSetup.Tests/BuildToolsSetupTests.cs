#region Using Directives
using Databank.Models;
using NUnit.Framework;
using TrainingSetup.Core.Installs;
using TrainingSetup.Core.Parsing;
using TrainingSetup.Core.Processes;
using TrainingSetup.Core.Reporting;
using TrainingSetup.Core.Winget;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// Tests for the C++ build tools install: the planning of buildTools, and the check, the add, and the wait for the C++ toolset.
/// </summary>
[TestFixture]
public class BuildToolsSetupTests
{
    #region Constants
    // The vswhere query the toolset check runs, as joined arguments.
    private const string ToolsetQuery = "-products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath";

    // The vswhere query that lists the instances, as joined arguments.
    private const string InstancesQuery = "-products * -format json";

    // The setup.exe modify command the add runs for the instance in InstanceJson, as joined arguments.
    private const string ModifyCommand = "modify --installPath C:\\VS\\Community --channelId VisualStudio.18.Release --add Microsoft.VisualStudio.Workload.NativeDesktop --includeRecommended --quiet --norestart";

    // The vswhere output for one Visual Studio Community instance, with its channel.
    private const string InstanceJson = "[{\"productId\":\"Microsoft.VisualStudio.Product.Community\",\"installationPath\":\"C:\\\\VS\\\\Community\",\"installationVersion\":\"18.0.11234.1\",\"channelId\":\"VisualStudio.18.Release\"}]";
    #endregion

    #region Fields
    // The Visual Studio Installer folder for the test, which holds the fake vswhere.exe and setup.exe.
    private string _installer = string.Empty;

    // The folder the test's files are in. It is removed after each test.
    private string _root = string.Empty;
    #endregion

    #region Setup and Teardown
    // Creates the installer folder with a vswhere.exe in it, so the setup finds vswhere.
    [SetUp]
    public void SetUp()
    {
        _root = Path.Combine(Path.GetTempPath(), "TrainingSetupTests", Guid.NewGuid().ToString("N"));
        _installer = Path.Combine(_root, "Installer");
        Directory.CreateDirectory(_installer);
        File.WriteAllText(Path.Combine(_installer, "vswhere.exe"), string.Empty);
    }

    // Removes the test's folder.
    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
    #endregion

    #region Tests
    /// <summary>
    /// Verifies that the buildTools install is planned as BuildTools, with the Build Tools winget ID.
    /// </summary>
    [Test]
    public void Plan_BuildTools_IsBuildToolsWithWingetId()
    {
        var config = SetupConfigParser.Parse(BuildToolsConfigJson);

        var item = InstallPlanner.Plan(config).Single();

        Assert.Multiple(() =>
        {
            Assert.That(item.Kind, Is.EqualTo(InstallKind.BuildTools));
            Assert.That(item.WingetId, Is.EqualTo("Microsoft.VisualStudio.BuildTools"));
            Assert.That(item.DisplayName, Is.EqualTo("C++ build tools"));
        });
    }

    /// <summary>
    /// Verifies that when the C++ toolset is already present, nothing is installed or changed.
    /// </summary>
    [Test]
    public async Task ConfirmBuildTools_ToolsetPresent_IsOkAndChangesNothing()
    {
        var runner = new FakeProcessRunner();
        runner.Reply(ToolsetQuery, 0, @"C:\VS\Community");
        var reporter = new CollectingReporter();

        await Setup(runner).ConfirmBuildToolsAsync(BuildToolsItem(), reporter);

        Assert.Multiple(() =>
        {
            Assert.That(runner.Requests.Count, Is.EqualTo(1));
            Assert.That(reporter.Outcomes, Is.EqualTo(new[] { "C++ build tools:ok:C++ toolset present" }));
        });
    }

    /// <summary>
    /// Verifies that when Visual Studio is installed without the C++ toolset, the toolset is added with its channel,
    /// and the setup waits until the toolset appears, since setup.exe returns before its work is finished.
    /// </summary>
    [Test]
    public async Task ConfirmBuildTools_VisualStudioWithoutToolset_AddsToolsetAndWaitsForIt()
    {
        var runner = new SequencedRunner(checksBeforeToolset: 2);
        var reporter = new CollectingReporter();

        await Setup(runner).ConfirmBuildToolsAsync(BuildToolsItem(), reporter);

        var modify = runner.Requests.Single(request => request.Arguments[0] == "modify");
        Assert.Multiple(() =>
        {
            Assert.That(modify.FileName, Is.EqualTo(Path.Combine(_installer, "setup.exe")));
            Assert.That(string.Join(" ", modify.Arguments), Is.EqualTo(ModifyCommand));
            Assert.That(reporter.Outcomes, Is.EqualTo(new[] { "C++ build tools:ok:C++ toolset added to Visual Studio" }));
        });
    }

    /// <summary>
    /// Verifies that the add is refused, and no change is made, while Visual Studio is open.
    /// </summary>
    [Test]
    public void ConfirmBuildTools_VisualStudioOpen_RefusesToModify()
    {
        var runner = new FakeProcessRunner();
        runner.Reply(ToolsetQuery, 0, string.Empty);
        runner.Reply(InstancesQuery, 0, InstanceJson);

        var exception = Assert.ThrowsAsync<DatabankException>(
            async () => await Setup(runner, visualStudioRunning: () => true).ConfirmBuildToolsAsync(BuildToolsItem(), new CollectingReporter()));

        Assert.Multiple(() =>
        {
            Assert.That(exception!.Message, Does.Contain("Visual Studio is open"));
            Assert.That(runner.Requests.Any(request => request.Arguments.Contains("modify")), Is.False);
        });
    }

    /// <summary>
    /// Verifies that the setup stops with a clear message when the toolset never appears within the time limit.
    /// </summary>
    [Test]
    public void ConfirmBuildTools_ToolsetNeverAppears_TimesOut()
    {
        var runner = new FakeProcessRunner();
        runner.Reply(ToolsetQuery, 0, string.Empty);
        runner.Reply(InstancesQuery, 0, InstanceJson);
        runner.Reply(ModifyCommand, 0);

        var exception = Assert.ThrowsAsync<DatabankException>(
            async () => await Setup(runner, timeout: TimeSpan.FromMilliseconds(50)).ConfirmBuildToolsAsync(BuildToolsItem(), new CollectingReporter()));

        Assert.That(exception!.Message, Does.Contain("did not appear"));
    }
    #endregion

    #region Helpers
    // The setup under test, with short waits and a stub for the Visual Studio check, so a test never waits for real time or a real process.
    private VisualStudioSetup Setup(IProcessRunner runner, Func<bool>? visualStudioRunning = null, TimeSpan? timeout = null) =>
        new(
            runner,
            new WingetInstaller(runner),
            _installer,
            timeout ?? TimeSpan.FromSeconds(5),
            TimeSpan.FromMilliseconds(5),
            visualStudioRunning ?? (() => false));

    // The buildTools install as the planner makes it, for the tests that call the setup directly.
    private static InstallItem BuildToolsItem() =>
        new("buildTools", InstallKind.BuildTools, VisualStudioSetup.BuildToolsWingetId, Array.Empty<string>(), DisplayName: "C++ build tools");
    #endregion

    #region Test Data
    // A setup.json with only the buildTools install, which is required.
    private const string BuildToolsConfigJson = """
        {
          "schemaVersion": 3,
          "name": "training-example",
          "folder": "training-example",
          "repoUrl": "https://github.com/databankimx/training-example.git",
          "branch": "main",
          "runTests": false,
          "installs": {
            "buildTools": { "install": true, "required": true, "description": "C++ build tools" }
          }
        }
        """;
    #endregion

    #region Nested Types
    // A runner that answers the toolset check with no toolset for the first checks, then with the toolset, as a real install does.
    private sealed class SequencedRunner : IProcessRunner
    {
        // The toolset checks that report it missing before the toolset reports as present.
        private readonly int _checksBeforeToolset;

        // The toolset checks so far.
        private int _toolsetChecks;

        // Creates the runner.
        public SequencedRunner(int checksBeforeToolset)
        {
            _checksBeforeToolset = checksBeforeToolset;
        }

        // Every request the runner has received, in order.
        public List<ProcessRequest> Requests { get; } = new();

        public Task<ProcessResult> RunAsync(
            ProcessRequest request,
            Action<string>? onOutputLine = null,
            CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            var key = string.Join(" ", request.Arguments);
            if (key == ToolsetQuery)
            {
                _toolsetChecks++;
                return Task.FromResult(new ProcessResult(0, _toolsetChecks > _checksBeforeToolset ? @"C:\VS\Community" : string.Empty));
            }

            if (key == InstancesQuery)
            {
                return Task.FromResult(new ProcessResult(0, InstanceJson));
            }

            return Task.FromResult(new ProcessResult(0, string.Empty));
        }
    }

    // Records each outcome as name:status:detail, so the tests can compare them.
    private sealed class CollectingReporter : ISetupReporter
    {
        // The outcomes reported so far.
        public List<string> Outcomes { get; } = new();

        public void Stage(string title)
        {
        }

        public void Step(string text)
        {
        }

        public void Detail(string text)
        {
        }

        public void Outcome(string name, string status, string detail) => Outcomes.Add($"{name}:{status}:{detail}");
    }
    #endregion
}
