# Rapport d'assurance qualité — Établi v1.0.2

Ce document rend compte des méthodes **et des résultats réels** de la passe de qualité de la v1.0.2 (correctifs N1–N10, U13, m10, T67 et refonte UI/UX §5–§6). Le journal rouge → vert des tests `T81`–`T110` et du diagnostic `0xC000041D` est consigné dans `docs/regression-1.0.2.md`.

## Modules livrés

| Module | Statut |
|---|---|
| M1 — Aujourd'hui (tableau de bord, 4 cartes KPI) | livré |
| M2 — Travaux (bons, saisie rapide, fiche, onglets de fiches) | livré |
| M3 — Production (tâches, file, contrôle qualité) | livré |
| M4 — Réception fichiers / visionneuse 3D | livré |
| M5 — Clients / praticiens / patients | livré |
| M6 — Catalogue, tarifs, kits, modèles d'étapes | livré |
| M7 — Matériaux et lots (FEFO, quarantaine, rappel) | livré |
| M8 — Dossier d'aide à la conformité MDR (déclaration Annexe XIII, adresse obligatoire, traçabilité) | livré |
| M9 — Sous-traitance (tâche sous-traitable, alimente la déclaration) | livré |
| M10 — Livraisons (bons, remise/transporteur) | livré |
| M11 — Facturation mensuelle (TVA par ligne, avoirs en négatif, exports comptables / FEC chronologique) | livré |
| M12 — Statistiques (activité, qualité, rapport trimestriel) | livré |
| M13 — Échange signé `.dentpack` (jumelage, TOFU, scellement) | livré |
| M14 — Archives annuelles | livré |
| M15 — Sauvegardes chiffrées, restauration | livré |
| M16 — Multi-postes NAS (verrou mono-écrivain `PID + startedUtc`, isolation horloge N1, `.dpapi` par poste N6) | livré |
| M17 — Poste d'atelier (`--atelier`, PIN, événements chiffrés) | livré |

## Chaîne de build

