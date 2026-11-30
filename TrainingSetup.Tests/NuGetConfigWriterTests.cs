#region Using Directives
using System.Xml.Linq;
using NUnit.Framework;
using TrainingSetup.Core.NuGet;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// Tests for <see cref="NuGetConfigWriter"/>.
/// </summary>
[TestFixture]
public class NuGetConfigWriterTests
{
    #region Fields
    private string _folder = string.Empty;
    private string _path = string.Empty;
    #endregion

    #region Setup
    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), "nuget-config-tests-" + Guid.NewGuid().ToString("N"));
        _path = Path.Combine(_folder, "NuGet.Config");
    }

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
    /// Verifies that a missing file is created with both DataBank feeds and the GitHub credential.
    /// </summary>
    [Test]
    public void EnsureDataBankFeeds_MissingFile_CreatesFeedsAndCredential()
    {
        NuGetConfigWriter.EnsureDataBankFeeds(_path);

        var document = XDocument.Load(_path);
        Assert.That(SourceValue(document, NuGetConfigWriter.NuGetOrgSourceName), Is.EqualTo(NuGetConfigWriter.NuGetOrgSourceUrl));
        Assert.That(SourceValue(document, NuGetConfigWriter.FeedSourceName), Is.EqualTo(NuGetConfigWriter.FeedSourceUrl));
        Assert.That(SourceValue(document, NuGetConfigWriter.GitHubSourceName), Is.EqualTo(NuGetConfigWriter.GitHubSourceUrl));

        var credential = document.Root!.Element("packageSourceCredentials")!.Element("DataBank_x0020_GitHub")!;
        Assert.That(AddValue(credential, "Username"), Is.EqualTo("x-access-token"));
        Assert.That(AddValue(credential, "ClearTextPassword"), Is.EqualTo("%DATABANKIMX_NUGET_PAT%"));
    }

    /// <summary>
    /// Verifies that running it again does not duplicate the feeds, and that other sources are kept.
    /// </summary>
    [Test]
    public void EnsureDataBankFeeds_ExistingFile_KeepsOtherSourcesAndDoesNotDuplicate()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(_path, """
            <?xml version="1.0" encoding="utf-8"?>
            <configuration>
              <packageSources>
                <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
                <add key="DataBank GitHub" value="https://old.example/NuGet/index.json" />
              </packageSources>
            </configuration>
            """);

        NuGetConfigWriter.EnsureDataBankFeeds(_path);
        NuGetConfigWriter.EnsureDataBankFeeds(_path);

        var document = XDocument.Load(_path);
        Assert.That(SourceValue(document, "nuget.org"), Is.EqualTo("https://api.nuget.org/v3/index.json"));
        Assert.That(SourceValue(document, NuGetConfigWriter.GitHubSourceName), Is.EqualTo(NuGetConfigWriter.GitHubSourceUrl));
        Assert.That(document.Root!.Element("packageSources")!.Elements("add").Count(element => (string?)element.Attribute("key") == "DataBank GitHub"), Is.EqualTo(1));
    }

    /// <summary>
    /// Verifies that a file without a configuration element is refused, rather than overwritten.
    /// </summary>
    [Test]
    public void EnsureDataBankFeeds_NoConfigurationElement_Throws()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(_path, "<other />");

        Assert.That(() => NuGetConfigWriter.EnsureDataBankFeeds(_path), Throws.TypeOf<InvalidDataException>());
    }
    #endregion

    #region Helpers
    private static string? SourceValue(XDocument document, string key) =>
        AddValue(document.Root!.Element("packageSources")!, key);

    private static string? AddValue(XElement parent, string key) =>
        parent.Elements("add").FirstOrDefault(element => (string?)element.Attribute("key") == key)?.Attribute("value")?.Value;
    #endregion
}
