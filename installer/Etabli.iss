; Établi — AGPL-3.0 — script Inno Setup 6
; Installation par utilisateur SANS droits administrateur par défaut.
; La désinstallation ne supprime JAMAIS les données (%APPDATA%\Etabli
; et le dossier de données choisi à l'assistant).
; Version à source unique : src/AppInfo.cs (AppInfo.Version). La CI
; compile avec /DAppVersion=<version> ; la valeur par défaut ci-dessous
; n'est qu'un filet de sécurité pour une compilation locale directe.
; 1.1.0 : mise à niveau sur place depuis la 1.0.4 (même AppId) —
; données, dossier choisi, associations et raccourcis conservés.

#ifndef AppVersion
#define AppVersion "1.1.0"
#endif

#define MyAppName "Établi"
#define AppPublisher "AMELO 1927"
#define AppContact "contact@amelo1927.com"
#define AppExeName "Etabli.exe"

[Setup]
AppId={{7B4E2C91-6A3F-4E58-9C4B-1D0E5A6F2B77}
AppName={#MyAppName}
AppVersion={#AppVersion}
AppVerName={#MyAppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppContact={#AppContact}
DefaultDirName={localappdata}\Programs\{#MyAppName}
DefaultGroupName={#MyAppName}
; installation par utilisateur : aucun droit administrateur requis
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
DisableProgramGroupPage=yes
OutputDir=Output
OutputBaseFilename=Etabli-Setup-{#AppVersion}
Compression=lzma
SolidCompression=yes
WizardStyle=modern
ArchitecturesInstallIn64BitMode=x64compatible
LicenseFile=..\LICENSE
SetupIconFile=..\Etabli.ico
UninstallDisplayName={#MyAppName}
UninstallDisplayIcon={app}\{#AppExeName}
VersionInfoVersion={#AppVersion}
VersionInfoCompany={#AppPublisher}
VersionInfoDescription=Programme d'installation d'Établi — gestion de laboratoire de prothèse dentaire
; fermeture propre d'Établi s'il est ouvert (installation, mise à niveau, désinstallation)
CloseApplications=yes
; le manifeste de l'exe gere l'elevation : aucun changement ici
ChangesAssociations=yes

[Languages]
Name: "french"; MessagesFile: "compiler:Languages\French.isl"

[Tasks]
Name: "desktopicon"; Description: "Créer une icône sur le bureau"; GroupDescription: "Icônes :";
Name: "portablemode"; Description: "Ne pas créer d'associations de fichiers"; Flags: unchecked

[Files]
Source: "..\dist\Etabli.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#AppExeName}"
Name: "{group}\Désinstaller {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Registry]
; associations .dentpack / .dentkey : ouvrir l'import avec Établi.
; La désinstallation supprime ces cles mais JAMAIS les donnees.
Root: HKCU; Subkey: "Software\Classes\.dentpack"; ValueType: string; ValueName: ""; ValueData: "Etabli.dentpack"; Flags: uninsdeletekey; Tasks: not portablemode
Root: HKCU; Subkey: "Software\Classes\Etabli.dentpack"; ValueType: string; ValueName: ""; ValueData: "Paquet dentpack Établi"; Flags: uninsdeletekey; Tasks: not portablemode
Root: HKCU; Subkey: "Software\Classes\Etabli.dentpack\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\{#AppExeName},0"; Flags: uninsdeletekey; Tasks: not portablemode
Root: HKCU; Subkey: "Software\Classes\Etabli.dentpack\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#AppExeName}"" ""%1"""; Flags: uninsdeletekey; Tasks: not portablemode
Root: HKCU; Subkey: "Software\Classes\.dentkey"; ValueType: string; ValueName: ""; ValueData: "Etabli.dentkey"; Flags: uninsdeletekey; Tasks: not portablemode
Root: HKCU; Subkey: "Software\Classes\Etabli.dentkey"; ValueType: string; ValueName: ""; ValueData: "Clé publique d'échange Établi"; Flags: uninsdeletekey; Tasks: not portablemode
Root: HKCU; Subkey: "Software\Classes\Etabli.dentkey\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\{#AppExeName},0"; Flags: uninsdeletekey; Tasks: not portablemode
Root: HKCU; Subkey: "Software\Classes\Etabli.dentkey\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#AppExeName}"" ""%1"""; Flags: uninsdeletekey; Tasks: not portablemode

[Run]
Filename: "{app}\{#AppExeName}"; Description: "Lancer {#MyAppName}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; VOLONTAIREMENT VIDE : aucune donnee n'est supprimee a la desinstallation.
; Les donnees chiffrees restent dans %APPDATA%\Etabli et le dossier choisi.

[Code]
procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
    if not WizardSilent() then
      MsgBox('L''assistant de premier lancement vous demandera le dossier des données chiffrées.' + #13#10 +
        'Sauvegardez la phrase de récupération affichée : sans elle et sans ce poste, les données sont indéchiffrables.',
        mbInformation, MB_OK);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
    if not UninstallSilent() then
      MsgBox('Établi a été désinstallé.' + #13#10 + #13#10 +
        'Vos données chiffrées sont conservées : %APPDATA%\Etabli et le dossier de données choisi ne sont pas supprimés.' + #13#10 +
        'Supprimez-les vous-même, après vérification de vos obligations de conservation, si vous souhaitez tout effacer.',
        mbInformation, MB_OK);
end;
