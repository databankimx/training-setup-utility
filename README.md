# training-setup-utility
Tutorial Setup Utility (UI Version of setup.ps1)

## Code files

Each file, grouped by project and folder, with its purpose.

### TrainingSetup.App

The WPF desktop application. Learners run this project.

* **App.xaml**: The application definition. It has no startup window in the XAML. `OnStartup` creates `MainWindow` itself, or runs the headless install pass when started with `--install`. It sets `ThemeMode` to `System`, so the app is dark or light to match the Windows setting.
* **App.xaml.cs**: The code-behind for `App`. It holds a named mutex, `Local\DataBankIMX.TrainingSetupUtility`, so a second copy shows a message and closes instead of opening. The mutex is released when the app exits. When started with `--install` (the elevated install pass), it skips the mutex and the window, and runs `InstallMode` instead.
* **InstallMode.cs**: The headless install pass, run by the elevated copy of the app. It reads the tutorial's `setup.json`, runs the installs named on the command line with `InstallRunner`, and writes its progress to the report file through `FileSetupReporter`. Exit code 0 means every install succeeded, 1 means one failed, and 2 means the pass could not run.
* **MainWindow.xaml**: The main window layout. It has the DataBank icon and heading, the theme toggle, the Refresh button, the tutorial drop-down, the base directory with a Browse button, the branch drop-down, the Set up tutorial button with a Verbose checkbox, a read-only colour output pane, and a status line. The drop-down shows each tutorial's repository name, sorted alphabetically. The base directory starts as `C:\Development\training`, and its checks are shown under it. The branch drop-down selects the repository's default branch, and a branch other than `main` shows a warning. The theme toggle is a pill switch, with a moon on the left for dark and a sun on the right for light, the same as the lesson runner's.
* **MainWindow.xaml.cs**: The code-behind for `MainWindow`. It shows the tutorial list, loads it when the window opens, and refreshes it from GitHub when the learner clicks Refresh. It sets the theme toggle to match the Windows app theme (`AppsUseLightTheme` under `HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize`), and switches the window's `ThemeMode` when the learner flips the toggle. The toggle is set before its events are handled, so the Windows setting is not overridden on startup. When a tutorial is chosen, it loads that repository's branches, offering only `main` and `dev`, and selects the default one. It checks the base directory with `BaseDirectoryChecker`, using the drive's type and free space and the Windows long-path setting, and shows each error and warning. Required free space is a placeholder of 5 GB until the real figure is confirmed. The Git name and email are prefilled from the global Git settings, and are written to the repository after it is set up, followed by the checkout check and the `setup.json` check. If the base directory does not exist, the run asks before creating it, and refuses if the learner says no. Answers for a tutorial that is no longer selected are ignored. The Set up tutorial button is enabled only when a tutorial and a branch are chosen and the base directory is valid. While a run is in progress every control is disabled. Choosing another tutorial clears the output. The output follows the scripts: stage titles in gold, steps in grey, passing steps in green, skipped steps in dark grey, and failures and warnings held for a summary at the end. The summary ends with the Done line, `Done - Select another tutorial or close.` The Verbose checkbox shows the detail lines, which are always written to the log file. It starts a log file in `<base>\logs` with `SetupLog`. The output pane gets its messages from the reporter, not from the log. If `git --version` does not run, it installs `Git.Git` with winget through `WingetInstaller`, then adds the machine and user PATH to the process, so the new Git can be found. It then syncs the folder `<base>\<repository>` from `https://github.com/databankimx/<repository>.git` with `RepositorySyncService`, which reports its steps to the window through `ISetupReporter`. When the branch is missing, it asks whether to use the default branch. The log is stopped when the run ends. When installs are selected, the run starts the install pass in an elevated copy of the app (`ElevatedInstallLauncher`, with `runas`). The copy writes its progress to `<base>\logs\install-<yyyyMMdd-HHmmss>.jsonl`, and the window replays it as it happens. A refused elevation prompt stops the run with `ElevationDenied`, and a failed install stops it with `InstallFailed`. The VS Code extensions of the selected installs are then installed as the standard user, so they go into the learner's own profile. When VS Code is selected, the Open with Code entries are then added to the Explorer right-click menu, through `VsCodeContextMenu`, reported as an outcome. The entries are written under HKEY_CURRENT_USER, so they belong to the learner, not the administrator account. After the installs, the steps run as the standard user, in order (see `StepRunner`). Only `command` and `write-file` steps run so far. Other step types are reported as warnings. If the run fails with an error that is not a setup error, the full error is written to the log and the run is shown as failed, so the window stays open. When Run tests is ticked, the summary shows a warning that running the tests is not built yet, until the test step is added. Only one run can start at a time.
* **Resources/AppIcon.ico**: The window and taskbar icon, the big D from the lesson runner. It is also the application icon in the executable.
* **serilog.json**: The logging settings for the app. It sets the minimum level and one File sink. Each setup run replaces that sink's path with its own log file, so the path here is only a placeholder. It is copied to the output folder on every build.

