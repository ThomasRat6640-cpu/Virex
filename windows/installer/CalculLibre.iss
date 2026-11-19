; Fichier d'installation de CalculLibre pour Windows (Inno Setup 6).
; Fabriqué par windows\make_installer.ps1, qui donne la version et le dossier publié.
; Installation pour l'utilisateur seul : pas besoin des droits d'administrateur.

#ifndef Version
  #define Version "1.0.0"
#endif
#ifndef Source
  #define Source "..\publish"
#endif

[Setup]
; Ne jamais changer AppId : c'est lui qui fait qu'une nouvelle version remplace l'ancienne.
AppId={{6F3B1C52-9A47-4E0B-8D21-CA1C01B4E5F7}
AppName=CalculLibre
AppVersion={#Version}
AppVerName=CalculLibre {#Version}
AppPublisher=Thomas RAT, Enzo DEMAILLY et Ethan DILLY
DefaultDirName={autopf}\CalculLibre
DefaultGroupName=CalculLibre
DisableProgramGroupPage=yes
DisableDirPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\..\dist
OutputBaseFilename=CalculLibre-Setup-{#Version}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayName=CalculLibre
UninstallDisplayIcon={app}\CalculLibre.exe
SetupIconFile=..\CalculLibre.Windows\Assets\CalculLibre.ico
; Mise à jour : ferme l'application ouverte, puis la relance.
CloseApplications=yes
RestartApplications=yes

[Languages]
Name: "french"; MessagesFile: "compiler:Languages\French.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#Source}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\CalculLibre"; Filename: "{app}\CalculLibre.exe"
Name: "{autodesktop}\CalculLibre"; Filename: "{app}\CalculLibre.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\CalculLibre.exe"; Description: "{cm:LaunchProgram,CalculLibre}"; Flags: nowait postinstall skipifsilent
; Après une mise à jour silencieuse, l'application est relancée.
Filename: "{app}\CalculLibre.exe"; Flags: nowait skipifnotsilent
