#define AppVersion GetEnv("GLOWDESK_VERSION")
#define VelopackSetupPath GetEnv("GLOWDESK_SETUP_PATH")
#define InstallerOutputDir GetEnv("GLOWDESK_INSTALLER_OUTPUT_DIR")

[Setup]
AppId={{4e69f18a-ae82-4e56-a416-c3bd69328eb8}
AppName=GlowDesk
AppVersion={#AppVersion}
AppPublisher=zubulika
DefaultDirName={localappdata}\GlowDesk
DefaultGroupName=GlowDesk
DisableProgramGroupPage=yes
DisableDirPage=no
UsePreviousAppDir=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
Uninstallable=no
OutputDir={#InstallerOutputDir}
OutputBaseFilename=GlowDesk-win-Installer
SetupIconFile=..\src\GlowDesk\Assets\icon.ico
WizardStyle=modern
Compression=lzma2
SolidCompression=yes

[Files]
Source: "{#VelopackSetupPath}"; DestDir: "{tmp}"; Flags: dontcopy

[Run]
Filename: "{app}\GlowDesk.exe"; Description: "Launch GlowDesk"; Flags: postinstall nowait skipifsilent

[Code]
procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
begin
  if CurStep = ssPostInstall then
  begin
    ExtractTemporaryFile('GlowDesk-win-Setup.exe');
    if not Exec(ExpandConstant('{tmp}\GlowDesk-win-Setup.exe'),
      '--silent --installto "' + ExpandConstant('{app}') + '"', '', SW_HIDE,
      ewWaitUntilTerminated, ResultCode) then
      RaiseException('Could not start the GlowDesk installer.');
    if ResultCode <> 0 then
      RaiseException(Format('GlowDesk installation failed with exit code %d.', [ResultCode]));
  end;
end;