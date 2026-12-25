# Journal des modifications

## 1.1.0 — 25/12/2026

Version 1.1.0 : programme d'installation Windows officiel, écran de licence clarifié, sauvegardes enrichies, et correction d'un faux blocage en multi-postes pendant l'essai.

### Corrigé

- **Faux blocage « Horloge en avance » le lundi en multi-postes pendant l'essai** : ce défaut existait en 1.0.4. Un poste qui rouvrait le lundi après une dernière utilisation le vendredi (par exemple) était bloqué à tort en lecture seule avec le message « Horloge en avance », alors que son horloge était parfaitement à l'heure. Le temps simplement écoulé sans activité ne déclenche plus ce blocage, ni à 3, 10 ou 30 jours d'écart. **Une vraie avance d'horloge d'un poste reste détectée et bloquée** : le poste passe en lecture seule et le message invite à vérifier la date Windows des postes ; le gérant dispose aussi de la phrase de récupération pour rétablir la situation sans perdre de données.
- **Ouverture des bases 1.0.0 à 1.0.4 sans perte** : un dossier de données créé avec une version 1.0.0 à 1.0.4 s'ouvre en 1.1.0 à l'identique ; une sauvegarde de sécurité est créée automatiquement avant la migration.
- **Exactitude des montants au centime près** : les calculs de factures, d'avoirs et d'écritures comptables (export FEC) ont été vérifiés au centime près : la somme des lignes, le total du document et les écritures comptables coïncident exactement, y compris avec remises, règlements partiels et avoirs.

### Ajouté

