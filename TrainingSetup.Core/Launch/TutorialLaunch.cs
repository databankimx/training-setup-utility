#region Using Directives
using System.Diagnostics;
using TrainingSetup.Core.Models;
#endregion

namespace TrainingSetup.Core.Launch;

/// <summary>
/// A program to start, with its arguments and the folder it runs in.
/// </summary>
/// <param name="FileName">The program or document to start.</param>
/// <param name="Arguments">The arguments, one per item. Items with spaces are quoted when the program starts.</param>
/// <param name="WorkingDirectory">The folder the program runs in.</param>
public sealed record LaunchRequest(string FileName, IReadOnlyList<string> Arguments, string WorkingDirectory);

/// <summary>
/// Works out how to start a tutorial's IDE and lesson runner from the launch section of setup.json, and starts them.
/// </summary>
public static class TutorialLaunch
{
    #region Constants
    /// <summary>
    /// The IDE value for Visual Studio Code.
    /// </summary>
    public const string VsCode = "vscode";

    /// <summary>
    /// The IDE value for Visual Studio.
    /// </summary>
    public const string VisualStudio = "visualstudio";
    #endregion

    #region Public Methods
    /// <summary>
    /// Returns how to start the lesson runner, or null when the tutorial has none.
    /// </summary>
    /// <param name="launch">The launch section of setup.json.</param>
    /// <param name="repositoryFolder">The tutorial repository's folder.</param>
    /// <exception cref="InvalidOperationException">The launch kind is not supported, or a setting it needs is missing.</exception>
    public static LaunchRequest? RunnerRequest(LaunchSettings launch, string repositoryFolder)
    {
        var folder = Path.GetFullPath(Path.Combine(repositoryFolder, launch.Folder ?? "."));
        switch (launch.Kind)
        {
            case "none":
                return null;

            case "electron":
                // npm installs the Electron program in the folder that the app runs from.
                var electron = Path.Combine(folder, "node_modules", "electron", "dist", "electron.exe");
                var entry = launch.Main is null ? "." : Path.GetFullPath(Path.Combine(repositoryFolder, launch.Main));
                return new LaunchRequest(electron, [entry], folder);

            case "exe":
                var program = Path.GetFullPath(Path.Combine(repositoryFolder, RequireValue(launch.File, "file")));
                var programFolder = launch.Folder is null ? Path.GetDirectoryName(program)! : folder;
                return new LaunchRequest(program, [], programFolder);

            case "command":
                var command = RequireValue(launch.Exe, "exe");
                var commandProgram = command.Contains('\\') || command.Contains('/')
                    ? Path.GetFullPath(Path.Combine(repositoryFolder, command))
                    : command;
                return new LaunchRequest(commandProgram, launch.Args, folder);

            default:
                throw new InvalidOperationException($"The launch kind '{launch.Kind}' is not supported by this app yet.");
        }
    }

    /// <summary>
    /// Returns how to open the tutorial in its IDE, or null when the tutorial has none. Visual Studio is started through its
    /// devenv.exe with the solution, so the file association for .sln files is not needed.
    /// </summary>
    /// <param name="launch">The launch section of setup.json.</param>
    /// <param name="repositoryFolder">The tutorial repository's folder.</param>
    /// <param name="devenvPath">The path to devenv.exe, from <see cref="FindDevenv"/>. Needed only for Visual Studio.</param>
    /// <exception cref="InvalidOperationException">Visual Studio is chosen but the tutorial names no solution, or devenv.exe is not found.</exception>
    public static LaunchRequest? IdeRequest(LaunchSettings launch, string repositoryFolder, string? devenvPath)
    {
        switch (launch.Ide)
        {
            case VsCode:
                return new LaunchRequest("code", [repositoryFolder], repositoryFolder);

            case VisualStudio:
                var solution = Path.GetFullPath(Path.Combine(repositoryFolder, RequireValue(launch.Solution, "solution")));
                if (devenvPath is null)
                {
                    throw new InvalidOperationException("Visual Studio could not be found. Check that it is installed.");
                }

                return new LaunchRequest(devenvPath, [solution], repositoryFolder);

            default:
                return null;
        }
    }

    /// <summary>
    /// Finds devenv.exe for the newest Visual Studio installed, using vswhere. Returns null when there is none.
    /// </summary>
    public static string? FindDevenv()
    {
        var vswhere = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            "Microsoft Visual Studio",
            "Installer",
            "vswhere.exe");
        if (!File.Exists(vswhere))
        {
            return null;
        }

        var startInfo = new ProcessStartInfo(vswhere)
        {
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add("-latest");
        startInfo.ArgumentList.Add("-products");
        startInfo.ArgumentList.Add("*");
        startInfo.ArgumentList.Add("-property");
        startInfo.ArgumentList.Add("productPath");

        using var process = Process.Start(startInfo);
        if (process is null)
        {
            return null;
        }

        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        var path = output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
        return process.ExitCode == 0 && path is not null && File.Exists(path) ? path : null;
    }

    /// <summary>
    /// Starts the program the way a double-click would. It does not wait for the program to finish.
    /// </summary>
    /// <param name="request">What to start.</param>
    /// <exception cref="FileNotFoundException">The program is a full path and the file is missing.</exception>
    public static void Start(LaunchRequest request)
    {
        if (Path.IsPathRooted(request.FileName) && !File.Exists(request.FileName))
        {
            throw new FileNotFoundException($"{request.FileName} is missing.", request.FileName);
        }

        // Shell execution starts .bat, .cmd and document files the way Explorer does, and finds programs on the PATH.
        var startInfo = new ProcessStartInfo
        {
            FileName = request.FileName,
            Arguments = string.Join(" ", request.Arguments.Select(QuoteArgument)),
            WorkingDirectory = request.WorkingDirectory,
            UseShellExecute = true,
        };
        Process.Start(startInfo)?.Dispose();
    }
    #endregion

    #region Private Methods
    private static string QuoteArgument(string argument) =>
        argument.Length > 0 && !argument.Any(character => char.IsWhiteSpace(character) || character == '"')
            ? argument
            : "\"" + argument.Replace("\"", "\\\"") + "\"";

    private static string RequireValue(string? value, string setting) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException($"The launch section of setup.json has no '{setting}' setting.")
            : value;
    #endregion
}
