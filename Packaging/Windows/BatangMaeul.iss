#ifndef AppVersion
  #error Pass the Unity bundle version with /DAppVersion=x.y.z
#endif
#define PlayerDir "..\..\Builds\v" + AppVersion + "\BatangMaeul"
#if !FileExists(SourcePath + "\" + PlayerDir + "\BatangMaeul.exe")
  #error Build the Windows player using NetworkBuild.WindowsPackage first.
#endif

[Setup]
AppId={{AC511B50-CA4A-44B5-8B9C-74AF9B209601}
AppName=옆집엘프
AppVersion={#AppVersion}
AppPublisher=옆집엘프
VersionInfoVersion={#AppVersion}
DefaultDirName={localappdata}\Programs\BatangMaeul
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\BatangMaeul.ico
SetupIconFile=BatangMaeul.ico
OutputDir=..\..\Builds
OutputBaseFilename=BatangMaeul-Setup-x64-v{#AppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
RestartApplications=no

[Languages]
Name: "korean"; MessagesFile: "compiler:Languages\Korean.isl"

[Tasks]
Name: "desktopicon"; Description: "바탕 화면에 바로 가기 만들기"; Flags: unchecked

[Files]
Source: "{#PlayerDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "BatangMaeul.ico"; DestDir: "{app}"; Flags: ignoreversion

[InstallDelete]
Type: files; Name: "{userprograms}\바탕화면 마을.lnk"
Type: files; Name: "{userdesktop}\바탕화면 마을.lnk"

[Icons]
Name: "{userprograms}\옆집엘프"; Filename: "{app}\BatangMaeul.exe"; WorkingDir: "{app}"; IconFilename: "{app}\BatangMaeul.ico"
Name: "{userdesktop}\옆집엘프"; Filename: "{app}\BatangMaeul.exe"; WorkingDir: "{app}"; IconFilename: "{app}\BatangMaeul.ico"; Tasks: desktopicon

[Run]
Filename: "{app}\BatangMaeul.exe"; WorkingDir: "{app}"; Description: "옆집엘프 실행"; Flags: postinstall nowait skipifsilent

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Command: String;
  RunKey: String;
begin
  if CurUninstallStep = usUninstall then begin
    RunKey := 'Software\Microsoft\Windows\CurrentVersion\Run';
    if RegQueryStringValue(HKCU, RunKey, 'BatangMaeul', Command) and
       (CompareText(RemoveQuotes(Command), ExpandConstant('{app}\BatangMaeul.exe')) = 0) then
      RegDeleteValue(HKCU, RunKey, 'BatangMaeul');
  end;
end;
