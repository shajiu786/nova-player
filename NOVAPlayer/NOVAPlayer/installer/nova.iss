[Setup]
AppName=NOVA Player
AppVersion=0.1.0
DefaultDirName={autopf}\NOVA Player
DefaultGroupName=NOVA Player
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
OutputDir=..\dist
OutputBaseFilename=NOVAPlayer-Setup
[Tasks]
Name: desktopicon; Description: "Create a desktop shortcut"; Flags: unchecked
[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: recursesubdirs
[Icons]
Name: "{group}\NOVA Player"; Filename: "{app}\NOVAPlayer.exe"
Name: "{autodesktop}\NOVA Player"; Filename: "{app}\NOVAPlayer.exe"; Tasks: desktopicon
[Run]
Filename: "netsh"; Parameters: "advfirewall firewall add rule name=""NOVA Player"" dir=in action=allow program=""{app}\NOVAPlayer.exe"" profile=private"; Flags: runhidden
[UninstallRun]
Filename: "netsh"; Parameters: "advfirewall firewall delete rule name=""NOVA Player"""; Flags: runhidden; RunOnceId: "fw"