- **Programme d'installation Windows** (`Etabli-Setup-1.1.0.exe`) : installation en un clic, sans droits administrateur, construite et vérifiée avant publication. La mise à niveau se fait **sur place, sans perte** (données, dossier choisi et raccourcis conservés) ; **la désinstallation ne supprime jamais vos données** — un message de fin le rappelle.
- **Écran Paramètres › Licence** : état exact et permanent de l'essai (« Essai : N jours restants », « Période de courtoisie : N jours », « Lecture seule — vos données restent consultables et exportables », ou « Licence active jusqu'au jj/mm/aaaa »), deux façons d'activer un fichier de licence (coller son contenu ou importer le fichier `.etlic`), et les coordonnées de l'éditeur (support).
- **Paramètres › Sauvegardes** : « Sauvegarder maintenant », « Restaurer… » avec confirmation tapée (une sauvegarde de sécurité de l'état actuel est créée avant toute restauration), et « Exporter une sauvegarde vers… » pour copier une sauvegarde sur une clé USB ou un disque externe.
- **Déclaration de conformité** : la signature reste refusée si un champ obligatoire manque, et le message liste désormais exactement les champs manquants (par exemple patient, prescripteur, description du dispositif, numéro de lot d'un matériau).
- **Onglet « À propos »** : version, éditeur, licence AGPL-3.0 avec le texte complet, lien vers le code source, et mention « aucune donnée n'est envoyée sur Internet ».

## 1.0.4 — 20/12/2026

Correctif critique du blocage après absence réelle (§3.1), sortie de secours en session courante (§3.2), affichage réel des alertes (§3.3), verrouillage strict au login et format du sélecteur mensuel (§3.4).

### Rectification sur les v1.0.2 et v1.0.3

- **Le blocage après une absence réelle de plus de 2 jours existait déjà en 1.0.2 et 1.0.3** : un poste sain rouvert après un week-end ou une absence (+3, +10 ou +30 jours) basculait à tort en `ClockAhead` (« Horloge en avance — lecture seule ») parce que la comparaison à `MaxForwardJumpDays (2)` s'appuyait sur la dernière utilisation du poste lui-même et passait avant la lecture d'une licence payante valide.
- **L'alerte non bloquante M5 (« horloge en retard ») annoncée en 1.0.3 ne s'affichait pas dans l'application** : `Store.UiAlerts` n'était initialisé que dans le harnais de tests (`tests/Tests.cs`) et restait `null` dans `Etabli.exe`, rendant `Store.Alert(...)` silencieux à l'exécution normale.

### Corrigé

- **Absence réelle non bloquante et licence prioritaire (§3.1)** :
  - `LicenseState.Evaluate` et `TouchLastSeen` vérifient désormais une licence signée valide (`ReadVerifiedLicense`) **avant** tout garde-fou temporel d'essai : un client sous licence n'est jamais bloqué par `ClockAhead`.
  - Hors licence payante, une absence réelle (+3, +10, +30 jours) ne déclenche jamais `ClockAhead` ni la lecture seule anticipée ; `ClockAhead` ne se déclenche qu'en cas de contradiction réelle avec une date fiable écrite par **un autre poste** (`StationId != CurrentStationId()` dans `StationClocks` / audits `TrustedClock` postérieurs au dernier `license.reset`), au-delà de `MaxForwardJumpDays`.
  - Les ancres locales marquées `|SUSPECT` par la v1.0.3 ne bloquent plus un poste sain et sont assainies automatiquement. L'isolation N1 multi-postes (`T111`–`T114`) et le garde-fou M5 contre le recul d'horloge (`T64`, `T84`) sont conservés.
- **Sortie de secours depuis `ClockAhead` dans la même session (§3.2)** :
  - `LicenseState.ResetTrialTracking` fonctionne directement depuis `ClockAhead` ou la lecture seule (avec vérification préalable de la phrase de récupération et du plancher M5 avant acquisition de `NasLock`), conserve la date de début d'essai la plus ancienne, audite `license.reset`, nettoie les horloges divergentes et rend le poste immédiatement inscriptible **dans la même session** sans redémarrage.
  - Le dialogue de saisie de la phrase (*Paramètres › Licence › Réinitialiser le suivi de dates…*) porte désormais le titre **« Phrase de récupération »** et sa mise en page (`WorkForm.PromptText` via `Ui.Form`) empêche tout chevauchement entre le libellé et le champ à 100 % comme à 150 % DPI.
- **Affichage réel des alertes dans l'interface (§3.3)** :
  - `Store.UiAlerts` est désormais instancié en production dans `Store` (accès protégé par verrou thread-safe), affiché dans la barre d'état (`MainForm._alertLabel` : compteur « n alerte(s) » cliquable vers *Aujourd'hui* avec info-bulle détaillée) et dans la carte **« État du poste »** de `TodayPage` avec retour à la ligne et hauteur dynamique sans masquage ni troncature (horloge en retard M5, date incohérente dans les données partagées, verrou détenu ou perdu).
- **Verrouillage au login et sélecteur Mois (§3.4)** :
  - `Program.Main` acquiert `NasLock` avant d'ouvrir `LoginForm` (avec `Evaluate()` exécuté en sonde lecture seule préalable), et `Store.Login` vérifie `!NasLock.HasActiveOtherWriter()` afin qu'aucune écriture de `data.etdb` (`auth.login`, compteur d'échecs `FailedCount`) n'ait lieu si un autre poste détient un verrou frais.
  - Le sélecteur **« Mois : »** de la page *Facturation* (`BillingUi.cs`) utilise le format personnalisé `MM/yyyy` (ex. `12/2026`).

### Ajouté

- **Tests T125–T130 et journal `docs/regression-1.0.4.md`** : tests de non-régression reproduisant chaque défaut à l'état rouge sur `v1.0.3` (`71a9dcb`) puis vert sur `v1.0.4`, sans réinitialisation artificielle de `Store.UiAlerts` dans le harnais pour `T127` / `T130`.

## 1.0.3 — 17/12/2026

Correctif ciblé multi-postes (horloge avancée N1), contrôle DPI 150 % réel (N3), durabilité des écritures sur disque, thème sombre à chaud et finition d'interface (U1–U10).

### Rectification sur la v1.0.2

- **N1 n'était que partiellement corrigé en 1.0.2** : au premier lancement à J+30, un poste en avance passait en lecture seule pour la licence mais prenait quand même `writer.lock` et écrivait `auth.login` daté dans le futur dans `data.etdb` ; au deuxième lancement, `CollectNonAnchorDataIndex` s'appuyait sur cette entrée d'audit future et sur `File.GetLastWriteTimeUtc`, validait J+30 et propageait `TrialLastSeenUtc` dans le conteneur partagé.
- **Les captures 150 % de la 1.0.2 étaient simulées** : faute de session Windows à 144 DPI en CI, `--shots-150-real` se repliait sur une mise à l'échelle simulée ×1,5 tout en écrivant « 144 DPI » par défaut dans `docs/qa-screens/index.md`.

### Corrigé

- **Isolation stricte de l'horloge multi-postes (N1)** :
  - Un poste détecté en avance (`LicenseState.ClockAhead`) reste strictement **Poste lecteur**, n'acquiert jamais `writer.lock`, ne déclenche ni battement ni sauvegarde automatique, et voit toute écriture système (`Store.SystemWrite`, `auth.login`, espace de travail, mise à jour de `TrialLastSeenUtc`) refusée dans le conteneur partagé.
  - Suppression des horodatages de fichiers (`File.GetLastWriteTimeUtc`) des indices de date ; la référence fiable ne retient que les dates marquées fiables (`TrustedClock` sur les entrées d'audit, carte `StationClocks` par identifiant de poste, `TrustedLastSeenUtc` local du poste non suspect et plancher `AppInfo.ReleaseDate`), en ignorant toute entrée future au-delà de `MaxForwardJumpDays`.
  - Libellé complet de la barre d'état (`Horloge en avance (jj/mm/aaaa) - lecture seule`, U8), récupération automatique après remise à l'heure, sortie de secours par phrase de récupération conservée (y compris sur une base 1.0.2 polluée) et alerte non bloquante « horloge en retard » (`ClockBehind`).
- **Contrôle DPI 150 % réel et barre latérale (N3)** :
  - Suppression du repli simulé ×1,5 et des valeurs par défaut `144`/`true` dans `Tests_101_Layout.cs` ; `--shots-150-real` et `T115` exigent un DPI effectif `GetDpiForWindow` mesuré dans `[143, 145]` et échouent à 96 DPI ; l'étape CI configure 144 DPI avant exécution et vérifie `--probe-dpi-150`.
  - Mise à l'échelle des icônes de la barre latérale (`SidebarNavButton.ComputeLayoutMetrics`) et correction du calcul de largeur pour que `Ctrl+1` à `Ctrl+9` restent complets à 100 %, 125 %, 150 % et 200 % DPI (`T116`).
- **Durabilité des écritures sur disque (§4.3)** : rétablissement de `FileOptions.WriteThrough` et `fs.Flush(true)` dans `Store.AtomicWrite` avant `File.Replace` avec conservation de `.bak` et repli automatique vérifié sur `.bak` en cas de fichier tronqué (`T117`).
- **Mode sombre appliqué à chaud (§4.4)** : réapplication récursive complète (`Theme.ApplyToTree` sur `MainForm`, pages en cache, onglets `UiTabControl`, fiches travail, en-tête, barre d'état, toasts, palette, dialogues) lors d'une bascule clair ↔ sombre sans redémarrage, avec contraste AA vérifié sur les KPI (`T118`).
- **Petits défauts d'interface U1–U10 (§5)** :
  - **U1** : largeur dynamique de `header.title` pour afficher `Travail TR-AAAA-NNNNN` sur une ligne à 100 % et 150 % DPI.
  - **U2** : résolution de la colonne « Par » des pièces jointes vers le nom affiché ou initiales de l'utilisateur (« — » si inconnu).
  - **U3** : barre d'outils Facturation maintenue sur une ligne à 1280 px (100 % et 150 %) avec `FlatButton.GhostBtn` bordé et colonnes dimensionnées.
  - **U4** : colonnes Kanban Production dessinées au thème (`OwnerDrawFixed`, cartes et en-têtes colorés) et champs « Sous-traiter » encadrés dans `UiFieldBox`.
  - **U5** : icône vectorielle GDI+ ajoutée sur chacune des 4 cartes KPI de la page *Aujourd'hui*.
  - **U6** : `EmptyStatePanel` avec texte court et bouton d'action sur chaque liste vide (Travaux, Réception, Clients, Livraisons, Facturation, Matériaux, Catalogue) et désactivation des actions dépendantes d'une sélection lorsque aucune ligne n'est sélectionnée.
  - **U7** : conversion des erreurs bloquantes et refus d'écriture vers `Ui.Error` (dialogue modal), les toasts restant réservés aux confirmations et informations.
  - **U8** : libellé complet `Horloge en avance (jj/mm/aaaa) - lecture seule` dans la barre d'état.
  - **U9** : contrôle `UiTabControl` peint au thème en clair et en sombre pour Paramètres et la fiche travail.
  - **U10** : contraste WCAG AA de la barre d'état en mode sombre et visibilité complète de la carte « État du poste » sans masquage sur *Aujourd'hui*.

### Ajouté

- **Tests T111–T124 et journal `docs/regression-1.0.3.md`** : tests de non-régression reproduisant chaque défaut à l'état rouge sur `v1.0.2` puis vert sur `1.0.3`, dont test multi-postes N1 avec déchiffrement du conteneur (`T111`), test négatif DPI (`T115`), contraste mode sombre à chaud (`T118`) et honnêteté documentaire (`T119`).

## 1.0.2 — 16/12/2026

> **Rectification (ajoutée en 1.0.3, historique conservé)** : les mentions ci-dessous sur N1 et les captures 150 % étaient incomplètes ou inexactes dans la livraison initiale 1.0.2 — la protection N1 ne bloquait ni `writer.lock` ni `auth.login` au 1er lancement et se contournait au 2e lancement via l'audit futur et les dates de fichiers ; les captures 150 % de 1.0.2 étaient simulées à 96 DPI faute de session 144 DPI en CI. Ces deux points sont corrigés et vérifiés en **1.0.3**.

Correctif de fiabilité multi-postes et refonte visuelle complète (conformité WCAG AA, thèmes clair/sombre, DPI réel 100–200 %).

### Corrigé

- **Horloge et essai hors ligne entre postes (N1)** : borne de saut maximal vers l'avant (`MaxForwardJumpDays = 2`) empêchant une machine mal réglée d'empoisonner le conteneur partagé ; récupération automatique en écriture dès que l'horloge système revient dans la tolérance ; sortie de secours auditée du gérant par phrase de récupération (« Réinitialiser le suivi de dates… » dans *Paramètres › Licence*) conservant la date de début d'essai ; garde-fou anti-recul M5 maintenu.
- **Stabilité à la fermeture WinForms / Win32 `0xC000041D` (N2)** : surcharge `Dispose(bool)` sur `MainForm`, `ReceptionPage` et `Toast` pour libérer tous les minuteurs WinForms et retirer le filtre de messages `IdleFilter`, et arrêt synchronisé du battement de cœur `NasLock._heartbeat`.
- **Cases à cocher et captures réelles multi-DPI (N3)** : suppression de la double mise à l'échelle des `CheckBox` à 100 %, 125 %, 150 % et 200 % DPI ; ajout de captures réelles sans activation via `PrintWindow` et sous-processus PerMonitorV2 à 144 DPI (`--shots-150-real`).
- **Adresse du laboratoire dans les déclarations MDR et PDF (N4)** : adresse postale du laboratoire exigée avant signature MDR (`SignDeclaration`) et à l'étape 2 de l'assistant ; suppression des virgules orphelines sur les PDF.
- **Changement de son propre mot de passe (N5)** : dialogue dédié « Mon mot de passe… » vérifiant mot de passe actuel, nouveau mot de passe et confirmation, sans verrouiller le compte gérant en cas d'erreur de saisie.
- **Clé locale DPAPI isolée par poste et dossier racine (N6)** : fichier local `station-<hashDossier>-<hashPoste>.dpapi` permettant `--root` partagé entre plusieurs profils ou postes Windows, avec migration transparente depuis `station.dpapi`.
- **Chronologie de l'export FEC (N7)** : tri stable des factures et avoirs émis le même jour (`Facture` avant `Avoir`) avec équilibre strict débit = crédit.
- **Rectifications documentaires et mentions (N8, N9)** : suppression des formulations prohibées et des chemins personnels dans les sources, documents et métadonnées PNG (`T13` étendu).
- **Barre d'état et aide Atelier (N10)** : barre d'état strictement sur une ligne (libellé court « Lecture seule : licence expirée » avec info-bulle complète au survol) et texte d'aide *Paramètres › Atelier* lisible sans troncature ni débordement de 100 % à 200 %.
- **Avoirs en négatif dans les PDF (U13)** : montants HT/TTC et prix unitaire des avoirs affichés en négatif dans le PDF d'avoir.
- **Nettoyage des variables inutilisées (m10)** : code compilé sans variable locale morte dans `Program.cs`, `SettingsUi.cs` et les tests.
- **Verrou mono-écrivain multi-hôte (T67)** : champ `startedUtc` dans `writer.lock` permettant d'identifier de manière fiable le processus détenteur sous Windows comme sous Mono/`dotnet` et de reprendre un PID réutilisé.
- **Rafraîchissement après saisie rapide** : la création d'un travail via « Créer (Entrée) » rafraîchit immédiatement la page active (*Travaux*, *Aujourd'hui*, *Production*).

### Interface

- **Design system centralisé (`Theme`)** : palette sémantique (accent bleu canard `#0E7490`), thèmes **Clair** et **Sombre** (plus option **Système**) conformes WCAG AA, grille d'espacement 4/8 px, échelle typographique Segoe UI / Consolas sans couleur ni police codées en dur dans les pages.
- **Coque épurée** : barre latérale sombre repliable avec icônes vectorielles GDI+ dessinées en code et suppression de la rangée d'onglets dupliquée pour les 12 pages ; en-tête unifié avec recherche globale (`Ctrl+K`), pastille utilisateur et onglets réservés aux fiches travail ouvertes.
- **Contrôles et retour visuel** : `FlatButton` 4 variantes (primaire, secondaire, danger, discret) avec anneau de focus clavier, `UiFieldBox` avec texte indicatif et erreur en ligne, grilles `UiGrid` avec zébrage, absence de traits verticaux et pastilles de statut colorées avec libellé, états vides illustrés (`EmptyStatePanel`) avec bouton d'action, notifications `Toast` empilables non bloquantes remplaçant les boîtes d'information courantes.
- **Parcours clés** : indicateur d'avancement en 6 étapes (*stepper*) sur l'assistant de premier lancement ; 4 cartes KPI dynamiques en tête de la page *Aujourd'hui* ; palette de commandes groupée (`Ctrl+K` : Pages, Actions dont bascule de thème, Travaux, Clients) et raccourcis `Ctrl+1..9`.

### Ajouté

- **Publication de `Etabli.Tests.exe`** : l'exécutable de la suite de tests autonome (`T01–T110`) est désormais publié dans les assets de la release GitHub et vérifié dans `SHA256SUMS.txt`.
- **Tests T81–T110 et planches QA** : non-régression complète des correctifs N1–N10/U13/T67 et de la refonte UI/UX (contrastes WCAG AA clair et sombre, navigation clavier/tabulation/accessibilité, fuites GDI, captures 100 % et 150 % réel PerMonitorV2, planches comparatives avant/après `1.0.1` vs `1.0.2`).

### Notes

- Rectifications documentaires N8 appliquées ; le champ `LicenseCrypto.PublicKeyXml` reste vide dans le dépôt public (hors étape éditeur).

## 1.0.1 — 16/12/2026

Correctif de stabilisation et d'interface après la 1.0.0 (assistant de premier lancement, chiffrement multi-postes, PDF WinAnsi, comptabilité/FEC, restauration à chaud, refonte de tous les écrans 100 % et 150 % DPI).

### Corrigé

- **Assistant — mot de passe maître (B1)** : validation de la robustesse du mot de passe corrigée (ne rejette plus les mots de passe forts contenant des chiffres et symboles) et jauge en direct protégée contre toute exception.
- **Assistant — finalisation et catalogue d'exemple (B2)** : l'ouverture de la session gérant se fait avant l'installation du catalogue d'exemple, les initiales techniques sont conservées, et une erreur en cours de finalisation ne laisse plus de compte orphelin bloquant une seconde tentative.
- **Assistant — création différée du coffre (B3)** : le dossier de données n'est plus écrit avant le clic final sur « Terminer » ; un abandon aux étapes 1 à 5 ne laisse aucun fichier orphelin ni état bloqué.
- **Documents PDF WinAnsi (B4)** : tous les octets supérieurs ou égaux à 128 et les caractères spéciaux (`\`, `(`, `)`) sont encodés en échappement octal conforme, éliminant les libellés tronqués ou corrompus dans les factures, BL, déclarations MDR et étiquettes.
- **Restauration de sauvegarde en direct (B5)** : la restauration recharge immédiatement le conteneur en mémoire sans nécessiter de redémarrage, vérifie l'archive avant toute modification, rejette les chemins hostiles, crée un instantané de sécurité avant remplacement et ne supprime jamais les pièces référencées, archivées ou récentes (< 24 h).
- **Exports comptables FEC et ventes CSV (M1)** : code client auxiliaire `CompAuxNum` généré et stable (`C00001`, …), avoirs passés en sens comptable inverse (Crédit 411 / Débit 701 / Débit 445710), totaux équilibrés débit = crédit, ventes CSV avec avoirs en négatif.
- **Avoirs et arrondis (M2, m4)** : interdiction d'émettre un avoir sur un avoir ou dépassant le montant restant de la facture d'origine, passage automatique de la facture au statut « avoirée » (exclue des relances), arrondi half-up cohérent sur les remises.
- **Contrôle d'accès à la restauration (M3)** : la restauration exige un utilisateur gérant authentifié et un poste détenteur du verrou d'écriture ; l'intégrité cryptographique de l'archive est vérifiée avant déchiffrement.
- **Période de courtoisie de 15 jours et pluriels (M4, m8)** : ajout de la période de courtoisie de 15 jours après les 14 jours d'essai avant passage en lecture seule, et accord grammatical correct des jours restants dans la barre d'état.
- **Ancres d'essai et détection de recul d'horloge (M5)** : cohérence vérifiée sur trois ancres locales (conteneur, fichier DPAPI, registre utilisateur) avec passage en lecture seule en cas d'horloge incohérente.
- **Verrouillage en lecture seule licence (M6)** : `Store.Save()` refuse toute écriture métier en mode lecture seule (`ReadOnlyException`) ; seules les écritures techniques autorisées (connexion, espace de travail, changement de son propre mot de passe, installation de licence) restent possibles.
- **Clé locale par poste et chiffrement v2 (M7)** : la clé DPAPI est enregistrée dans un fichier local par poste et compte Windows (la phrase de récupération n'est demandée qu'une seule fois sur un nouveau poste) ; normalisation tolérante de la phrase (casse/espaces), sel aléatoire sans biais et enveloppe `AesBox` v2 avec taille chiffrée authentifiée.
- **Verrou mono-écrivain atomique (M8)** : acquisition atomique via `FileMode.CreateNew` et détection fiable d'une seconde instance sur la même machine tant que le processus détenteur est actif.
- **Conteneur illisible protégé (M9)** : un conteneur corrompu ou chiffré avec une mauvaise clé bascule immédiatement en état protégé sans jamais écraser le fichier sur disque, et propose la récupération depuis une sauvegarde.
- **Déclaration MDR Annexe XIII (M10)** : caractéristiques prescrites pré-remplies depuis les lignes du travail et obligatoires à la signature, date de déclaration enregistrée, retour à la ligne et pagination multi-pages des PDF.
- **Anti-rejeu `.dentpack` sur paquets refusés (M11)** : un paquet précédemment refusé (clé changée, erreur de rattachement) reste ré-importable après approbation de la clé ; seuls les imports acceptés alimentent l'anti-rejeu.
- **Quantité par dent, travail facturé et tâches d'exemple (m1, m2, m3)** : décompte automatique du nombre de dents FDI distinctes sur les produits facturés « par dent », désactivation de l'ajout/retrait de lignes sur un travail facturé, et modèles d'étapes installés avec le catalogue d'exemple pour que la génération des tâches fonctionne dès le premier jour.
- **Écriture atomique de `boot.cfg` et ergonomie (m5, m6, m7, m9, m10, m11)** : remplacement atomique sans suppression préalable de `boot.cfg`, utilisation de `Path.Combine` pour le dossier par défaut, fenêtres de connexion centrées sur l'écran, journal de plantage pseudonymisé (nom de machine haché, message tronqué à 300 caractères, mention prudente, retrait de `&attach=`), suppression des variables inutilisées et harmonisation de la documentation.
- **Refonte complète de l'interface WinForms (U1–U14)** : nouvel empilement déterministe `Ui.Stack` / `Ui.Form` éliminant tous les chevauchements et ordres inversés (assistant 6 étapes, connexion, phrase de récupération, poste d'atelier, fiche travail, page Aujourd'hui, barre latérale, réglages), boutons `FlatButton` auto-dimensionnés sans ellipse, barres d'outils fluides, visionneuse 3D plein cadre en vue simple avec centrage automatique, filtre visible « Tous / À livrer / Livrés » dans Livraisons, avoirs affichés en négatif et colonnes de grilles dimensionnées sans troncature à 100 % et 150 % DPI.

### Ajouté

- **Option en ligne de commande `--root <dossier>`** : permet de fixer un dossier racine dédié (usage portable, profils multiples, tests).
- **Suite de non-régression et harnais de layout (T55–T80)** : vérification automatique de tous les écrans et onglets à 100 % et 150 % DPI (avec test négatif T76), parcours UI en processus T77–T79 (dont aller-retour `.dentpack` entre deux profils indépendants) et contrôle de cohérence de version T80.
- **Fumée graphique UI Automation sans vol de focus (`tools/smoke-ui.ps1`)** : pilote `Etabli.exe` sans aucune frappe synthétique ni activation de fenêtre (assistant 6 étapes, connexion, 12 pages, création client/travail, relance et persistance).

## 1.0.0

Première version publiée. C# 5 / .NET Framework 4.x, WinForms, exécutable unique portable, interface entièrement en français, local-first, hors ligne par défaut, aucune dépendance externe. Toutes les données sont chiffrées au repos (conteneur AES-256-CBC + HMAC-SHA256, pièces chiffrées une à une).

### Noyau et sécurité

- Conteneur de données chiffré `data.etdb` (écriture atomique tmp + `.bak`), clé maîtresse protégée par DPAPI (par poste) **et** par une phrase de récupération de 12 mots (PBKDF2-SHA256, 310 000 itérations) ; déverrouillage par phrase sur un autre poste.
- Chaîne d'audit hachée : chaque entrée hache la précédente ; vérification de la chaîne depuis *Paramètres › Journal d'audit* et la palette de commandes ; journal filtrable et exportable en CSV.
- Droits par rôle (gérant, secrétariat, technicien, lecture) appliqués dans la couche domaine, pas seulement dans l'interface ; verrouillage de compte progressif après 5 échecs de connexion ; verrouillage de session après inactivité (15 min par défaut, réglable).
- Verrou mono-écrivain `writer.lock` (battement de cœur 30 s, reprise d'un verrou orphelin au-delà de 2 min) : un seul poste écrit, les autres sont en lecture seule claire avec bouton « Demander la main » ; coupure réseau en cours de session ⇒ passage en lecture seule, jamais de perte silencieuse.
- Sauvegardes chiffrées quotidiennes, à la fermeture, hebdomadaires et mensuelles, rotation 7/4/12 ; restauration vérifiée avec instantané de sécurité préalable ; dossier de sauvegarde paramétrable.
- Aucune donnée de santé n'est jamais écrite en clair sur le disque ; les sorties (PDF, CSV, exports) sont des actions volontaires de l'utilisateur.

### M1 — Aujourd'hui

Page d'accueil entièrement calculée (aucune donnée inventée) : livraisons du jour et du lendemain, retards, essayages du jour, travaux sans tâche planifiée, dossiers MDR incomplets, lots périmés et périmant sous 30 jours, stock sous le seuil, lots rappelés, BL livrés non facturés, factures en retard, état de la sauvegarde du jour, du verrou et de la licence. Chaque ligne de travail s'ouvre d'un double-clic.

### M2 — Clients, praticiens et patients

- Cabinets : fiche complète (coordonnées, adresses de facturation et de livraison, SIRET, remise de facturation, délai de paiement, notes), recherche instantanée, duplication (la clé de confiance n'est jamais copiée), désactivation avec motif audité (suppression possible seulement sans historique).
- Historique par cabinet : travaux, solde dû, praticiens prescripteurs (nom, RPPS), patients.
- Patients identifiés par un **code unique** (`P-00001`, `P-00002`, …) ; nom, prénom, initiales et année de naissance facultatifs selon le réglage de confidentialité (`code` ou `nom`). Aucune donnée de sécurité sociale n'est saisie.

### M3 — Travaux

- Création par **saisie rapide** (`Ctrl+N`) : une ligne de texte décrit cabinet, patient, produits, dents, teintes, dates ; analyse en direct avec aperçu ; `Entrée` crée, `Tab` crée et ouvre la fiche, `Échap` annule. Exemple : `dupont @martin 36 zir A2 +37 +38 pont zir B1 liv=+7j`.
- Numérotation `TR-AAAA-NNNNN` sans trou, par année ; date de livraison promise calculée par défaut (réception + délai du produit le plus long, en jours ouvrés, 11 jours fériés français calculés, Pâques par l'algorithme de Meeus/Jones/Butcher).
- Statuts : reçu → planifié → en cours → contrôle → prêt → livré → facturé ; retour contrôle → en cours (retouche) ; `livré → en cours` interdit (création d'un **refait** lié avec cause obligatoire) ; annulation motivée depuis reçu/planifié/en cours/contrôle ; indicateur d'essayage indépendant.
- Fiche travail : lignes (produit du catalogue ou ligne libre « à qualifier », dents FDI via schéma dentaire cliquable adulte/enfant, teintes Vita Classical / 3D-Master / Bleach, matériau, quantité), tâches, matériaux et lots utilisés, dossier MDR, fichiers, livraison, historique ; impressions PDF du bon de travail, de l'étiquette (Code 128 du numéro, 100×50 mm) et de la fiche de production.
- Livraison bloquée si le dossier MDR d'un produit sur mesure est incomplet ; forçage possible par le gérant uniquement, avec motif audité (déclaration signalée « incomplète » sur Aujourd'hui).
- Recherche globale instantanée (numéro, cabinet, patient, produit, lot, dent), grille virtualisée adaptée à de gros volumes.

### M4 — Catalogue, tarifs et kits

Produits (famille, prix HT saisi par le laboratoire, taux et régime de TVA dont exonération article 261-4-1° du CGI et franchise 293 B, unité par dent ou par ensemble, délai standard, alias de saisie rapide, drapeaux dispositif sur mesure et implantable) ; tarifs par cabinet ; paliers de remise par client ou généraux ; kits (matériaux suggérés + modèles d'étapes) ; modèles d'étapes par produit (poste, durée, sous-traitable) ; export CSV ; catalogue d'exemple d'environ 25 produits courants à prix 0,00 €.

### M5 — Production

Vue Kanban des travaux par statut avec compteurs ; « ma file » de l'opérateur connecté (démarrer / terminer avec durée enregistrée) ; affectation à un technicien ; sous-traitance d'une étape (nom, pays — alimente la déclaration) ; contrôle qualité avec points de contrôle par produit (conforme / non conforme / retouche), le non conforme remet le travail en fabrication et peut ouvrir une non-conformité ; retards prévisionnels (durées restantes vs date promise) et charge des opérateurs (capacité 8 h/jour, alerte de surcharge). Génération des tâches depuis les modèles d'étapes du produit.

### M6 — Fichiers et visionneuse 3D

- Pièces jointes par travail, chiffrées, avec SHA-256 et **versionnement** (même nom = nouvelle version, les précédentes sont conservées) ; ouverture temporaire déchiffrée nettoyée à la fermeture.
- Visionneuse 3D logicielle (GDI+, sans OpenGL) pour STL binaire/ASCII, PLY et OBJ : orbite, zoom, pan, fil de fer, **mesure de distance en millimètres** (deux clics), effacement des mesures, capture PNG, décimation d'affichage à 60 000 triangles, comparaison côte à côte d'une version avec la précédente. Fichier invalide ou tronqué ⇒ message clair, jamais de plantage.
- Boîte de réception : dossier surveillé (scanner, mail enregistré, clé USB), liste des nouveaux fichiers, création d'un travail depuis le fichier (pré-remplissage de la saisie rapide) ou association à un travail existant ; après import vérifié, déplacement vers `_importes` ou suppression selon le réglage — jamais de suppression avant import vérifié.
- Export « pour la CAO » : copie en clair des fichiers choisis vers un dossier désigné, avec avertissement « contenu non chiffré ». Aucune intégration propriétaire de scanner ou de logiciel de CAO (voir README).

### M7 — Matériaux et lots

Matériaux (fabricant, référence, GTIN, indication, marquage CE, traçabilité exigée, seuil d'alerte, unité) ; réception de stock par saisie ou **scan GS1** (AI 01 GTIN, 10 lot, 17 péremption, 21 série ; formes brutes ou lisibles) ; **FEFO** (le lot proposé est celui de péremption la plus proche, en état « ok » et non périmé ; lots périmés, en quarantaine ou rappelés refusés ; choix d'un autre lot avec motif) ; sorties de stock liées aux travaux, mouvements justifiés (entrée, correction, perte) — jamais de modification directe d'une quantité ; alertes de péremption (périmé, moins de 30 jours) et de seuil ; étiquettes de lot en PDF (Code 128) ; **rappel de lot** : liste exacte des travaux, cabinets, patients (codes) et dates concernés — y compris dans les archives annuelles — exportable en CSV, et incident qualité ouvert automatiquement.

### M8 — Documents imprimés

Bon de travail A4 (Code 128 du numéro, cabinet, patient selon réglage, schéma dentaire, lignes, instructions, dates), étiquette de colis 100×50 mm, fiche de production atelier, bon de livraison, feuille de route de tournée. Tous les PDF sont produits par le logiciel (WinAnsi, accents français corrects), sans dépendance.

### M9 — Dossier MDR (aide à la conformité)

Pour chaque travail contenant au moins un produit marqué « dispositif sur mesure » : **déclaration de conformité** construite selon l'Annexe XIII du règlement (UE) 2017/745 (fabricant, sites de fabrication, sous-traitants, identification des dispositifs, matériaux avec fabricant/référence/lot/marquage CE, patient par code ou nom, praticien et RPPS, caractéristiques prescrites, exigences non satisfaites et motifs, texte légal paramétrable) ; refus de génération si un matériau tracé n'a pas de lot ; **signature par ré-authentification** du responsable MDR ou du gérant ; versions successives avec motif, l'ancienne restant consultable « remplacée » ; PDF chiffré avec empreinte SHA-256 enregistrée ; **fiche de traçabilité patient** en PDF ; conservation 10 ans par défaut, 15 ans pour les produits implantables, à compter de la mise sur le marché (livraison), avec blocage des suppressions pendant la durée et purge gérant après échéance (jamais les factures). Avertissement permanent : « Texte fourni à titre d'aide ; il appartient au fabricant de le valider (voir docs/mdr.md). » Aucune déclaration automatique aux autorités.

### M10 — Livraisons et tournées

Bons de livraison regroupant les travaux prêts d'un même cabinet (`BL-AAAA-NNNNN`) ; modes remise en main propre, transporteur (nom, n° de suivi — aucun appel à un transporteur) ou tournée ; passage à « livré » avec contrôle du dossier MDR et forçage gérant motivé ; impression du BL et de la feuille de route d'une tournée pour un jour donné ; scan d'un numéro de travail ou de BL au clavier.

### M11 — Facturation

Facturation mensuelle par cabinet : brouillon avec aperçu détaillé, émission immuable (`FA-AAAA-NNNNN`), corrections par **avoir lié** (`AV-…`, montant et motif) ; TVA calculée ligne par ligne (régimes exonéré 261-4-1° du CGI, normal 20/10/5,5 %, franchise 293 B), totaux par taux ; mentions légales de facture (identité du laboratoire et du client, numérotation séquentielle, dates, catégorie d'opération, TVA, échéance, pénalités de retard et indemnité forfaitaire de recouvrement — textes paramétrables) ; règlements avec imputation automatique ou manuelle et contre-passation motivée (jamais de suppression) ; relances : liste des factures échues et courrier PDF **à envoyer par vos soins** ; statut de paiement et solde client calculés ; exports comptables : journal des ventes CSV, **FEC** 18 colonnes (à contrôler avec votre comptable) et archive ZIP mensuelle des factures (PDF + CSV). Pas de facturation électronique normée dans cette version (voir `docs/mdr.md` et `docs/decisions.md`).

### M12 — Archives annuelles

Clôture annuelle avec simulation préalable : les travaux livrés depuis plus de 12 mois (réglable) et facturés partent dans `archive-AAAA.etdb` chiffré en lecture seule, remplacés par un index minimal ; ils restent consultables et imprimables (déclarations, fiches), couverts par la recherche et les rappels de lots ; factures, BL, règlements, utilisateurs et audit restent dans le conteneur principal ; opération atomique (en cas d'interruption, rien ne change).

### M13 — Pointage atelier

Mode poste léger `Etabli.exe --atelier` (même exécutable, plein écran) : jumelage par fichier `atelier.etpair` protégé par une phrase (PBKDF2) exporté depuis *Paramètres › Atelier* ; opérateurs identifiés par leurs initiales et un **PIN à 4 chiffres** (jamais le mot de passe du compte) ; scan ou saisie du numéro de travail puis Démarrer / Pause / Terminé / Problème. Le poste d'atelier **n'écrit jamais** dans le conteneur : chaque action produit un événement chiffré (AES + HMAC) dans `events\<POSTE>\`, ingéré par le poste écrivain toutes les 30 s avec validation complète (MAC, opérateur actif, travail existant, transition légale, anti-rejeu) ; un événement invalide est rejeté sans application partielle et signalé. Révocation d'un opérateur ou régénération de la clé : les jumelages précédents deviennent invalides.

### M14 — Échange signé avec les cabinets (`.dentpack`)

Identité d'échange RSA-2048 par installation, clé publique exportée en `.dentkey`, **empreinte** SHA-256 affichée par groupes à comparer à voix haute au téléphone ; paquets signés (RSA PKCS#1 v1.5 / SHA-256) pour le bon de travail reçu du cabinet, la déclaration de conformité et les statuts renvoyés ; **scellement** (RSA-OAEP + AES-256-CBC + HMAC, vérifié avant déchiffrement) dès que le nom du patient voyage ou que la clé du cabinet est connue ; import strict : vérification de signature, de SHA-256 et de taille de chaque fichier, expiration, anti-rejeu, chemins hostiles refusés (traversal, zip imbriqué, bombes), confiance explicite au premier contact (TOFU), **alerte bloquante en cas de clé modifiée** ; création d'un travail `recu` avec lignes mappées au catalogue par alias (aucun prix repris du paquet) et proposition de mise à jour si la référence externe existe déjà ; journal des échanges. Aucun compte, aucun serveur : le fichier voyage par e-mail, clé USB ou dossier partagé, et le logiciel n'envoie jamais lui-même de courriel.

### M15 — Statistiques

Période au choix (mois, trimestre, année, 12 derniers mois) : travaux par mois et par statut, chiffre d'affaires HT par mois (factures émises, avoirs déduits, graphique à barres intégré), top cabinets par chiffre d'affaires, délai moyen réception → livraison, travaux en retard, livraisons promises sous 7 jours, charge à venir (tâches et heures) ; rapport qualité trimestriel en PDF. Aucune donnée nominative de patient dans les statistiques.

### M16 — Qualité et incidents

Registre des incidents (réclamation, non-conformité, incident, autre ; gravité ; description ; mesures ; clôture) relié aux travaux et aux rappels de lots ; rapport trimestriel PDF ; aucun envoi automatique aux autorités — le logiciel affiche que les incidents graves sont à déclarer par vos soins sur le portail de l'ANSM.

### M17 — Administration, RGPD, reprise de données

- Import CSV de reprise (clients, prescripteurs, catalogue, matériaux, lots) : séparateur `;` ou `,`, UTF-8/ANSI détectés, décimales à la virgule, **aperçu sans écriture** avec rapport d'erreurs, import atomique tout-ou-rien, audité.
- Utilisateurs et rôles, changement de mot de passe, désactivation ; journal d'audit filtrable et exportable avec vérification de la chaîne.
- **Export RGPD d'un patient** : CSV de ses travaux + ZIP de ses pièces déchiffrées (dossier choisi, sortie volontaire) ; **anonymisation refusée tant que la durée de conservation MDR n'est pas écoulée** (l'obligation légale prime) ; purge des dossiers MDR arrivés à échéance, avec confirmation tapée, jamais les factures.
- Assistant de premier lancement (voir README) ; registre local de plantages consultable depuis « À propos » ; page « À propos » mentionnant la licence AGPL-3.0 et la disponibilité du code source.

### Interface

Coque à onglets avec barre latérale ; un onglet par travail ouvert, détachable en fenêtre autonome par glissement ou menu contextuel, rattachable ; navigation `Ctrl+Tab` ; palette de commandes `Ctrl+K` ; annulation à un niveau du dernier changement de statut (`Ctrl+Z`, audité) ; thème clair/sombre ; DPI-aware (100 %, 125 %, 150 %) ; espace de travail (onglets ouverts) mémorisé par utilisateur ; verrouillage de session après inactivité réglable.

### Licence du logiciel

Essai complet 14 jours sans carte bancaire, 15 jours de courtoisie, puis lecture seule — données et exports toujours accessibles. Tarif : 29,90 € par mois et par site. Code source sous AGPL-3.0.

### Note

Les modules sont livrés dans leur intégralité ; les choix non spécifiés par le cahier des charges sont consignés dans `docs/decisions.md`, la méthode et les résultats des tests dans `docs/QA.md`.
