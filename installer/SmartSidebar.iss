; Installer di SmartSidebar (Inno Setup 6). Lo compila il workflow delle release:
;   ISCC /DVersion=0.4.0 /DSource=<cartella di dotnet publish> installer\SmartSidebar.iss
; Installa solo per questo utente, senza amministratore, nella stessa cartella di installa.ps1 e degli aggiornamenti.
; Disinstallando restano i dati in %APPDATA%\SmartSidebar.

#ifndef Version
  #define Version "0.0.0"
#endif
#ifndef Source
  #define Source "..\out"
#endif

[Setup]
AppId={{6943415E-F5F3-4B93-BE38-452E6593B232}
AppName=SmartSidebar
AppVersion={#Version}
AppVerName=SmartSidebar {#Version}
AppPublisher=Vito-Dem
AppPublisherURL=https://github.com/Vito-Dem/SmartSidebar
AppUpdatesURL=https://github.com/Vito-Dem/SmartSidebar/releases
DefaultDirName={localappdata}\Programs\SmartSidebar
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir=..
OutputBaseFilename=SmartSidebar-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\SmartSidebar.exe
UninstallDisplayName=SmartSidebar
; la barra aperta tiene bloccati i file: la chiude Windows (Gestione riavvio) e la si riapre alla fine
CloseApplications=force
RestartApplications=no

[Languages]
Name: "it"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[Tasks]
; stesso valore che scrive Impostazioni > Generale (Core/Autostart.cs)
Name: "autostart"; Description: "Avvia SmartSidebar insieme a Windows"; Flags: unchecked

[Files]
Source: "{#Source}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
; stesso collegamento di installa.ps1: lo sostituisce invece di farne un secondo
Name: "{userprograms}\SmartSidebar"; Filename: "{app}\SmartSidebar.exe"; WorkingDir: "{app}"

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "SmartSidebar"; ValueData: """{app}\SmartSidebar.exe"""; Tasks: autostart

[Run]
Filename: "{app}\SmartSidebar.exe"; Description: "Avvia SmartSidebar"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; gli aggiornamenti dalla barra possono aver aggiunto file che l'installer non conosce
Type: filesandordirs; Name: "{app}"

[Code]
const
  DotnetPage = 'https://dotnet.microsoft.com/download/dotnet/10.0';

// la barra non e' autonoma: serve il runtime desktop di .NET 10
function HasDesktopRuntime(): Boolean;
var
  F: TFindRec;
begin
  Result := FindFirst(ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.WindowsDesktop.App\10.*'), F);
  if Result then FindClose(F);
end;

function InitializeSetup(): Boolean;
var
  Code: Integer;
begin
  Result := HasDesktopRuntime();
  if not Result then
    if MsgBox('SmartSidebar ha bisogno di .NET Desktop Runtime 10 (x64), che su questo PC manca.' + #13#10#13#10 +
              'Apro la pagina per scaricarlo? Installalo e poi rilancia questo programma.', mbConfirmation, MB_YESNO) = IDYES then
      ShellExec('open', DotnetPage, '', '', SW_SHOWNORMAL, ewNoWait, Code);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  // anche se l'avvio con Windows e' stato acceso dalle impostazioni della barra
  if CurUninstallStep = usPostUninstall then
    RegDeleteValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', 'SmartSidebar');
end;
