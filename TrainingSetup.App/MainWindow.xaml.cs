#region Using Directives
using Microsoft.Win32;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Databank.Extensions;
using Databank.Models;
using TrainingSetup.Core.Caching;
using TrainingSetup.Core.Credentials;
using TrainingSetup.Core.Errors;
using TrainingSetup.Core.Git;
using TrainingSetup.Core.GitHub;
using TrainingSetup.Core.Installs;
using TrainingSetup.Core.Integration;
using TrainingSetup.Core.Launch;
using TrainingSetup.Core.Logging;
using TrainingSetup.Core.NuGet;
using TrainingSetup.Core.Models;
using TrainingSetup.Core.Parsing;
using TrainingSetup.Core.Preflight;
using TrainingSetup.Core.Processes;
using TrainingSetup.Core.Reporting;
using TrainingSetup.Core.Steps;
using TrainingSetup.Core.Winget;
#endregion

namespace TrainingSetup.App;

/// <summary>
/// The main window of the tutorial setup utility. It shows the list of tutorials, the base directory and branch for the chosen one,
/// and runs the setup for it. It also shows the progress of the run as it happens.
/// </summary>
public partial class MainWindow : Window, ISetupReporter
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

    // The tag of the Run tests checkbox. The install checkboxes are tagged with their install names.
    private const string RunTestsTag = "runTests";

    // The text shown when a run has finished.
    private const string DoneText = "Done - Select another tutorial or close.";

    // The colours of the output. They follow the scripts: stages in yellow, steps in grey, passing steps in green.
    private static readonly Brush StageBrush = Solid(0xD7, 0xA1, 0x00);
    private static readonly Brush StepBrush = Solid(0x9A, 0x9A, 0x9A);
    private static readonly Brush OkBrush = Solid(0x3F, 0xA3, 0x4D);
    private static readonly Brush DetailBrush = Solid(0x7A, 0x7A, 0x7A);
    private static readonly Brush WarningBrush = Solid(0xD7, 0xA1, 0x00);
    private static readonly Brush FailBrush = Solid(0xD9, 0x53, 0x4F);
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

    // Runs the VS Code extension installs of the chosen tutorial, as the standard user.
    private readonly InstallRunner _installRunner = new(new ProcessRunner());

    // Syncs the tutorial folder with its branch on origin.
    private readonly RepositorySyncService _sync;

    // The problems and warnings of the current run, shown in the summary at the end.
    private readonly List<(string Text, Brush Color)> _problems = new();

    // Whether the theme toggle has been set to the Windows setting. Until then, its change events are ignored.
    private bool _themeReady;

    // The setup.json of the chosen branch, or null when it is missing or invalid. Setup needs it.
    private SetupConfig? _config;

    // Whether the base directory passed its checks, so setup can start.
    private bool _baseDirectoryValid;

    // Whether the Git name and email are valid, so setup can start.
    private bool _identityValid;

    // Whether a setup run is in progress. Only one run can start at a time.
    private bool _setupRunning;

    // Whether the tutorial has an IDE or a lesson runner that setup can start. Read from its setup.json.
    private bool _hasIdeLaunch;
    private bool _hasRunnerLaunch;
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

        GitNameBox.TextChanged += GitIdentityBox_TextChanged;
        GitEmailBox.TextChanged += GitIdentityBox_TextChanged;

        ThemeToggle.IsChecked = IsWindowsLightTheme();
        _themeReady = true;

        // Wired here rather than in the XAML. The starting text is set during InitializeComponent, before the report labels exist.
        BaseDirectoryBox.TextChanged += BaseDirectoryBox_TextChanged;
        UpdateBaseDirectoryReport();
    }
    #endregion

    #region Public Methods
    /// <summary>
    /// Starts a stage of the run. The title is shown as a heading in the output.
    /// </summary>
    /// <param name="title">The stage title.</param>
    public void Stage(string title)
    {
        if (OnUiThread(() => Stage(title)))
        {
            return;
        }

        title.Info();
        Render(string.Empty, StepBrush);
        Render(title, StageBrush);
    }

    /// <summary>
    /// Shows a step that is starting.
    /// </summary>
    /// <param name="text">What the step is doing.</param>
    public void Step(string text)
    {
        if (OnUiThread(() => Step(text)))
        {
            return;
        }

        text.Info();
        Render("   " + text + " ...", StepBrush);
    }

    /// <summary>
    /// Shows a detail line. It appears only when Verbose is checked. It is always written to the log file.
    /// </summary>
    /// <param name="text">The detail line.</param>
    public void Detail(string text)
    {
        if (OnUiThread(() => Detail(text)))
        {
            return;
        }

        text.Info();
        if (VerboseCheckBox.IsChecked == true)
        {
            Render("      " + text, DetailBrush);
        }
    }

    /// <summary>
    /// Shows the result of a step. Failures and warnings are kept for the summary at the end of the run.
    /// </summary>
    /// <param name="name">The name of the step.</param>
    /// <param name="status">The result: ok, skipped, warning, or failed.</param>
    /// <param name="detail">More about the result. May be empty.</param>
    public void Outcome(string name, string status, string detail)
    {
        if (OnUiThread(() => Outcome(name, status, detail)))
        {
            return;
        }

        var line = $"{name}: {status} {detail}".TrimEnd();
        line.Info();

        if (status == "failed")
        {
            _problems.Add(("   " + line, FailBrush));
        }
        else if (status == "warning")
        {
            _problems.Add(("   " + line, WarningBrush));
        }
        else
        {
            Render("   " + line, status == "skipped" ? DetailBrush : OkBrush);
        }
    }
    #endregion

    #region Event Handlers
    // Opens the Environment Setup menu above its button.
    private void EnvironmentButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = EnvironmentButton.ContextMenu;
        menu.PlacementTarget = EnvironmentButton;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Top;
        menu.IsOpen = true;
    }

    // Saves the NuGet feed's token as a user variable, then adds the DataBank feeds to the NuGet.Config in AppData that reads it.
    private void NuGetFeedMenu_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new TokenWindow(
            "NuGet feed",
            "Enter the personal access token for the DataBank GitHub Enterprise NuGet feed. It is saved as the user environment variable "
            + NuGetConfigWriter.PatVariable + ", and your NuGet.Config is set up to read it.")
        {
            Owner = this,
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            UserSettings.SetUserVariable(NuGetConfigWriter.PatVariable, dialog.Secret);
            NuGetConfigWriter.EnsureDataBankFeeds(NuGetConfigWriter.DefaultPath);
            StatusText.Text = "The NuGet feed is set up. Open a new terminal, or restart VS Code, so it sees " + NuGetConfigWriter.PatVariable + ".";
        }
        catch (Exception ex)
        {
            StatusText.Text = "The NuGet feed could not be set up: " + ex.Message;
        }
    }

    // Saves the GitHub training token as a user variable, where training-python reads it.
    private void GitHubTokenMenu_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new TokenWindow(
            "GitHub training token",
            "Enter your GitHub personal access token for the training tutorials. It is saved as the user environment variable "
            + UserSettings.GitHubTrainingToken + ".")
        {
            Owner = this,
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            UserSettings.SetUserVariable(UserSettings.GitHubTrainingToken, dialog.Secret);
            StatusText.Text = "The GitHub training token is saved. Open a new terminal, or restart VS Code, so it sees " + UserSettings.GitHubTrainingToken + ".";
        }
        catch (Exception ex)
        {
            StatusText.Text = "The GitHub training token could not be saved: " + ex.Message;
        }
    }

    // Loads the list when the window opens, using the saved copy if it is fresh.
    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        await LoadListAsync(forceRefresh: false);
        await PrefillGitIdentityAsync();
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
    private async void BranchComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateBranchWarning();
        UpdateSetupButton();
        await LoadSetupAsync();
    }

    // Limits the controls to 60% of the window height, so the output keeps room. Longer controls scroll.
    private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        ControlsScroll.MaxHeight = System.Math.Max(200, ActualHeight * 0.6);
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

    // Sets up the chosen tutorial on the chosen branch, with a log file, colored progress, and a summary.
    private async void SetupButton_Click(object sender, RoutedEventArgs e)
    {
        var repository = (GitHubRepository)TutorialsComboBox.SelectedItem;
        var requested = (string)BranchComboBox.SelectedItem;
        var baseDirectory = BaseDirectoryBox.Text.Trim();
        var folder = Path.Combine(baseDirectory, repository.Name);
        var url = $"{RepositoryHost}{Organization}/{repository.Name}.git";
        string? logPath = null;

        _setupRunning = true;
        _problems.Clear();
        UpdateSetupButton();
        SetControlsEnabled(false);
        OutputBox.Document.Blocks.Clear();
        StatusText.Text = "Setting up...";

        try
        {
            if (!Directory.Exists(baseDirectory))
            {
                if (!ConfirmCreateBaseDirectory(baseDirectory))
                {
                    throw SetupExceptionFactory.Create(
                        SetupErrorCode.BaseDirectoryInvalid,
                        $"The base directory {baseDirectory} does not exist, and it was not created.");
                }

                Directory.CreateDirectory(baseDirectory);
            }

            logPath = SetupLog.Start(
                Path.Combine(AppContext.BaseDirectory, LoggingSettingsFileName),
                Path.Combine(baseDirectory, LogsFolderName),
                repository.Name,
                DateTimeOffset.Now);
            $"Setting up {repository.Name} on branch '{requested}' in {folder}.".Info();

            Stage("Preflight");
            var preflightFailures = await new PreflightService(new ProcessRunner()).RunAsync(baseDirectory, this);
            if (preflightFailures.Count > 0)
            {
                throw SetupExceptionFactory.Create(
                    preflightFailures[0].Code,
                    string.Join(" ", preflightFailures.Select(failure => failure.Message)));
            }

            Stage("Git");
            await EnsureGitAsync();

            Stage("Repository");
            Detail($"Installs selected: {string.Join(", ", SelectedInstalls())}");
            Detail($"Run tests: {RunTestsSelected()}");
            var used = await _sync.SyncAsync(
                url,
                requested,
                folder,
                repository.DefaultBranch,
                name => ConfirmDefaultBranch(requested, name),
                this);

            Stage("Git identity");
            await _git.SetLocalIdentityAsync(folder, GitNameBox.Text, GitEmailBox.Text);

            Stage("Verify");
            await _git.VerifyCheckoutAsync(folder, used);
            if (!File.Exists(Path.Combine(folder, "setup.json")))
            {
                throw SetupExceptionFactory.Create(
                    SetupErrorCode.RepositoryStateConflict,
                    "setup.json is missing from the tutorial folder.");
            }

            var selected = SelectedInstalls();
            if (selected.Count > 0)
            {
                Stage("Installs");
                var reportPath = Path.Combine(baseDirectory, LogsFolderName, $"install-{DateTimeOffset.Now:yyyyMMdd-HHmmss}.jsonl");
                Directory.CreateDirectory(Path.GetDirectoryName(reportPath)!);

                // The winget installs run in an elevated copy of the app. Its progress is replayed here as it happens.
                var (fileName, leadingArguments) = ElevatedInstallLauncher.CurrentProgram();
                var exitCode = await ElevatedInstallLauncher.RunAsync(
                    fileName,
                    leadingArguments,
                    Path.Combine(folder, "setup.json"),
                    reportPath,
                    selected,
                    this);
                if (exitCode != 0)
                {
                    throw SetupExceptionFactory.Create(SetupErrorCode.InstallFailed, "One or more installs failed. See the lines above.");
                }

                Stage("Extensions");
                var extensions = InstallPlanner.Plan(_config!)
                    .Where(item => selected.Contains(item.Name))
                    .SelectMany(item => item.Extensions)
                    .ToList();
                if (extensions.Count > 0)
                {
                    await _installRunner.InstallExtensionsAsync(extensions, this);
                }

                if (selected.Contains("vscode"))
                {
                    InstallVsCodeContextMenu();
                }

                if (selected.Contains("msys2"))
                {
                    AddMsys2ToUserPath();
                }
            }

            // The steps build and configure the tutorial. A step runs only when every install it requires was selected and is supported.
            if (_config!.Steps.Count > 0)
            {
                Stage("Steps");
                var satisfied = InstallPlanner.Plan(_config)
                    .Where(item => selected.Contains(item.Name) && item.Kind != InstallKind.Unsupported)
                    .Select(item => item.Name)
                    .ToList();

                var stepFailures = await new StepRunner(new ProcessRunner()).RunAsync(_config.Steps, folder, satisfied, this, runTests: RunTestsSelected());
                if (stepFailures.Count > 0)
                {
                    throw SetupExceptionFactory.Create(SetupErrorCode.StepFailed, "One or more steps failed. See the lines above.");
                }
            }

            if (LaunchIdeCheckBox.IsChecked == true || LaunchRunnerCheckBox.IsChecked == true)
            {
                Stage("Launch");
                // Installs and the MSYS2 PATH change are in the user PATH now. Refresh this process so the launched IDE and runner inherit them.
                RefreshPath();
                LaunchTutorial(folder);
            }

            Outcome("Repository", "ok", $"branch '{used}' in {folder}");
        }
        catch (DatabankException ex)
        {
            ex.Message.Error();
            Outcome("Setup", "failed", ex.Message);
        }
        catch (Exception ex)
        {
            // Anything else is logged in full and shown as a failed setup, so the window stays open.
            ex.ToString().Error();
            Outcome("Setup", "failed", $"Unexpected error: {ex.Message}");
        }
        finally
        {
            ShowSummary(logPath);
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
        OutputBox.Document.Blocks.Clear();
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
            if (!ReferenceEquals(TutorialsComboBox.SelectedItem, repository))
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

    // Reads the setup.json of the chosen branch and shows its options. A missing or invalid file makes the branch unavailable.
    private async Task LoadSetupAsync()
    {
        var repository = TutorialsComboBox.SelectedItem as GitHubRepository;
        var branch = BranchComboBox.SelectedItem as string;
        _config = null;
        ShowLaunchOptions(null);
        OptionsPanel.Children.Clear();
        OptionsExpander.Visibility = Visibility.Collapsed;
        UpdateSetupButton();

        if (repository is null || branch is null)
        {
            return;
        }

        StatusText.Text = "Loading setup.json...";

        try
        {
            var text = await _github.GetSetupJsonAsync(Organization, repository.Name, branch);
            if (!IsStillSelected(repository, branch))
            {
                return;
            }

            _config = SetupConfigParser.Parse(text);
            ShowOptions(_config);
            ShowLaunchOptions(_config);
            StatusText.Text = string.Empty;
        }
        catch (DatabankException ex)
        {
            if (IsStillSelected(repository, branch))
            {
                StatusText.Text = $"Branch '{branch}' is not available: {ex.Message}";
            }
        }

        UpdateSetupButton();
    }

    // True when the repository and branch are still the ones the learner has chosen.
    private bool IsStillSelected(GitHubRepository repository, string branch) =>
        ReferenceEquals(TutorialsComboBox.SelectedItem, repository) && BranchComboBox.SelectedItem as string == branch;

    // Shows the label, one checkbox per install, and a Run tests checkbox. Required installs are ticked and locked.
    private void ShowOptions(SetupConfig config)
    {
        OptionsPanel.Children.Clear();
        OptionsExpander.Visibility = Visibility.Visible;
        OptionsExpander.IsExpanded = false;
        foreach (var (name, settings) in config.Installs.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
        {
            OptionsPanel.Children.Add(InstallBox(name, settings));
        }

        OptionsPanel.Children.Add(OptionBox("Run tests", config.RunTests, RunTestsTag));
    }

    // Creates one install checkbox, with the install's description under its name. Required installs are ticked and locked.
    private static CheckBox InstallBox(string name, InstallSettings settings)
    {
        var content = new StackPanel();
        content.Children.Add(new TextBlock
        {
            Text = settings.Required ? $"{name} (required)" : name,
            FontWeight = FontWeights.SemiBold,
        });
        content.Children.Add(new TextBlock
        {
            Text = settings.Description,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 300,
            Opacity = 0.8,
        });

        var box = new CheckBox
        {
            Content = content,
            IsChecked = settings.Required || settings.Install,
            IsEnabled = !settings.Required,
            Tag = name,
            ToolTip = settings.Winget is null ? null : $"Winget package: {settings.Winget}",
            Margin = new Thickness(0, 0, 20, 10),
        };

        // Required installs are locked, but their winget package should still show on hover.
        ToolTipService.SetShowOnDisabled(box, true);
        return box;
    }

    // Creates one option checkbox.
    private static CheckBox OptionBox(string text, bool isChecked, string tag) =>
        new() { Content = text, IsChecked = isChecked, Tag = tag, Margin = new Thickness(0, 0, 20, 4) };

    // The names of the installs whose checkboxes are ticked.
    private IReadOnlyList<string> SelectedInstalls() =>
        OptionsPanel.Children.OfType<CheckBox>()
            .Where(box => box.IsChecked == true && (string)box.Tag != RunTestsTag)
            .Select(box => (string)box.Tag)
            .ToList();

    // True when the Run tests checkbox is ticked.
    private bool RunTestsSelected() =>
        OptionsPanel.Children.OfType<CheckBox>().Any(box => box.IsChecked == true && (string)box.Tag == RunTestsTag);

    // Installs Git with winget when it is missing, then refreshes PATH so this process can find it.
    private async Task EnsureGitAsync()
    {
        if (await _git.IsInstalledAsync())
        {
            Outcome("Git", "ok", "already installed");
            return;
        }

        Step("Installing Git with winget");
        await new WingetInstaller(new ProcessRunner()).InstallAsync("Git.Git", SetupErrorCode.GitInstallFailed);
        RefreshPath();

        if (!await _git.IsInstalledAsync())
        {
            throw SetupExceptionFactory.Create(
                SetupErrorCode.GitInstallFailed,
                "Git was installed, but it is not on PATH yet. Close and reopen the utility, then try again.");
        }

        Outcome("Git", "ok", "installed with winget");
    }

    // Adds "Open with Code" to the Explorer right-click menu for this user. It is written under HKEY_CURRENT_USER, so it runs as the standard user.
    private void InstallVsCodeContextMenu()
    {
        var codeExe = VsCodeContextMenu.FindCodeExe();
        if (codeExe is null)
        {
            Outcome("Open with Code", "warning", "Code.exe was not found, so the Open with Code menu entries were not added.");
            return;
        }

        try
        {
            VsCodeContextMenu.Add(Registry.CurrentUser, codeExe);
            Outcome("Open with Code", "ok", "added to the Explorer right-click menu for this user");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Outcome("Open with Code", "warning", "Couldn't add the Open with Code menu entries: " + ex.Message);
        }
    }

    // Adds MSYS2's compiler folder (ucrt64\bin) to the user PATH, so VS Code and its terminals can find gcc, cmake, and gdb. The old scripts did the same.
    // Programs that were already running keep their old PATH, so VS Code must be restarted after this.
    private void AddMsys2ToUserPath()
    {
        var root = _config!.Installs["msys2"].Root ?? @"C:\msys64";
        var folder = Path.Combine(root, "ucrt64", "bin");
        if (!Directory.Exists(folder))
        {
            Outcome("MSYS2 PATH", "warning", $"{folder} was not found, so it was not added to the PATH.");
            return;
        }

        var user = Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.User) ?? string.Empty;
        var entries = user.Split(';', StringSplitOptions.RemoveEmptyEntries).ToList();
        var wanted = folder.TrimEnd('\\');
        if (!entries.Any(entry => entry.TrimEnd('\\').Equals(wanted, StringComparison.OrdinalIgnoreCase)))
        {
            entries.Add(folder);
            Environment.SetEnvironmentVariable("Path", string.Join(";", entries), EnvironmentVariableTarget.User);
        }

        Outcome("MSYS2 PATH", "ok", $"{folder} is on the user PATH. Restart VS Code to pick it up.");
    }

    // Adds the machine and user PATH to this process, so a program installed just now can be found.
    private static void RefreshPath()
    {
        var machine = Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.Machine);
        var user = Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.User);
        var path = string.Join(";", new[] { machine, user }.Where(part => !string.IsNullOrEmpty(part)));
        Environment.SetEnvironmentVariable("Path", path, EnvironmentVariableTarget.Process);
    }

    // Shows the summary of the run: the problems and warnings, the log file, and the Done line.
    // Ticks the launch boxes that the tutorial can use. The lesson runner is ticked by default. A box is disabled when the tutorial has nothing to start.
    private void ShowLaunchOptions(SetupConfig? config)
    {
        var launch = config?.Launch ?? new LaunchSettings();
        _hasIdeLaunch = launch.Ide == TutorialLaunch.VsCode
            || (launch.Ide == TutorialLaunch.VisualStudio && launch.Solution is not null);
        _hasRunnerLaunch = launch.Kind != "none";

        LaunchIdeCheckBox.IsEnabled = _hasIdeLaunch;
        LaunchIdeCheckBox.IsChecked = false;
        LaunchRunnerCheckBox.IsEnabled = _hasRunnerLaunch;
        LaunchRunnerCheckBox.IsChecked = _hasRunnerLaunch;
    }

    // Starts the IDE and the lesson runner that the learner ticked. It runs only after the setup has succeeded. A launch that fails is a
    // warning in the summary, because the setup itself has finished.
    private void LaunchTutorial(string folder)
    {
        var launch = _config!.Launch ?? new LaunchSettings();
        if (LaunchIdeCheckBox.IsChecked == true)
        {
            StartLaunch("IDE", () => TutorialLaunch.IdeRequest(
                launch,
                folder,
                launch.Ide == TutorialLaunch.VisualStudio ? TutorialLaunch.FindDevenv() : null));
        }

        if (LaunchRunnerCheckBox.IsChecked == true)
        {
            StartLaunch("Lesson runner", () => TutorialLaunch.RunnerRequest(launch, folder));
        }
    }

    // Starts one program from its request. A problem is shown as a warning in the output.
    private void StartLaunch(string name, Func<LaunchRequest?> createRequest)
    {
        try
        {
            var request = createRequest();
            if (request is null)
            {
                Outcome(name, "skipped", "nothing to start for this tutorial.");
                return;
            }

            TutorialLaunch.Start(request);
            Outcome(name, "ok", $"started {Path.GetFileName(request.FileName)}.");
        }
        catch (Exception ex)
        {
            Outcome(name, "warning", $"could not start: {ex.Message}");
        }
    }

    private void ShowSummary(string? logPath)
    {
        Stage("Summary");
        if (_problems.Count == 0)
        {
            Render("   No problems.", OkBrush);
        }
        else
        {
            foreach (var (text, color) in _problems)
            {
                Render(text, color);
            }
        }

        if (logPath is not null)
        {
            Render("   Log file: " + logPath, DetailBrush);
        }

        Render(string.Empty, StepBrush);
        Render(DoneText, OkBrush);
        StatusText.Text = DoneText;
    }

    // The steps report from a background thread, because a program's output arrives there. WPF objects may only be used on the UI thread,
    // so when the call comes from another thread, it is run on the UI thread instead. Returns true when it was handed over.
    private bool OnUiThread(Action action)
    {
        if (Dispatcher.CheckAccess())
        {
            return false;
        }

        Dispatcher.Invoke(action);
        return true;
    }

    // Adds one coloured line to the output.
    private void Render(string text, Brush color)
    {
        OutputBox.Document.Blocks.Add(new Paragraph(new Run(text) { Foreground = color }) { Margin = new Thickness(0) });
        OutputBox.ScrollToEnd();
    }

    // Enables or disables every control the learner can use. The branch list stays disabled while it has no branches.
    private void SetControlsEnabled(bool enabled)
    {
        TutorialsComboBox.IsEnabled = enabled;
        RefreshButton.IsEnabled = enabled;
        BrowseButton.IsEnabled = enabled;
        BaseDirectoryBox.IsEnabled = enabled;
        ThemeToggle.IsEnabled = enabled;
        VerboseCheckBox.IsEnabled = enabled;
        OptionsExpander.IsEnabled = enabled;
        GitNameBox.IsEnabled = enabled;
        GitEmailBox.IsEnabled = enabled;
        OptionsPanel.IsEnabled = enabled;
        EnvironmentButton.IsEnabled = enabled;
        LaunchIdeCheckBox.IsEnabled = enabled && _hasIdeLaunch;
        LaunchRunnerCheckBox.IsEnabled = enabled && _hasRunnerLaunch;
        BranchComboBox.IsEnabled = enabled && BranchComboBox.Items.Count > 0;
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
            && BranchComboBox.SelectedItem is string
            && _config is not null
            && _identityValid;
    }

    // Fills the Git name and email from the learner's global Git settings, when Git is installed and the boxes are empty.
    private async Task PrefillGitIdentityAsync()
    {
        if (!await _git.IsInstalledAsync())
        {
            return;
        }

        var (name, email) = await _git.GetGlobalIdentityAsync();
        if (string.IsNullOrEmpty(GitNameBox.Text) && name is not null)
        {
            GitNameBox.Text = name;
        }

        if (string.IsNullOrEmpty(GitEmailBox.Text) && email is not null)
        {
            GitEmailBox.Text = email;
        }
    }

    // Checks the Git name and email each time either changes, and shows what is wrong with them.
    private void GitIdentityBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var problems = GitIdentityValidator.Validate(GitNameBox.Text, GitEmailBox.Text);
        _identityValid = problems.Count == 0;
        IdentityText.Text = string.Join(" ", problems);
        UpdateSetupButton();
    }

    // Asks the learner whether to create the base directory when it does not exist yet.
    private bool ConfirmCreateBaseDirectory(string path) =>
        MessageBox.Show(
            this,
            $"The base directory does not exist:\n\n{path}\n\nCreate it?",
            "Create folder",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question) == MessageBoxResult.Yes;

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

    // Creates a frozen solid brush from its red, green, and blue values.
    private static Brush Solid(byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
        brush.Freeze();
        return brush;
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
