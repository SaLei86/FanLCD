; FanLCD setup (Inno Setup 6). Built by GitHub Actions: iscc /DAppVersion=x.y.z installer\FanLCD.iss
#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#define AppName "FanLCD"
#define BinDir "..\src\FanLCD\bin\Release\net48"

[Setup]
AppId={{6E0C4D2B-7F4A-4C2E-9B51-3F0B5A9C2D11}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=FanLCD community project
AppPublisherURL=https://github.com/SaLei86/FanLCD
AppSupportURL=https://github.com/SaLei86/FanLCD/issues
AppComments=Gauges for Lian Li TL / SL wireless LCD fan screens. Independent project, not affiliated with Lian Li.
DefaultDirName={autopf}\{#AppName}
DisableProgramGroupPage=yes
DisableDirPage=auto
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\out
OutputBaseFilename=FanLCD-Setup-{#AppVersion}
SetupIconFile=..\src\FanLCD\app.ico
UninstallDisplayIcon={app}\FanLCD.exe
UninstallDisplayName={#AppName}
LicenseFile=..\installer\NOTICE.txt
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
; A running FanLCD is asked to exit in InitializeSetup (below); Restart Manager closes it as a fallback.
CloseApplications=yes
RestartApplications=no
VersionInfoVersion={#AppVersion}
VersionInfoDescription={#AppName} setup

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "startmenuicon"; Description: "Start menu shortcut"; GroupDescription: "Shortcuts:"
Name: "desktopicon"; Description: "Desktop shortcut"; GroupDescription: "Shortcuts:"; Flags: unchecked
Name: "autostart"; Description: "Start FanLCD with Windows (recommended: the screens only update while FanLCD runs)"; GroupDescription: "Startup:"

[InstallDelete]
; Shortcut and Apps entry of unpublished pre-release builds (harmless if absent)
Type: files; Name: "{commonprograms}\FanLCD.lnk"

[Files]
Source: "{#BinDir}\FanLCD.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#BinDir}\FanLCD.exe.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#BinDir}\*.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"
Source: "..\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; DestName: "THIRD-PARTY-NOTICES.txt"

[Icons]
Name: "{autoprograms}\FanLCD"; Filename: "{app}\FanLCD.exe"; Comment: "Gauges for Lian Li TL / SL wireless LCD fan screens"; Tasks: startmenuicon
Name: "{autodesktop}\FanLCD"; Filename: "{app}\FanLCD.exe"; Comment: "Gauges for Lian Li TL / SL wireless LCD fan screens"; Tasks: desktopicon

[Registry]
; (see above)
Root: HKLM64; Subkey: "Software\Microsoft\Windows\CurrentVersion\Uninstall\FanLCD"; Flags: deletekey noerror

[Run]
; Start with Windows: a scheduled task, because FanLCD needs administrator rights (USB screens, CPU sensors)
Filename: "{sys}\schtasks.exe"; Parameters: "/Create /TN ""FanLCD"" /TR ""\""{app}\FanLCD.exe\"""" /SC ONLOGON /RL HIGHEST /DELAY 0000:20 /F"; Flags: runhidden; Tasks: autostart; StatusMsg: "Setting up start with Windows..."
Filename: "{sys}\schtasks.exe"; Parameters: "/Delete /TN ""FanLCD"" /F"; Flags: runhidden; Tasks: not autostart
Filename: "{app}\FanLCD.exe"; Description: "Run FanLCD now"; Flags: postinstall nowait skipifsilent runascurrentuser
; Updates started from FanLCD run silently: start the new version again afterwards
Filename: "{app}\FanLCD.exe"; Flags: postinstall nowait skipifnotsilent runascurrentuser

[UninstallRun]
Filename: "{app}\FanLCD.exe"; Parameters: "--exit"; Flags: runhidden waituntilterminated; RunOnceId: "ExitFanLCD"
Filename: "{sys}\schtasks.exe"; Parameters: "/Delete /TN ""FanLCD"" /F"; Flags: runhidden; RunOnceId: "DelTask"

[UninstallDelete]
Type: filesandordirs; Name: "{app}"

[Code]
// True if a process with this exe name is running (WMI; false if WMI is unavailable).
function IsRunning(ExeName: String): Boolean;
var
  Locator, Svc, List: Variant;
begin
  Result := False;
  try
    Locator := CreateOleObject('WbemScripting.SWbemLocator');
    Svc := Locator.ConnectServer('.', 'root\CIMV2');
    List := Svc.ExecQuery('SELECT ProcessId FROM Win32_Process WHERE Name = ''' + ExeName + '''');
    Result := List.Count > 0;
  except
  end;
end;


function InitializeSetup(): Boolean;
var
  Code: Integer;
begin
  Result := True;

  // 1) Ask a running FanLCD (this version or newer) to close. The new FanLCD.exe from this setup sends
  //    the request; "--exit" only signals the running copy and waits up to 10 s, it never starts the app.
  try
    ExtractTemporaryFile('FanLCD.exe');
    Exec(ExpandConstant('{tmp}\FanLCD.exe'), '--exit', '', SW_HIDE, ewWaitUntilTerminated, Code);
  except
  end;

  // 2) Still running (didn't respond in time)? Let the user close it instead of failing on locked files.
  while IsRunning('FanLCD.exe') do
  begin
    if MsgBox('FanLCD is still running and must be closed before setup can continue.' + #13#10#13#10 +
              'Please close it:' + #13#10#13#10 +
              '   1.  Find the FanLCD icon in the tray (next to the clock; check the ^ arrow).' + #13#10 +
              '   2.  Right-click it and choose Exit.' + #13#10 +
              '   3.  If there is no icon, end it in Task Manager (Details tab).' + #13#10#13#10 +
              'Then click Retry.', mbError, MB_RETRYCANCEL) = IDCANCEL then
    begin
      Result := False;
      Exit;
    end;
  end;

end;

// Offer to remove settings and themes on uninstall.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Data: String;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    Data := ExpandConstant('{commonappdata}\FanLCD');
    if DirExists(Data) and (MsgBox('Also delete your FanLCD settings and themes?' + #13#10 + Data,
                                   mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES) then
      DelTree(Data, True, True, True);
  end;
end;
