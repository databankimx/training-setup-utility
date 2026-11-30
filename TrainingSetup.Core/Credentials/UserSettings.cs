namespace TrainingSetup.Core.Credentials;

/// <summary>
/// Saves values as user environment variables, so every program the learner starts later can read them.
/// </summary>
public static class UserSettings
{
    #region Constants
    /// <summary>
    /// The user variable that holds the GitHub token the training tutorials read.
    /// </summary>
    public const string GitHubTrainingToken = "GITHUB_TRAINING_TOKEN";
    #endregion

    #region Public Methods
    /// <summary>
    /// Saves a value as a user environment variable, and sets it for this process too. Programs already running keep their old value.
    /// </summary>
    /// <param name="name">The variable name.</param>
    /// <param name="value">The value to save.</param>
    public static void SetUserVariable(string name, string value)
    {
        Environment.SetEnvironmentVariable(name, value, EnvironmentVariableTarget.User);
        Environment.SetEnvironmentVariable(name, value, EnvironmentVariableTarget.Process);
    }
    #endregion
}
