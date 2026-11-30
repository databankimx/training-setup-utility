#region Using Directives
using NUnit.Framework;
using TrainingSetup.Core.Parsing;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// Tests that the steps section of setup.json is read into the fields of each step type.
/// </summary>
[TestFixture]
public class SetupStepTests
{
    #region Tests
    /// <summary>
    /// Verifies that a command step keeps its program, arguments, check file, PATH folders, and requirements.
    /// </summary>
    [Test]
    public void Parse_CommandStep_ReadsEveryCommandField()
    {
        var step = SetupConfigParser.Parse(StepsJson).Steps.Single(item => item.Name == "Runner build");

        Assert.Multiple(() =>
        {
            Assert.That(step.Type, Is.EqualTo("command"));
            Assert.That(step.Exe, Is.EqualTo("cmake"));
            Assert.That(step.Args, Is.EqualTo(new[] { "--build", "build" }));
            Assert.That(step.Check, Is.EqualTo("build\\app.exe"));
            Assert.That(step.PathPrepend, Is.EqualTo(new[] { "C:\\msys64\\ucrt64\\bin" }));
            Assert.That(step.Requires, Is.EqualTo(new[] { "msys2" }));
        });
    }

    /// <summary>
    /// Verifies that an npm-run step keeps its script and its runTests flag.
    /// </summary>
    [Test]
    public void Parse_NpmRunStep_ReadsScriptAndRunTests()
    {
        var step = SetupConfigParser.Parse(StepsJson).Steps.Single(item => item.Name == "Course tests");

        Assert.Multiple(() =>
        {
            Assert.That(step.Script, Is.EqualTo("test"));
            Assert.That(step.RunTests, Is.True);
        });
    }

    /// <summary>
    /// Verifies that a write-file step keeps its path, its ifMissing flag, and its content.
    /// </summary>
    [Test]
    public void Parse_WriteFileStep_ReadsPathIfMissingAndContent()
    {
        var step = SetupConfigParser.Parse(StepsJson).Steps.Single(item => item.Name == "Editor settings");

        Assert.Multiple(() =>
        {
            Assert.That(step.Path, Is.EqualTo(".vscode\\settings.json"));
            Assert.That(step.IfMissing, Is.True);
            Assert.That(step.Content, Is.Not.Null);
            Assert.That(step.Content!.Value.GetProperty("version").GetInt32(), Is.EqualTo(4));
        });
    }

    /// <summary>
    /// Verifies that a copy step keeps its source, destination, and backup flag.
    /// </summary>
    [Test]
    public void Parse_CopyStep_ReadsSourceDestAndBackup()
    {
        var step = SetupConfigParser.Parse(StepsJson).Steps.Single(item => item.Name == "VS Code settings");

        Assert.Multiple(() =>
        {
            Assert.That(step.Source, Is.EqualTo("resources\\settings.json"));
            Assert.That(step.Dest, Is.EqualTo(".vscode\\settings.json"));
            Assert.That(step.Backup, Is.True);
        });
    }

    /// <summary>
    /// Verifies that a python-venv step keeps its path and requirements file, and that a check-variable step keeps its variable and message.
    /// </summary>
    [Test]
    public void Parse_PythonAndVariableSteps_ReadTheirFields()
    {
        var config = SetupConfigParser.Parse(StepsJson);
        var venv = config.Steps.Single(item => item.Name == "Python environment");
        var variable = config.Steps.Single(item => item.Name == "GitHub token");

        Assert.Multiple(() =>
        {
            Assert.That(venv.Path, Is.EqualTo(".venv"));
            Assert.That(venv.Requirements, Is.EqualTo("requirements.txt"));
            Assert.That(variable.Variable, Is.EqualTo("GITHUB_TRAINING_TOKEN"));
            Assert.That(variable.Message, Is.EqualTo("Set it."));
        });
    }
    #endregion

    #region Test Data
    // A setup.json with one step of each type the tests check.
    private const string StepsJson = """
        {
          "schemaVersion": 3,
          "name": "Example",
          "folder": "example",
          "repoUrl": "https://github.com/databankimx/example.git",
          "branch": "main",
          "runTests": false,
          "installs": {
            "msys2": { "install": true, "required": true, "description": "MSYS2" }
          },
          "steps": [
            { "name": "Runner build", "type": "command", "folder": "lesson-runner", "exe": "cmake", "args": [ "--build", "build" ], "check": "build\\app.exe", "pathPrepend": [ "C:\\msys64\\ucrt64\\bin" ], "requires": [ "msys2" ] },
            { "name": "Course tests", "type": "npm-run", "folder": ".", "script": "test", "runTests": true, "requires": [ "node" ] },
            { "name": "Editor settings", "type": "write-file", "path": ".vscode\\settings.json", "ifMissing": true, "content": { "version": 4 } },
            { "name": "VS Code settings", "type": "copy", "source": "resources\\settings.json", "dest": ".vscode\\settings.json", "backup": true },
            { "name": "Python environment", "type": "python-venv", "path": ".venv", "requirements": "requirements.txt", "requires": [ "python" ] },
            { "name": "GitHub token", "type": "check-variable", "variable": "GITHUB_TRAINING_TOKEN", "message": "Set it." }
          ]
        }
        """;
    #endregion
}
