#region Using Directives
using System.Text.Json;
using TrainingSetup.Core.Errors;
using TrainingSetup.Core.Models;
#endregion

namespace TrainingSetup.Core.Parsing;

/// <summary>
/// Reads and validates a setup.json file.
/// </summary>
public static class SetupConfigParser
{
    #region Constants
    /// <summary>
    /// The only schema version this app understands.
    /// </summary>
    public const int SupportedSchemaVersion = 3;

    // Options for deserializing setup.json. Lenient about comments and trailing commas, and ignore case on property names.
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };
    #endregion

    #region Public Methods
    /// <summary>
    /// Parses and validates the text of a setup.json file.
    /// </summary>
    /// <param name="json">The raw text of the file.</param>
    /// <returns>The parsed configuration.</returns>
    /// <exception cref="Databank.Models.DatabankException">
    /// The text is not valid JSON, a required field is missing or still a placeholder, or the schema version is not supported.
    /// </exception>
    public static SetupConfig Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        SetupConfig? config;
        try
        {
            config = JsonSerializer.Deserialize<SetupConfig>(json, Options);
        }
        catch (JsonException ex)
        {
            throw SetupExceptionFactory.Create(SetupErrorCode.SetupJsonInvalid, "setup.json is not valid JSON: " + ex.Message, ex);
        }

        if (config is null)
        {
            throw SetupExceptionFactory.Create(SetupErrorCode.SetupJsonInvalid, "setup.json is empty.");
        }

        if (config.SchemaVersion != SupportedSchemaVersion)
        {
            throw SetupExceptionFactory.Create(
                SetupErrorCode.SetupSchemaUnsupported,
                $"setup.json schemaVersion {config.SchemaVersion} is not supported. This app supports version {SupportedSchemaVersion}.");
        }

        RequireUsableValue(config.Name, "name");
        RequireUsableValue(config.Folder, "folder");
        RequireUsableValue(config.RepoUrl, "repoUrl");
        RequireUsableValue(config.Branch, "branch");

        foreach (var (name, settings) in config.Installs)
        {
            RequireInstallDetails(name, settings);
        }

        return config;
    }
    #endregion

    #region Private Methods
    // Throws when an install has no description, or is required but not set to install.
    private static void RequireInstallDetails(string name, InstallSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.Description))
        {
            throw SetupExceptionFactory.Create(SetupErrorCode.SetupJsonInvalid, $"setup.json install '{name}' is missing a description.");
        }

        if (settings.Required && !settings.Install)
        {
            throw SetupExceptionFactory.Create(SetupErrorCode.SetupJsonInvalid, $"setup.json install '{name}' is required, so its install value must be true.");
        }
    }

    // Throws when a required value is missing, or still contains a template placeholder such as TUTORIAL.
    private static void RequireUsableValue(string value, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw SetupExceptionFactory.Create(SetupErrorCode.SetupJsonInvalid, $"setup.json is missing a value for '{fieldName}'.");
        }

        if (value.Contains('<') || value.Contains('>'))
        {
            throw SetupExceptionFactory.Create(
                SetupErrorCode.SetupJsonInvalid,
                $"setup.json '{fieldName}' still contains a template placeholder: {value}");
        }
    }
    #endregion
}
