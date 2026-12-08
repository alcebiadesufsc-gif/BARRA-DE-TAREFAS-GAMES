; Instalador do GlassCarousel (Inno Setup 6)
; Compilar:  ISCC.exe GlassCarousel.iss /DAppVersion=1.0.0 /DPublishDir=..\publish\win-x64
; (o build.ps1 na raiz faz isso automaticamente)

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef PublishDir
  #define PublishDir "..\publish\win-x64"
#endif

[Setup]
AppId={{B7D2C1E4-5A3F-4C8B-9E21-6F0A7D4C9A11}
AppName=GlassCarousel
AppVersion={#AppVersion}
AppPublisher=GlassCarousel
DefaultDirName={autopf}\GlassCarousel
DisableProgramGroupPage=yes
; Instala só para o usuário atual (sem pedir administrador); o assistente permite escolher "todos os usuários".
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist
OutputBaseFilename=GlassCarousel-Setup-{#AppVersion}
SetupIconFile=..\src\GlassCarousel\Assets\GlassCarousel.ico
UninstallDisplayIcon={app}\GlassCarousel.exe
UninstallDisplayName=GlassCarousel
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
CloseApplications=no

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "autostart"; Description: "Iniciar o GlassCarousel junto com o Windows"
Name: "desktopicon"; Description: "Criar atalho na área de trabalho"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\GlassCarousel"; Filename: "{app}\GlassCarousel.exe"
Name: "{autoprograms}\Desinstalar GlassCarousel"; Filename: "{uninstallexe}"
Name: "{autodesktop}\GlassCarousel"; Filename: "{app}\GlassCarousel.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "GlassCarousel"; \
  ValueData: """{app}\GlassCarousel.exe"" --autostart"; Flags: uninsdeletevalue; Tasks: autostart

[Run]
Filename: "{app}\GlassCarousel.exe"; Description: "Abrir o GlassCarousel agora"; Flags: nowait postinstall skipifsilent

[Code]
procedure KillApp();
var
  ResultCode: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM GlassCarousel.exe', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  KillApp();  { atualização por cima: encerra a instância em execução }
  Result := '';
end;

procedure CurrentUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
  begin
    KillApp();
    RegDeleteValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', 'GlassCarousel');
  end;
  if CurUninstallStep = usPostUninstall then
  begin
    if MsgBox('Deseja também remover suas configurações e a biblioteca de jogos?' + #13#10 +
              '(pasta %AppData%\GlassCarousel)', mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
      DelTree(ExpandConstant('{userappdata}\GlassCarousel'), True, True, True);
  end;
end;
