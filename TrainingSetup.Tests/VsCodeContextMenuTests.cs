#region Using Directives
using Microsoft.Win32;
using NUnit.Framework;
using TrainingSetup.Core.Integration;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// Tests for <see cref="VsCodeContextMenu"/>. Each test writes under a throwaway key in HKEY_CURRENT_USER, and removes it afterwards.
/// </summary>
[TestFixture]
public class VsCodeContextMenuTests
{
    #region Constants
    // The fake install location of Code.exe.
    private const string CodeExe = @"C:\Users\Learner\AppData\Local\Programs\Microsoft VS Code\Code.exe";

    // The parent of each test's throwaway key.
    private const string TestParent = @"Software\TrainingSetupTests";
    #endregion

    #region Fields
    // The throwaway key for the current test.
    private string _key = string.Empty;
    #endregion

    #region Setup and Teardown
    // Picks a new throwaway key for the test.
    [SetUp]
    public void SetUp()
    {
        _key = TestParent + "\\" + Guid.NewGuid().ToString("N");
    }

    // Removes the throwaway key and everything under it.
    [TearDown]
    public void TearDown()
    {
        Registry.CurrentUser.DeleteSubKeyTree(_key, throwOnMissingSubKey: false);
    }
    #endregion

    #region Tests
    /// <summary>
    /// Verifies that the three entries are written with their labels and commands.
    /// </summary>
    [Test]
    public void Add_WritesLabelsAndCommandsForEachEntry()
    {
        using var root = Registry.CurrentUser.CreateSubKey(_key);

        VsCodeContextMenu.Add(root, CodeExe);

        Assert.Multiple(() =>
        {
            Assert.That(ReadDefault(root, "Software\\Classes\\*\\shell\\VSCode"), Is.EqualTo("Open w&ith VS Code"));
            Assert.That(ReadDefault(root, "Software\\Classes\\*\\shell\\VSCode\\command"), Is.EqualTo($"\"{CodeExe}\" \"%1\""));
            Assert.That(ReadDefault(root, "Software\\Classes\\Directory\\shell\\VSCode\\command"), Is.EqualTo($"\"{CodeExe}\" \"%1\""));
            Assert.That(ReadDefault(root, "Software\\Classes\\Directory\\Background\\shell\\VSCode\\command"), Is.EqualTo($"\"{CodeExe}\" \"%V\""));
        });
    }

    /// <summary>
    /// Verifies that running the add twice leaves the same entries, with no error.
    /// </summary>
    [Test]
    public void Add_RunTwice_LeavesTheSameEntries()
    {
        using var root = Registry.CurrentUser.CreateSubKey(_key);

        VsCodeContextMenu.Add(root, CodeExe);
        VsCodeContextMenu.Add(root, CodeExe);

        Assert.That(ReadDefault(root, "Software\\Classes\\*\\shell\\VSCode\\command"), Is.EqualTo($"\"{CodeExe}\" \"%1\""));
    }
    #endregion

    #region Private Methods
    // Reads the default value of a key under the root, or null when the key is missing.
    private static string? ReadDefault(RegistryKey root, string path)
    {
        using var key = root.OpenSubKey(path);
        return key?.GetValue(string.Empty) as string;
    }
    #endregion
}
