[Setup]
AppName=NILDA Accounting
AppVersion=0.1
DefaultDirName={localappdata}\Programs\NILDA Accounting
PrivilegesRequired=lowest
OutputBaseFilename=NILDA-Accounting-Setup
Compression=lzma2
[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion
[Icons]
Name: "{autoprograms}\NILDA Accounting"; Filename: "{app}\NildaAccounting.exe"
