#region Using Directives
using Microsoft.Win32;
#endregion

namespace TrainingSetup.Core.Integration;

/// <summary>
/// Adds "Open with Code" to the Explorer right-click menu for the current user. The entries are written under
/// HKEY_CURRENT_USER, so no administrator rights are needed, and they apply to this user only.
/// </summary>
public static class VsCodeContextMenu
{
    #region Constants
    // The label shown in the right-click menu. The ampersand makes the w the access key.
    private const string MenuLabel = "Open w&ith VS Code";
    #endregion

    #region Public Methods
    /// <summary>
    /// Finds Code.exe in the per-user install folder, or in Program Files.
    /// </summary>
    /// <returns>The full path to Code.exe, or <see langword="null"/> when VS Code is not installed.</returns>
    public static string? FindCodeExe()
    {
        var candidates = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Microsoft VS Code", "Code.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft VS Code", "Code.exe"),
        };

        return candidates.FirstOrDefault(File.Exists);
    }

    /// <summary>
    /// Writes the three right-click entries (files, folders, and the background of a folder) under the given root.
    /// </summary>
    /// <param name="root">The key the entries are written under, normally <see cref="Registry.CurrentUser"/>.</param>
    /// <param name="codeExe">The full path to Code.exe.</param>
    public static void Add(RegistryKey root, string codeExe)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentException.ThrowIfNullOrWhiteSpace(codeExe);

        // The argument is what Explorer passes to Code.exe: %1 for a file or folder, %V for the folder that is open.
        var entries = new (string Key, string Argument)[]
        {
            ("Software\\Classes\\*\\shell\\VSCode", "%1"),
            ("Software\\Classes\\Directory\\shell\\VSCode", "%1"),
            ("Software\\Classes\\Directory\\Background\\shell\\VSCode", "%V"),
        };

        foreach (var (key, argument) in entries)
        {
            using var shell = root.CreateSubKey(key);
            shell.SetValue(string.Empty, MenuLabel);
            shell.SetValue("Icon", $"\"{codeExe}\",0");

            using var command = root.CreateSubKey(key + "\\command");
            command.SetValue(string.Empty, $"\"{codeExe}\" \"{argument}\"");
        }
    }
    #endregion
}
