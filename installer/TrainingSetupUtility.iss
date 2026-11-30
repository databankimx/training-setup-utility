; Installer for the Tutorial Setup Utility. scripts\Build-Release.ps1 passes the version and the publish folder.
; It installs for the current user, so no administrator rights are needed.

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef PublishDir
  #define PublishDir "..\artifacts\publish"
#endif

[Setup]
AppId={{A9E20939-0BDC-4BFC-B6B0-A46B9B2ABEDA}
AppName=Tutorial Setup Utility
AppVersion={#AppVersion}
AppPublisher=DataBank IMX
AppCopyright=Copyright (c) 2026 DataBank IMX (a KYOCERA Group Company)
VersionInfoVersion={#AppVersion}.0
VersionInfoCompany=DataBank IMX
VersionInfoProductName=Tutorial Setup Utility
DefaultDirName={autopf}\Tutorial Setup Utility
DefaultGroupName=Tutorial Setup Utility
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\artifacts
OutputBaseFilename=TrainingSetupUtility-{#AppVersion}-setup
SetupIconFile=..\TrainingSetup.App\Resources\AppIcon.ico
UninstallDisplayIcon={app}\TrainingSetup.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Shortcuts:"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\Tutorial Setup Utility"; Filename: "{app}\TrainingSetup.exe"
Name: "{autodesktop}\Tutorial Setup Utility"; Filename: "{app}\TrainingSetup.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\TrainingSetup.exe"; Description: "Start the Tutorial Setup Utility"; Flags: nowait postinstall skipifsilent
