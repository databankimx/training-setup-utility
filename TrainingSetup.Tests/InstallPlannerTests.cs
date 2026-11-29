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

        Assert.That(items.Select(item => item.Name), Is.EqualTo(new[] { "git", "msys2", "mystery", "vcRuntime" }));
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

        var item = InstallPlanner.Plan(config).Single(install => install.Name == "mystery");

        Assert.Multiple(() =>
        {
            Assert.That(item.Kind, Is.EqualTo(InstallKind.Unsupported));
            Assert.That(item.WingetId, Is.Null);
        });
    }

    /// <summary>
    /// Verifies that an install with a root is planned as MSYS2, with its root and packages.
    /// </summary>
    [Test]
    public void Plan_Msys2WithRoot_IsMsys2WithRootAndPackages()
    {
        var config = SetupConfigParser.Parse(ConfigJson);

        var item = InstallPlanner.Plan(config).Single(install => install.Name == "msys2");

        Assert.Multiple(() =>
        {
            Assert.That(item.Kind, Is.EqualTo(InstallKind.Msys2));
            Assert.That(item.WingetId, Is.EqualTo("MSYS2.MSYS2"));
            Assert.That(item.Root, Is.EqualTo("C:\\msys64"));
            Assert.That(item.Packages, Is.EqualTo(new[] { "mingw-w64-ucrt-x86_64-gcc", "mingw-w64-ucrt-x86_64-cmake" }));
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

    /// <summary>
    /// Verifies that a known install is shown by its product name, and that an unknown one keeps its setup.json name.
    /// </summary>
    [Test]
    public void Plan_KnownAndUnknownNames_ShowProductNameOrKey()
    {
        var config = SetupConfigParser.Parse(ConfigJson);
        var items = InstallPlanner.Plan(config);

        Assert.Multiple(() =>
        {
            Assert.That(items.Single(item => item.Name == "git").DisplayName, Is.EqualTo("Git"));
            Assert.That(items.Single(item => item.Name == "mystery").DisplayName, Is.EqualTo("mystery"));
        });
    }

    /// <summary>
    /// Verifies that the maven install is planned as Maven, with its root and its archive url, and no winget ID.
    /// </summary>
    [Test]
    public void Plan_MavenWithUrl_IsMavenWithRootAndUrl()
    {
        var config = SetupConfigParser.Parse(MavenConfigJson);

        var item = InstallPlanner.Plan(config).Single();

        Assert.Multiple(() =>
        {
            Assert.That(item.Kind, Is.EqualTo(InstallKind.Maven));
            Assert.That(item.WingetId, Is.Null);
            Assert.That(item.Root, Is.EqualTo(@"C:\Tools"));
            Assert.That(item.Url, Is.EqualTo("https://repo1.maven.org/maven2/org/apache/maven/apache-maven/3.10.0/apache-maven-3.10.0-bin.zip"));
        });
    }

    /// <summary>
    /// Verifies that an install with workloads is planned as Visual Studio, with its known winget ID and its workloads.
    /// </summary>
    [Test]
    public void Plan_VisualStudioWithWorkloads_IsVisualStudioWithWorkloads()
    {
        var config = SetupConfigParser.Parse(VisualStudioConfigJson);

        var item = InstallPlanner.Plan(config).Single();

        Assert.Multiple(() =>
        {
            Assert.That(item.Kind, Is.EqualTo(InstallKind.VisualStudio));
            Assert.That(item.WingetId, Is.EqualTo("Microsoft.VisualStudio.Community"));
            Assert.That(item.Pinned, Is.EqualTo("17"));
            Assert.That(item.DisplayName, Is.EqualTo("Visual Studio"));
            Assert.That(item.Workloads, Is.EqualTo(new[] { "Microsoft.VisualStudio.Workload.ManagedDesktop", "Microsoft.Net.Component.4.8.TargetingPack" }));
        });
    }
    #endregion

    #region Test Data
    // A setup.json with only a Maven install, which is required and has a root and a url.
    private const string MavenConfigJson = """
        {
          "schemaVersion": 3,
          "name": "training-example",
          "folder": "training-example",
          "repoUrl": "https://github.com/databankimx/training-example.git",
          "branch": "main",
          "runTests": false,
          "installs": {
            "maven": {
              "install": true,
              "required": true,
              "description": "Apache Maven 3.10.0",
              "pinned": "3.10.0",
              "root": "C:\\Tools",
              "url": "https://repo1.maven.org/maven2/org/apache/maven/apache-maven/3.10.0/apache-maven-3.10.0-bin.zip"
            }
          }
        }
        """;

    // A setup.json with only a Visual Studio install, which is required and has two workloads.
    private const string VisualStudioConfigJson = """
        {
          "schemaVersion": 3,
          "name": "training-example",
          "folder": "training-example",
          "repoUrl": "https://github.com/databankimx/training-example.git",
          "branch": "main",
          "runTests": false,
          "installs": {
            "visualStudio": {
              "install": true,
              "required": true,
              "description": "Visual Studio Community",
              "pinned": "17",
              "workloads": [ "Microsoft.VisualStudio.Workload.ManagedDesktop", "Microsoft.Net.Component.4.8.TargetingPack" ]
            }
          }
        }
        """;

    // A setup.json with a required install, selected installs with a known winget ID, an MSYS2 root, and an unknown name,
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
            "msys2": {
              "install": true,
              "required": false,
              "description": "MSYS2",
              "root": "C:\\msys64",
              "packages": [ "mingw-w64-ucrt-x86_64-gcc", "mingw-w64-ucrt-x86_64-cmake" ]
            },
            "mystery": { "install": true, "required": false, "description": "Something with no winget ID" },
            "vscode": { "install": false, "required": false, "description": "VS Code", "winget": "Microsoft.VisualStudioCode" }
          }
        }
        """;
    #endregion
}
