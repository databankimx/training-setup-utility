#region Using Directives
using Microsoft.Win32;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using Databank.Extensions;
using Databank.Models;
using TrainingSetup.Core.Caching;
using TrainingSetup.Core.Errors;
using TrainingSetup.Core.Git;
using TrainingSetup.Core.GitHub;
using TrainingSetup.Core.Logging;
using TrainingSetup.Core.Preflight;
using TrainingSetup.Core.Processes;
using TrainingSetup.Core.Winget;
#endregion

namespace TrainingSetup.App;

/// <summary>
/// The main window of the tutorial setup utility. It shows the list of tutorials, the base directory and branch for the chosen one,
/// and runs the setup for it.
/// </summary>
public partial class MainWindow : Window
{
    #region Constants
    // The organization whose public repositories are listed as tutorials.
    private const string Organization = "databankimx";

    // The Windows setting for app themes. AppsUseLightTheme is 1 when the light theme is set.
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    // The machine setting for Windows long paths. LongPathsEnabled is 1 when long paths are allowed.
    private const string LongPathsKey = @"SYSTEM\CurrentControlSet\Control\FileSystem";

    // The branch that is used without a warning.
    private const string MainBranch = "main";

    // The base directory the learner starts with.
    private const string DefaultBaseDirectory = @"C:\Development\training";

    // The free space the base directory's drive needs. This is a placeholder until the real requirement is confirmed.
    private const long RequiredFreeBytes = 5L * 1024 * 1024 * 1024;

    // The folder inside the base directory that holds the log file of each run.
    private const string LogsFolderName = "logs";

    // The logging settings file, copied next to the app on every build.
    private const string LoggingSettingsFileName = "serilog.json";

    // The address that tutorial repositories are cloned from. The owner and name are added to it.
    private const string RepositoryHost = "https://github.com/";
    #endregion

    #region Fields
    // The HTTP client for GitHub requests. It is shared, because each client holds its own connections.
    private static readonly HttpClient GitHubHttp = CreateHttpClient();

    // Reads branch names from GitHub.
    private readonly GitHubClient _github;

    // Loads the tutorial list from the saved copy or from GitHub.
    private readonly TutorialListService _tutorials;

    // Runs git. It is declared first, because the sync service below uses it.
    private readonly GitService _git = new(new ProcessRunner());

    // Syncs the tutorial folder with its branch on origin.
    private readonly RepositorySyncService _sync;

    // Whether the theme toggle has been set to the Windows setting. Until then, its change events are ignored.
    private bool _themeReady;

    // Whether the base directory passed its checks, so setup can start.
    private bool _baseDirectoryValid;

    // Whether a setup run is in progress. Only one run can start at a time.
    private bool _setupRunning;
    #endregion

    #region Constructors
    /// <summary>
    /// Initializes a new instance of the <see cref="MainWindow"/> class.
    /// </summary>
    public MainWindow()
    {
        InitializeComponent();

        _sync = new RepositorySyncService(_git);

        var cachePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TrainingSetup",
            "repositories.json");
        _github = new GitHubClient(GitHubHttp);
        _tutorials = new TutorialListService(_github, new RepositoryListCache(cachePath), Organization);

        ThemeToggle.IsChecked = IsWindowsLightTheme();
        _themeReady = true;

