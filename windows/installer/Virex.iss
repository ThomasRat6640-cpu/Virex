; Fichier d'installation de Virex pour Windows (Inno Setup 6).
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
AppName=Virex
AppVersion={#Version}
AppVerName=Virex {#Version}
AppPublisher=Thomas RAT, Enzo DEMAILLY et Ethan DILLY
DefaultDirName={autopf}\Virex
DefaultGroupName=Virex
DisableProgramGroupPage=yes
DisableDirPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\..\dist
OutputBaseFilename=Virex-Setup-{#Version}
Compression=lzma2
SolidCompression=yes
; Avec l'IA (3,4 Go), le fichier dépasse la limite d'un seul .exe : il est coupé en morceaux (Virex-Setup-<version>.exe + .bin), à garder ensemble.
DiskSpanning=yes
DiskSliceSize=max
WizardStyle=modern
UninstallDisplayName=Virex
UninstallDisplayIcon={app}\Virex.exe
SetupIconFile=..\Virex.Windows\Assets\Virex.ico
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
Name: "{autoprograms}\Virex"; Filename: "{app}\Virex.exe"
Name: "{autodesktop}\Virex"; Filename: "{app}\Virex.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Virex.exe"; Description: "{cm:LaunchProgram,Virex}"; Flags: nowait postinstall skipifsilent
; Après une mise à jour silencieuse, l'application est relancée.
Filename: "{app}\Virex.exe"; Flags: nowait skipifnotsilent
