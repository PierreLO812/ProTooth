# Établi

[![Release](https://img.shields.io/github/v/release/PierreLO812/ProTooth)](https://github.com/PierreLO812/ProTooth/releases/tag/v1.1.0)
[![Licence AGPL-3.0](https://img.shields.io/badge/licence-AGPL--3.0-blue.svg)](LICENSE)
[![Plateforme](https://img.shields.io/badge/plateforme-Windows%2010%2F11-0078D6.svg)](docs/installation.md)

Établi est un logiciel de gestion pour laboratoire de prothèse dentaire, pour Windows 10/11 (64 bits). Il est **local-first** : toutes les données restent sur votre poste ou sur votre dossier réseau, chiffrées ; le logiciel ne fait **aucun appel réseau**, n'envoie **aucune télémétrie**, et **aucune donnée n'est envoyée sur Internet**.

- Deux façons d'installer : un **programme d'installation en un clic** (`Etabli-Setup-1.1.0.exe`, sans droits administrateur) ou un **exécutable portable unique** (`Etabli.exe`), sans dépendance.
- Configuration requise : Windows 10 ou 11 ; le composant logiciel nécessaire (.NET Framework 4.x) est inclus dans Windows.
- Interface en français (thème clair / sombre à chaud, WCAG AA), pilotable au clavier, vérifiée à 100 %, 125 %, 150 % et 200 % DPI.
- Code source ouvert sous licence **AGPL-3.0** (voir `LICENSE` et l'onglet « À propos » du logiciel).
- Version : **1.1.0** ([notes de version et téléchargement v1.1.0](https://github.com/PierreLO812/ProTooth/releases/tag/v1.1.0)).

Guide utilisateur complet : `docs/guide.md` — installation, mise à niveau et multi-postes : `docs/installation.md`.

## Démarrer (Premiers pas)

Trois façons de passer à Établi 1.1.0 :

1. **Installation en un clic** (recommandée) : téléchargez `Etabli-Setup-1.1.0.exe` depuis la [version 1.1.0 publiée](https://github.com/PierreLO812/ProTooth/releases/tag/v1.1.0) et double-cliquez : installation sans droits administrateur, raccourcis créés, désinstallation propre depuis le Panneau de configuration — **qui ne supprime jamais vos données**.
2. **Version portable** : récupérez `Etabli.exe` (ou le ZIP portable `Etabli-1.1.0-portable.zip` accompagné de `LICENSE` et de la documentation), copiez-le où vous voulez (dossier local, dossier réseau, clé USB) et double-cliquez. Aucune installation, aucune dépendance.
3. **Mise à niveau depuis 1.0.x, sans perte** : si vous utilisez déjà Établi 1.0.0 à 1.0.4, lancez simplement l'installeur 1.1.0 par-dessus l'installation existante (ou remplacez `Etabli.exe` en mode portable). Vos données, le dossier choisi et les raccourcis sont conservés ; une sauvegarde de sécurité est créée automatiquement avant la migration.

Au premier lancement, l'assistant en 6 étapes configure le dossier de données chiffré (AES-256), votre laboratoire, le compte gérant et le catalogue d'exemple sans blocage, puis vous affiche votre **phrase de récupération** de 12 mots — notez-la sur papier et conservez-la précieusement. L'option `--root <dossier>` permet aussi de choisir un dossier racine dédié (mode portable ou multi-profils).

Le périmètre couvert : cabinets clients et praticiens prescripteurs, patients, bons de travail (avec saisie rapide au clavier), catalogue et tarifs, production (tâches, file opérateur, contrôle qualité), réception de fichiers de scan et visionneuse 3D, matériaux et lots avec traçabilité, dossier d'aide à la conformité au règlement (UE) 2017/745 (déclaration de conformité Annexe XIII et fiche de traçabilité), livraisons et tournées, facturation mensuelle avec TVA par ligne et exports comptables, échange signé de fichiers `.dentpack` avec les cabinets, statistiques, archives annuelles, sauvegardes chiffrées avec restauration en direct et multi-postes sur NAS.

> Vocabulaire volontairement prudent : Établi est un outil d'**aide à la conformité**. Il produit des documents et conserve des traces ; il n'établit pas à votre place la conformité de vos dispositifs, qui reste la responsabilité du fabricant. Voir `docs/mdr.md`.

## Installation

### Version portable (recommandée pour essayer)

1. Récupérez `Etabli.exe` depuis la [version 1.1.0](https://github.com/PierreLO812/ProTooth/releases/tag/v1.1.0) (ou le ZIP portable `Etabli-1.1.0-portable.zip` accompagné de `LICENSE` et de la documentation, ainsi que `Etabli.Tests.exe` pour rejouer la suite de vérifications sans recompiler).
2. Copiez-le où vous voulez (dossier local, dossier réseau, clé USB — il fonctionne depuis n'importe quel dossier, y compris amovible).
3. Double-cliquez : l'assistant de premier lancement s'ouvre (voir ci-dessous).

Aucun droit administrateur n'est nécessaire. Le mode portable fonctionne depuis une clé USB ou un dossier réseau ; seul le dossier de données, choisi à l'assistant (ou via `--root <dossier>`), doit être accessible en écriture.

### Programme d'installation (recommandé)

L'installeur officiel `Etabli-Setup-1.1.0.exe` est publié avec chaque version, construit et vérifié avant publication :

- installation **par utilisateur**, sans droits administrateur, dans `%LOCALAPPDATA%\Programs\Établi` ;
- si Établi est ouvert pendant l'installation, il est fermé proprement automatiquement ;
- icône de bureau facultative, groupe du menu Démarrer, langue française ;
- association facultative des extensions `.dentpack` et `.dentkey` (le double-clic ouvre Établi ; l'import d'un paquet se fait ensuite depuis la page Échange) ;
- **mise à niveau sur place** : lancer l'installeur d'une nouvelle version par-dessus l'installation existante conserve les données, le dossier choisi et les raccourcis ;
- la **désinstallation ne supprime jamais vos données** (ni `%APPDATA%\Etabli`, ni le dossier de données choisi à l'assistant) — un message de fin le rappelle.

Le dépôt contient aussi `installer/Etabli.iss`, le script Inno Setup 6 correspondant, si vous préférez compiler l'installeur vous-même (menu *Tools › Compile* d'Inno Setup, ou `ISCC.exe Etabli.iss` ; le script attend `dist\Etabli.exe` — lancez `build.cmd` d'abord).

## Premier lancement : l'assistant

Au premier démarrage, un assistant en six étapes configure le logiciel (rien n'est écrit sur le disque avant la validation finale à l'étape 6) :

1. **Emplacement des données** : dossier local ou dossier réseau (NAS), créé si besoin ; c'est là que vivent le conteneur chiffré `data.etdb`, la clé `key.etk` et les pièces `files\`. Test d'écriture immédiat.
2. **Votre laboratoire** : raison sociale (obligatoire), forme juridique, SIRET, adresse, téléphone, email.
3. **Compte gérant** : identifiant, nom affiché, initiales techniques, mot de passe maître avec jauge de robustesse.
4. **Phrase de récupération** : 12 mots générés par le logiciel, affichés **une seule fois**. Notez-les sur papier, hors de l'ordinateur : ils permettent de rouvrir les données si la clé du poste est perdue. Une case confirme que vous les avez notés.
5. **Validation** : vous recopiez deux des douze mots tirés au hasard, pour vérifier votre note.
6. **Options** : catalogue d'exemple (25 produits courants avec modèles d'étapes, **prix à 0,00 € à renseigner par vous** — aucune liste de prix « officielle » n'est embarquée) et dossier de réception des scans (facultatif, modifiable plus tard).

Ensuite : connexion avec le compte gérant, puis la fenêtre principale s'ouvre sur la page *Aujourd'hui*. Sur un autre poste pointant vers le même dossier de données, le logiciel demande la **phrase de récupération** une seule fois pour enregistrer la clé locale protégée par DPAPI de ce poste et de ce compte Windows ; les lancements suivants ne la redemandent plus.

**Avertissement important** : les données sont chiffrées (AES-256). Sans la phrase de récupération **et** sans un poste déjà déverrouillé, elles sont indéchiffrables — c'est le comportement voulu. Il n'existe aucun contournement.

## Multi-postes et sauvegardes

- **Plusieurs postes peuvent travailler sur le même dossier de données** partagé (NAS ou serveur de fichiers) : un seul poste écrit à la fois (verrou d'écriture), les autres consultent en lecture seule et peuvent « Demander la main » d'un clic.
- **Sauvegardes locales** : quotidiennes, hebdomadaires et mensuelles, chiffrées, conservées sur votre poste ou votre réseau. *Paramètres › Sauvegardes* propose « Sauvegarder maintenant », la restauration avec confirmation, et l'export d'une sauvegarde vers une clé USB. **Aucune sauvegarde n'est envoyée sur Internet.**

## Licence du logiciel

- **Essai complet de 14 jours**, sans carte bancaire ni engagement. Toutes les fonctions sont disponibles.
- À l'issue de l'essai : **15 jours de courtoisie** (toutes les fonctions restent actives avec rappel discret), puis le logiciel passe en **lecture seule**.
- En lecture seule, **vos données et vos exports restent toujours accessibles** : consultation, impression, PDF, CSV, sauvegarde, restauration et export complet des pièces ne sont jamais bloqués. Rien n'est verrouillé contre vous.
- Tarif de l'éditeur : **29,90 € HT par mois et par site**. L'écran *Paramètres › Licence* affiche l'état exact de votre essai (jours restants, courtoisie, lecture seule ou licence active) et permet d'activer votre licence — un fichier vérifié hors ligne — en collant son contenu ou en important le fichier `.etlic`. Éditeur : AMELO 1927 — contact@amelo1927.com (bouton d'achat affiché seulement si l'éditeur a configuré un lien).
- Code source sous **AGPL-3.0** : vous pouvez étudier, modifier et redistribuer le logiciel selon les termes de cette licence. L'onglet « À propos » du logiciel rappelle qu'aucune donnée n'est envoyée sur Internet.

## Ce que le logiciel ne fait PAS

Par choix de périmètre (et pour rester un simple outil de gestion, pas un dispositif médical), Établi ne couvre volontairement pas :

- **Sécurité sociale** : aucun échange avec les organismes d'assurance maladie, aucune lecture de carte de patient ou de carte de professionnel de santé, pas de tiers payant.
- **Dossier médical partagé** : pas d'accès DMP / Mon espace santé, pas de MSSanté.
- **Nomenclatures de remboursement** : aucune nomenclature ni base de remboursement intégrée ; les tarifs du catalogue sont des **listes locales saisies et modifiables par le laboratoire**, sans plafond réglementaire géré par le logiciel.
- **Diagnostic** : aucune analyse clinique automatisée, aucune aide au diagnostic (analyse de caries ou de scans, proposition de conception) ; pas d'IA clinique dans le code ni dans l'interface.
- **Portail web ou application mobile** : aucun.
- **Connecteurs cloud de scanners** : pas d'intégration 3Shape Communicate, Medit Link ou DS Core. Les fichiers de scan arrivent par dossier surveillé, clé USB ou paquet signé.
- **CAO/FAO** : pas de CAO-FAO intégrée, pas d'envoi aux machines. La visionneuse 3D est une visionneuse ; l'export vers votre CAO se fait par copie de fichiers dans un dossier que vous choisissez.
- **Déclarations aux autorités** : pas de télétransmission vers l'ANSM ni Eudamed. Le registre d'activité et la déclaration vous incombent (voir `docs/mdr.md`) ; le logiciel affiche au plus un rappel du numéro d'enregistrement que vous saisissez.
- **Comptabilité et paie** : pas de comptabilité complète, pas de paie. Les exports comptables (CSV, FEC) sont fournis **à faire contrôler par votre comptable**.

## Compiler depuis les sources

Prérequis : Windows 10/11 avec .NET Framework 4.x actif (inclus dans Windows). Aucun Visual Studio, aucun NuGet, aucune dépendance.

```
build.cmd
```

Le script utilise le compilateur livré avec Windows (`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`) avec les options `/warn:4 /warnaserror+ /codepage:65001` : la compilation doit produire **zéro erreur et zéro avertissement**. Sorties : `dist\Etabli.exe` (application) et `dist\Etabli.Tests.exe` (suite de tests autonome ; code de sortie non nul en cas d'échec).

La signature de code est facultative : si les variables d'environnement `ET_SIGN_CERT` (chemin d'un fichier `.pfx`) et `ET_SIGN_PASSWORD` sont définies, `build.cmd` signe les deux exécutables avec `signtool`. Sans certificat, Windows peut afficher un avertissement SmartScreen au premier lancement : c'est le comportement normal pour un exécutable non signé ; faites vérifier l'empreinte du fichier téléchargé.

Pour les règles de contribution (C# 5 uniquement, zéro avertissement, tests obligatoires), voir `CONTRIBUTING.md`.

## Structure du dépôt

```
build.cmd, app.rsp, tests.rsp, scratch.rsp   compilation (3 étapes, csc de Windows)
LICENSE                                      AGPL-3.0 complète
PROMPT_V1.md                                 cahier des charges de la v1.0
api-index.txt                                index de l'API publique de la couche domaine
Etabli.manifest, Etabli.ico, make_icon.py    identité de l'application
src\                                         52 fichiers C# (namespace Etabli), un fichier par responsabilité
tests\                                       suite de tests autonome
installer\Etabli.iss                         script Inno Setup 6 (installation par utilisateur)
tools\                                       scripts de vérification
dist\                                        sorties de build (ignorées par git)
docs\                                        guide, installation, raccourcis, mdr, rgpd, etc.
reference-toothvibe\                         fichiers de référence en lecture seule (même éditeur)
```

Dans `src\` : la couche domaine est le `Store` (classe partielle répartie en `Store*.cs`, toute écriture passe par lui : permission, modification, audit, sauvegarde) ; l'interface est constituée de pages (`TodayPage`, `WorkUi`, `ProductionUi`, `FilesUi`, `ClientsUi`, `CatalogUi`, `MaterialsUi`, `DeliveryUi`, `BillingUi`, `ExchangeUi`, `StatsUi`, `SettingsUi`) et de la coque `MainForm` (onglets, palette de commandes, raccourcis). Le point d'entrée `Program.cs` gère l'assistant, le déverrouillage du coffre, la licence, la connexion et le verrou mono-écrivain.

## Documentation

- `docs/installation.md` — poste seul, multi-poste NAS, poste d'atelier, sauvegardes, pertes de mot de passe ou de phrase.
- `docs/guide.md` — guide utilisateur, module par module.
- `docs/raccourcis.md` — raccourcis clavier et grammaire de la saisie rapide.
- `docs/mdr.md` — note d'aide à la conformité au règlement (UE) 2017/745 (à valider par le fabricant).
- `docs/rgpd.md` — données personnelles, conservation, droits des patients.

Ces documents sont des notes d'information prudentes, pas des conseils juridiques : vérifiez avec un conseil juridique ou votre fédération professionnelle (UNPPD).
