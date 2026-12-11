; Ferrydpi installer (Inno Setup 6). Built by build/package.ps1:
;   ISCC.exe /DAppVersion=0.3.0 /DSourceDir=<publish folder> installer\Ferrydpi.iss
; The service is never installed here; the app asks the user first.

#ifndef AppVersion
  #error AppVersion must be passed with /DAppVersion=
#endif
#ifndef SourceDir
  #error SourceDir must be passed with /DSourceDir=
#endif

[Setup]
AppId={{6F2B7C1E-3A0D-4E5B-9C8F-1D2E3F4A5B6C}
AppName=Ferrydpi
AppVersion={#AppVersion}
AppVerName=Ferrydpi {#AppVersion}
AppPublisher=Ferrydpi
AppPublisherURL=https://github.com/iwhimss/ferrydpi
AppSupportURL=https://github.com/iwhimss/ferrydpi/issues
DefaultDirName={autopf}\Ferrydpi
DefaultGroupName=Ferrydpi
DisableProgramGroupPage=yes
LicenseFile=..\LICENSE
OutputDir=..\artifacts\release
OutputBaseFilename=Ferrydpi-{#AppVersion}-win-x64-setup
Compression=lzma2/max
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
PrivilegesRequired=admin
WizardStyle=modern
SetupIconFile=..\src\Ferrydpi.App\Assets\ferrydpi.ico
UninstallDisplayIcon={app}\Ferrydpi.exe
UninstallDisplayName=Ferrydpi
CloseApplications=yes
RestartApplications=no
ShowLanguageDialog=auto

[Languages]
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"; InfoBeforeFile: "antivirus-tr.txt"
Name: "en"; MessagesFile: "compiler:Default.isl"; InfoBeforeFile: "antivirus-en.txt"

[CustomMessages]
tr.DesktopIcon=Masaüstü kısayolu oluştur
en.DesktopIcon=Create a desktop shortcut
tr.RestorePoint=Kurulumdan önce bir sistem geri yükleme noktası oluştur
en.RestorePoint=Create a system restore point first
tr.RepairName=Ferrydpi onar ve temizle
en.RepairName=Ferrydpi repair and clean
tr.CreatingRestorePoint=Geri yükleme noktası oluşturuluyor...
en.CreatingRestorePoint=Creating a restore point...
tr.DeleteData=Ferrydpi ayarlarını, kayıtlı stratejileri ve logları da silmek ister misin?
en.DeleteData=Also delete Ferrydpi settings, saved strategies and logs?
tr.Cleaning=Ferrydpi'nin sistemde yaptığı değişiklikler geri alınıyor...
en.Cleaning=Undoing the changes Ferrydpi made to Windows...

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopIcon}"; Flags: unchecked
Name: "restorepoint"; Description: "{cm:RestorePoint}"; Flags: unchecked

[Files]
; The portable marker must not reach the installed copy (data then lives in %ProgramData%\Ferrydpi).
Source: "{#SourceDir}\*"; DestDir: "{app}"; Excludes: "portable.flag,SHA256SUMS.txt,data"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\Ferrydpi"; Filename: "{app}\Ferrydpi.exe"
Name: "{group}\{cm:RepairName}"; Filename: "{app}\Ferrydpi.exe"; Parameters: "--repair"
Name: "{autodesktop}\Ferrydpi"; Filename: "{app}\Ferrydpi.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Ferrydpi.exe"; Parameters: "--create-restore-point"; StatusMsg: "{cm:CreatingRestorePoint}"; Tasks: restorepoint; Flags: runhidden waituntilterminated
; postinstall entries run as the original (non-elevated) user; Ferrydpi.exe requires administrator, so
; CreateProcess fails with 740. shellexec goes through ShellExecute, which shows the UAC prompt instead.
Filename: "{app}\Ferrydpi.exe"; Description: "{cm:LaunchProgram,Ferrydpi}"; Flags: nowait postinstall skipifsilent shellexec
; In-app update (/SILENT /AUTOUPDATE=1): start the new version again; it resumes the previous connection state.
Filename: "{app}\Ferrydpi.exe"; Parameters: "--updated"; Flags: nowait; Check: IsAutoUpdate

[UninstallRun]
Filename: "{app}\Ferrydpi.exe"; Parameters: "--uninstall-cleanup"; StatusMsg: "{cm:Cleaning}"; RunOnceId: "FerrydpiCleanup"; Flags: runhidden waituntilterminated

[Code]
function IsAutoUpdate: Boolean;
begin
  Result := ExpandConstant('{param:AUTOUPDATE|0}') = '1';
end;

var
  ServiceWasRunning: Boolean;

function ServiceRunning(): Boolean;
var
  Code: Integer;
begin
  { "sc query" prints RUNNING; findstr sets exit code 0 only when it is found. }
  Result := Exec(ExpandConstant('{cmd}'), '/C sc.exe query FerrydpiService | findstr /C:"RUNNING" >nul', '', SW_HIDE, ewWaitUntilTerminated, Code) and (Code = 0);
end;

procedure StopOurApp();
var
  Code: Integer;
begin
  { Only Ferrydpi.exe from this install folder; another copy elsewhere is left alone. }
  Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
    '-NoProfile -NonInteractive -Command "Get-Process Ferrydpi -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq ''' + ExpandConstant('{app}') + '\Ferrydpi.exe'' } | Stop-Process -Force"',
    '', SW_HIDE, ewWaitUntilTerminated, Code);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Code, I: Integer;
begin
  Result := '';
  { Upgrade: stop the service so its files can be replaced; it is started again right after. }
  ServiceWasRunning := ServiceRunning();
  if ServiceWasRunning then
  begin
    Exec(ExpandConstant('{sys}\sc.exe'), 'stop FerrydpiService', '', SW_HIDE, ewWaitUntilTerminated, Code);
    for I := 1 to 20 do
    begin
      if not ServiceRunning() then Break;
      Sleep(250);
    end;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Code: Integer;
begin
  if (CurStep = ssPostInstall) and ServiceWasRunning then
    Exec(ExpandConstant('{sys}\sc.exe'), 'start FerrydpiService', '', SW_HIDE, ewNoWait, Code);
end;

function InitializeUninstall(): Boolean;
begin
  StopOurApp();
  Result := True;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
  begin
    if UninstallSilent or (MsgBox(CustomMessage('DeleteData'), mbConfirmation, MB_YESNO or MB_DEFBUTTON1) = IDYES) then
      DelTree(ExpandConstant('{commonappdata}\Ferrydpi'), True, True, True);
  end;
end;
