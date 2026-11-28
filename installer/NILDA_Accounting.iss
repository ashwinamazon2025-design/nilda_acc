[Setup]
#if FileExists("..\branding\nilda.ico")
SetupIconFile=..\branding\nilda.ico
#endif
AppId=NILDAAccounting
AppName=NILDA Accounting
AppVersion=0.2
DefaultDirName={localappdata}\Programs\NILDA Accounting
PrivilegesRequired=lowest
OutputBaseFilename=NILDA-Accounting-Setup
Compression=lzma2
WizardStyle=modern
[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion
[Icons]
Name: "{autoprograms}\NILDA Accounting"; Filename: "{app}\NildaAccounting.exe"
[Run]
Filename: "{app}\NildaAccounting.exe"; Description: "Launch NILDA Accounting"; Flags: nowait postinstall skipifsilent
