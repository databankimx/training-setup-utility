#region Using Directives
using NUnit.Framework;
using TrainingSetup.Core.Installs;
using TrainingSetup.Core.Parsing;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// Tests for <see cref="InstallPlanner"/>.
/// </summary>
[TestFixture]
public class InstallPlannerTests
{
    #region Tests
    /// <summary>
    /// Verifies that only selected and required installs are planned, in name order.
    /// </summary>
    [Test]
    public void Plan_SelectedAndRequiredOnly_ReturnsThemInNameOrder()
    {
        var config = SetupConfigParser.Parse(ConfigJson);

        var items = InstallPlanner.Plan(config);

        Assert.That(items.Select(item => item.Name), Is.EqualTo(new[] { "git", "msys2", "vcRuntime" }));
    }

    /// <summary>
    /// Verifies that an install with no winget ID uses the known ID for its name.
    /// </summary>
    [Test]
    public void Plan_NoWingetIdButKnownName_UsesKnownWingetId()
    {
        var config = SetupConfigParser.Parse(ConfigJson);

        var item = InstallPlanner.Plan(config).Single(install => install.Name == "vcRuntime");

        Assert.Multiple(() =>
        {
            Assert.That(item.Kind, Is.EqualTo(InstallKind.Winget));
            Assert.That(item.WingetId, Is.EqualTo("Microsoft.VCRedist.2015+.x64"));
        });
    }

    /// <summary>
    /// Verifies that an install with no winget ID and no known ID is unsupported.
    /// </summary>
    [Test]
    public void Plan_NoWingetIdAndUnknownName_IsUnsupported()
    {
        var config = SetupConfigParser.Parse(ConfigJson);

        var item = InstallPlanner.Plan(config).Single(install => install.Name == "msys2");

        Assert.Multiple(() =>
        {
            Assert.That(item.Kind, Is.EqualTo(InstallKind.Unsupported));
            Assert.That(item.WingetId, Is.Null);
        });
    }

    /// <summary>
    /// Verifies that the extensions of a selected install are carried into its item.
    /// </summary>
    [Test]
    public void Plan_SelectedInstallWithExtensions_CarriesExtensions()
    {
        var config = SetupConfigParser.Parse(ConfigJson);

        var item = InstallPlanner.Plan(config).Single(install => install.Name == "git");

        Assert.That(item.Extensions, Is.EqualTo(new[] { "ms-python.python" }));
    }
    #endregion

    #region Test Data
    // A setup.json with a required install, a selected install with a known winget ID, an unsupported selected install,
    // and an install that is not selected.
    private const string ConfigJson = """
        {
          "schemaVersion": 3,
          "name": "training-example",
          "folder": "training-example",
          "repoUrl": "https://github.com/databankimx/training-example.git",
          "branch": "main",
          "runTests": false,
          "installs": {
            "git": { "install": true, "required": true, "description": "Git", "winget": "Git.Git", "extensions": [ "ms-python.python" ] },
            "vcRuntime": { "install": true, "required": false, "description": "Visual C++ runtime" },
            "msys2": { "install": true, "required": false, "description": "MSYS2" },
            "vscode": { "install": false, "required": false, "description": "VS Code", "winget": "Microsoft.VisualStudioCode" }
          }
        }
        """;
    #endregion
}
