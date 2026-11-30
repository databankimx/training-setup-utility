#region Using Directives
using Databank.Models;
#endregion

namespace TrainingSetup.Core.Errors;

/// <summary>
/// Builds the <see cref="DatabankException"/> used for setup failures. The specific
/// <see cref="SetupErrorCode"/> is written into the message and into
/// <see cref="Exception.Data"/> under the key <c>SetupErrorCode</c>.
/// </summary>
public static class SetupExceptionFactory
{
    #region Constants
    /// <summary>
    /// The key used to store the setup error code in exception data.
    /// </summary>
    public const string DataKey = "SetupErrorCode";
    #endregion

    #region Public Methods
    /// <summary>
    /// Creates a <see cref="DatabankException"/> for the specified error code and message.
    /// </summary>
    /// <param name="code">The error code to associate with the exception.</param>
    /// <param name="message">The non-whitespace message to include in the exception.</param>
    /// <param name="inner">The exception that caused the error, or <see langword="null"/> if there is no inner exception.</param>
    /// <returns>A <see cref="DatabankException"/> containing the error code and message, and the optional inner exception.</returns>
    public static DatabankException Create(SetupErrorCode code, string message, Exception? inner = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        var text = $"[{code}] {message}";
        var exception = inner is null
            ? new DatabankException(text)
            : new DatabankException(text, inner);

        exception.Data[DataKey] = code.ToString();
        return exception;
    }
    #endregion
}