### TrainingSetup.Core

The logic with no user interface. It reads GitHub, validates `setup.json`, and models the data the app uses. It has no WPF references. Each folder is its own namespace, such as `TrainingSetup.Core.Models`.

#### Models

Namespace `TrainingSetup.Core.Models`. The shape of a `setup.json` file.

* **SetupConfig.cs**: The model for the root of a repository's `setup.json`. It holds the name, folder, clone URL, branch, and the installs, steps, and launch sections.
* **InstallSettings.cs**: The model for one entry in the `installs` section. It records whether the install is selected, its winget ID, any version pin, any extensions, and for MSYS2 its install root and packages.
* **SetupStep.cs**: The model for one entry in the `steps` section. Each of the ten step types uses its own fields: `npm` (`command`), `npm-run` (`script`, `runTests`), `command` (`exe`, `args`, `check`, `pathPrepend`), `python-venv` (`path`, `requirements`), `write-file` (`path`, `ifMissing`, `content`), `copy` (`source`, `dest`, `backup`), `verify-hashes` (`manifest`), `msbuild-restore` (`solution`), `dotnet-build` (`projects`), and `check-variable` (`variable`, `message`). The steps are read now, and they are run in a later part of the work.
* **LaunchSettings.cs**: The model for the `launch` section, which says which editor to open and what to start.

#### Parsing

Namespace `TrainingSetup.Core.Parsing`. Turns the text of a file into a validated model.

* **SetupConfigParser.cs**: Reads the text of a `setup.json` file. It checks the schema version (version 3 only) and that the required fields are present and do not contain template placeholders such as `<TUTORIAL>`. A failed check throws a `DatabankException` with the matching setup error code.

#### Errors

Namespace `TrainingSetup.Core.Errors`. How setup failures are reported.

* **SetupErrorCode.cs**: The list of specific reasons a setup can fail, such as `GitInstallFailed` or `ElevationDenied`. These codes are local to this utility, so they are not part of `Databank.Exceptions`.
* **SetupExceptionFactory.cs**: Builds the `DatabankException` used for every setup failure. It puts the error code into the message and into the exception's `Data` dictionary, so logs can show the exact failure.

#### GitHub

Namespace `TrainingSetup.Core.GitHub`. Everything that talks to GitHub, and the repository list built from it.

* **GitHubClient.cs**: Talks to GitHub. It lists an organization's public repositories across every page, lists branch names, and downloads `setup.json` from a branch. It turns a missing file, a rate limit, and a network failure into setup errors.
* **GitHubRepository.cs**: A small record with the repository fields the tutorial list needs: name, private, archived, template, and the default branch.
* **GitHubRepositoryDto.cs**: Reads one repository from a GitHub API list response and converts it to a `GitHubRepository`. It is internal, so only the Core project uses it.
* **GitHubBranchDto.cs**: Reads one branch name from a GitHub API branch list response. It is internal, for the same reason.
* **BranchFilter.cs**: Decides which branches the learner can choose. Only `main` and `dev` are offered, so feature and bot branches are left out. The match ignores letter case.
* **TutorialListService.cs**: Loads the tutorial list. It returns the saved copy while it is fresh, and otherwise fetches from GitHub and saves every repository. The filter runs on the way out, so changing it does not need a new fetch. The list is sorted by name, ignoring case. `TutorialList` is the result: the repositories, when they were fetched, and whether they came from the saved copy.
* **RepositoryFilter.cs**: Decides which repositories appear in the tutorial list. It keeps public, unarchived, non-template repositories whose names start with `training-`, and never lists this utility itself.

#### Caching

Namespace `TrainingSetup.Core.Caching`. Keeps the app usable offline and within GitHub's rate limit.

