; Installateur de Minecraft Dungeons II Trainer, en français ou en anglais selon Windows, pour Inno Setup 6.7 ou plus.
; Lance construire.ps1 : il publie le trainer, puis compile ce script.
#ifndef Dossier
  #error Lance construire.ps1 plutôt que ce script seul.
#endif
#define Nom "Minecraft Dungeons II Trainer"
#define Page "https://github.com/TheUnknownMurda/Minecraft-Dungeons-II-Trainer"

[Setup]
AppId={{7D0B4B52-6C1E-4E0B-9B55-2F1C5A0E7D31}
AppName={#Nom}
AppVersion={#Version}
AppVerName={#Nom} {#Version}
AppPublisher=TheUnknownMurda
AppPublisherURL={#Page}
AppSupportURL={#Page}/issues
AppUpdatesURL={#Page}/releases
DefaultDirName={autopf}\{#Nom}
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir={#Sortie}
OutputBaseFilename=Minecraft-Dungeons-II-Trainer-Setup
SetupIconFile=..\Ressources\icone.ico
UninstallDisplayIcon={app}\{#Nom}.exe
UninstallDisplayName={#Nom}
VersionInfoVersion={#Version}
VersionInfoDescription={#Nom} Setup
VersionInfoCopyright=Copyright (c) 2026 TheUnknownMurda
Compression=lzma2/max
SolidCompression=yes
LZMAUseSeparateProcess=yes
LZMANumBlockThreads=4
; la langue de Windows, à chaque ouverture ; l'anglais, premier de la liste, sert pour toutes les autres langues
ShowLanguageDialog=no
LanguageDetectionMethod=uilanguage
UsePreviousLanguage=no
; une seule page : le dossier, le raccourci et le bouton Installer
DisableDirPage=no
DisableProgramGroupPage=yes
DisableReadyPage=yes
DirExistsWarning=no
CloseApplications=no
SetupMutex=MinecraftDungeonsIITrainer.Setup
WizardStyle=modern dark hidebevels
WizardBackColor=#15171C
WizardBackImageFile=fond-*.png
WizardImageFile=
WizardSmallImageFile=

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"

[LangOptions]
DialogFontName=Segoe UI
DialogFontSize=9

[Messages]
SetupAppTitle={#Nom}
SetupWindowTitle={#Nom}
UninstallAppTitle={#Nom}
UninstallAppFullTitle={#Nom}
SelectDirBrowseLabel=
ClickFinish=

en.WizardSelectDir=Install the trainer
en.SelectDirDesc=The mod tool for Minecraft Dungeons II, ready to play.
en.SelectDirLabel3=Folder
en.DiskSpaceMBLabel=Takes [mb] MB. No administrator rights, nothing else to install.
en.WizardPreparing=One moment
en.PreparingDesc=Checking before the installation.
en.CannotContinue=Setup can't continue. Click Cancel.
en.WizardInstalling=Installing
en.InstallingLabel=This only takes a few seconds.
en.StatusExtractFiles=Copying files…
en.StatusCreateIcons=Creating shortcuts…
en.StatusSavingUninstall=Finishing…
en.StatusRunProgram=Finishing…
en.FinishedHeadingLabel=All set
en.FinishedLabel=Open the trainer and the game in any order: they link by themselves.%n%nF10 shows or hides the trainer while you play.
en.FinishedLabelNoIcons=Open the trainer and the game in any order: they link by themselves.%n%nF10 shows or hides the trainer while you play.
en.SetupAppRunningError=%1 is open, or is already being installed.%n%nClose it, then click OK.
en.UninstallAppRunningError=%1 is open.%n%nClose it, then click OK.
en.ExitSetupMessage=The trainer isn't installed yet.%n%nQuit anyway?
en.InvalidPath=Type a full path with the drive letter. For example:%n%nC:\Games\{#Nom}
en.ConfirmUninstall=Uninstall %1?
en.WizardUninstalling=Uninstalling
en.UninstallStatusLabel=Removing %1.
en.StatusUninstalling=Uninstalling %1…
en.UninstalledAll=%1 is uninstalled.
en.UninstalledMost=%1 is uninstalled.%n%nSome files are still there, including what you chose to keep.

fr.WizardSelectDir=Installer le trainer
fr.SelectDirDesc=Le mod tool de Minecraft Dungeons II, prêt à jouer.
fr.SelectDirLabel3=Dossier
fr.DiskSpaceMBLabel=Prend [mb] Mo. Aucun droit d'administrateur, rien d'autre à installer.
fr.WizardPreparing=Un instant
fr.PreparingDesc=Vérification avant l'installation.
fr.CannotContinue=L'installation ne peut pas continuer. Clique sur Annuler.
fr.WizardInstalling=Installation
fr.InstallingLabel=Quelques secondes suffisent.
fr.StatusExtractFiles=Copie des fichiers…
fr.StatusCreateIcons=Création des raccourcis…
fr.StatusSavingUninstall=Dernières touches…
fr.StatusRunProgram=Dernières touches…
fr.FinishedHeadingLabel=C'est prêt
fr.FinishedLabel=Ouvre le trainer et le jeu dans l'ordre que tu veux : ils se relient tout seuls.%n%nF10 montre ou cache le trainer pendant que tu joues.
fr.FinishedLabelNoIcons=Ouvre le trainer et le jeu dans l'ordre que tu veux : ils se relient tout seuls.%n%nF10 montre ou cache le trainer pendant que tu joues.
fr.SetupAppRunningError=%1 est ouvert, ou son installation est déjà en cours.%n%nFerme-le, puis clique sur OK.
fr.UninstallAppRunningError=%1 est ouvert.%n%nFerme-le, puis clique sur OK.
fr.ExitSetupMessage=Le trainer n'est pas encore installé.%n%nQuitter quand même ?
fr.InvalidPath=Écris un chemin complet, avec la lettre du lecteur. Par exemple :%n%nC:\Jeux\{#Nom}
fr.ConfirmUninstall=Désinstaller %1 ?
fr.WizardUninstalling=Désinstallation
fr.UninstallStatusLabel=%1 s'en va.
fr.StatusUninstalling=Désinstallation de %1…
fr.UninstalledAll=%1 est désinstallé.
fr.UninstalledMost=%1 est désinstallé.%n%nCertains fichiers sont restés en place, dont ce que tu as choisi de garder.

[CustomMessages]
en.Resume=Trainer for Minecraft Dungeons II
en.Ouvrir=Open the trainer
en.Bureau=Desktop shortcut
en.Ouvert=The trainer is open. Close it, then click Try again.
en.EncoreOuvert=The trainer is still open.
en.Protege=Windows doesn't let you write to this folder. Choose another one, or keep the one suggested at first.
en.Garder=Keep your save copies and settings?%n%nYes: they stay in %1%nNo: they are deleted for good.
fr.Resume=Trainer pour Minecraft Dungeons II
fr.Ouvrir=Ouvrir le trainer
fr.Bureau=Raccourci sur le Bureau
fr.Ouvert=Le trainer est ouvert. Ferme-le, puis clique sur Recommencer.
fr.EncoreOuvert=Le trainer est encore ouvert.
fr.Protege=Windows ne te laisse pas écrire dans ce dossier. Choisis-en un autre, ou garde celui proposé au départ.
fr.Garder=Garder tes copies de sauvegarde et tes réglages ?%n%nOui : ils restent dans %1%nNon : ils sont supprimés pour de bon.

[Dirs]
; le contrôle d'écriture crée ce dossier avant l'installation : sans cette ligne, il resterait vide après la désinstallation
Name: "{app}"; Flags: uninsalwaysuninstall

[Files]
Source: "{#Dossier}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs
; reprend les copies et les réglages d'une version portable posée à côté de l'installateur
Source: "{src}\Trainer Data\*"; DestDir: "{app}\Trainer Data"; Flags: external recursesubdirs createallsubdirs onlyifdoesntexist skipifsourcedoesntexist uninsneveruninstall; Check: AutreDossier

[InstallDelete]
Type: files; Name: "{autodesktop}\{#Nom}.lnk"; Check: RaccourciRetire

[Icons]
Name: "{autoprograms}\{#Nom}"; Filename: "{app}\{#Nom}.exe"; Comment: "{cm:Resume}"
Name: "{autodesktop}\{#Nom}"; Filename: "{app}\{#Nom}.exe"; Comment: "{cm:Resume}"; Check: RaccourciBureau

[Run]
Filename: "{app}\{#Nom}.exe"; Description: "{cm:Ouvrir}"; Flags: nowait postinstall skipifsilent

[Code]
const
  Verrou = 'MinecraftDungeonsIITrainer';

function OpenEvent(Acces: DWORD; Herite: BOOL; Nom: String): THandle; external 'OpenEventW@kernel32.dll stdcall';
function SetEvent(Evenement: THandle): BOOL; external 'SetEvent@kernel32.dll stdcall';
function CloseHandle(Objet: THandle): BOOL; external 'CloseHandle@kernel32.dll stdcall';
function CreateFile(Nom: String; Acces, Partage, Securite, Mode, Attributs: DWORD; Modele: THandle): THandle; external 'CreateFileW@kernel32.dll stdcall';

var
  CaseBureau: TNewCheckBox;
  DejaSurLeBureau: Boolean;

function AutreDossier: Boolean;
begin
  Result := CompareText(ExpandConstant('{src}'), ExpandConstant('{app}')) <> 0;
end;

function RaccourciBureau: Boolean;
begin
  Result := CaseBureau.Checked;
end;

// Seulement celui que l'installateur avait créé.
function RaccourciRetire: Boolean;
begin
  Result := DejaSurLeBureau and not CaseBureau.Checked;
end;

procedure RegisterPreviousData(Cle: Integer);
var
  V: String;
begin
  if CaseBureau.Checked then V := '1' else V := '0';
  SetPreviousData(Cle, 'Bureau', V);
end;

// ---------------------------------------------------------------- trainer ouvert

// Le verrou tombe un instant avant la fin du programme : son fichier doit aussi être libre.
function TrainerOuvert: Boolean;
var
  F: THandle;
begin
  Result := CheckForMutexes(Verrou);
  if Result then Exit;
  F := CreateFile(ExpandConstant('{app}\{#Nom}.exe'), $40000000, 0, 0, 3, 0, 0);
  if F <> THandle(-1) then
    CloseHandle(F)
  else
    Result := DLLGetLastError = 32;
end;

// Demande au trainer de se fermer comme à la croix : il éteint ses mods et rend son état normal au jeu.
function TrainerFerme: Boolean;
var
  E: THandle;
  I: Integer;
begin
  E := OpenEvent(2, False, Verrou + '.Fermer');
  if E <> 0 then
  begin
    SetEvent(E);
    CloseHandle(E);
    for I := 1 to 100 do
      if TrainerOuvert then Sleep(100);
  end;
  Result := not TrainerOuvert;
end;

function FermerTrainer: Boolean;
begin
  Result := TrainerFerme;
  while not Result do
  begin
    if SuppressibleMsgBox(CustomMessage('Ouvert'), mbInformation, MB_RETRYCANCEL, IDCANCEL) <> IDRETRY then Exit;
    Result := TrainerFerme;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  if not FermerTrainer then Result := CustomMessage('EncoreOuvert');
end;

// ---------------------------------------------------------------- pages

procedure Placer(C: TControl; X, Y, L, H: Integer);
begin
  C.SetBounds(X, Y, L, H);
end;

procedure InitializeWizard;
var
  F: TWizardForm;
  X, L, Y: Integer;
begin
  F := WizardForm;
  X := F.ClientWidth * 190 div 596 + ScaleX(26);
  L := F.ClientWidth - X - ScaleX(24);

  F.WizardSmallBitmapImage.Visible := False;
  F.MainPanel.Height := ScaleY(100);
  F.PageNameLabel.Font.Name := 'Segoe UI Semibold';
  F.PageNameLabel.Font.Size := 16;
  F.PageNameLabel.Font.Style := [];
  Placer(F.PageNameLabel, X, ScaleY(30), L, ScaleY(32));
  Placer(F.PageDescriptionLabel, X, ScaleY(64), L, ScaleY(18));
  Placer(F.InnerNotebook, X, ScaleY(112), L, F.CancelButton.Top - ScaleY(124));

  F.SelectDirBitmapImage.Visible := False;
  F.SelectDirBrowseLabel.Visible := False;
  Placer(F.SelectDirLabel, 0, 0, L, ScaleY(16));
  Y := ScaleY(20);
  Placer(F.DirBrowseButton, L - F.DirBrowseButton.Width, Y - ScaleY(1), F.DirBrowseButton.Width, F.DirBrowseButton.Height);
  Placer(F.DirEdit, 0, Y, F.DirBrowseButton.Left - ScaleX(8), F.DirEdit.Height);

  DejaSurLeBureau := GetPreviousData('Bureau', '0') = '1';
  CaseBureau := TNewCheckBox.Create(F);
  CaseBureau.Parent := F.SelectDirPage;
  CaseBureau.Caption := CustomMessage('Bureau');
  CaseBureau.Checked := GetPreviousData('Bureau', '1') = '1';
  Placer(CaseBureau, 0, Y + ScaleY(40), L, ScaleY(20));
  Placer(F.DiskSpaceLabel, 0, F.InnerNotebook.Height - ScaleY(36), L, ScaleY(34));
  F.DiskSpaceLabel.WordWrap := True;

  Placer(F.StatusLabel, 0, 0, L, ScaleY(16));
  Placer(F.FilenameLabel, 0, ScaleY(18), L, ScaleY(16));
  F.FilenameLabel.Visible := False;
  Placer(F.ProgressGauge, 0, ScaleY(24), L, ScaleY(18));

  F.WizardBitmapImage2.Visible := False;
  F.FinishedHeadingLabel.Font.Name := 'Segoe UI Semibold';
  F.FinishedHeadingLabel.Font.Size := 16;
  F.FinishedHeadingLabel.Font.Style := [];
end;

procedure CurPageChanged(Page: Integer);
var
  F: TWizardForm;
  X, L: Integer;
begin
  F := WizardForm;
  if Page = wpSelectDir then
    F.NextButton.Caption := SetupMessage(msgButtonInstall)
  else if Page = wpFinished then
  begin
    X := F.InnerNotebook.Left;
    L := F.InnerNotebook.Width;
    Placer(F.FinishedHeadingLabel, X, ScaleY(30), L, ScaleY(32));
    Placer(F.FinishedLabel, X, ScaleY(70), L, ScaleY(100));
    Placer(F.RunList, X, ScaleY(170), L, ScaleY(30));
  end;
end;

// Un dossier protégé, comme Program Files, ferait échouer la copie, puis empêcherait le trainer de garder ses réglages.
function NextButtonClick(Page: Integer): Boolean;
var
  D, T: String;
begin
  Result := True;
  if Page <> wpSelectDir then Exit;
  D := WizardDirValue;
  T := AddBackslash(D) + '.test';
  Result := ForceDirectories(D) and SaveStringToFile(T, '', False);
  if Result then
    DeleteFile(T)
  else
    MsgBox(CustomMessage('Protege'), mbError, MB_OK);
end;

// ---------------------------------------------------------------- désinstallation

procedure CurUninstallStepChanged(Etape: TUninstallStep);
var
  D: String;
begin
  if (Etape = usAppMutexCheck) and not FermerTrainer then Abort;
  D := ExpandConstant('{app}\Trainer Data');
  if (Etape <> usPostUninstall) or UninstallSilent or not DirExists(D) then Exit;
  if MsgBox(FmtMessage(CustomMessage('Garder'), [D]), mbConfirmation, MB_YESNO) = IDNO then
  begin
    DelTree(D, True, True, True);
    RemoveDir(ExpandConstant('{app}'));
  end
  else
    DelTree(D + '\Map', True, True, True);  // images que le jeu redessine
end;
