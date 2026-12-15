# Établi

[![Build & tests](https://github.com/PierreLO812/ProTooth/actions/workflows/build.yml/badge.svg)](https://github.com/PierreLO812/ProTooth/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/PierreLO812/ProTooth)](https://github.com/PierreLO812/ProTooth/releases/latest)
[![Licence AGPL-3.0](https://img.shields.io/badge/licence-AGPL--3.0-blue.svg)](LICENSE)
[![Plateforme](https://img.shields.io/badge/plateforme-Windows%2010%2F11-0078D6.svg)](docs/installation.md)
[![Tests](https://img.shields.io/badge/tests-160%20439%20assertions-success.svg)](docs/QA.md)

Établi est un logiciel de gestion pour laboratoire de prothèse dentaire, pour Windows 10/11 (64 bits). Il est **local-first** : toutes les données restent sur votre poste ou sur votre dossier réseau, chiffrées ; le logiciel ne fait **aucun appel réseau** et n'envoie **aucune télémétrie**.

- Un seul exécutable portable, `Etabli.exe`, sans installation obligatoire ni dépendance.
- Interface en français, pilotable au clavier.
- Code source ouvert sous licence **AGPL-3.0** (voir `LICENSE` et la page « À propos » du logiciel).
- Version : **1.0.0**.

## Démarrage en 1 clic

Téléchargez **`Etabli.exe`** depuis la [dernière version publiée](https://github.com/PierreLO812/ProTooth/releases/latest), mettez-le où vous voulez, double-cliquez. C'est tout : aucun droit administrateur, aucune installation, aucune dépendance. L'assistant de premier lancement crée le coffre de données chiffré (AES-256) et vous affiche votre **phrase de récupération** de 12 mots — notez-la sur papier.

Le périmètre couvert : cabinets clients et praticiens prescripteurs, patients, bons de travail (avec saisie rapide au clavier), catalogue et tarifs, production (tâches, file opérateur, contrôle qualité), réception de fichiers de scan et visionneuse 3D, matériaux et lots avec traçabilité, dossier d'aide à la conformité au règlement (UE) 2017/745 (déclaration de conformité Annexe XIII et fiche de traçabilité), livraisons et tournées, facturation mensuelle avec TVA par ligne et exports comptables, échange signé de fichiers `.dentpack` avec les cabinets, statistiques, archives annuelles, sauvegardes chiffrées et multi-postes sur NAS.

> Vocabulaire volontairement prudent : Établi est un outil d'**aide à la conformité**. Il produit des documents et conserve des traces ; il n'établit pas à votre place la conformité de vos dispositifs, qui reste la responsabilité du fabricant. Voir `docs/mdr.md`.

## Installation

### Version portable (recommandée pour essayer)

1. Récupérez `Etabli.exe` depuis la [dernière version publiée](https://github.com/PierreLO812/ProTooth/releases/latest) (ou le ZIP de distribution accompagné de `LICENSE`).
2. Copiez-le où vous voulez (dossier local, dossier réseau, clé USB — il fonctionne depuis n'importe quel dossier, y compris amovible).
3. Double-cliquez : l'assistant de premier lancement s'ouvre (voir ci-dessous).

Aucun droit administrateur n'est nécessaire. Le mode portable fonctionne depuis une clé USB ou un dossier réseau ; seul le dossier de données, choisi à l'assistant, doit être accessible en écriture.

### Programme d'installation (Inno Setup)

Le dépôt contient `installer/Etabli.iss`, un script Inno Setup 6 prêt à compiler (menu *Tools › Compile* d'Inno Setup, ou `ISCC.exe Etabli.iss`). Il produit `Etabli-Setup-1.0.0.exe` :

- installation **par utilisateur**, sans droits administrateur, dans `%LOCALAPPDATA%\Programs\Établi` ;
- icône de bureau facultative, groupe du menu Démarrer, langue française ;
- association facultative des extensions `.dentpack` et `.dentkey` (le double-clic ouvre Établi ; l'import d'un paquet se fait ensuite depuis la page Échange) ;
- la **désinstallation ne supprime jamais vos données** (ni `%APPDATA%\Etabli`, ni le dossier de données choisi à l'assistant).

Le script n'est pas distribué compilé : si vous compilez l'installeur vous-même, vérifiez le certificat de signature que vous souhaitez appliquer (voir plus bas).

## Premier lancement : l'assistant

Au premier démarrage, un assistant en six étapes configure le logiciel :

1. **Emplacement des données** : dossier local ou dossier réseau (NAS), créé si besoin ; c'est là que vivent le conteneur chiffré `data.etdb`, la clé `key.etk` et les pièces `files\`. Test d'écriture immédiat.
2. **Votre laboratoire** : raison sociale (obligatoire), forme juridique, SIRET, adresse, téléphone, email.
3. **Compte gérant** : identifiant, nom affiché, initiales techniques, mot de passe maître avec jauge de robustesse.
4. **Phrase de récupération** : 12 mots générés par le logiciel, affichés **une seule fois**. Notez-les sur papier, hors de l'ordinateur : ils permettent de rouvrir les données si la clé du poste est perdue. Une case confirme que vous les avez notés.
5. **Validation** : vous recopiez deux des douze mots tirés au hasard, pour vérifier votre note.
6. **Options** : catalogue d'exemple (environ 25 produits courants, **prix à 0,00 € à renseigner par vous** — aucune liste de prix « officielle » n'est embarquée) et dossier de réception des scans (facultatif, modifiable plus tard).

Ensuite : connexion avec le compte gérant, puis la fenêtre principale s'ouvre sur la page *Aujourd'hui*. Sur un autre poste pointant vers le même dossier de données, le logiciel demande la **phrase de récupération** (la clé DPAPI du poste d'origine n'y est pas lisible) — saisissez les 12 mots.

**Avertissement important** : les données sont chiffrées (AES-256). Sans la phrase de récupération **et** sans le poste d'origine, elles sont indéchiffrables — c'est le comportement voulu. Il n'existe aucun contournement.

## Licence du logiciel

- **Essai complet de 14 jours**, sans carte bancaire ni engagement. Toutes les fonctions sont disponibles.
- À l'issue de l'essai : **15 jours de courtoisie**, puis le logiciel passe en **lecture seule**.
- En lecture seule, **vos données et vos exports restent toujours accessibles** : consultation, impression, PDF, CSV, sauvegarde, restauration et export complet des pièces ne sont jamais bloqués. Rien n'est verrouillé contre vous.
- Tarif de l'éditeur : **29,90 € par mois et par site**. La licence est un fichier signé, vérifié hors ligne, que vous installez depuis *Paramètres › Licence* (bouton d'achat affiché seulement si l'éditeur a configuré un lien).
- Code source sous **AGPL-3.0** : vous pouvez étudier, modifier et redistribuer le logiciel selon les termes de cette licence.

## Ce que le logiciel ne fait PAS

Par choix de périmètre (et pour rester un simple outil de gestion, pas un dispositif médical), Établi ne couvre volontairement pas :

- **Sécurité sociale** : pas de SESAM-Vitale, pas de FSE, pas de lecture de carte Vitale ou de CPS, pas de tiers payant.
- **Dossier médical partagé** : pas d'accès DMP / Mon espace santé, pas de MSSanté.
- **Nomenclatures de remboursement** : pas de codes LPP ni CCAM, pas de bases de remboursement ; les tarifs du catalogue sont des **listes locales saisies et modifiables par le laboratoire**, sans plafond ni logique « 100 % Santé » gérés par le logiciel.
- **Diagnostic** : aucune détection, conception ou aide au diagnostic automatique (analyse de caries ou de scans, proposition de design) ; pas d'IA clinique dans le code ni dans l'interface.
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
