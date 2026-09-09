#define AppVersion "0.2.1"
[Setup]
AppId={{0F408ACB-3E2B-4EFA-A08D-CB66B54E93F6}
AppName=TraLive
AppVersion={#AppVersion}
AppPublisher=TraLive
DefaultDirName={autopf}\TraLive
DefaultGroupName=TraLive
DisableProgramGroupPage=yes
OutputDir=..\artifacts
OutputBaseFilename=TraLive-Setup
SetupIconFile=..\src\TraLive\Assets\TraLive.ico
UninstallDisplayIcon={app}\TraLive.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog commandline
CloseApplications=yes
RestartApplications=no
[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"
[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
[Files]
Source: "..\artifacts\TraLive-win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.pdb,self-test-results.json"
[Icons]
Name: "{group}\TraLive"; Filename: "{app}\TraLive.exe"
Name: "{autodesktop}\TraLive"; Filename: "{app}\TraLive.exe"; Tasks: desktopicon
[Run]
Filename: "{app}\TraLive.exe"; Description: "{cm:LaunchProgram,TraLive}"; Flags: nowait postinstall skipifsilent
[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var StartupCommand: String;
begin
  if CurUninstallStep = usUninstall then
    if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'TraLive', StartupCommand) then
      if CompareText(StartupCommand, '"' + ExpandConstant('{app}\TraLive.exe') + '"') = 0 then
        RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'TraLive');
end;