- Compilateur : `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe` (C# 5 strict).
- `build.cmd` : étapes application puis tests (`/warn:4 /warnaserror+ /optimize+ /codepage:65001`), étape de signature facultative via `ET_SIGN_CERT` / `ET_SIGN_PASSWORD` (non exécutée : pas de certificat sur le poste).
- Résultat réel de la passe de livraison (zéro erreur et zéro avertissement) :

```text
[1/3] Compilation de Etabli.exe...
Microsoft (R) Visual C# Compiler version 14.8.10001.0
for C# 5
Copyright (C) Microsoft Corporation. All rights reserved.
[2/3] Compilation de Etabli.Tests.exe...
Compilation reussie : dist\Etabli.exe et dist\Etabli.Tests.exe
Sans avertissement (option /warn:4 /warnaserror+).
```

- Sorties : `dist\Etabli.exe` (`1 070 592` octets, < 2 Mo, portable, icône 6 tailles, manifeste `PerMonitorV2,PerMonitor` / `asInvoker`) et `dist\Etabli.Tests.exe` (`1 453 568` octets, livré dans la release `v1.0.2`).
- Sources C# (`src\*.cs` et `tests\*.cs`) en UTF-8 **avec BOM**, référencées à l'identique dans `app.rsp`, `tests.rsp` et `tests-check.rsp`.
- Optimisation cryptographique : `Pbkdf2.Derive` (PBKDF2-HMAC-SHA256, `310 000` itérations) accéléré via Win32 CNG `bcrypt.dll` (`BCryptDeriveKeyPBKDF2`) avec repli géré bit-à-bit identique (`dk=16/32/48/64` vérifiés identiques).

## Tests d'acceptation et de non-régression (T01–T110)

Suite autonome (`tests\Tests.cs`, `tests\Tests_101_*.cs`, `tests\Tests_102_*.cs`) : horloge injectée (`Clock.Now` fixée au `2026-03-10 10:00`), aucun `%APPDATA%` réel touché, code de sortie non nul si échec, exécutée **10 fois de suite** avec code de sortie `0` :

```text
201519 assertions, 0 échec
```

Mesures notables de la passe :
- **T49 Performance** (20 000 travaux, 60 000 lignes, 100 000 entrées d'audit) : `FastJsonWriter.Serialize 991 ms (56349 Kio)`, `AesBox.Encrypt 693 ms`, `Save 1394 ms`, `Load 1650 ms`, `mémoire de travail 188 Mo`, `Total 8211 ms, echecs: 0`.
- **T100 Contrastes WCAG AA** (15 paires en mode clair et 15 paires en mode sombre) : toutes ≥ `4,57:1` (`Text/Bg = 16,77` clair / `16,30` sombre, `Muted/Bg = 7,12` / `6,96`, `Ok/OkBg = 4,57`, `Warn/WarnBg = 6,37`, `Danger/DangerBg = 5,30`).
- **T109 Handles GDI** (200 changements de page) : `avant=860, apres=860 (delta=0)` (`avant=76, apres=76, delta=0` isolément), `LiveTimerCount == 0`.
- **T13 étendu** : `70` fichiers sources/docs/outils et `174` fichiers PNG de `docs/qa-screens` scannés, `0` mention interdite et `0` chemin utilisateur personnel.
- **Temps de démarrage (5 lancements à froid sur base fictive `--root`, hors assistant)** : `2 591,5 ms ; 2 226,9 ms ; 1 858,9 ms ; 1 835,0 ms ; 2 647,4 ms` — médiane `2 226,9 ms` jusqu'à `"Connexion - Établi"` (à titre de comparaison : `1 410 ms` à chaud en session préchauffée ; `643 ms` médiane pour un exécutable WinForms minimal vide sur le même poste Windows 11). Écart au seuil cible `< 1,5 s` documenté : coût de démarrage à froid du CLR .NET 4, de `System.Web.Extensions` (`JavaScriptSerializer`) et de l'inspection antimalware sur binaire non signé.

## Fumée graphique UI Automation (`tools/smoke-ui.ps1`)

Exécutée réellement sur Windows contre `dist\Etabli.exe --root <dossier jetable>` sans aucune frappe clavier/souris synthétique ni vol de focus (`0` changement de fenêtre active pendant les phases de saisie), à l'échelle réelle Windows **144 DPI (150 %)** relevée par `GetDpiForWindow` :

```text
DPI effectif (GetDpiForWindow) : 144 (150 %)
[OK] Assistant 6 etapes termine
[OK] Connexion gerant reussie
DPI MainForm (GetDpiForWindow) : 144 (150 %)
[OK] 12 pages parcourues et verifiees (barre laterale + root > 100 px)
[OK] Palette Ctrl+K (recherche + bascule theme sombre/clair + fermeture) verifiee
[OK] Client 'Cabinet Fumee UIA' cree
[OK] Travail cree via saisie rapide (QuickEntryDialog)
[OK] Fermeture propre session 1 (exit 0)
[OK] Persistance confirmee apres relance (client + travail presents)
[OK] Fermeture propre session 2 (exit 0)
[OK] Fichiers verifies : boot.cfg, data.etdb, key.etk presents ; 0 fichier imprevu ; 0 crash-*.txt
Mesure focus : changements pendant les phases de saisie = 0
=== FUMEE UIA REUSSIE en 53,0 s ===
```

## Captures QA et défauts visuels corrigés en relecture (§6.4)

174 PNG archivés dans `docs/qa-screens/` et indexés dans `docs/qa-screens/index.md` :
- `docs/qa-screens/1.0.1/` : base de référence 1.0.1 (100 % / 150 %)
- `docs/qa-screens/1.0.2/` : 58 PNG en thème clair (100 % à 96 DPI via `PrintWindow` sans activation ; 150 % réel à 144 DPI via processus enfant `PerMonitorV2` `--shots-150-real`) + 16 PNG dans `1.0.2/dark/` (thème sombre à 100 %)
- `docs/qa-screens/avant-apres/` : 50 planches comparatives côte à côte `1.0.1` vs `1.0.2`

Défauts visuels détectés pendant la relecture et corrigés avant livraison :
1. **Rognage de 20 px à droite et en bas sur les captures** : corrigé dans le harnais de capture réelle en positionnant la fenêtre à `(0, 0)` avant `PrintWindow(PW_RENDERFULLCONTENT)`.
2. **Stepper et corps de l'assistant tronqués à 150 % DPI** (`src/Wizard.cs`, `tests/Tests_101_Layout.cs`) : augmentation de la hauteur de `WizardStepper` (`52` px), mise à l'échelle proportionnelle et mesure `TextRenderer.MeasureText` pour `"Laboratoire"` et `"Options"`, ajustement des hauteurs des blocs texte aux étapes 1 et 4 (`114` px et `78` px), suivi `_formScale` lors des transitions Suivant/Précédent et mise à l'échelle récursive des sous-panneaux dynamiques lors de `--shots-150-real`.
3. **Cases à cocher géantes et tronquées à 150 % DPI** (`src/Wizard.cs`, grille travaux) : suppression de la double mise à l'échelle et vérification systématique par `T87`/`T89`.
4. **Contrôle automatisé sur les 174 PNG** : aucune bande noire d'artefact `PrintWindow` (maximum `0,08 %` de pixels noirs provenant des glyphes) et aucune trace de chemin personnel (`T13`).

## Ce qui n'a pas pu être vérifié sur le poste

- **Compilation sous Mono (`mcs`)** : `mcs` / Mono 6 n'est pas installé sur le poste Windows de build (`0` avertissement vérifié sous `csc.exe` `/warn:4 /warnaserror+` et variables inutilisées `m10` contrôlées par `T95`, mais compilation `mcs` non exécutée).
- **Partage réseau SMB réel (NAS multi-postes)** : le verrou `writer.lock` (`PID + startedUtc`), l'isolation d'horloge N1 et les fichiers `.dpapi` par poste N6 sont testés localement en multi-dossiers / multi-identités simulées, pas entre deux PC distincts sur partage SMB.
- **Échelles système Windows réelles 125 % et 200 %** : vérifiées par l'audit de layout multi-DPI `T108`, alors que les captures d'écran réelles `PrintWindow` ont été effectuées à 100 % (96 DPI) et 150 % réel (144 DPI).
- **Impression réelle et scanner** : aucun périphérique physique ; les documents sont vérifiés en PDF et l'import de scan est testé sur fichiers.
- **Compilation de l'installeur Inno Setup** : `installer\Etabli.iss` est mis à jour et vérifié (`1.0.2`) par `T80`, mais Inno Setup n'est pas installé sur le poste de build ; la CI publie les assets portables + `Etabli.Tests.exe`.
- **Signature de code (Authenticode) et clé de licence éditeur** : `LicenseCrypto.PublicKeyXml` reste vide à dessein et aucun certificat de signature n'est présent sur le poste.

## Vérifications conseillées avant diffusion commerciale

1. Tester le verrou multi-postes et la gestion d'horloge N1 sur un vrai partage réseau SMB entre deux postes Windows distincts.
2. Imprimer un bon de travail, une déclaration MDR et une facture depuis un lecteur PDF.
3. Renseigner `LicenseCrypto.PublicKeyXml`, signer l'exécutable, compiler l'installeur `installer\Etabli.iss` et revalider auprès de 2 à 3 laboratoires.


