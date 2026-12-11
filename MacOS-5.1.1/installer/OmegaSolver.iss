; OmegaSolver V5 - Inno Setup 6
; Compilar: scripts\make-installer.ps1  (o ISCC.exe installer\OmegaSolver.iss)
; Instalacion silenciosa: OmegaSolver-Setup-5.1.0.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-
; Modo portatil por parametro: OmegaSolver-Setup-5.1.0.exe /PORTABLE=1
; El asistente tambien ofrece elegir entre instalacion completa y version portatil.

#define AppName "OmegaSolver"
#define AppVersion "5.1.0"
#define AppPublisher "OmegaAlpha10"
#define AppExe "OmegaSolver.exe"

[Setup]
AppId={{7C3F1B52-9A64-4E1B-9D2A-0F6B8C4E51D3}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL=https://github.com/OmegaAlpha10/OmegaSolver
AppSupportURL=https://github.com/OmegaAlpha10/OmegaSolver/issues
AppUpdatesURL=https://github.com/OmegaAlpha10/OmegaSolver/releases
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName} {#AppVersion}
OutputDir=..\dist
OutputBaseFilename=OmegaSolver-Setup-{#AppVersion}
SetupIconFile=..\icon.ico
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
CloseApplications=yes
RestartApplications=no
AllowNoIcons=yes
LicenseFile=license.txt
VersionInfoVersion={#AppVersion}.0
VersionInfoCompany={#AppPublisher}
VersionInfoDescription={#AppName} maintenance and diagnostics
VersionInfoProductName={#AppName}
VersionInfoProductVersion={#AppVersion}

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[CustomMessages]
spanish.LaunchApp=Iniciar OmegaSolver
english.LaunchApp=Launch OmegaSolver
brazilianportuguese.LaunchApp=Iniciar OmegaSolver
spanish.ModeTitle=Tipo de instalacion
english.ModeTitle=Installation type
brazilianportuguese.ModeTitle=Tipo de instalacao
spanish.ModeSubtitle=Como quieres usar OmegaSolver?
english.ModeSubtitle=How do you want to use OmegaSolver?
brazilianportuguese.ModeSubtitle=Como voce quer usar o OmegaSolver?
spanish.ModeDesc=Instalada: iconos, desinstalador y tareas de Windows. Portatil: todos los datos quedan junto al ejecutable; ideal para USB o pruebas.
english.ModeDesc=Installed: shortcuts, uninstaller and Windows tasks. Portable: all data stays next to the executable; ideal for USB drives or testing.
brazilianportuguese.ModeDesc=Instalada: atalhos, desinstalador e tarefas do Windows. Portatil: todos os dados ficam junto ao executavel; ideal para USB ou testes.
spanish.ModeFull=Instalacion completa (recomendada)
english.ModeFull=Full installation (recommended)
brazilianportuguese.ModeFull=Instalacao completa (recomendada)
spanish.ModePortable=Version portatil (sin iconos ni tareas; datos junto al .exe)
english.ModePortable=Portable version (no shortcuts or tasks; data next to the .exe)
brazilianportuguese.ModePortable=Versao portatil (sem atalhos ou tarefas; dados junto ao .exe)
spanish.PortableNote=Modo portatil: elige una carpeta escribible (por ejemplo en tu unidad USB o Documentos).
english.PortableNote=Portable mode: choose a writable folder (for example on your USB drive or Documents).
brazilianportuguese.PortableNote=Modo portatil: escolha uma pasta gravavel (por exemplo no seu USB ou Documentos).

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked; Check: not IsPortable

[Files]
Source: "..\dist\win-x64\OmegaSolver.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"; Check: not IsPortable
Name: "{group}\{cm:UninstallProgram,{#AppName}}"; Filename: "{uninstallexe}"; Check: not IsPortable
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon; Check: not IsPortable

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchApp}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "schtasks.exe"; Parameters: "/Delete /TN ""\OmegaSolver\Limpieza mensual segura"" /F"; Flags: runhidden; RunOnceId: "DelOmegaTask"; Check: not FileExists(ExpandConstant('{app}\portable.flag'))

[Code]
var
  ModePage: TInputOptionWizardPage;
  PortableMode: Boolean;

function IsPortable: Boolean;
begin
  Result := PortableMode;
end;

function GetPortableParam: Boolean;
var
  Value: String;
begin
  Value := ExpandConstant('{param:PORTABLE|0}');
  Result := (Value = '1') or (CompareText(Value, 'yes') = 0) or (CompareText(Value, 'true') = 0);
end;

procedure InitializeWizard;
begin
  PortableMode := GetPortableParam;

  ModePage := CreateInputOptionPage(wpSelectDir,
    ExpandConstant('{cm:ModeTitle}'),
    ExpandConstant('{cm:ModeSubtitle}'),
    ExpandConstant('{cm:ModeDesc}'),
    True, False);
  ModePage.Add(ExpandConstant('{cm:ModeFull}'));
  ModePage.Add(ExpandConstant('{cm:ModePortable}'));
  ModePage.Values[0] := not PortableMode;
  ModePage.Values[1] := PortableMode;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if CurPageID = ModePage.ID then
    PortableMode := ModePage.Values[1];
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := PortableMode and (PageID = wpSelectTasks);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
  begin
    if PortableMode then
      SaveStringToFile(ExpandConstant('{app}\portable.flag'), 'portable', False)
    else
      DeleteFile(ExpandConstant('{app}\portable.flag'));
  end;
end;
