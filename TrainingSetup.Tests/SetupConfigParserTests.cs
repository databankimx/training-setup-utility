#region Using Directives
using Databank.Models;
using NUnit.Framework;
using TrainingSetup.Core.Errors;
using TrainingSetup.Core.Parsing;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// Tests for <see cref="SetupConfigParser"/>.
/// </summary>
[TestFixture]
public class SetupConfigParserTests
{
    #region Constants
    // Sample setup.json used by the parser tests. Matches the training-typescript file.
    private const string SampleJson = """
        {
          "schemaVersion": 3,
          "name": "Working With TypeScript",
          "folder": "training-typescript",
          "repoUrl": "https://github.com/databankimx/training-typescript.git",
          "branch": "main",
          "baseDirectory": "C:\\Development\\training",
          "runTests": true,
          "installs": {
            "git": { "install": true, "required": true, "description": "Git, used to download the tutorial.", "winget": "Git.Git" },
            "node": { "install": true, "required": true, "description": "Node.js, used by the lesson runner.", "pinned": "24", "orNewer": true, "winget": "OpenJS.NodeJS.LTS" },
            "vscode": { "install": true, "required": false, "description": "Visual Studio Code, the editor for this tutorial.", "winget": "Microsoft.VisualStudioCode", "extensions": [] }
          },
          "steps": [
            { "name": "npm packages", "type": "npm", "folder": ".", "command": "ci", "requires": [ "node" ] },
            { "name": "Course tests", "type": "npm-run", "folder": ".", "script": "test", "runTests": true, "requires": [ "node" ] }
          ],
          "launch": { "ide": "vscode", "kind": "electron", "folder": ".", "main": "lesson-runner/dist/main.js" }
        }
        """;
    #endregion

    #region Tests
    /// <summary>
    /// Verifies that a complete setup.json is read into the matching models.
    /// </summary>
    [Test]
    public void Parse_ReadsSampleFile()
    {
        var config = SetupConfigParser.Parse(SampleJson);

        Assert.That(config.Name, Is.EqualTo("Working With TypeScript"));
        Assert.That(config.Branch, Is.EqualTo("main"));
        Assert.That(config.RunTests, Is.True);
        Assert.That(config.Installs["node"].Pinned, Is.EqualTo("24"));
        Assert.That(config.Installs["node"].OrNewer, Is.True);
        Assert.That(config.Steps, Has.Count.EqualTo(2));
        Assert.That(config.Steps[0].Requires, Is.EqualTo(new[] { "node" }));
        Assert.That(config.Launch?.Ide, Is.EqualTo("vscode"));
    }

    /// <summary>
    /// Verifies that a schema version other than 2 is rejected with the unsupported-schema code.
    /// </summary>
    [Test]
    public void Parse_RejectsUnsupportedSchemaVersion()
    {
        const string json = """{ "schemaVersion": 1, "name": "A", "folder": "a", "repoUrl": "https://example.com/a.git", "branch": "main" }""";

        var exception = Assert.Throws<DatabankException>(() => SetupConfigParser.Parse(json));

        Assert.That(exception!.Data[SetupExceptionFactory.DataKey], Is.EqualTo("SetupSchemaUnsupported"));
    }

    /// <summary>
    /// Verifies that malformed JSON is rejected with the invalid-JSON code.
    /// </summary>
    [Test]
    public void Parse_RejectsMalformedJson()
    {
        var exception = Assert.Throws<DatabankException>(() => SetupConfigParser.Parse("{ not json"));

        Assert.That(exception!.Data[SetupExceptionFactory.DataKey], Is.EqualTo("SetupJsonInvalid"));
    }

    /// <summary>
    /// Verifies that a template placeholder left in a required field is rejected.
    /// </summary>
    [Test]
    public void Parse_RejectsPlaceholderInName()
    {
        const string json = """{ "schemaVersion": 3, "name": "<TUTORIAL>", "folder": "a", "repoUrl": "https://example.com/a.git", "branch": "main" }""";

        var exception = Assert.Throws<DatabankException>(() => SetupConfigParser.Parse(json));

        Assert.That(exception!.Message, Does.Contain("placeholder"));
        Assert.That(exception.Data[SetupExceptionFactory.DataKey], Is.EqualTo("SetupJsonInvalid"));
    }

    /// <summary>
    /// Verifies that a missing branch is rejected.
    /// </summary>
    [Test]
    public void Parse_RejectsMissingBranch()
    {
        const string json = """{ "schemaVersion": 3, "name": "A", "folder": "a", "repoUrl": "https://example.com/a.git" }""";

        var exception = Assert.Throws<DatabankException>(() => SetupConfigParser.Parse(json));

        Assert.That(exception!.Message, Does.Contain("'branch'"));
    }

    /// <summary>
    /// Verifies that the required and description fields are read.
    /// </summary>
    [Test]
    public void Parse_ReadsRequiredAndDescription()
    {
        var config = SetupConfigParser.Parse(SampleJson);

        Assert.That(config.Installs["git"].Required, Is.True);
        Assert.That(config.Installs["git"].Description, Is.EqualTo("Git, used to download the tutorial."));
        Assert.That(config.Installs["vscode"].Required, Is.False);
    }

    /// <summary>
    /// Verifies that an install without a description is rejected.
    /// </summary>
    [Test]
    public void Parse_RejectsInstallWithoutDescription()
    {
        const string json = """{ "schemaVersion": 3, "name": "A", "folder": "a", "repoUrl": "https://example.com/a.git", "branch": "main", "installs": { "git": { "install": true, "required": true } } }""";

        var exception = Assert.Throws<DatabankException>(() => SetupConfigParser.Parse(json));

        Assert.That(exception!.Message, Does.Contain("'git'").And.Contain("description"));
    }

    /// <summary>
    /// Verifies that a required install must be set to install.
    /// </summary>
    [Test]
    public void Parse_RejectsRequiredInstallThatIsNotInstalled()
    {
        const string json = """{ "schemaVersion": 3, "name": "A", "folder": "a", "repoUrl": "https://example.com/a.git", "branch": "main", "installs": { "git": { "install": false, "required": true, "description": "Git." } } }""";

        var exception = Assert.Throws<DatabankException>(() => SetupConfigParser.Parse(json));

        Assert.That(exception!.Message, Does.Contain("required"));
    }
    #endregion
}
