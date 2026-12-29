[Setup]
AppName=FSS Tally Connector
AppVersion=1.0.0
AppPublisher=Friends Software Solutions
AppPublisherURL=https://friendssoftwaresolutions.in
DefaultDirName={autopf}\Friends Software Solutions\FSS Tally Connector
DefaultGroupName=FSS Tally Connector
OutputDir=output
OutputBaseFilename=FSS-Tally-Connector-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Dirs]
Name: "{commonappdata}\FSS\TallyConnector"; Permissions: users-modify

[Files]
Source: "output\desktop_only_update_phase11_161\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "output\service_only_update_phase11_160\*"; DestDir: "{app}\service"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\FSS Tally Connector"; Filename: "{app}\FSS.Connector.Desktop.exe"
Name: "{autodesktop}\FSS Tally Connector"; Filename: "{app}\FSS.Connector.Desktop.exe"; Tasks: desktopicon

[Run]
Filename: "sc.exe"; Parameters: "stop FSSTallyConnectorService"; Flags: runhidden; StatusMsg: "Stopping existing FSS Tally Connector Service..."
Filename: "sc.exe"; Parameters: "delete FSSTallyConnectorService"; Flags: runhidden; StatusMsg: "Removing previous service registration..."
Filename: "sc.exe"; Parameters: "create FSSTallyConnectorService binPath= ""\""{app}\service\FSS.Connector.Service.exe\"""" start= auto DisplayName= ""FSS Tally Connector Service"""; Flags: runhidden; StatusMsg: "Registering FSS Tally Connector Service..."
Filename: "sc.exe"; Parameters: "description FSSTallyConnectorService ""Background synchronization service for FSS Tally Connector"""; Flags: runhidden
Filename: "sc.exe"; Parameters: "start FSSTallyConnectorService"; Flags: runhidden; StatusMsg: "Starting FSS Tally Connector Service..."
Filename: "{app}\FSS.Connector.Desktop.exe"; Description: "{cm:LaunchProgram,FSS Tally Connector}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "sc.exe"; Parameters: "stop FSSTallyConnectorService"; Flags: runhidden; RunOnceId: "StopFSSService"
Filename: "sc.exe"; Parameters: "delete FSSTallyConnectorService"; Flags: runhidden; RunOnceId: "DeleteFSSService"
