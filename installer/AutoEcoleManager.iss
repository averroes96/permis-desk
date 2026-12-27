; AutoEcoleManager installer.
; Compile on Windows with Inno Setup 6, after the Release builds (which need
; the product licence key: docs\licence-keys.md):
;   ISCC.exe /DArch=x86 installer\AutoEcoleManager.iss
;   ISCC.exe /DArch=x64 installer\AutoEcoleManager.iss
; Optional redistributables, placed in installer\redist before compiling,
; are embedded. If they are absent, the setup looks beside itself at
; redist\ and skips a component that is already installed.
; The .NET and Visual C++ redistributables are not stored in the repository.
; The root certificate Windows 7 needs to accept the .NET one is: certificates\.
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
; The .NET Framework setups: 4.8 wherever Windows accepts it, 4.6.2 on the first two versions of Windows 10.
#define NetRedist "ndp48-x86-x64-allos-enu.exe"
#define Net462Redist "ndp462-kb3151800-x86-x64-allos-enu.exe"
; The root of the signature on the 4.8 one, and its SHA-1 thumbprint, which names it in Windows' certificate store.
; A test (InstallerScriptTests) checks that the file is the one Microsoft publishes.
#define RootCert "MicrosoftRootCertificateAuthority2011.cer"
#define RootCertThumbprint "8F43288AD272F3103B6FB1428485EA3014C0BCFE"

; /DUpdatePackage builds the light setup the application downloads to update
; itself (AutoEcoleManager-Update-x64): the same program, without the .NET and
; Visual C++ redistributables, which a machine that updates already has.
#if Arch == "x64"
  #define Payload "..\\src\\AutoEcole.Desktop\\bin\\Release\\net462\\win-x64\\*"
  #ifdef UpdatePackage
    #define SetupName "AutoEcoleManager-Update-x64"
  #else
    #define SetupName "AutoEcoleManager-Setup-x64"
  #endif
  #define VcRedist "vc_redist.x64.exe"
#else
  #define Payload "..\\src\\AutoEcole.Desktop\\bin\\Release\\net462\\win-x86\\*"
  #ifdef UpdatePackage
    #define SetupName "AutoEcoleManager-Update-x86"
  #else
    #define SetupName "AutoEcoleManager-Setup-x86"
  #endif
  #define VcRedist "vc_redist.x86.exe"
#endif

#define HasNetRedist 0
#define HasVcRedist 0
#define HasRootCert 0
#ifndef UpdatePackage
  #define HasRootCert 1
  #ifexist "redist\\ndp48-x86-x64-allos-enu.exe"
    #ifexist "redist\\ndp462-kb3151800-x86-x64-allos-enu.exe"
      #define HasNetRedist 1
    #else
      #error installer\redist holds one of the two .NET setups. Place both, or none.
    #endif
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

; Windows lays out each line of a page's text from left to right, and nothing here can say otherwise. So the Arabic of
; these texts holds no Latin word and no final full stop: they would land at the wrong end of the line. In [Code], the
; function Arabic takes care of it.
[Messages]
WelcomeLabel1=Installation / التثبيت
WelcomeLabel2=Français : installe AutoEcoleManager hors ligne. Les données de l'école restent dans ProgramData et ne sont pas effacées par une mise à jour.%nالعربية: يثبت أوتو إيكول ماناجر دون اتصال. تبقى بيانات المدرسة في مجلد منفصل ولا تُمسح عند التحديث
WizardSelectDir=Dossier du programme / مجلد البرنامج
SelectDirDesc=Français : choisissez le dossier du programme. Les candidats et les paiements ne sont pas rangés ici.%nالعربية: اختر مجلد البرنامج. المترشحون والمدفوعات لا تُحفظ هنا
FinishedRestartLabel=Français : l'ordinateur doit redémarrer pour terminer l'installation. Le faire maintenant ?%nالعربية: هل تريد إعادة تشغيل الحاسوب الآن لإكمال التثبيت؟
FinishedLabel=Français : l'installation est terminée. Au premier lancement, choisissez le français ou l'arabe.%nالعربية: اكتمل التثبيت. عند أول تشغيل، اختر الفرنسية أو العربية
ConfirmUninstall=Français : désinstaller le programme ? Les données de l'école sont conservées, sauf confirmation séparée.%nالعربية: إزالة البرنامج؟ تُحفظ بيانات المدرسة ما لم يُؤكد حذفها بشكل منفصل