* **RepositoryListCache.cs**: Saves the repository list to a file with the time it was saved. It returns the list only while it is less than 24 hours old. A missing or unreadable file is treated as no cache. A list saved before default branches were stored is ignored, so it is fetched again.

#### Preflight

Namespace `TrainingSetup.Core.Preflight`. Checks the learner's choices before setup changes anything.

* **BaseDirectoryReport.cs**: The result of a base directory check. It holds errors, which stop setup, and warnings, which setup can continue past.
* **BaseDirectoryChecker.cs**: Checks the base directory. Errors cover a path that is not fully qualified, a drive that is not a local fixed disk, and too little free space. Warnings cover a long path with long paths disabled (over 150 characters), non-ASCII characters, and a path inside OneDrive.
* **PreflightService.cs**: Runs the checks that must pass before setup changes anything: `winget --version` runs, `https://github.com/` answers, and the base directory accepts a test file. A base directory that does not exist yet passes, because the run creates it. Each check reports its outcome to the window, and any failure stops the run with its error code.
* **PreflightFailure.cs**: One failed check, with its error code and the message for the learner.

#### Git

Namespace `TrainingSetup.Core.Git`. Git identity checks, the clone and update rules, and the commands that carry them out.

* **GitIdentityValidator.cs**: Checks the Git user name and email. The email check is deliberately simple, and returns a list of messages the window can show.
* **RepositoryState.cs**: A snapshot of a local tutorial repository: whether the folder exists, whether it is a Git repository, its origin URL, its branch, and whether it has uncommitted changes or local commits.
* **RepositorySyncAction.cs**: The three sync steps: clone, fast-forward, or switch branch.
* **RepositorySyncPlanner.cs**: Applies the clone and update rules to a `RepositoryState`. It returns the sync step, or throws a `RepositoryStateConflict` when the learner must fix the folder first, such as with uncommitted changes or a different origin.
* **GitService.cs**: Runs git through an `IProcessRunner`. It also reads the global Git name and email, writes them to the repository's local config, and checks that a checkout is at the tip of `origin/<branch>` with no uncommitted changes. It reads the state of a folder (the folder must be its own repository, not one inside another), clones, fetches, fast-forwards, and switches branches. Every call disables Git's password prompt. It also checks whether a branch exists on origin, with `git ls-remote`, and reports a missing branch as `BranchNotFound`. `IsInstalledAsync` runs `git --version` and reports whether git is present. A missing `git` is reported as `GitInstallFailed`.
* **RepositorySyncService.cs**: Syncs one tutorial folder. It checks that the branch exists on origin. If it does not, and the default branch exists, it asks the learner through a callback whether to use the default branch instead. If the learner declines, or there is no default branch to offer, it stops with `BranchNotFound`. Then it reads the local state, and fetches only after the planner confirms the folder is safe to change. Then it clones, fast-forwards, or switches branch, as the planner decides. It returns the branch it synced to.

#### Reporting

Namespace `TrainingSetup.Core.Reporting`. How a run reports its progress to the window.

* **ISetupReporter.cs**: The interface a setup run reports to. It has four calls: a stage title, a step that is starting, a detail line that only shows in verbose mode, and the outcome of a step (ok, skipped, warning, or failed). The window implements it, so the output and the log file get the same messages.
* **ReportLine.cs**: One line of a report, written as JSON: a stage, step, detail, or outcome. The elevated install pass writes these to a file, and the window reads them back.
* **FileSetupReporter.cs**: Writes the reporter's calls to a file, one JSON line each, appended and flushed after every line so another process sees progress as it happens.
* **ReportReplay.cs**: Reads the lines written since the last read and passes them to a reporter. It reads only complete lines, so a line still being written is left for the next read.

#### Integration

Namespace `TrainingSetup.Core.Integration`. Connects the app to the tools the learner has just installed.

* **VsCodeContextMenu.cs**: Adds "Open with Code" to the Explorer right-click menu for files, folders, and the background of a folder. It finds `Code.exe` in the per-user install folder or in Program Files. It writes the entries under `HKEY_CURRENT_USER`, so no administrator rights are needed and the entries apply to the current user only. Running it again leaves the same entries.

#### Steps

Namespace `TrainingSetup.Core.Steps`. Runs the steps section of a `setup.json`, in order, as the standard user.