        // Wired here rather than in the XAML. The starting text is set during InitializeComponent, before the report labels exist.
        BaseDirectoryBox.TextChanged += BaseDirectoryBox_TextChanged;
        UpdateBaseDirectoryReport();
    }
    #endregion

    #region Event Handlers
    // Loads the list when the window opens, using the saved copy if it is fresh.
    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        await LoadListAsync(forceRefresh: false);
    }

    // Turns the light theme on when the toggle is checked.
    private void ThemeToggle_Checked(object sender, RoutedEventArgs e) => SetTheme(System.Windows.ThemeMode.Light);

    // Turns the dark theme on when the toggle is unchecked.
    private void ThemeToggle_Unchecked(object sender, RoutedEventArgs e) => SetTheme(System.Windows.ThemeMode.Dark);

    // Fetches the list from GitHub, even when a saved copy exists.
    private async void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        await LoadListAsync(forceRefresh: true);
    }

    // Loads the branches of the chosen tutorial.
    private async void TutorialsComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        await LoadBranchesAsync();
    }

    // Shows the warning when the chosen branch is not main, and enables setup once a branch is chosen.
    private void BranchComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateBranchWarning();
        UpdateSetupButton();
    }

    // Checks the base directory each time it changes.
    private void BaseDirectoryBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        UpdateBaseDirectoryReport();
    }

    // Lets the learner pick the base directory with a folder dialog.
    private void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Choose the base directory",
            InitialDirectory = BaseDirectoryBox.Text.Trim()
        };

        if (dialog.ShowDialog(this) == true)
        {
            BaseDirectoryBox.Text = dialog.FolderName;
        }
    }

    // Sets up the chosen tutorial on the chosen branch, with a log file and live output.
    private async void SetupButton_Click(object sender, RoutedEventArgs e)
    {
        var repository = (GitHubRepository)TutorialsComboBox.SelectedItem;
        var requested = (string)BranchComboBox.SelectedItem;
        var baseDirectory = BaseDirectoryBox.Text.Trim();
        var folder = Path.Combine(baseDirectory, repository.Name);
        var url = $"{RepositoryHost}{Organization}/{repository.Name}.git";

        _setupRunning = true;
        UpdateSetupButton();
        SetControlsEnabled(false);
        OutputBox.Clear();

        try
        {
            var logPath = SetupLog.Start(
                Path.Combine(AppContext.BaseDirectory, LoggingSettingsFileName),
                Path.Combine(baseDirectory, LogsFolderName),
                repository.Name,
                DateTimeOffset.Now,
                AppendOutput);
            StatusText.Text = $"Log file: {logPath}";

            $"Setting up {repository.Name} on branch '{requested}' in {folder}.".Info();
            await EnsureGitAsync();
            var used = await _sync.SyncAsync(
                url,
                requested,
                folder,
                repository.DefaultBranch,
                name => ConfirmDefaultBranch(requested, name));

            StatusText.Text = $"Set up {repository.Name} on branch '{used}' in {folder}.";
            $"Set up {repository.Name} on branch '{used}'.".Info();
        }
        catch (DatabankException ex)
        {
            ex.Message.Error();
            StatusText.Text = ex.Message;
        }
        finally
        {
            SetupLog.Stop();
            _setupRunning = false;
            SetControlsEnabled(true);
            UpdateSetupButton();
        }
    }
    #endregion

    #region Private Methods
    // Loads the tutorial list and shows it, or shows the reason it could not be loaded.
    private async Task LoadListAsync(bool forceRefresh)
    {
        RefreshButton.IsEnabled = false;
        StatusText.Text = "Loading the tutorial list...";

        try
        {
            var list = await _tutorials.LoadAsync(DateTimeOffset.Now, forceRefresh);
            TutorialsComboBox.ItemsSource = list.Repositories;
            StatusText.Text = list.FromCache
                ? $"Showing the list saved at {list.FetchedAt.LocalDateTime:g}. Click Refresh to update it."
                : $"Loaded {list.Repositories.Count} tutorials.";
        }
        catch (DatabankException ex)
        {
            StatusText.Text = ex.Message;
        }
        finally
        {
            RefreshButton.IsEnabled = true;
        }
    }

    // Loads the branches of the chosen tutorial, and selects its default branch. A slow answer for an earlier choice is ignored.
    private async Task LoadBranchesAsync()
    {
        var repository = TutorialsComboBox.SelectedItem as GitHubRepository;
        OutputBox.Clear();
        BranchComboBox.ItemsSource = null;
        BranchComboBox.IsEnabled = false;
        UpdateBranchWarning();
        UpdateSetupButton();

        if (repository is null)
        {
            return;
        }

        StatusText.Text = "Loading branches...";

        try
        {
            var branches = BranchFilter.Selectable(await _github.GetBranchNamesAsync(Organization, repository.Name));
            if (TutorialsComboBox.SelectedItem != repository)
            {
                return;
            }

            BranchComboBox.ItemsSource = branches;
            BranchComboBox.SelectedItem = branches.Contains(repository.DefaultBranch)
                ? repository.DefaultBranch
                : branches.FirstOrDefault();
            BranchComboBox.IsEnabled = branches.Count > 0;
            StatusText.Text = string.Empty;
        }
        catch (DatabankException ex)
        {
            StatusText.Text = ex.Message;
        }
    }

    // Shows a warning when the chosen branch is not main.
    private void UpdateBranchWarning()
    {
        var branch = BranchComboBox.SelectedItem as string;
        BranchWarningText.Text = branch is not null && branch != MainBranch
            ? $"Branch '{branch}' may contain untested code and lesson content. Choose '{MainBranch}' unless you are testing this branch."
            : string.Empty;
    }

    // Checks the base directory and shows its errors and warnings.
    private void UpdateBaseDirectoryReport()
    {
        var path = BaseDirectoryBox.Text.Trim();
        var drive = DriveFor(path);
        var report = BaseDirectoryChecker.Check(
            path,
            drive is { DriveType: DriveType.Fixed },
            FreeSpace(drive),
            RequiredFreeBytes,
            LongPathsEnabled());

        _baseDirectoryValid = report.IsValid;
        ValidationText.Text = string.Join(Environment.NewLine, report.Errors.Concat(report.Warnings));
        UpdateSetupButton();
    }

    // Enables setup only when a tutorial and a branch are chosen, the base directory is valid, and no run is in progress.
    private void UpdateSetupButton()
    {
        SetupButton.IsEnabled = !_setupRunning
            && _baseDirectoryValid
            && TutorialsComboBox.SelectedItem is GitHubRepository
            && BranchComboBox.SelectedItem is string;
    }

    // Enables or disables every control the learner can use. The branch list stays disabled while it has no branches.
    private void SetControlsEnabled(bool enabled)
    {
        TutorialsComboBox.IsEnabled = enabled;
        RefreshButton.IsEnabled = enabled;
        BrowseButton.IsEnabled = enabled;
        BaseDirectoryBox.IsEnabled = enabled;
        ThemeToggle.IsEnabled = enabled;
        BranchComboBox.IsEnabled = enabled && BranchComboBox.Items.Count > 0;
    }

    // Installs Git with winget when it is missing, then refreshes PATH so this process can find it.
    private async Task EnsureGitAsync()
    {
        if (await _git.IsInstalledAsync())
        {
            return;
        }

        "Git is not installed. Installing Git with winget.".Info();
        StatusText.Text = "Installing Git with winget...";
        await new WingetInstaller(new ProcessRunner()).InstallAsync("Git.Git", SetupErrorCode.GitInstallFailed);
        RefreshPath();

        if (!await _git.IsInstalledAsync())
        {
            throw SetupExceptionFactory.Create(
                SetupErrorCode.GitInstallFailed,
                "Git was installed, but it is not on PATH yet. Close and reopen the utility, then try again.");
        }

        "Git is installed.".Info();
    }

    // Adds the machine and user PATH to this process, so a program installed just now can be found.
    private static void RefreshPath()
    {
        var machine = Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.Machine);
        var user = Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.User);
        var path = string.Join(";", new[] { machine, user }.Where(part => !string.IsNullOrEmpty(part)));
        Environment.SetEnvironmentVariable("Path", path, EnvironmentVariableTarget.Process);
    }

    // Asks the learner whether to use the default branch when the chosen branch is not on origin.
    private Task<bool> ConfirmDefaultBranch(string requested, string defaultBranch)
    {
        var answer = MessageBox.Show(
            this,
            $"Branch '{requested}' was not found on origin. Use the default branch '{defaultBranch}' instead?",
            "Branch not found",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        return Task.FromResult(answer == MessageBoxResult.Yes);
    }

    // Adds one line to the output pane. Log messages can arrive from any thread, so the change is made on the window's thread.
    private void AppendOutput(string line)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            OutputBox.AppendText(line + Environment.NewLine);
            OutputBox.ScrollToEnd();
        }));
    }

    // Returns the drive that holds the path, or null when the path has no drive.
    private static DriveInfo? DriveFor(string path)
    {
        var root = Path.GetPathRoot(path);
        if (string.IsNullOrEmpty(root))
        {
            return null;
        }

        try
        {
            return new DriveInfo(root);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    // Returns the free space on a drive, or zero when the drive is not ready.
    private static long FreeSpace(DriveInfo? drive)
    {
        if (drive is null)
        {
            return 0;
        }

        try
        {
            return drive.AvailableFreeSpace;
        }
        catch (IOException)
        {
            return 0;
        }
    }

    // Reads the Windows long-path setting. True when long paths are allowed.
    private static bool LongPathsEnabled()
    {
        using var key = Registry.LocalMachine.OpenSubKey(LongPathsKey);
        return key?.GetValue("LongPathsEnabled") is int value && value == 1;
    }

    // Sets the window's theme. Ignored until the toggle has been set to the Windows setting.
    private void SetTheme(System.Windows.ThemeMode mode)
    {
        if (_themeReady)
        {
            ThemeMode = mode;
        }
    }

    // Reads the Windows app theme setting. True when the light theme is set.
    private static bool IsWindowsLightTheme()
    {
        using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
        return key?.GetValue("AppsUseLightTheme") is int value && value == 1;
    }

    // Creates the HTTP client with the headers GitHub expects.
    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("TrainingSetupUtility");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }
    #endregion
}
