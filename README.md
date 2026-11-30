# training-setup-utility

## What is this repository for?

* The Tutorial Setup Utility, a Windows desktop app that sets up the public DataBank IMX training tutorials on a learner's computer. It is the window version of each tutorial's `setup.ps1`.
* It reads each tutorial's `setup.json`, then installs the tools the tutorial needs, clones or updates the tutorial's repository, runs its setup steps, and starts its IDE and lesson runner.
* The app never writes secrets into a repository or a file the learner shares. The NuGet token and the GitHub token are saved as user environment variables, and the NuGet.Config refers to the NuGet token by its variable name.
* Installs run in a second, elevated copy of the app, so the learner only sees one prompt, and the window itself never runs as administrator.
* The learner must accept the license and responsibilities text before the app runs. The acceptance is saved, and the text is shown again only when it changes.
* The learner-facing instructions are in [USER-GUIDE.md](USER-GUIDE.md).

### Code layout

* **TrainingSetup.App**: the WPF app that learners run.
* **TrainingSetup.Core**: the logic with no user interface, in one folder per area (GitHub, Git, Installs, Steps, Launch, NuGet, Agreement, and others). Each folder is its own namespace.
* **TrainingSetup.Tests**: NUnit tests for the Core project.
* **Directory.Build.props**: the version, company, and copyright shared by every project. Change the version here for a release.

### Building and testing

* Requires the .NET 10 SDK on Windows, and Visual Studio 2026 with the *.NET desktop development* workload to open the solution.
* The Core project uses the Databank.Exceptions and Databank.Logging packages from the DataBank GitHub Enterprise feed. Restoring them needs the NuGet feed set up, which the app's Environment Setup menu does for a learner.

```pwsh
dotnet build .\TrainingSetup.sln -c Release
dotnet test .\TrainingSetup.sln -c Release
```

* The process runner tests start `cmd.exe`, so run the tests on Windows.

### Design notes

* Setup steps follow the tutorial's own `setup.ps1` for the same tutorial, so a learner gets the same result from either. The app does not add processes the script does not have.
* Visual Studio is started through its own `devenv.exe` with the solution, because the file association for `.sln` files is not reliable on every computer.
* The app refreshes its PATH before it starts the IDE and lesson runner, so programs installed during the run are found.

## Project Information

* Author: [Scott McLean](mailto:smclean@databankimx.com)
* Customer: DataBank IMX (internal training)
* Project: Public DataBank IMX training tutorials

## Setup/Requirements

* Windows 10 or Windows 11
* winget (the Windows Package Manager). The app stops with a clear message if it is missing.
* The .NET 10 SDK, to build the app
* Visual Studio 2026 with the *.NET desktop development* workload, to open and build the solution
* Access to the DataBank GitHub Enterprise NuGet feed, with a personal access token, to restore the Core packages
* NuGet packages: Databank.Exceptions 2.0.1 and Databank.Logging 2.0.1

## Known Conflicts/Compatibility Notes

* The app runs only on Windows, and the tutorials it sets up are Windows-only.
* A Visual Studio install or change stops with exit code 8006 while Visual Studio, or a `devenv.exe` left behind by an earlier Visual Studio setup, is running. Close Visual Studio and end any `devenv.exe` process before a setup that installs Visual Studio components.
* A base directory inside OneDrive, a path longer than 150 characters with long paths disabled, or a path with non-ASCII characters produces a warning in the checks.
* Environment variables saved by the app reach only programs started after the save. Open a new terminal, or restart VS Code, after saving a token.

## Documentation

* [USER-GUIDE.md](USER-GUIDE.md): for learners. Installing, running the setup, the launch options, the Environment Setup menu, logs, and troubleshooting.

## Version History

* 1.0.0: first release. The version is set in `Directory.Build.props`.

## Who do I talk to?

* Any questions can be addressed to the following
    * [Scott McLean](mailto:smclean@databankimx.com)
    * [Dev Team](mailto:development@databankimx.com)
