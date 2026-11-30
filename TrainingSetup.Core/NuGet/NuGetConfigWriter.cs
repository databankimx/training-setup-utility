#region Using Directives
using System.Xml.Linq;
#endregion

namespace TrainingSetup.Core.NuGet;

/// <summary>
/// Adds the DataBank NuGet feeds, and the credential for the GitHub Enterprise feed, to a NuGet.Config file. Other sources and settings
/// in the file are kept as they are.
/// </summary>
public static class NuGetConfigWriter
{
    #region Constants
    /// <summary>
    /// The user variable that holds the personal access token for the GitHub Enterprise feed.
    /// </summary>
    public const string PatVariable = "DATABANKIMX_NUGET_PAT";

    /// <summary>
    /// The public NuGet feed. Visual Studio uses it only until a feed is added to NuGet.Config, so it is written too.
    /// </summary>
    public const string NuGetOrgSourceName = "Nuget.org";

    /// <summary>
    /// The address of the public NuGet feed.
    /// </summary>
    public const string NuGetOrgSourceUrl = "https://api.nuget.org/v3/index.json";

    /// <summary>
    /// The DataBank package feed.
    /// </summary>
    public const string FeedSourceName = "DataBank Feed";

    /// <summary>
    /// The address of the DataBank package feed.
    /// </summary>
    public const string FeedSourceUrl = "https://software.databankcloud.com/baget/v3/index.json";

    /// <summary>
    /// The DataBank GitHub Enterprise feed.
    /// </summary>
    public const string GitHubSourceName = "DataBank GitHub";

    /// <summary>
    /// The address of the DataBank GitHub Enterprise feed.
    /// </summary>
    public const string GitHubSourceUrl = "https://nuget.databankimx.ghe.com/NuGet/index.json";

    // The user name NuGet sends with the token for the GitHub Enterprise feed.
    private const string FeedUsername = "x-access-token";

    // NuGet writes a space in a source name as _x0020_ in the name of its credentials element.
    private const string GitHubCredentialElement = "DataBank_x0020_GitHub";
    #endregion

    #region Properties
    /// <summary>
    /// The NuGet.Config for the current user, in %AppData%\NuGet.
    /// </summary>
    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NuGet", "NuGet.Config");
    #endregion

    #region Public Methods
    /// <summary>
    /// Adds or updates the two DataBank feeds and the GitHub Enterprise credential. The file is created when it is missing.
    /// </summary>
    /// <param name="path">The NuGet.Config to change.</param>
    /// <exception cref="InvalidDataException">The file exists but its root element is not configuration.</exception>
    public static void EnsureDataBankFeeds(string path)
    {
        var document = File.Exists(path)
            ? XDocument.Load(path)
            : new XDocument(new XElement("configuration"));
        var configuration = document.Root;
        if (configuration is null || configuration.Name.LocalName != "configuration")
        {
            throw new InvalidDataException($"{path} is not a NuGet.Config file: its root element is not configuration.");
        }

        var sources = Section(configuration, "packageSources");
        SetAdd(sources, NuGetOrgSourceName, NuGetOrgSourceUrl);
        SetAdd(sources, FeedSourceName, FeedSourceUrl);
        SetAdd(sources, GitHubSourceName, GitHubSourceUrl);

        var credentials = Section(configuration, "packageSourceCredentials");
        var github = credentials.Element(GitHubCredentialElement);
        if (github is null)
        {
            github = new XElement(GitHubCredentialElement);
            credentials.Add(github);
        }

        // NuGet expands %NAME% in the config, so the token is read from the environment variable instead of being written into the file.
        SetAdd(github, "Username", FeedUsername);
        SetAdd(github, "ClearTextPassword", $"%{PatVariable}%");

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        document.Save(path);
    }
    #endregion

    #region Private Methods
    // Returns the named section under the parent, adding it when it is missing.
    private static XElement Section(XElement parent, string name)
    {
        var section = parent.Element(name);
        if (section is null)
        {
            section = new XElement(name);
            parent.Add(section);
        }

        return section;
    }

    // Sets the value of the add element with this key, adding the element when it is missing.
    private static void SetAdd(XElement parent, string key, string value)
    {
        var existing = parent.Elements("add").FirstOrDefault(element => (string?)element.Attribute("key") == key);
        if (existing is null)
        {
            parent.Add(new XElement("add", new XAttribute("key", key), new XAttribute("value", value)));
        }
        else
        {
            existing.SetAttributeValue("value", value);
        }
    }
    #endregion
}