* **StepRunner.cs**: Runs the steps. A step whose `requires` names an install that was not selected or is not supported is skipped with the reason. A `command` step runs its `exe` with its `args` in its `folder`, with its `pathPrepend` folders at the front of PATH, and is skipped when its `check` file already exists. Its output goes to the window as detail lines. A `write-file` step writes its `content` as formatted JSON, and with `ifMissing` leaves an existing file alone. Every path must stay inside the tutorial folder. Other step types are reported as warnings until their runners are added. A failed step is reported and the run goes on, and the run fails at the end.

#### Installs

Namespace `TrainingSetup.Core.Installs`. Turns the selected installs of a `setup.json` into the work of the install pass.

* **InstallKind.cs**: Whether an install is a winget install, an MSYS2 install (winget, then pacman packages), or unsupported by the app yet.
* **InstallItem.cs**: One install ready to run: its name, kind, winget ID, VS Code extensions, MSYS2 root and packages, and the product name shown to the learner.
* **InstallPlanner.cs**: Picks the installs that are selected or required, in name order, and gives each its winget ID. An install with no winget ID uses a known ID for its name (`vcRuntime` maps to `Microsoft.VCRedist.2015+.x64`, and `msys2` to `MSYS2.MSYS2`), or is marked unsupported. An install with a `root` is planned as MSYS2.
* **InstallRunner.cs**: Runs the installs in order, reporting each as `ok installed` when this run installed it, or `skipped already installed` when it was already there. A failed install is reported and the pass goes on. Unsupported installs are reported as warnings. An MSYS2 install installs MSYS2 with winget, then checks that `usr\bin\bash.exe` exists under its root, then runs `pacman -Sy --needed --noconfirm` with the listed packages inside that bash. `-Sy` refreshes the package list, because a fresh MSYS2 has none. A step line says the packages can take several minutes, and pacman's output is streamed to the window as detail lines, which show with Verbose. Each package name must be plain lowercase letters, digits, and the characters `+._-`, because the names are passed to bash. It also installs VS Code extensions with `code --install-extension`, where a failure is a warning, and refreshes PATH after each winget install so programs installed during the run can be found.
* **ElevatedInstallLauncher.cs**: Starts the install pass in an elevated copy of the app and replays its report until it exits. The copy is started with `--install`, the setup.json path, the report path, and the selected names. Under `dotnet.exe` the app's DLL is passed first. A refused prompt (native error 1223) throws `ElevationDenied`.

#### Processes

Namespace `TrainingSetup.Core.Processes`. Starts programs and collects their output.

* **IProcessRunner.cs**: The interface the rest of Core uses to run programs. Tests replace it with a fake.
* **ProcessRequest.cs**: The program to run, its arguments, working folder, and extra environment variables.
* **ProcessResult.cs**: The exit code and the captured output of a finished program.
* **ProcessRunner.cs**: Runs a program with standard input closed, so a prompt cannot hang the run. It streams each output line to a callback, and stops the whole process tree when cancelled.

#### Logging

Namespace `TrainingSetup.Core.Logging`. Starts the log for each setup run.

* **SetupLog.cs**: Starts logging for one run. The file settings come from `serilog.json`, and the code replaces the file path with a name for that run, such as `setup-utility-training-typescript-20261128-091500.log`. It also adds a sink that sends each message to the output pane. `Stop` flushes and closes the log when the run ends.

#### Winget

Namespace `TrainingSetup.Core.Winget`. Installs packages with the Windows Package Manager.

* **WingetInstaller.cs**: Installs a package by its exact winget ID, accepting the agreements without prompting. A failed install throws the error code the caller passes in. A missing winget is reported as `WingetUnavailable`.

### TrainingSetup.Tests

NUnit tests for the Core project. Run them from Visual Studio's Test Explorer, or with `dotnet test`. The GitHub, Git, and winget tests use fakes, so they never call GitHub, Git, or winget. The process runner tests start `cmd.exe`, so they run on Windows only.

