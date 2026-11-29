#region Using Directives
using System.ComponentModel;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Databank.Models;
using TrainingSetup.Core.Errors;
using TrainingSetup.Core.Processes;
using TrainingSetup.Core.Reporting;
using TrainingSetup.Core.Winget;
#endregion

namespace TrainingSetup.Core.Installs;

/// <summary>
/// Runs the install pass: winget installs and MSYS2 installs (run elevated) and VS Code extensions (run as the standard user).
/// </summary>
public sealed class InstallRunner
{
    #region Constants
    // A plain MSYS2 package name, such as mingw-w64-ucrt-x86_64-gcc. The names are passed to bash, so nothing else is allowed.
    private static readonly Regex PackageName = new("^[a-z0-9][a-z0-9+._-]*$", RegexOptions.CultureInvariant);
    #endregion

    #region Fields
    // Runs code.
    private readonly IProcessRunner _runner;

    // Installs packages with winget.
    private readonly WingetInstaller _winget;

    // Installs and checks Visual Studio, the way the old setup script did.
    private readonly VisualStudioSetup _visualStudio;
    #endregion

    #region Constructors
    /// <summary>
    /// Initializes a new instance of the <see cref="InstallRunner"/> class.
    /// </summary>
    /// <param name="runner">Runs winget, bash, and code.</param>
    public InstallRunner(IProcessRunner runner)
    {
        ArgumentNullException.ThrowIfNull(runner);
        _runner = runner;
        _winget = new WingetInstaller(runner);
        _visualStudio = new VisualStudioSetup(runner, _winget);
    }
    #endregion

    #region Public Methods
    /// <summary>
    /// Installs each item in order. A failed install is reported, and the pass goes on with the next one.
    /// </summary>
    /// <param name="items">The items to install.</param>
    /// <param name="reporter">Receives the progress.</param>
    /// <param name="cancellationToken">Cancels the pass.</param>
    /// <returns>The failure messages. An empty list means every install succeeded.</returns>
    public async Task<IReadOnlyList<string>> RunAsync(
        IReadOnlyList<InstallItem> items,
        ISetupReporter reporter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(reporter);

        var failures = new List<string>();
        foreach (var item in items)
        {
            var name = item.DisplayName ?? item.Name;

            if (item.Kind == InstallKind.Unsupported)
            {
                reporter.Outcome(name, "warning", "not supported by this app yet. Install it by hand.");
                continue;
            }

            if (item.Kind == InstallKind.BuildTools)
            {
                // Build Tools can take a long time with no output, so the learner is told before the wait starts.
                reporter.Step($"Installing {name}, this can take a long time with no other output");
                try
                {
                    await _visualStudio.ConfirmBuildToolsAsync(item, reporter, cancellationToken);
                }
                catch (DatabankException ex)
                {
                    reporter.Outcome(name, "failed", ex.Message);
                    failures.Add(ex.Message);
                }

                RefreshPath();
                continue;
            }

            if (item.Kind == InstallKind.VisualStudio)
            {
                // Visual Studio installs can take a long time with no output, so the learner is told before the wait starts.
                reporter.Step($"Installing {name}, this can take a long time with no other output");
                try
                {
                    await _visualStudio.ConfirmAsync(item, reporter, cancellationToken);
                }
                catch (DatabankException ex)
                {
                    reporter.Outcome(name, "failed", ex.Message);
                    failures.Add(ex.Message);
                }

                RefreshPath();
                continue;
            }

            reporter.Step($"Installing {name}");
            try
            {
                var installedNow = item.Kind switch
                {
                    InstallKind.Msys2 => await InstallMsys2Async(item, reporter, cancellationToken),
                    InstallKind.Maven => await InstallMavenAsync(item, cancellationToken),
                    _ => await _winget.InstallAsync(item.WingetId!, SetupErrorCode.InstallFailed, cancellationToken),
                };

                reporter.Outcome(name, installedNow ? "ok" : "skipped", installedNow ? "installed" : "already installed");
            }
            catch (DatabankException ex)
            {
                reporter.Outcome(name, "failed", ex.Message);
                failures.Add(ex.Message);
            }

            RefreshPath();
        }

        return failures;
    }

    /// <summary>
    /// Installs VS Code extensions. A failed extension is a warning, as in the scripts.
    /// </summary>
    /// <param name="extensions">The extension IDs to install.</param>
    /// <param name="reporter">Receives the progress.</param>
    /// <param name="cancellationToken">Cancels the installs.</param>
    public async Task InstallExtensionsAsync(
        IReadOnlyList<string> extensions,
        ISetupReporter reporter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(extensions);
        ArgumentNullException.ThrowIfNull(reporter);

        // VS Code may have been installed during this run, so pick up the PATH that winget changed.
        RefreshPath();

        foreach (var extension in extensions)
        {
            reporter.Step($"Installing VS Code extension {extension}");
            try
            {
                var result = await _runner.RunAsync(
                    // code is a .cmd script, which a direct start cannot find, so the call goes through cmd.exe.
                    new ProcessRequest("cmd.exe", new[] { "/c", "code", "--install-extension", extension }),
                    null,
                    cancellationToken);

                if (result.ExitCode == 0)
                {
                    reporter.Outcome(extension, "ok", "installed");
                }
                else
                {
                    reporter.Outcome(extension, "warning", $"code exited with {result.ExitCode}. {result.Output.Trim()}");
                }
            }
            catch (Win32Exception)
            {
                reporter.Outcome(extension, "warning", "The VS Code command (code) was not found. Install the extension from VS Code.");
            }
        }
    }
    #endregion

