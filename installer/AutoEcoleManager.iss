; AutoEcoleManager installer.
; Compile on Windows with Inno Setup 6, after the Release builds (which need
; the product licence key: docs\licence-keys.md):
;   ISCC.exe /DArch=x86 installer\AutoEcoleManager.iss
;   ISCC.exe /DArch=x64 installer\AutoEcoleManager.iss
; Optional redistributables, placed in installer\redist before compiling,
; are embedded. If they are absent, the setup looks beside itself at
; redist\ and skips a component that is already installed.
; The .NET and Visual C++ redistributables are not stored in the repository.
; /DAppVersion=1.2.0 sets the version shown in Windows (the release workflow
; passes the tag's); without it the version is 1.0.0.

#ifndef Arch
  #define Arch "x86"
#endif

#define AppName "AutoEcoleManager"
#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#define AppExe "AutoEcoleManager.exe"
#define AppId "{{A7C3E1B2-4D58-4F0A-9C6E-2B8F1D0A6E44}"
#define NetRedist "ndp48-x86-x64-allos-enu.exe"

; /DUpdatePackage builds the light setup the application downloads to update
; itself (AutoEcoleManager-Update-x64): the same program, without the .NET and
; Visual C++ redistributables, which a machine that updates already has.
#if Arch == "x64"
  #define Payload "..\\src\\AutoEcole.Desktop\\bin\\Release\\net48\\win-x64\\*"
  #ifdef UpdatePackage
    #define SetupName "AutoEcoleManager-Update-x64"
  #else
    #define SetupName "AutoEcoleManager-Setup-x64"
  #endif
  #define VcRedist "vc_redist.x64.exe"
#else
  #define Payload "..\\src\\AutoEcole.Desktop\\bin\\Release\\net48\\win-x86\\*"
  #ifdef UpdatePackage
    #define SetupName "AutoEcoleManager-Update-x86"
  #else
    #define SetupName "AutoEcoleManager-Setup-x86"
  #endif
  #define VcRedist "vc_redist.x86.exe"
#endif

#define HasNetRedist 0
#define HasVcRedist 0
#ifndef UpdatePackage
  #ifexist "redist\\ndp48-x86-x64-allos-enu.exe"
    #define HasNetRedist 1
  #endif
  #ifexist "redist\\{#VcRedist}"
    #define HasVcRedist 1
  #endif
#endif

[Setup]
AppId={#AppId}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=AutoEcoleManager
DefaultDirName={autopf}\AutoEcoleManager
DefaultGroupName={#AppName}
OutputDir=output
OutputBaseFilename={#SetupName}
Compression=lzma2
SolidCompression=yes
PrivilegesRequired=admin
MinVersion=6.1sp1
#if Arch == "x64"
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#else
ArchitecturesAllowed=x86 x64compatible
#endif
WizardStyle=modern
DisableWelcomePage=no
SetupLogging=yes
UsePreviousAppDir=yes
CloseApplications=yes
CloseApplicationsFilter={#AppExe}
AppMutex=AutoEcoleManager
UninstallDisplayName={#AppName}
; The road sign mark: on the setup program, and in Windows' list of installed programs.
SetupIconFile=..\src\AutoEcole.Desktop\Assets\app.ico
UninstallDisplayIcon={app}\{#AppExe}
ExtraDiskSpaceRequired=314572800
DisableDirPage=no
AllowNoIcons=no

[Languages]
Name: "french"; MessagesFile: "compiler:Languages\French.isl"

[Messages]
WelcomeLabel1=Installation / التثبيت
WelcomeLabel2=Français : installe AutoEcoleManager hors ligne. Les données de l'école restent dans ProgramData et ne sont pas effacées par une mise à jour.%nالعربية: يثبت أوتو إيكول ماناجر دون اتصال. تبقى بيانات المدرسة في ProgramData ولا تُمسح عند التحديث.
WizardSelectDir=Dossier du programme / مجلد البرنامج
SelectDirDesc=Français : choisissez le dossier du programme. Les candidats et les paiements ne sont pas rangés ici.%nالعربية: اختر مجلد البرنامج. المترشحون والمدفوعات لا تُحفظ هنا.
FinishedLabel=Français : l'installation est terminée. Au premier lancement, choisissez le français ou l'arabe.%nالعربية: اكتمل التثبيت. عند أول تشغيل، اختر الفرنسية أو العربية.
ConfirmUninstall=Français : désinstaller le programme ? Les données de l'école sont conservées, sauf confirmation séparée.%nالعربية: إزالة البرنامج؟ تُحفظ بيانات المدرسة ما لم يُؤكد حذفها بشكل منفصل.

[Tasks]
Name: "desktopicon"; Description: "Raccourci sur le bureau / اختصار على سطح المكتب"; GroupDescription: "Raccourcis / الاختصارات"

[Dirs]
Name: "{commonappdata}\AutoEcoleManager"; Permissions: users-modify; Flags: uninsneveruninstall

[Files]
Source: "{#Payload}"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs
#if HasNetRedist == 1
Source: "redist\{#NetRedist}"; Flags: dontcopy
#endif
#if HasVcRedist == 1
Source: "redist\{#VcRedist}"; Flags: dontcopy
#endif

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "Lancer AutoEcoleManager / تشغيل البرنامج"; Flags: postinstall nowait skipifsilent
; An update started from the application (/SILENT /RELAUNCH=1) reopens it for the person who was using it, not as administrator.
Filename: "{app}\{#AppExe}"; Flags: nowait runasoriginaluser; Check: RelaunchAfterUpdate

[Code]
function RelaunchAfterUpdate: Boolean;
begin
  Result := ExpandConstant('{param:RELAUNCH|0}') = '1';
end;

function Net48Installed: Boolean;
var
  Release: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', Release) and (Release >= 528040);
end;

// .NET Framework 4.8 installs on Windows 7 SP1, Windows 8.1, and Windows 10 from version 1607 (build 14393), so
// Windows 11 too. It does not install on Windows 8 (6.2) nor on Windows 10 1507 (build 10240) or 1511 (10586):
// its installer stops there with code 5100.
// Note: in [Code], a line must never start with "[" (even indented): Inno Setup reads it as a new section.
function WindowsTooOldForNet48(const Version: TWindowsVersion): Boolean;
begin
  Result := ((Version.Major = 6) and (Version.Minor = 2)) or ((Version.Major = 10) and (Version.Build < 14393));
end;

function InitializeSetup: Boolean;
var
  ResultCode: Integer;
  Redist: String;
  Version: TWindowsVersion;
  Installed: Cardinal;
begin
  GetWindowsVersionEx(Version);
  Log(Format('Windows %d.%d.%d service pack %d, 64-bit=%d, arch={#Arch}', [Version.Major, Version.Minor, Version.Build, Version.ServicePackMajor, Integer(IsWin64)]));

  if Net48Installed then
  begin
    Log('.NET Framework 4.8 is already installed. The redistributable will not run.');
  end
  else if WindowsTooOldForNet48(Version) then
  begin
    Log(Format('Windows %d.%d build %d cannot install .NET Framework 4.8. Setup stops.', [Version.Major, Version.Minor, Version.Build]));
    MsgBox(Format('Français : cette version de Windows (%d.%d, build %d) ne peut pas installer .NET Framework 4.8, nécessaire à AutoEcoleManager.' + #13#10 +
                  'Mettez d''abord Windows à jour : Windows 10 version 1607 ou plus récente (build 14393 et suivants), Windows 11, Windows 8.1 ou Windows 7 SP1.' + #13#10 + #13#10 +
                  'العربية: هذا الإصدار من ويندوز (%d.%d، البناء %d) لا يمكنه تثبيت دوت نت 4.8 الضروري لـ AutoEcoleManager.' + #13#10 +
                  'حدّث ويندوز أولا: ويندوز 10 الإصدار 1607 أو أحدث (البناء 14393 فما فوق)، أو ويندوز 11، أو ويندوز 8.1، أو ويندوز 7 SP1.', [
                  Version.Major, Version.Minor, Version.Build, Version.Major, Version.Minor, Version.Build]), mbError, MB_OK);
    Result := False;
    Exit;
  end
  else
  begin
#if HasNetRedist == 1
    ExtractTemporaryFile('{#NetRedist}');
    Redist := ExpandConstant('{tmp}\{#NetRedist}');
#else
    Redist := ExpandConstant('{src}\redist\{#NetRedist}');
#endif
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

    if ResultCode = 5100 then
    begin
      // The .NET installer's own verdict: this computer does not meet its requirements.
      MsgBox('Français : .NET Framework 4.8 refuse de s''installer sur cet ordinateur (code 5100 : configuration requise non remplie).' + #13#10 +
             'Causes habituelles : espace disque insuffisant sur C:, ou sous Windows 7 SP1 les mises à jour KB4474419 et KB4490628 absentes.' + #13#10 +
             'Le journal %TEMP%\Microsoft .NET Framework 4.8 Setup_*.html indique la raison exacte.' + #13#10 + #13#10 +
             'العربية: يرفض دوت نت 4.8 التثبيت على هذا الحاسوب (الرمز 5100: المتطلبات غير متوفرة).' + #13#10 +
             'الأسباب المعتادة: مساحة غير كافية على القرص C:، أو على ويندوز 7 SP1 غياب التحديثين KB4474419 و KB4490628.' + #13#10 +
             'يذكر السجل %TEMP%\Microsoft .NET Framework 4.8 Setup_*.html السبب بالضبط.', mbError, MB_OK);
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
      Exit;
    end;
  end;

  if RegQueryDWordValue(HKLM, 'SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\{#Arch}', 'Installed', Installed) and (Installed = 1) then
    Log('Visual C++ runtime is already installed. The redistributable will not run.')
  else if RegQueryDWordValue(HKLM, 'SOFTWARE\WOW6432Node\Microsoft\VisualStudio\14.0\VC\Runtimes\x86', 'Installed', Installed) and (Installed = 1) then
    Log('Visual C++ runtime is already installed. The redistributable will not run.')
  else
  begin
#if HasVcRedist == 1
    ExtractTemporaryFile('{#VcRedist}');
    Redist := ExpandConstant('{tmp}\{#VcRedist}');
#else
    Redist := ExpandConstant('{src}\redist\{#VcRedist}');
#endif
    if not FileExists(Redist) then
      Log('Visual C++ redistributable was not bundled. Continuing.')
    else if Exec(Redist, '/install /quiet /norestart', '', SW_SHOW, ewWaitUntilTerminated, ResultCode) then
      Log(Format('vc_redist exit %d', [ResultCode]))
    else
      Log('Visual C++ redistributable could not be started.');
  end;

  Result := True;
end;

function Sha256Of(FileName: String; var Hash: String): Boolean;
var
  ResultCode: Integer;
  TempFile: String;
  Lines: TArrayOfString;
  Index: Integer;
begin
  TempFile := ExpandConstant('{tmp}\aem-hash.txt');
  Result := Exec(ExpandConstant('{cmd}'), '/C certutil -hashfile "' + FileName + '" SHA256 > "' + TempFile + '"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  if (not Result) or (ResultCode <> 0) or (not LoadStringsFromFile(TempFile, Lines)) then
  begin
    Result := False;
    Exit;
  end;

  Hash := '';
  for Index := 0 to GetArrayLength(Lines) - 1 do
  begin
    Hash := Trim(Lines[Index]);
    StringChangeEx(Hash, ' ', '', True);
    if Length(Hash) = 64 then
    begin
      Result := True;
      Exit;
    end;
  end;
  Result := False;
end;

procedure CopyTree(Source, Dest: String);
var
  FindRec: TFindRec;
begin
  if not DirExists(Source) then
    Exit;
  ForceDirectories(Dest);
  if FindFirst(AddBackslash(Source) + '*', FindRec) then
  try
    repeat
      if (FindRec.Name <> '.') and (FindRec.Name <> '..') then
      begin
        if FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY <> 0 then
          CopyTree(AddBackslash(Source) + FindRec.Name, AddBackslash(Dest) + FindRec.Name)
        else
          FileCopy(AddBackslash(Source) + FindRec.Name, AddBackslash(Dest) + FindRec.Name, False);
      end;
    until not FindNext(FindRec);
  finally
    FindClose(FindRec);
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Root, Dest, SourceDb, DestDb, SourceHash, DestHash: String;
begin
  Result := '';
  Root := ExpandConstant('{commonappdata}\AutoEcoleManager');
  SourceDb := Root + '\Database\autoecole.db';
  if not FileExists(SourceDb) then
    Exit;

  Dest := Root + '\Backups\Automatic\pre-upgrade-' + GetDateTimeString('yyyymmddhhnnss', #0, #0);
  CopyTree(Root + '\Database', Dest + '\Database');
  CopyTree(Root + '\Documents', Dest + '\Documents');
  CopyTree(Root + '\Licence', Dest + '\Licence');
  DestDb := Dest + '\Database\autoecole.db';
  if (not Sha256Of(SourceDb, SourceHash)) or (not Sha256Of(DestDb, DestHash)) or (CompareText(SourceHash, DestHash) <> 0) then
    Result := 'Français : la sauvegarde avant mise à jour n''a pas pu être vérifiée. L''installation est arrêtée.' + #13#10 +
              'العربية: تعذر التحقق من النسخة قبل التحديث. توقف التثبيت.';
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Dir: String;
begin
  if CurUninstallStep <> usUninstall then
    Exit;
  if UninstallSilent then
    Exit;
  Dir := ExpandConstant('{commonappdata}\AutoEcoleManager');
  if not DirExists(Dir) then
    Exit;
  if MsgBox('Français : supprimer aussi les données de l''école (candidats, paiements, documents) ?' + #13#10 +
            'العربية: هل تريد حذف بيانات المدرسة أيضا (المترشحون والمدفوعات والوثائق)؟', mbConfirmation, MB_YESNO) <> IDYES then
    Exit;
  if MsgBox('Français : confirmation définitive. Cette suppression est irréversible.' + #13#10 +
            'العربية: تأكيد نهائي. هذا الحذف لا رجعة فيه.', mbConfirmation, MB_YESNO) <> IDYES then
    Exit;
  DelTree(Dir, True, True, True);
end;
