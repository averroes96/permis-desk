; AutoEcoleManager M0 spike installer.
; Builds only on Windows, with Inno Setup 6.
; Place the offline .NET Framework 4.8 redistributable, when you have it, at:
;   redist\ndp48-x86-x64-allos-enu.exe
; next to this script's compiled setup, or beside the script for a local build.
; The redistributable is not stored in the repository.

#define AppName "AutoEcole Spike M0"
#define AppVersion "0.0.1"
#define AppExe "AutoEcole.Spike.M0.exe"

[Setup]
AppId={{B7E1A2C4-5F30-4C1A-9D2E-6A0E8F1C3B70}
AppName={#AppName}
AppVersion={#AppVersion}
DefaultDirName={autopf}\AutoEcoleSpikeM0
DefaultGroupName={#AppName}
OutputDir=..\out
OutputBaseFilename=AutoEcoleSpikeM0-Setup
Compression=lzma2
SolidCompression=yes
PrivilegesRequired=admin
MinVersion=6.1sp1
ArchitecturesAllowed=x86 x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
WizardStyle=modern
DisableWelcomePage=no
SetupLogging=yes

[Languages]
Name: "french"; MessagesFile: "compiler:Languages\French.isl"

[Messages]
WelcomeLabel1=Essai Windows 7 / اختبار ويندوز 7
WelcomeLabel2=Français : ce programme d'essai vérifie .NET Framework 4.8, l'affichage arabe, SQLite et un PDF.%nالعربية: يتحقق هذا البرنامج التجريبي من إطار دوت نت 4.8 ومن العرض العربي وقاعدة البيانات وملف PDF.
FinishedLabel=Français : l'installation de l'essai est terminée.%nالعربية: اكتمل تثبيت البرنامج التجريبي.

[Files]
Source: "..\out\app\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"

[Run]
Filename: "{app}\{#AppExe}"; Description: "Lancer l'essai / تشغيل التجربة"; Flags: postinstall nowait skipifsilent

[Code]
function Net48Installed: Boolean;
var
  Release: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', Release) and (Release >= 528040);
end;

function InitializeSetup: Boolean;
var
  ResultCode: Integer;
  Redist: String;
  Version: TWindowsVersion;
begin
  GetWindowsVersionEx(Version);
  Log(Format('Windows %d.%d.%d service pack %d, 64-bit=%d', [Version.Major, Version.Minor, Version.Build, Version.ServicePackMajor, Integer(IsWin64)]));

  if Net48Installed then
  begin
    Result := True;
    Exit;
  end;

  Redist := ExpandConstant('{src}\redist\ndp48-x86-x64-allos-enu.exe');
  if not FileExists(Redist) then
  begin
    MsgBox('Français : .NET Framework 4.8 est absent, et le programme d''installation hors ligne n''est pas inclus.' + #13#10 +
           'العربية: إطار دوت نت 4.8 غير مثبت، وملف التثبيت دون اتصال غير مرفق.', mbError, MB_OK);
    Result := False;
    Exit;
  end;

  if not Exec(Redist, '/q /norestart', '', SW_SHOW, ewWaitUntilTerminated, ResultCode) then
  begin
    MsgBox('Français : le programme .NET Framework 4.8 n''a pas pu démarrer.' + #13#10 +
           'العربية: تعذر تشغيل برنامج تثبيت دوت نت 4.8.', mbError, MB_OK);
    Result := False;
    Exit;
  end;

  if (ResultCode <> 0) and (ResultCode <> 3010) and (ResultCode <> 1641) then
  begin
    MsgBox('Français : l''installation de .NET Framework 4.8 a échoué avec le code ' + IntToStr(ResultCode) + '.' + #13#10 +
           'Sur un Windows 7 SP1 propre, la cause habituelle est l''absence de la mise à jour SHA-2 ou du certificat racine Microsoft 2011.' + #13#10 +
           'العربية: فشل تثبيت دوت نت 4.8 بالرمز ' + IntToStr(ResultCode) + '.' + #13#10 +
           'على ويندوز 7 SP1 النظيف، السبب المعتاد هو غياب تحديث SHA-2 أو شهادة مايكروسوفت الجذرية 2011.', mbError, MB_OK);
    Result := False;
    Exit;
  end;

  Result := Net48Installed or (ResultCode = 3010) or (ResultCode = 1641);
  if not Result then
  begin
    MsgBox('Français : .NET Framework 4.8 n''est toujours pas détecté après l''installation.' + #13#10 +
           'العربية: لم يتم العثور على دوت نت 4.8 بعد التثبيت.', mbError, MB_OK);
  end;
end;