    #region Private Methods
    // Installs MSYS2 with winget, then installs its packages with pacman inside its own bash.
    // pacman -Sy refreshes the package list first, because a fresh MSYS2 has none. Returns whether winget installed MSYS2 in this call.
    private async Task<bool> InstallMsys2Async(InstallItem item, ISetupReporter reporter, CancellationToken cancellationToken)
    {
        var installedNow = await _winget.InstallAsync(item.WingetId!, SetupErrorCode.InstallFailed, cancellationToken);

        var bash = Path.Combine(item.Root!, "usr", "bin", "bash.exe");
        if (!File.Exists(bash))
        {
            throw SetupExceptionFactory.Create(SetupErrorCode.InstallFailed, $"MSYS2 was not found at {item.Root}.");
        }

        var packages = item.Packages ?? [];
        if (packages.Count == 0)
        {
            return installedNow;
        }

        var invalid = packages.FirstOrDefault(package => !PackageName.IsMatch(package));
        if (invalid is not null)
        {
            throw SetupExceptionFactory.Create(SetupErrorCode.SetupJsonInvalid, $"'{invalid}' is not a valid MSYS2 package name.");
        }

        // pacman can take several minutes, so the learner is told up front, and its output is streamed as detail lines.
        reporter.Step("Installing MSYS2 packages, this can take several minutes");
        var gate = new object();
        var command = "pacman -Sy --needed --noconfirm " + string.Join(" ", packages);
        var result = await _runner.RunAsync(
            new ProcessRequest(bash, new[] { "-lc", command }),
            line =>
            {
                lock (gate)
                {
                    reporter.Detail(line);
                }
            },
            cancellationToken);

        if (result.ExitCode != 0)
        {
            throw SetupExceptionFactory.Create(
                SetupErrorCode.InstallFailed,
                $"pacman exited with {result.ExitCode} while installing the MSYS2 packages.");
        }

        return installedNow;
    }

    // Downloads Maven's archive, checks it against the SHA-1 file published beside it, and extracts it to the root folder, as the script did.
    // Returns whether this call installed it. Nothing is extracted unless the check passes.
    private static async Task<bool> InstallMavenAsync(InstallItem item, CancellationToken cancellationToken)
    {
        var root = item.Root ?? @"C:\Tools";
        if (Directory.Exists(root) && Directory.GetDirectories(root, "apache-maven-*").Any(folder => File.Exists(Path.Combine(folder, "bin", "mvn.cmd"))))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(item.Url))
        {
            throw SetupExceptionFactory.Create(SetupErrorCode.SetupJsonInvalid, "setup.json has no url for maven.");
        }

        Directory.CreateDirectory(root);
        var zip = Path.Combine(Path.GetTempPath(), $"maven-{Guid.NewGuid():N}.zip");
        try
        {
            using var http = new HttpClient();
            await using (var download = await http.GetStreamAsync(item.Url, cancellationToken))
            await using (var file = File.Create(zip))
            {
                await download.CopyToAsync(file, cancellationToken);
            }

            var expected = (await http.GetStringAsync(item.Url + ".sha1", cancellationToken)).Trim();
            var actual = Convert.ToHexString(SHA1.HashData(await File.ReadAllBytesAsync(zip, cancellationToken)));
            if (!expected.StartsWith(actual, StringComparison.OrdinalIgnoreCase))
            {
                throw SetupExceptionFactory.Create(SetupErrorCode.InstallFailed, "The Maven download failed its SHA-1 check. Nothing was installed.");
            }

            ZipFile.ExtractToDirectory(zip, root, overwriteFiles: true);
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            throw SetupExceptionFactory.Create(SetupErrorCode.InstallFailed, $"Maven couldn't be downloaded or extracted to {root}: {ex.Message}", ex);
        }
        finally
        {
            if (File.Exists(zip))
            {
                File.Delete(zip);
            }
        }
    }

    // Rebuilds PATH from the machine and user values, so programs installed during this run can be found.
    private static void RefreshPath()
    {
        var machine = Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.Machine);
        var user = Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.User);
        Environment.SetEnvironmentVariable("Path", string.Join(";", new[] { machine, user }.Where(part => !string.IsNullOrEmpty(part))));
    }
    #endregion
}
