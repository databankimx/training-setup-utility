#region Using Directives
using Microsoft.Win32;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using Databank.Models;
using TrainingSetup.Core.Caching;
using TrainingSetup.Core.GitHub;
using TrainingSetup.Core.Preflight;
#endregion

namespace TrainingSetup.App;

/// <summary>
/// The main window of the tutorial setup utility. It shows the list of tutorials, and the base directory and branch for the chosen one.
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
    #endregion

    #region Fields
    // The HTTP client for GitHub requests. It is shared, because each client holds its own connections.
    private static readonly HttpClient GitHubHttp = CreateHttpClient();

    // Reads branch names from GitHub.
    private readonly GitHubClient _github;

    // Loads the tutorial list from the saved copy or from GitHub.
    private readonly TutorialListService _tutorials;

    // Whether the theme toggle has been set to the Windows setting. Until then, its change events are ignored.
    private bool _themeReady;
    #endregion

    #region Constructors
    /// <summary>
    /// Initializes a new instance of the <see cref="MainWindow"/> class.
    /// </summary>
    public MainWindow()
    {
        InitializeComponent();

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

    // Shows the warning when the chosen branch is not main.
    private void BranchComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateBranchWarning();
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
        BranchComboBox.ItemsSource = null;
        BranchComboBox.IsEnabled = false;
        UpdateBranchWarning();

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

        ValidationText.Text = string.Join(Environment.NewLine, report.Errors.Concat(report.Warnings));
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
