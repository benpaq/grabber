; Grabber installer (Inno Setup 6). The build workflow compiles it with:
;   ISCC.exe /DAppVersion=1.0.N installer\Grabber.iss
; It installs per-user into %LOCALAPPDATA%\Programs\Grabber, so there's no admin prompt
; and Grabber can update itself later without one.

#ifndef AppVersion
  #define AppVersion "1.0"
#endif

[Setup]
AppId={{8C3E1B6A-5F2D-4A97-B0E4-6D21C9A7F3B8}
AppName=Grabber
AppVersion={#AppVersion}
AppVerName=Grabber {#AppVersion}
AppPublisher=benpaq
AppPublisherURL=https://downloads.armeniabot.com
AppSupportURL=https://github.com/benpaq/grabber
AppUpdatesURL=https://downloads.armeniabot.com
VersionInfoVersion={#AppVersion}
VersionInfoCompany=benpaq
VersionInfoDescription=Grabber Setup
VersionInfoProductName=Grabber
DefaultDirName={localappdata}\Programs\Grabber
DisableProgramGroupPage=yes
DisableDirPage=yes
UsePreviousAppDir=yes
PrivilegesRequired=lowest
MinVersion=10.0
OutputDir=Output
OutputBaseFilename=GrabberSetup
SetupIconFile=..\src\Grabber.ico
UninstallDisplayIcon={app}\Grabber.exe
UninstallDisplayName=Grabber
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
CloseApplications=force
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Shortcuts:"

[Files]
Source: "..\Grabber.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\Grabber"; Filename: "{app}\Grabber.exe"; Comment: "Download videos and music with yt-dlp"
Name: "{userdesktop}\Grabber"; Filename: "{app}\Grabber.exe"; Comment: "Download videos and music with yt-dlp"; Tasks: desktopicon

[Run]
Filename: "{app}\Grabber.exe"; Description: "Launch Grabber"; Flags: nowait postinstall; Check: ShouldLaunch

[UninstallDelete]
; the tools Grabber downloaded (yt-dlp, FFmpeg, Deno) and its settings - not the user's downloads
Type: filesandordirs; Name: "{localappdata}\Grabber"

[Code]
function HasParam(const Value: string): Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), Value) = 0 then
    begin
      Result := True;
      Exit;
    end;
end;

{ Normal install: the "Launch Grabber" checkbox on the last page.
  Silent install: only when Grabber's own updater asked for it with /RELAUNCH. }
function ShouldLaunch: Boolean;
begin
  Result := (not WizardSilent) or HasParam('/RELAUNCH');
end;
