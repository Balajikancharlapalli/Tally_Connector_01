; FSS Tally Connector - Inno Setup Production Installer Script
[Setup]
AppName=FSS Tally Connector
AppVersion=1.0.0-PROD
AppPublisher=Friends Software Solutions
DefaultDirName={autopf}\FSS Tally Connector
DefaultGroupName=FSS Tally Connector
OutputBaseFilename=FSS_Tally_Connector_Setup
Compression=lzma2
SolidCompression=yes
PrivilegesRequired=admin

[Dirs]
Name: "{commonappdata}\FSS\TallyConnector"; Permissions: users-modify
Name: "{commonappdata}\FSS\TallyConnector\logs"; Permissions: users-modify

[Files]
Source: "..\src\Desktop\FSS.Connector.Desktop\bin\Release\net10.0-windows\publish\*"; DestDir: "{app}\Desktop"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\src\Services\FSS.Connector.Service\bin\Release\net10.0\publish\*"; DestDir: "{app}\Service"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\FSS Tally Connector"; Filename: "{app}\Desktop\FSS.Connector.Desktop.exe"
Name: "{commondesktop}\FSS Tally Connector"; Filename: "{app}\Desktop\FSS.Connector.Desktop.exe"

[Run]
Filename: "sc.exe"; Parameters: "create FSSTallyConnectorService binPath= ""{app}\Service\FSS.Connector.Service.exe"" start= auto"; Flags: runhidden
Filename: "sc.exe"; Parameters: "start FSSTallyConnectorService"; Flags: runhidden

[UninstallRun]
Filename: "sc.exe"; Parameters: "stop FSSTallyConnectorService"; Flags: runhidden
Filename: "sc.exe"; Parameters: "delete FSSTallyConnectorService"; Flags: runhidden
