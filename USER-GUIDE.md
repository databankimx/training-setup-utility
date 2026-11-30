# Tutorial Setup Utility: User Guide

This guide explains how to use the Tutorial Setup Utility to set up a DataBank IMX training tutorial on your computer. It is for learners. The steps are in order, and each one says what you should see.

## Install

There are two ways to get the utility:

* **Installer:** run `TrainingSetupUtility-<version>-setup.exe`. It installs for your user account, so no administrator rights are needed. It adds a Start menu entry, and a desktop shortcut if you choose one.
* **ZIP:** extract `TrainingSetupUtility-<version>.zip` to any folder, then run `TrainingSetup.exe` from it. Keep all the files together.

Both are published on the releases page of the training-setup-utility repository on GitHub. Check the file's signature if you want to confirm it came from DataBank IMX: the signer shown in its Properties is DataBank IMX.

## Before you start

* You need Windows 10 or Windows 11.
* You need winget, the Windows Package Manager. It comes with the Microsoft App Installer. If it is missing, install **App Installer** from the Microsoft Store first.
* Some installs need administrator rights. The app asks for them with a Windows prompt, so answer **Yes** when it appears.
* To use the DataBank NuGet feed, you need a personal access token for DataBank's GitHub Enterprise. You cannot create this yourself. Ask a DataBank GitHub administrator to issue one for you before you start.

## 1. Open the app and accept the agreement

Open **Tutorial Setup Utility**. Before anything else, it shows **Before you continue**, with the license and responsibilities for the training code.

* Read the text. You can scroll it, and hold **Ctrl** while you turn the mouse wheel to make it larger or smaller.
* Click **I agree** to continue. Your agreement is saved on this computer, so you are not asked again unless the text changes.
* Click **Exit** to close the app without setting anything up.

## 2. Choose your tutorial and branch

* In **Tutorial**, choose the tutorial you want. The list shows the training tutorials sorted by name.
* In **Branch**, the default branch is selected. Choose `main` unless you have been asked to test another branch. A branch other than `main` shows a warning, because it can contain untested code.
* If the tutorial list cannot be refreshed, the app uses the copy it saved earlier, for up to 24 hours. Click **Refresh** to fetch it again.

## 3. Check the base directory

The **Base directory** is where the tutorial's folder is created. It starts as `C:\Development\training`, and the tutorial goes in a subfolder with the tutorial's name.

* If no message appears under the directory, it is fine.
* A warning, such as a path inside OneDrive or a path longer than 150 characters, can be ignored, but it may cause problems later. Choose another folder if you can.
* An error must be fixed before you can click **Set up tutorial**. The message says what is wrong.
* If the folder does not exist, the app asks before it creates it.

## 4. Check the installs and your Git identity

* Click **Installs and options** to see what the setup installs. Untick a tool to skip it. Required tools are always installed, and they are ticked and locked.
* Enter your **Git name** and **Git email**. The app fills them in from your Git settings if Git is already set up. They are saved in the tutorial's repository, so commits you make there carry your name.

## 5. Set up the tutorial

Click **Set up tutorial**. The output pane shows each stage as it happens:

* Stage titles are in gold.
* Each step is in grey, and passing steps are in green.
* Skipped steps are dark grey.
* Failures and warnings are listed in a summary at the end.

Installs can take a long time, and some stages show no output while they wait. This is normal. Visual Studio and the C++ build tools can take a long time.

If you want more detail, tick **Verbose**. The detail lines show what each program is doing, and they are always written to the log file.

When the summary says **Done**, the setup has finished. You can choose another tutorial or close the app.

## 6. Choose what to open when setup finishes

Next to the Set up tutorial button, the **Launch** row has two checkboxes:

* **IDE** opens the tutorial in its editor. For a tutorial that uses VS Code, the tutorial folder opens in VS Code. For a tutorial that uses Visual Studio, the tutorial's solution opens in Visual Studio.
* **Lesson Runner** starts the tutorial's lesson runner. It is ticked by default.

A box is disabled when the tutorial has nothing to open. If a program cannot start, the summary shows a warning, and your setup is still complete.

## 7. Environment Setup

The **Environment Setup** button, at the bottom right of the window, opens a menu with two items:

* **NuGet feed...** sets up the DataBank NuGet feed. Enter the personal access token that a DataBank GitHub administrator issued to you for DataBank's GitHub Enterprise. If you don't have one, ask a DataBank GitHub administrator before you use this item. The token is saved as the user environment variable `DATABANKIMX_NUGET_PAT`, and your NuGet settings are updated to use it. Visual Studio and the tutorials then find the DataBank packages.
* **GitHub token...** saves your personal access token from GitHub as the user environment variable `GITHUB_TRAINING_TOKEN`. The training-python tutorial reads it, and warns if it is missing.

Your token is hidden as you type it. After saving a token, open a new terminal, or restart VS Code, so the new value is picked up. Programs that are already running do not see it.

The menu is unavailable while a setup is running.

## 8. Logs

Each run writes its log to the `logs` folder inside your base directory, such as `C:\Development\training\logs`. The file name contains the tutorial name and the time the run started. If an install is done in the elevated pass, its progress is also saved there as an `install-` file.

Send the log with any question about a setup. It contains what the app did, and every error it hit.

## Troubleshooting

* **Setup stops with "Visual Studio Installer exited with code 8006":** Visual Studio is open, or a `devenv.exe` process left behind by an earlier Visual Studio setup is still running. Close Visual Studio. Then open Task Manager, and on the Details tab end any `devenv.exe` process. Run the setup again.
* **Setup says winget is missing:** install **App Installer** from the Microsoft Store, then run the setup again.
* **An install is refused:** the Windows administrator prompt was cancelled. Run the setup again, and answer **Yes** to the prompt.
* **The summary says restore couldn't find some NuGet packages:** the DataBank NuGet feed is not set up. Use **Environment Setup**, then **NuGet feed...**, and open a new terminal before you build again.
* **training-python says the GitHub token is not set up:** use **Environment Setup**, then **GitHub token...**, and open a new terminal.
* **The IDE or lesson runner does not start:** the summary shows the reason. If it says a file is missing, run the setup for that tutorial again. If VS Code cannot be found, check that VS Code is installed and that `code` works in a new terminal.
* **A branch warning appears:** you chose a branch other than `main`. Choose `main` unless you were asked to test that branch.
* **The base directory has a warning:** read the message. Choose another folder if you can, and check the OneDrive and long-path notes.
* **Something else:** send the log file from the `logs` folder, together with the text in the output pane.
