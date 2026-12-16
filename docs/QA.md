# Rapport d'assurance qualité — Établi v1.0.1

Ce document rend compte des méthodes **et des résultats réels** de la passe de qualité de la v1.0.1 (correctifs B1–B5, M1–M11, U1–U14, m1–m11) : sorties de `build.cmd`, nombre d'assertions, fumée UI Automation sans vol de focus et points non vérifiables sur le poste de build. Le journal rouge → vert des nouveaux tests est consigné dans `docs/regression-1.0.1.md`.

## Modules livrés

| Module | Statut |
|---|---|
| M1 — Aujourd'hui (tableau de bord) | livré |
| M2 — Travaux (bons, saisie rapide, fiche) | livré |
| M3 — Production (tâches, file, contrôle qualité) | livré |
| M4 — Réception fichiers / visionneuse 3D | livré |
| M5 — Clients / praticiens / patients | livré |
| M6 — Catalogue, tarifs, kits, modèles d'étapes | livré |
| M7 — Matériaux et lots (FEFO, quarantaine, rappel) | livré |
| M8 — Dossier d'aide à la conformité MDR (déclaration Annexe XIII, traçabilité) | livré |
| M9 — Sous-traitance (tâche sous-traitable, alimente la déclaration) | livré |
| M10 — Livraisons (bons, remise/transporteur) | livré |
| M11 — Facturation mensuelle (TVA par ligne, exports comptables) | livré |
| M12 — Statistiques (activité, qualité, rapport trimestriel) | livré |
| M13 — Échange signé `.dentpack` (jumelage, TOFU, scellement) | livré |
| M14 — Archives annuelles | livré |
| M15 — Sauvegardes chiffrées, restauration | livré |
| M16 — Multi-postes NAS (verrou mono-écrivain) | livré |
| M17 — Poste d'atelier (`--atelier`, PIN, événements chiffrés) | livré |

## Chaîne de build

- Compilateur : `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe` (C# 5 strict).
- `build.cmd` : étapes application puis tests (`/warn:4 /warnaserror+ /optimize+ /codepage:65001`), étape de signature facultative via `ET_SIGN_CERT` / `ET_SIGN_PASSWORD` (non exécutée : pas de certificat sur le poste).
- Résultat réel de la dernière passe (recopié de la sortie du compilateur, zéro erreur et zéro avertissement) :

```
[1/3] Compilation de Etabli.exe...
Microsoft (R) Visual C# Compiler version 14.8.10001.0
for C# 5
Copyright (C) Microsoft Corporation. All rights reserved.
[2/3] Compilation de Etabli.Tests.exe...
Compilation reussie : dist\Etabli.exe et dist\Etabli.Tests.exe
Sans avertissement (option /warn:4 /warnaserror+).
```

- Sorties : `dist\Etabli.exe` (`1 009 664` octets, < 2 Mo, portable, icône 6 tailles, manifeste `dpiAware`/`asInvoker`) et `dist\Etabli.Tests.exe` (même base + suite).
- Sources C# (`src\*.cs` et `tests\*.cs`), toutes en UTF-8 **avec BOM**, référencées de façon identique dans `app.rsp`, `tests.rsp` et `tests-check.rsp`.

## Tests d'acceptation et de non-régression (T01–T80)

Suite autonome dans `tests\Tests.cs` et `tests\Tests_101_*.cs` : mini-framework d'assertions, horloge injectée (`Clock.Now` fixée au 2026-03-10 10:00), aucun `%APPDATA%` réel touché, code de sortie non nul si échec. Exécution réelle de la dernière passe complète (durée totale : 438 107 ms / ~7,3 min) :

```
179522 assertions, 0 échec
```

Mesures de performance T49 (jeu complet : 20 000 travaux, 60 000 lignes, 100 000 entrées d'audit) :

```
T49 FastJsonWriter.Serialize : 708 ms (56349 Kio JSON)
T49 AesBox.Encrypt           : 676 ms
T49 Save                     : 2031 ms
T49 Load                     : 2299 ms
T49 memoire de travail       : 220 Mo
T49 Performance              : 9166 ms, echecs: 0
```

Tous les seuils du cahier des charges sont tenus : sauvegarde < 2,5 s, ouverture < 3 s, vérification de la chaîne d'audit < 3 s, recherche < 100 ms, mémoire < 400 Mo, `Etabli.exe` < 2 Mo, aucune pile réseau hors mise à jour facultative désactivée par défaut, aucun fichier hors liste dans le dossier de données (T50), mentions interdites absentes des sources et docs (T13) et de l'interface (T51), harnais de layout `T74–T76` vert à 100 % et 150 %, parcours UI en processus `T77–T79` et cohérence de version `T80` verts.

## Fumée graphique UI Automation (`tools/smoke-ui.ps1`) et captures

Exécutée réellement sur Windows contre `dist\Etabli.exe --root <dossier jetable>` sans aucune frappe clavier/souris synthétique ni vol de focus (`0` changement de fenêtre active pendant les phases de saisie), à l'échelle réelle Windows **144 DPI (150 %)** relevée par `GetDpiForWindow` :

```
DPI effectif (GetDpiForWindow) : 144 (150 %)
[OK] Assistant 6 etapes termine
[OK] Connexion gerant reussie
[OK] 12 pages parcourues et verifiees (root > 100 px, grilles > 60 px)
[OK] Client 'Cabinet Fumee UIA' cree
[OK] Travail cree via saisie rapide (QuickEntryDialog)
[OK] Fermeture propre session 1 (exit 0)
[OK] Persistance confirmee apres relance (client + travail presents)
[OK] Fermeture propre session 2 (exit 0)
[OK] Fichiers verifies : boot.cfg, data.etdb, key.etk presents ; 0 fichier imprevu ; 0 crash-*.txt
Mesure focus : changements pendant les phases de saisie = 0
=== FUMEE UIA REUSSIE en 55,3 s ===
```

50 captures PNG sans focus (`Control.DrawToBitmap` à 100 % et 150 % pour l'assistant 1–6, la connexion, les 12 pages, la fiche travail, l'atelier et la visionneuse 3D simple/comparée) sont archivées dans `docs/qa-screens/` et générées par `Etabli.Tests.exe --shots`.

## Ce qui n'a pas pu être vérifié sur le poste

- **Partage réseau SMB réel (NAS multi-postes)** : le verrou `writer.lock` et l'absence de réécriture de `key.etk` sont testés en multi-dossiers / multi-threads locaux (T04, T66, T67), pas entre deux PC distincts sur partage SMB.
- **Impression réelle et scanner** : aucun périphérique physique ; les documents sont produits en PDF et l'import de scan est testé sur fichiers.
- **Compilation de l'installeur Inno Setup** : `installer\Etabli.iss` est fourni et vérifié par T80 (version `1.0.1`), mais Inno Setup n'est pas installé sur le poste de build ; la distribution portable zip + exe est produite par la CI.
- **Signature de code (Authenticode)** : aucun certificat sur le poste (`ET_SIGN_CERT` facultatif).

## Vérifications manuelles conseillées avant diffusion commerciale

1. Tester le verrou multi-postes sur un vrai partage réseau SMB entre deux postes Windows distincts.
2. Imprimer un bon de travail, une déclaration MDR et une facture depuis un lecteur PDF.
3. Renseigner `LicenseCrypto.PublicKeyXml`, signer l'exécutable et compiler l'installeur `installer\Etabli.iss` si un installeur est diffusé.

