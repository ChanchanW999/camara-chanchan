#define MyAppName "Cámara Chanchan"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "Christopher Cubero Chanchan"
#define MyAppURL "https://github.com/ChanchanW999/camara-chanchan"
#define MyAppExeName "CamaraChanchan.Desktop.exe"

[Setup]
AppId={{9A4F6D12-8C2E-4F3B-A7D1-6E5C8B9A0100}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
DefaultDirName={autopf}\CamaraChanchan
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
LicenseFile=..\LICENSE
OutputDir=output
OutputBaseFilename=CamaraChanchan-Setup-v{#MyAppVersion}
SetupIconFile=..\src\CamaraChanchan.Desktop\Assets\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
MinVersion=10.0.22000

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "desktopicon"; Description: "Crear un acceso directo en el escritorio"; GroupDescription: "Accesos directos:"; Flags: unchecked

[Dirs]
Name: "{commonappdata}\CamaraChanchan"

[Files]
Source: "..\publish\CamaraChanchan-v1.0.0\*"; DestDir: "{app}"; Excludes: "CamaraChanchan.VirtualCam.dll,registrar-vcam.ps1"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\publish\CamaraChanchan-v1.0.0\CamaraChanchan.VirtualCam.dll"; DestDir: "{commonappdata}\CamaraChanchan"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{sys}\icacls.exe"; Parameters: """{commonappdata}\CamaraChanchan"" /grant ""*S-1-5-19:(OI)(CI)RX"" /grant ""*S-1-15-2-1:(OI)(CI)RX"" /T"; StatusMsg: "Configurando permisos de Windows Camera Frame Server..."; Flags: runhidden waituntilterminated
Filename: "{sys}\regsvr32.exe"; Parameters: "/s ""{commonappdata}\CamaraChanchan\CamaraChanchan.VirtualCam.dll"""; StatusMsg: "Registrando Cámara Chanchan Virtual en Windows 11..."; Flags: runhidden waituntilterminated
Filename: "{app}\{#MyAppExeName}"; Description: "Iniciar {#MyAppName}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\regsvr32.exe"; Parameters: "/u /s ""{commonappdata}\CamaraChanchan\CamaraChanchan.VirtualCam.dll"""; RunOnceId: "UnregCamaraChanchanVCam"; Flags: runhidden waituntilterminated
