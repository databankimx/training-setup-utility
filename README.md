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

### Building a release

* Install Inno Setup 6 on the build machine. It is used for the installer, and it must support the `ISCC.exe` command-line compiler.
* Set the new version in `Directory.Build.props`, and add a line to the version history below.
* Run `scripts\Build-Release.ps1` from the repository. The script publishes a self-contained Release build, signs `TrainingSetup.exe`, builds the installer, signs it, and then writes the ZIP and `SHA256SUMS.txt` to `artifacts`.
* Each signature is checked before the script continues. If a signature fails, the script stops. Fix the signing problem and run the script again.
* For a quick test build that is not signed, run `scripts\Build-Release.ps1 -SkipSigning`. Do not distribute an unsigned build.
* Commit the version change, tag the commit `vX.Y.Z`, and push the tag. Create the GitHub release by hand, and attach the installer, the ZIP, and `SHA256SUMS.txt`.

### Signing

The release files are signed with the DataBank code-signing certificate, `C:\Certs\DBIMX.Sign.pfx`. Sign on the build machine, and keep the certificate and its password out of the repository.

`scripts\Build-Release.ps1` signs `TrainingSetup.exe` and the installer for you, using the timestamp server `http://timestamp.digicert.com`. It finds `signtool.exe` in the Windows SDK, and it gets the certificate password in this order:

* The PowerShell SecretStore entry named `NUGET_SIGN_PFX_PASSWORD`.
* The `NUGET_SIGN_PFX_PASSWORD` environment variable, if it is set in the session.
* A secure prompt.

The password is never written to a file in the repository.

#### Storing the password in the SecretStore (one time)

The SecretStore encrypts the password with Windows DPAPI, so only your Windows account can read it. Run these once on the build machine:

```pwsh
Install-Module Microsoft.PowerShell.SecretManagement, Microsoft.PowerShell.SecretStore -Scope CurrentUser
Register-SecretVault -Name LocalStore -ModuleName Microsoft.PowerShell.SecretStore -DefaultVault
Set-Secret -Name NUGET_SIGN_PFX_PASSWORD -Secret (Read-Host -Prompt "Signing certificate password" -AsSecureString)
```

If you prefer not to store the password, leave it out of the SecretStore. The script prompts for it on each run.

#### Checking a signature by hand

The status must be `Valid`, and the signer must be DataBank IMX:

```pwsh
Get-AuthenticodeSignature "<FILE>" | Format-List Status, StatusMessage, SignerCertificate
```

#### Test builds

* `scripts\Build-Release.ps1 -SkipSigning` builds everything without signing. The output is for testing only.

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