[Tasks]
Name: "desktopicon"; Description: "Raccourci sur le bureau / اختصار على سطح المكتب"; GroupDescription: "Raccourcis / الاختصارات"

[Dirs]
Name: "{commonappdata}\AutoEcoleManager"; Permissions: users-modify; Flags: uninsneveruninstall

[InstallDelete]
; Up to version 0.2.11 the PDF library came with these files (docs\adr\005). The ones used since have other names, so an
; update would leave 53 MB behind. Only these files: the folder could hold something the school put there.
Type: files; Name: "{app}\questpdf_*"
Type: files; Name: "{app}\runtimes\win-x86\native\questpdf_*"
Type: files; Name: "{app}\runtimes\win-x64\native\questpdf_*"
Type: files; Name: "{app}\runtimes\win-arm64\native\questpdf_*"

[Files]
Source: "{#Payload}"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs
#if HasNetRedist == 1
Source: "redist\{#NetRedist}"; Flags: dontcopy
Source: "redist\{#Net462Redist}"; Flags: dontcopy
#endif
#if HasRootCert == 1
Source: "certificates\{#RootCert}"; Flags: dontcopy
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

// A message box lays out each of its lines from left to right. In an Arabic line, a Latin word such as "SP1" and the
// final full stop then land at the wrong end. Here each word goes between two invisible marks, "right-to-left embedding"
// (U+202B) and "pop directional formatting" (U+202C), so that a line keeps its order wherever Windows breaks it.
// Every Arabic text of this section goes through this function, with two rules:
// - Two Latin words in a row would trade places: a path or a command stands on a line of its own, for both languages.
// - An error code comes after the mark U+200E, which keeps its minus sign on the left.
function Arabic(const Line: String): String;
begin
  Result := Line;
  StringChangeEx(Result, ' ', #$202C' '#$202B, True);
  Result := #$202B + Result + #$202C;
end;

var
  // The .NET Framework setup asks for a restart when Windows is using the files it replaces.
  DotNetNeedsRestart: Boolean;

// Microsoft's numbers for the installed .NET Framework: 394802 is the first of 4.6.2, 528040 the first of 4.8.
function DotNetInstalled(const FirstRelease: Cardinal): Boolean;
var
  Release: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', Release) and (Release >= FirstRelease);
end;

// The program needs .NET Framework 4.6.2. This setup installs 4.8 wherever Windows accepts it: Windows 7 SP1, Windows 8.1,
// and Windows 10 from version 1607 (build 14393), so Windows 11 too. The first two versions of Windows 10, 1507 (build
// 10240) and 1511 (10586), stop at 4.6.2: they get that one. Windows 8 (6.2) accepts neither.
// Note: in [Code], a line must never start with "[" (even indented): Inno Setup reads it as a new section.
function FirstWindows10(const Version: TWindowsVersion): Boolean;
begin
  Result := (Version.Major = 10) and (Version.Build < 14393);
end;

function Windows8(const Version: TWindowsVersion): Boolean;
begin
  Result := (Version.Major = 6) and (Version.Minor = 2);
end;

// True when the .NET Framework already there will do. The light package has none to offer: what the program needs is enough.
function DotNetIsReady(const Version: TWindowsVersion): Boolean;
begin
#ifdef UpdatePackage
  Result := DotNetInstalled(394802);
#else
  Result := DotNetInstalled(528040) or (FirstWindows10(Version) and DotNetInstalled(394802));
#endif
end;

// Windows 7 is older than the root certificate behind the signature of the .NET Framework 4.8 setup. Windows Update brings
// it, so a computer that stayed offline does not have it, and the .NET setup stops there with 0x800B0109. Microsoft asks
// for this certificate before an offline installation. Later versions of Windows come with it.
// Only the certificate inside this setup is ever added: a file lying beside it could be anyone's.
procedure TrustMicrosoftRoot2011(const Version: TWindowsVersion);
var
  ResultCode: Integer;
begin
  if (Version.Major <> 6) or (Version.Minor <> 1) then
    Exit;

  if RegKeyExists(HKLM, 'SOFTWARE\Microsoft\SystemCertificates\ROOT\Certificates\{#RootCertThumbprint}') or
     RegKeyExists(HKLM, 'SOFTWARE\Microsoft\SystemCertificates\AuthRoot\Certificates\{#RootCertThumbprint}') then
  begin
    Log('The Microsoft 2011 root certificate is already trusted.');
    Exit;
  end;

#if HasRootCert == 1
  ExtractTemporaryFile('{#RootCert}');
  if Exec(ExpandConstant('{sys}\certutil.exe'), '-addstore -f Root "' + ExpandConstant('{tmp}\{#RootCert}') + '"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
    Log(Format('The Microsoft 2011 root certificate was missing. certutil -addstore exit %d', [ResultCode]))
  else
    Log('The Microsoft 2011 root certificate is missing, and certutil could not be started: ' + SysErrorMessage(ResultCode));
#else
  Log('The Microsoft 2011 root certificate is missing and was not bundled. Continuing.');
#endif
end;

// Runs the .NET Framework setup that this one carries, or that lies in a redist folder beside it, and explains a failure.
// True when the program can start, at once or after a restart.
function InstallDotNet(const Number, FileName: String; const FirstRelease: Cardinal; const Version: TWindowsVersion): Boolean;
var
  ResultCode: Integer;
  Redist: String;
begin
  Result := False;
#if HasNetRedist == 1
  ExtractTemporaryFile(FileName);
  Redist := ExpandConstant('{tmp}\') + FileName;
#else
  Redist := ExpandConstant('{src}\redist\') + FileName;
#endif
  if not FileExists(Redist) then
  begin
    MsgBox(Format('Français : .NET Framework %s est absent, et le programme d''installation hors ligne n''est pas inclus.', [Number]) + #13#10 +
           Arabic(Format('العربية: إطار دوت نت %s غير مثبت، وملف التثبيت دون اتصال غير مرفق.', [Number])), mbError, MB_OK);
    Exit;
  end;

  TrustMicrosoftRoot2011(Version);

  if not Exec(Redist, '/q /norestart', '', SW_SHOW, ewWaitUntilTerminated, ResultCode) then
  begin
    MsgBox(Format('Français : le programme .NET Framework %s n''a pas pu démarrer.', [Number]) + #13#10 +
           Arabic(Format('العربية: تعذر تشغيل برنامج تثبيت دوت نت %s.', [Number])), mbError, MB_OK);
    Exit;
  end;
  Log(Format('The .NET Framework %s setup returned %d', [Number, ResultCode]));

  if ResultCode = 5100 then
  begin
    // The .NET installer's own verdict: this computer does not meet its requirements.
    MsgBox(Format('Français : .NET Framework %s refuse de s''installer sur cet ordinateur (code 5100 : configuration requise non remplie).', [Number]) + #13#10 +
           'Causes habituelles : espace disque insuffisant sur C:, ou sous Windows 7 SP1 les mises à jour KB4474419 et KB4490628 absentes.' + #13#10 +
           'Le journal ci-dessous indique la raison exacte.' + #13#10 + #13#10 +
           Arabic(Format('العربية: يرفض دوت نت %s التثبيت على هذا الحاسوب (الرمز 5100: المتطلبات غير متوفرة).', [Number])) + #13#10 +
           Arabic('الأسباب المعتادة: مساحة غير كافية على القرص C، أو على ويندوز 7 SP1 غياب التحديثين KB4474419 و KB4490628.') + #13#10 +
           Arabic('يذكر السجل أدناه السبب بالضبط.') + #13#10 + #13#10 +
           '%TEMP%\Microsoft .NET Framework ' + Number + ' Setup_*.html', mbError, MB_OK);
    Exit;
  end;

  if (ResultCode = -2146762487) or (ResultCode = -2146762486) then
  begin
    // 0x800B0109 and 0x800B010A: Windows does not trust, or does not find, the root of the .NET setup's signature.
    MsgBox(Format('Français : l''installation de .NET Framework %s a échoué avec le code %d : il manque à Windows le certificat racine Microsoft 2011.', [Number, ResultCode]) + #13#10 +
           'Téléchargez-le sur le site de Microsoft, ajoutez-le avec la commande ci-dessous en tant qu''administrateur, puis relancez l''installation.' + #13#10 + #13#10 +
           Arabic(Format('العربية: فشل تثبيت دوت نت %s بالرمز '#$200E'%d: تنقص ويندوز شهادة مايكروسوفت الجذرية 2011.', [Number, ResultCode])) + #13#10 +
           Arabic('نزّلها من موقع مايكروسوفت، وأضفها بالأمر أدناه بصلاحيات المسؤول، ثم أعد التثبيت.') + #13#10 + #13#10 +
           'certutil -addstore -f Root {#RootCert}', mbError, MB_OK);
    Exit;
  end;

  if (ResultCode <> 0) and (ResultCode <> 3010) and (ResultCode <> 1641) then
  begin
    MsgBox(Format('Français : l''installation de .NET Framework %s a échoué avec le code %d.', [Number, ResultCode]) + #13#10 +
           'Sur un Windows 7 SP1 propre, la cause habituelle est l''absence des deux mises à jour ci-dessous (SHA-2).' + #13#10 + #13#10 +
           Arabic(Format('العربية: فشل تثبيت دوت نت %s بالرمز '#$200E'%d.', [Number, ResultCode])) + #13#10 +
           Arabic('على ويندوز 7 النظيف، السبب المعتاد هو غياب التحديثين أدناه.') + #13#10 + #13#10 +
           'KB4490628, KB4474419', mbError, MB_OK);
    Exit;
  end;

  DotNetNeedsRestart := ResultCode <> 0;
  Result := DotNetNeedsRestart or DotNetInstalled(FirstRelease);
  if not Result then
    MsgBox(Format('Français : .NET Framework %s n''est toujours pas détecté après l''installation.', [Number]) + #13#10 +
           Arabic(Format('العربية: لم يتم العثور على دوت نت %s بعد التثبيت.', [Number])), mbError, MB_OK);
end;

// Asked by Inno Setup at the end: it then offers to restart, instead of starting a program that cannot run yet.
function NeedRestart: Boolean;
begin
  Result := DotNetNeedsRestart;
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

  if DotNetIsReady(Version) then
  begin
    Log('The .NET Framework is already installed. The redistributable will not run.');
  end
  else if Windows8(Version) then
  begin
    Log(Format('Windows %d.%d build %d cannot install the .NET Framework. Setup stops.', [Version.Major, Version.Minor, Version.Build]));
    MsgBox('Français : Windows 8 ne peut pas installer .NET Framework 4.8, nécessaire à AutoEcoleManager.' + #13#10 +
           'Mettez d''abord Windows à jour : Windows 8.1, Windows 10 ou Windows 11.' + #13#10 + #13#10 +
           Arabic('العربية: لا يمكن لويندوز 8 تثبيت دوت نت 4.8 الضروري لـ AutoEcoleManager.') + #13#10 +
           Arabic('حدّث ويندوز أولا: ويندوز 8.1 أو ويندوز 10 أو ويندوز 11.'), mbError, MB_OK);
    Result := False;
    Exit;
  end
  else
  begin
    if FirstWindows10(Version) then
      Result := InstallDotNet('4.6.2', '{#Net462Redist}', 394802, Version)
    else
      Result := InstallDotNet('4.8', '{#NetRedist}', 528040, Version);
    if not Result then
      Exit;
  end;

  // The runtime of this setup's own architecture: HKLM is the 64-bit registry in the x64 setup, the 32-bit one in the
  // x86 setup. The x86 runtime does not serve the x64 program.
  if RegQueryDWordValue(HKLM, 'SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\{#Arch}', 'Installed', Installed) and (Installed = 1) then
    Log('Visual C++ {#Arch} runtime is already installed. The redistributable will not run.')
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
              Arabic('العربية: تعذر التحقق من النسخة قبل التحديث. توقف التثبيت.');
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
            Arabic('العربية: هل تريد حذف بيانات المدرسة أيضا (المترشحون والمدفوعات والوثائق)؟'), mbConfirmation, MB_YESNO) <> IDYES then
    Exit;
  if MsgBox('Français : confirmation définitive. Cette suppression est irréversible.' + #13#10 +
            Arabic('العربية: تأكيد نهائي. هذا الحذف لا رجعة فيه.'), mbConfirmation, MB_YESNO) <> IDYES then
    Exit;
  DelTree(Dir, True, True, True);
end;
