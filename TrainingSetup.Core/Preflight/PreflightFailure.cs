#region Using Directives
using TrainingSetup.Core.Errors;
#endregion

namespace TrainingSetup.Core.Preflight;

/// <summary>
/// One failed preflight check, with the error code and the message to show the learner.
/// </summary>
/// <param name="Code">The error code for the failure.</param>
/// <param name="Message">The message to show the learner.</param>
public sealed record PreflightFailure(SetupErrorCode Code, string Message);
