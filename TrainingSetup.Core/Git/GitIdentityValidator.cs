#region Using Directives
using System.Text.RegularExpressions;
#endregion

namespace TrainingSetup.Core.Git;

/// <summary>
/// Checks the Git user name and email the learner enters before setup writes them to the repository.
/// </summary>
public static class GitIdentityValidator
{
    #region Constants
    // A deliberately simple check: something@something.something with no spaces. Git accepts more than this.
    private static readonly Regex EmailPattern = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.CultureInvariant);
    #endregion

    #region Public Methods
    /// <summary>
    /// Checks a Git user name and email.
    /// </summary>
    /// <param name="name">The user name.</param>
    /// <param name="email">The email address.</param>
    /// <returns>The problems found. The list is empty when the identity is valid.</returns>
    public static IReadOnlyList<string> Validate(string? name, string? email)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(name))
        {
            errors.Add("Enter a Git user name.");
        }

        if (string.IsNullOrWhiteSpace(email))
        {
            errors.Add("Enter a Git email address.");
        }
        else if (!EmailPattern.IsMatch(email.Trim()))
        {
            errors.Add("The Git email address is not valid.");
        }

        return errors;
    }
    #endregion
}
