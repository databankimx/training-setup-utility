#region Using Directives
using Microsoft.Win32;
using System.IO;
using System.Net.Http;
using System.Windows;
using Databank.Models;
using TrainingSetup.Core.Caching;
using TrainingSetup.Core.GitHub;
#endregion

namespace TrainingSetup.App;

/// <summary>
/// The main window of the tutorial setup utility. It shows the list of tutorials.
/// </summary>
public partial class MainWindow : Window
{
    #region Constants
    // The organization whose public repositories are listed as tutorials.
    private const string Organization = "databankimx";

    // The Windows setting for app themes. AppsUseLightTheme is 1 when the light theme is set.
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    #endregion

    #region Fields
    // The HTTP client for GitHub requests. It is shared, because each client holds its own connections.
    private static readonly HttpClient GitHubHttp = CreateHttpClient();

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
        _tutorials = new TutorialListService(
            new GitHubClient(GitHubHttp),
            new RepositoryListCache(cachePath),
            Organization);

        ThemeToggle.IsChecked = IsWindowsLightTheme();
        _themeReady = true;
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
