; ============================================================
;  Mizan  -  Inno Setup script
;  Builds ONE installer (.exe). Requires Inno Setup 6.3 or newer: https://jrsoftware.org/isinfo.php
;
;  Do not run this file by hand: build_installer.bat publishes the program first and then compiles this script.
;  Options (passed by build_installer.bat):
;     /DPublishDir=...   folder with the published program (default: ..\publish\win-x64)
;     /DArch=x86         build the installer for 32-bit Windows (default: 64-bit)
;
;  CLEAN INSTALLATION
;  The installer contains NO database, NO settings and NO users. The program creates an empty database the first time it
;  starts and asks for the first administrator and the first ticket number. Data lives in
;  C:\ProgramData\Mizan, so updating or uninstalling the program never touches the tickets by accident.
; ============================================================

#define AppName       "Mizan"
#define AppShortName  "Mizan"
#define AppVersion    "2.0.0"
#define AppPublisher  "Mizan"
#define AppExeName    "Mizan.exe"
#define AppID         "F79F679A-50C9-42F6-A507-E79F73E62E63"
; The data folder: {commonappdata}\Mizan - or, on a PC updated from the program's old name, the old folder
; {commonappdata}\AlphaWeighingBridge, so the tickets, users, settings and licence carry on (the program makes the same choice).
#define DataFolder    "{code:DataPathConst}"

#ifndef PublishDir
  #define PublishDir "..\publish\win-x64"
#endif
#ifndef Arch
  #define Arch "x64"
#endif

[Setup]
AppId={{#AppID}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} v{#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={autopf}\{#AppPublisher}\{#AppName}
DefaultGroupName={#AppPublisher}\{#AppName}
AllowNoIcons=yes

OutputDir=output
OutputBaseFilename=Mizan_Setup_v{#AppVersion}_{#Arch}
SetupIconFile=..\src\Mizan.App\Assets\mizan_logo.ico
UninstallDisplayIcon={app}\{#AppExeName}
UninstallDisplayName={#AppName}

Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern

; .NET 10 runs on Windows 10 (version 1607) and newer. The program is self-contained: nothing else has to be installed.
MinVersion=10.0.14393
#if Arch == "x64"
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#endif

CloseApplications=yes
RestartApplications=no
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Shortcuts:"
Name: "cleandata";   Description: "Start with an EMPTY database (deletes any tickets, users and settings already on this PC)"; GroupDescription: "Data:"; Flags: unchecked

[Dirs]
; every Windows user may write here (tickets, settings, logs, exports)
Name: "{#DataFolder}"; Permissions: users-modify

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExeName}"
Name: "{group}\Data folder"; Filename: "{#DataFolder}"
Name: "{group}\Uninstall {#AppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExeName}"; Description: "Start {#AppName} now"; Flags: nowait postinstall skipifsilent

[Registry]
Root: HKLM; Subkey: "Software\{#AppPublisher}\{#AppShortName}"; ValueType: string; ValueName: "InstallPath"; ValueData: "{app}"; Flags: uninsdeletekey
Root: HKLM; Subkey: "Software\{#AppPublisher}\{#AppShortName}"; ValueType: string; ValueName: "Version"; ValueData: "{#AppVersion}"

[Code]
function DataPath: string;
var
  Current, Legacy: string;
begin
  Current := ExpandConstant('{commonappdata}\Mizan');
  Legacy := ExpandConstant('{commonappdata}\AlphaWeighingBridge');
  if (not DirExists(Current)) and DirExists(Legacy) then Result := Legacy else Result := Current;
end;

function DataPathConst(Param: string): string;
begin
  Result := DataPath;
end;

function DataExists: Boolean;
begin
  Result := FileExists(DataPath + '\weighbridge.db') or FileExists(DataPath + '\settings.json');
end;

{ Deleting the database is irreversible: ask once, right when the task is accepted. }
function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID = wpSelectTasks) and WizardIsTaskSelected('cleandata') and DataExists then
    Result := MsgBox('All tickets, users and settings stored on this PC will be DELETED and cannot be recovered.' + #13#10#13#10 +
                     'Continue with an empty database?', mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssInstall) and WizardIsTaskSelected('cleandata') then
  begin
    DeleteFile(DataPath + '\weighbridge.db');
    DeleteFile(DataPath + '\weighbridge.db-wal');
    DeleteFile(DataPath + '\weighbridge.db-shm');
    DeleteFile(DataPath + '\settings.json');
  end;
end;

{ Uninstalling removes the program only. The data stays unless the user explicitly says otherwise. }
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if (CurUninstallStep = usPostUninstall) and DirExists(ExpandConstant('{#DataFolder}')) then
    if MsgBox('Also delete the tickets, users and settings stored in:' + #13#10 + ExpandConstant('{#DataFolder}') + #13#10#13#10 +
              'Choose No to keep them (recommended if you may install the program again).', mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
      DelTree(ExpandConstant('{#DataFolder}'), True, True, True);
end;