* **SetupConfigParserTests.cs**: Tests that a complete `setup.json` is read correctly, and that an unsupported schema version, malformed JSON, a placeholder value, and a missing branch are each rejected with the right error code.
* **RepositoryFilterTests.cs**: Tests that public, active, non-template repositories are listed, that private, archived, and template repositories are excluded, and that this utility's own repository is never listed, regardless of case.
* **BranchFilterTests.cs**: Tests that only `main` and `dev` are offered, in the order given, that other branches are left out even when their names resemble them, and that the match ignores letter case.
* **SetupExceptionFactoryTests.cs**: Tests that the factory puts the error code into the message and the `Data` dictionary, keeps the inner exception, and rejects a blank message.
* **GitHubClientTests.cs**: Tests that every page of a repository list is followed, that repository flags and the default branch are mapped, that `setup.json` and branch names are read, and that a missing file and a rate limit are reported with the right codes.
* **RepositoryListCacheTests.cs**: Tests that a fresh list is loaded, that a list older than 24 hours is ignored, that a list saved without default branches is ignored, and that a missing or unreadable cache file gives no list.
* **BaseDirectoryCheckerTests.cs**: Tests that a valid path passes, and that a relative path, a non-local drive, and too little space are errors. It also checks that the long-path, non-ASCII, and OneDrive warnings appear.
* **PreflightServiceTests.cs**: Tests that every check passes when winget, GitHub, and the base directory are fine, that a missing winget and an unreachable GitHub are reported with their error codes, and that a base directory that does not exist yet is not a failure.
* **GitIdentityValidatorTests.cs**: Tests that a valid identity passes, and that a missing name and a missing or malformed email are reported.
* **RepositorySyncPlannerTests.cs**: Tests each sync rule: a missing folder clones, a clean clone fast-forwards or switches branch, the origin is compared loosely, and each state that must stop setup throws a conflict.
* **GitServiceTests.cs**: Tests the state readout for missing, clean, detached, changed, and ahead folders, that clone, fetch, fast-forward, and switch commands use the right arguments, and that the origin branch check finds present, missing, and failed branches.
* **GitCheckoutTests.cs**: Tests that the global name and email are read, and reported as null when unset, that the local name and email are written to the repository, and that a checkout is verified against origin and for uncommitted changes.
* **RepositorySyncServiceTests.cs**: Tests that a missing folder is cloned, that a clean clone is fetched before it is fast-forwarded, that a missing origin branch stops the sync with `BranchNotFound`, that accepting the default branch syncs to it, that declining it stops with `BranchNotFound` before any fetch, that a clone reports its clone step to the reporter, and that a different origin stops the sync before any fetch.
* **TutorialListServiceTests.cs**: Tests that a fresh saved list is returned without a network request, that a missing saved list is fetched and filtered while every repository is saved, and that a forced refresh ignores a fresh saved list.
* **SetupLogTests.cs**: Tests that a run's log file is named for the repository and start time, placed in the logs folder, and that each message reaches both the file and the output pane.
* **WingetInstallerTests.cs**: Tests that a successful install completes, a failed install throws the code the caller asked for, and a missing winget is reported.
* **ProcessRunnerTests.cs**: Tests that a real program's output is captured and streamed, that its exit code is returned, and that a missing program throws.
* **InstallPlannerTests.cs**: Tests that only selected and required installs are planned in name order, that a known winget ID is used when setup.json has none, that an install with no winget ID and no known ID is unsupported, that an install with a root is planned as MSYS2 with its root and packages, and that extensions are carried into the item.
* **ReportingTests.cs**: Tests that a report line survives the JSON round trip, that the reporter writes one line per message, that a replay reads only complete lines and passes the rest on the next read, and that a missing report file passes nothing.
* **SetupStepTests.cs**: Tests that a command, npm-run, write-file, copy, python-venv, and check-variable step each keep the fields of its type.
* **InstallRunnerTests.cs**: Tests that an MSYS2 install runs its packages through the MSYS2 bash, that a failed pacman run is reported, that a missing MSYS2 root stops before pacman, and that a package name with shell characters is refused.
* **VsCodeContextMenuTests.cs**: Tests that the three right-click entries are written with their labels and commands, and that running the add twice leaves the same entries. Each test uses a throwaway key under HKEY_CURRENT_USER and removes it afterwards.
* **StepRunnerTests.cs**: Tests that a command step runs in its folder with its PATH folders at the front, that a command step is skipped when its check file exists or its requirement is not met, that a failing command is reported, that a write-file step writes formatted JSON and leaves an existing file alone with ifMissing, that a path outside the tutorial folder is refused, and that an unsupported step type is a warning.
* **FakeProcessRunner.cs**: The test double for `IProcessRunner`. It records every request and returns scripted replies or failures.
