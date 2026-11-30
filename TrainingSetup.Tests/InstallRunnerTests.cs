#region Using Directives
using NUnit.Framework;
using TrainingSetup.Core.Installs;
using TrainingSetup.Core.Processes;
using TrainingSetup.Core.Reporting;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// Tests for the MSYS2 install in <see cref="InstallRunner"/>.
/// </summary>
[TestFixture]
public class InstallRunnerTests
{
    #region Constants
    // The arguments of the pacman command the runner should build for the two test packages.
    private const string PacmanArguments =
        "-lc pacman -Sy --needed --noconfirm mingw-w64-ucrt-x86_64-gcc mingw-w64-ucrt-x86_64-cmake";
    #endregion

    #region Fields
    // The folder for each test. It holds the fake MSYS2 root, and is removed after each test.
    private string _folder = string.Empty;

    // The fake MSYS2 root, with a bash.exe in usr\bin.
    private string _root = string.Empty;
    #endregion

    #region Setup and Teardown
    // Creates a fake MSYS2 root with a bash.exe, as a winget install would leave it.
    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), "TrainingSetupTests", Guid.NewGuid().ToString("N"));
        _root = Path.Combine(_folder, "msys64");
        Directory.CreateDirectory(Path.Combine(_root, "usr", "bin"));
        File.WriteAllText(Path.Combine(_root, "usr", "bin", "bash.exe"), string.Empty);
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
    /// Verifies that the packages are installed through the MSYS2 bash, and that the install succeeds.
    /// </summary>
    [Test]
    public async Task RunAsync_Msys2_InstallsPackagesThroughBash()
    {
        var runner = new FakeProcessRunner();
        runner.Reply(PacmanArguments, 0);

        var failures = await new InstallRunner(runner).RunAsync(new[] { Msys2Item(_root, TestPackages) }, new NullReporter());

        var pacman = runner.Requests.Single(request => request.Arguments.Contains("-lc"));
        Assert.Multiple(() =>
        {
            Assert.That(failures, Is.Empty);
            Assert.That(pacman.FileName, Is.EqualTo(Path.Combine(_root, "usr", "bin", "bash.exe")));
            Assert.That(string.Join(" ", pacman.Arguments), Is.EqualTo(PacmanArguments));
        });
    }

    /// <summary>
    /// Verifies that a failed pacman run is reported as a failure.
    /// </summary>
    [Test]
    public async Task RunAsync_Msys2PacmanFails_ReportsFailure()
    {
        var runner = new FakeProcessRunner();
        runner.Reply(PacmanArguments, 1);

        var failures = await new InstallRunner(runner).RunAsync(new[] { Msys2Item(_root, TestPackages) }, new NullReporter());

        Assert.That(failures, Has.Count.EqualTo(1));
        Assert.That(failures[0], Does.Contain("pacman exited with 1"));
    }

    /// <summary>
    /// Verifies that a missing MSYS2 root is reported, and pacman is not run.
    /// </summary>
    [Test]
    public async Task RunAsync_Msys2RootMissing_ReportsFailureWithoutPacman()
    {
        var runner = new FakeProcessRunner();
        var missingRoot = Path.Combine(_folder, "nowhere");

        var failures = await new InstallRunner(runner).RunAsync(new[] { Msys2Item(missingRoot, TestPackages) }, new NullReporter());

        Assert.Multiple(() =>
        {
            Assert.That(failures, Has.Count.EqualTo(1));
            Assert.That(failures[0], Does.Contain("MSYS2 was not found"));
            Assert.That(runner.Requests.Any(request => request.Arguments.Contains("-lc")), Is.False);
        });
    }

    /// <summary>
    /// Verifies that a package name with shell characters is refused before bash is run.
    /// </summary>
    [Test]
    public async Task RunAsync_Msys2PackageNameNotPlain_IsRefusedBeforeBash()
    {
        var runner = new FakeProcessRunner();

        var failures = await new InstallRunner(runner).RunAsync(new[] { Msys2Item(_root, new[] { "gcc;rm" }) }, new NullReporter());

        Assert.Multiple(() =>
        {
            Assert.That(failures, Has.Count.EqualTo(1));
            Assert.That(failures[0], Does.Contain("not a valid MSYS2 package name"));
            Assert.That(runner.Requests.Any(request => request.Arguments.Contains("-lc")), Is.False);
        });
    }
    #endregion

    #region Test Data
    // The two packages used by the tests.
    private static readonly string[] TestPackages =
    [
        "mingw-w64-ucrt-x86_64-gcc",
        "mingw-w64-ucrt-x86_64-cmake",
    ];

    // Builds an MSYS2 install item for a root and its packages.
    private static InstallItem Msys2Item(string root, IReadOnlyList<string> packages) =>
        new("msys2", InstallKind.Msys2, "MSYS2.MSYS2", Array.Empty<string>(), root, packages);
    #endregion

    #region Nested Types
    // A reporter that discards every message, for tests that do not check the output.
    private sealed class NullReporter : ISetupReporter
    {
        public void Stage(string title)
        {
        }

        public void Step(string text)
        {
        }

        public void Detail(string text)
        {
        }

        public void Outcome(string name, string status, string detail)
        {
        }
    }
    #endregion
}
