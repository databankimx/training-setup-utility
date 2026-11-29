#region Using Directives
using Databank.Models;
using NUnit.Framework;
using TrainingSetup.Core.Installs;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// Tests for <see cref="VisualStudioSetup"/>: the install override, the pin comparison, and reading vswhere's output.
/// </summary>
[TestFixture]
public class VisualStudioSetupTests
{
    #region Tests
    /// <summary>
    /// Verifies that the install override is the script's: quiet, wait, no restart, recommended components, then one --add per workload.
    /// </summary>
    [Test]
    public void InstallOverride_MatchesTheScript()
    {
        var workloads = new[] { "Microsoft.VisualStudio.Workload.ManagedDesktop", "Microsoft.VisualStudio.Workload.NetWeb" };

        var result = VisualStudioSetup.InstallOverride(workloads);

        Assert.That(result, Is.EqualTo(
            "--quiet --wait --norestart --includeRecommended --add Microsoft.VisualStudio.Workload.ManagedDesktop --add Microsoft.VisualStudio.Workload.NetWeb"));
    }

    /// <summary>
    /// Verifies that a workload ID with a space or extra switch is refused, since the IDs go to the installer.
    /// </summary>
    [Test]
    public void InstallOverride_WorkloadWithSpace_IsRefused()
    {
        Assert.That(
            () => VisualStudioSetup.InstallOverride(new[] { "Microsoft.VisualStudio.Workload.ManagedDesktop --passive" }),
            Throws.InstanceOf<DatabankException>());
    }

    /// <summary>
    /// Verifies the pin comparison for a version that matches the pinned major version.
    /// </summary>
    [Test]
    public void PinState_SameMajorVersion_Matches()
    {
        Assert.That(VisualStudioSetup.PinState("18.0.11234.1", "18"), Is.EqualTo(VisualStudioSetup.PinStatus.Match));
    }

    /// <summary>
    /// Verifies that a version older than the pin is below it, and a newer one is above it.
    /// </summary>
    [Test]
    public void PinState_OlderAndNewer_AreBelowAndAbove()
    {
        Assert.Multiple(() =>
        {
            Assert.That(VisualStudioSetup.PinState("17.14.5", "18"), Is.EqualTo(VisualStudioSetup.PinStatus.Below));
            Assert.That(VisualStudioSetup.PinState("18.2.0.1", "17"), Is.EqualTo(VisualStudioSetup.PinStatus.Above));
        });
    }

    /// <summary>
    /// Verifies that a pin with a build number also compares the build.
    /// </summary>
    [Test]
    public void PinState_BuildBelowPinnedBuild_IsBelow()
    {
        Assert.That(VisualStudioSetup.PinState("18.0.1", "18.0.2"), Is.EqualTo(VisualStudioSetup.PinStatus.Below));
    }

    /// <summary>
    /// Verifies that no pin, or an unreadable installed version, is handled the way the script handles it.
    /// </summary>
    [Test]
    public void PinState_NoPinOrUnreadableVersion()
    {
        Assert.Multiple(() =>
        {
            Assert.That(VisualStudioSetup.PinState("18.0.1", null), Is.EqualTo(VisualStudioSetup.PinStatus.Match));
            Assert.That(VisualStudioSetup.PinState("not-a-version", "18"), Is.EqualTo(VisualStudioSetup.PinStatus.Below));
        });
    }

    /// <summary>
    /// Verifies that the instances are read from vswhere's JSON, even when a warning line comes before it.
    /// </summary>
    [Test]
    public void ParseInstances_ReadsInstancesAroundNoise()
    {
        const string output = """
            warning: something unrelated
            [
              {
                "productId": "Microsoft.VisualStudio.Product.Community",
                "installationPath": "C:\\Program Files\\Microsoft Visual Studio\\18\\Community",
                "installationVersion": "18.0.11234.1"
              }
            ]
            """;

        var instances = VisualStudioSetup.ParseInstances(output);

        Assert.Multiple(() =>
        {
            Assert.That(instances, Has.Count.EqualTo(1));
            Assert.That(instances[0].ProductId, Is.EqualTo("Microsoft.VisualStudio.Product.Community"));
            Assert.That(instances[0].InstallationPath, Is.EqualTo(@"C:\Program Files\Microsoft Visual Studio\18\Community"));
            Assert.That(instances[0].InstallationVersion, Is.EqualTo("18.0.11234.1"));
        });
    }

    /// <summary>
    /// Verifies that output with no JSON array gives no instances, rather than an error.
    /// </summary>
    [Test]
    public void ParseInstances_NoArray_IsEmpty()
    {
        Assert.That(VisualStudioSetup.ParseInstances("nothing installed"), Is.Empty);
    }
    #endregion
}
