#region Using Directives
using NUnit.Framework;
using TrainingSetup.Core.Errors;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// Provides tests for setup exception creation and validation.
/// </summary>
[TestFixture]
public class SetupExceptionFactoryTests
{
    #region Tests
    /// <summary>
    /// Verifies that the exception message contains the error code and supplied details.
    /// </summary>
    [Test]
    public void Create_IncludesCodeInMessage()
    {
        var exception = SetupExceptionFactory.Create(SetupErrorCode.GitInstallFailed, "winget returned 1");

        Assert.That(exception.Message, Does.Contain("[GitInstallFailed]"));
        Assert.That(exception.Message, Does.Contain("winget returned 1"));
    }

    /// <summary>
    /// Verifies that the exception stores its error code in the Data dictionary.
    /// </summary>
    [Test]
    public void Create_StoresCodeInData()
    {
        var exception = SetupExceptionFactory.Create(SetupErrorCode.ElevationDenied, "UAC cancelled");

        Assert.That(exception.Data[SetupExceptionFactory.DataKey], Is.EqualTo("ElevationDenied"));
    }

    /// <summary>
    /// Verifies that the created exception retains the supplied inner exception.
    /// </summary>
    [Test]
    public void Create_KeepsInnerException()
    {
        var inner = new InvalidOperationException("boom");

        var exception = SetupExceptionFactory.Create(SetupErrorCode.StepFailed, "step failed", inner);

        Assert.That(exception.InnerException, Is.SameAs(inner));
    }

    /// <summary>
    /// Verifies that creating a setup exception with a blank message throws an ArgumentException.
    /// </summary>
    [Test]
    public void Create_RejectsBlankMessage()
    {
        Assert.Throws<ArgumentException>(() => SetupExceptionFactory.Create(SetupErrorCode.StepFailed, " "));
    }
    #endregion
}
