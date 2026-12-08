#ifndef PublishDir
  #error PublishDir deve ser informado pelo script de build.
#endif
[Setup]
AppId={{D8646B5D-285A-4B60-8F1A-D1BB09656D1E}
AppName=SYGMA ERP Industrial
AppVersion=1.0 RC24
AppVerName=SYGMA ERP Industrial 1.0 RC24
AppPublisher=SYGMA
DefaultDirName={localappdata}\Programs\SYGMA
DefaultGroupName=SYGMA
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19045
OutputBaseFilename=SYGMA_Setup_1.0_RC24
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupIconFile=..\InstallAssets\SYGMA.ico
UninstallDisplayIcon={app}\SYGMA.Desktop.exe
AppMutex=Local\SYGMA_Producao_Etapa18
CloseApplications=yes
RestartApplications=no
[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
[Tasks]
Name: "desktopicon"; Description: "Criar atalho na Área de Trabalho"; GroupDescription: "Atalhos:"
[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{userprograms}\SYGMA"; Filename: "{app}\SYGMA.Desktop.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\SYGMA"; Filename: "{app}\SYGMA.Desktop.exe"; WorkingDir: "{app}"; Tasks: desktopicon
[Run]
Filename: "{app}\SYGMA.Desktop.exe"; Description: "Abrir o SYGMA"; Flags: nowait postinstall skipifsilent
