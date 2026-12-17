# Rapport d'assurance qualité — Établi v1.0.3

Ce document rend compte des méthodes **et des résultats réels** de la passe de qualité de la **v1.0.3** (correctif prioritaire N1 d'isolation d'horloge multi-postes, contrôle DPI 150 % strict à 144 DPI, rétablissement de la durabilité disque `WriteThrough` + `Flush(true)`, mode sombre appliqué à chaud, honnêteté documentaire et finition UI U1–U10). Le journal rouge → vert des tests `T111`–`T124` (avec preuves d'échec sur `v1.0.2` `6933c48`) est consigné dans `docs/regression-1.0.3.md`.

## Modules livrés

| Module | Statut |
|---|---|
| M1 — Aujourd'hui (tableau de bord, 4 cartes KPI avec icônes GDI+) | livré |
| M2 — Travaux (bons, saisie rapide, fiche, onglets de fiches `UiTabControl`) | livré |
| M3 — Production (tâches, kanban stylé au thème, contrôle qualité) | livré |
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
| M16 — Multi-postes NAS (verrou mono-écrivain `PID + startedUtc`, isolation stricte horloge N1 sans écriture partagée ni verrou pour poste suspect, `.dpapi` par poste N6) | livré |
| M17 — Poste d'atelier (`--atelier`, PIN, événements chiffrés) | livré |

## Chaîne de build

- Compilateur : `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe` (C# 5 strict).
- `build.cmd` : compilation application puis tests (`/warn:4 /warnaserror+ /optimize+ /codepage:65001`), signature facultative via `ET_SIGN_CERT` / `ET_SIGN_PASSWORD` (ignorée en l'absence de certificat).
- Résultat réel :

```text
[1/3] Compilation de Etabli.exe...
Microsoft (R) Visual C# Compiler version 14.8.10001.0
for C# 5
[2/3] Compilation de Etabli.Tests.exe...
Compilation reussie : dist\Etabli.exe et dist\Etabli.Tests.exe
Sans avertissement (option /warn:4 /warnaserror+).
```

- Sorties : `dist\Etabli.exe` (`1 086 976` octets, < 2 Mo, portable, icône 6 tailles, manifeste `PerMonitorV2,PerMonitor` / `asInvoker`) et `dist\Etabli.Tests.exe` (`1 508 864` octets, publié dans les assets `v1.0.3`).
- `LicenseCrypto.PublicKeyXml` : chaîne vide (`""`) dans le dépôt public.
- Sources C# (`src\*.cs` et `tests\*.cs`) en UTF-8 **avec BOM**, référencées à l'identique dans `app.rsp` et `tests.rsp`.

## Méthode de capture 150 % et contrôle DPI strict (N3)

1. **Suppression du repli simulé** : `RunShots150Real` (`tests/Tests_101_Layout.cs`) n'effectue plus aucun repli ×1,5 sur session 96 DPI et `RunShots` n'initialise plus `sysDpi150 = 144` / `usedReal150 = true` par défaut.
2. **Processus enfant `PerMonitorV2`** : `--shots-150-real` vérifie avant capture que `GetDpiForSystem()` et `GetDpiForWindow` sur la fenêtre sonde sont dans `[143, 145]` (`LayoutAudit.IsStrict150Dpi`), puis contrôle chaque PNG capturé et consigne les valeurs réellement mesurées dans `_dpis150.txt` (sinon code de sortie `2` ou `3`).
3. **Configuration CI (`windows-latest`)** : le workflow `.github/workflows/build.yml` configure l'échelle 150 % (`SystemParametersInfo(SPI_SETLOGICALDPIOVERRIDE=0x009F, +2)` et registre `LogPixels`/`AppliedDPI=144`) puis exécute `.\dist\Etabli.Tests.exe --probe-dpi-150` et bloque le job si la sortie ne correspond pas à `DPI=(143|144|145)`.
4. **Preuve par test négatif (`T115`)** : avec `ETABLI_TEST_FORCE_96_DPI=1`, `.\dist\Etabli.Tests.exe --only:T115` mesure `96` et échoue explicitement (`EXIT:1`) ; sans forçage, il mesure `144` (`EXIT:0`).

## Tests d'acceptation et de non-régression (T01–T124)

Suite autonome (`tests\Tests*.cs`) : horloge injectée (`Clock.Now`), dossiers temporaires isolés (aucun `%APPDATA%` réel touché), code de sortie non nul en cas d'échec, exécutée **10 fois consécutives** avec code de sortie `0` (`0` échec sur les 10 passes) :

```text
207872 assertions, 0 échec
```

Mesures notables relevées sur `v1.0.3` :
- **T49 Performance & Durabilité (§4.3)** (20 000 travaux, 60 000 lignes, 100 000 entrées d'audit, avec `FileOptions.WriteThrough` et `fs.Flush(true)` dans `Store.AtomicWrite`) : `FastJsonWriter.Serialize : 491 ms (59865 Kio JSON)`, `AesBox.Encrypt : 416 ms`, `Save : 1248 ms`, `Load : 1712 ms`, `mémoire de travail : 160 Mo`, `Total 5714 ms, echecs: 0`.
- **T100 Contrastes WCAG AA (clair et sombre)** : toutes les paires ≥ `4,57:1` (`Text/Bg = 16,77` clair / `16,30` sombre, `Muted/Bg = 7,12` / `6,96`, `Ok/OkBg = 4,57`, `Warn/WarnBg = 6,37`, `Danger/DangerBg = 5,30`).
- **T109 Handles GDI** (200 changements de page) : `avant=857, apres=857 (delta=0)` en suite complète (`avant=74, apres=74, delta=0` en exécution isolée), `LiveTimerCount == 0`.
- **T111–T114 Isolation horloge N1** : poste 1 à J+30 (`2027-01-16`) bloqué en lecture seule locale (`Horloge en avance (16/01/2027) - lecture seule`), `AcquiredLock=False`, `0` entrée d'audit future et `TrialLastSeenUtc` intact (`2026-12-17`) dans le conteneur déchiffré après 4 lancements ; poste 2 à la date normale (`2026-12-17`) maintenu en `trial` inscriptible ; récupération sur base 1.0.2 polluée (`T112`), sortie de secours & M5 (`T113`), alerte non bloquante horloge en retard (`T114`).
- **T118 Mode sombre à chaud** : bascule clair → sombre → clair sans recréer `MainForm`, contraste KPI ≥ 4,5:1, `0` contrôle resté en clair.
- **T13 étendu** : `71` fichiers sources/docs/outils et `264` fichiers PNG de `docs/qa-screens` scannés (`569 assertions, 0 échec`), `0` mention interdite et `0` chemin utilisateur personnel.
- **Temps de démarrage local (5 lancements à froid sur base fictive `--root`, UIA)** : `967,6 ms ; 720,3 ms ; 740,8 ms ; 758,2 ms ; 725,2 ms` — médiane **`740,8 ms`** (< 1,5 s).

## Fumée graphique UI Automation (`tools/smoke-ui.ps1`)

Exécutée réellement sur Windows contre `dist\Etabli.exe --root <dossier jetable>` sans frappe synthétique ni vol de focus (`0` changement de fenêtre active pendant les saisies), à l'échelle réelle Windows **144 DPI (150 %)** relevée par `GetDpiForWindow` :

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
=== FUMEE UIA REUSSIE en 38,8 s ===
```

## Captures QA et planches comparatives (`docs/qa-screens/`)

- `docs/qa-screens/1.0.3/` : **66 PNG** en thème clair (100 % à 96 DPI via `PrintWindow` sans activation ; 150 % réel à **144 DPI mesuré** via `--shots-150-real`, y compris `work-files`, `empty-recep`, `clock-ahead`, `hot-dark`) + **16 PNG** dans `1.0.3/dark/` (thème sombre à 100 %).
- `docs/qa-screens/avant-apres/` : **58 planches** comparatives côte à côte `1.0.2` vs `1.0.3`.
- `docs/qa-screens/index.md` : généré exclusivement à partir des DPI mesurés par `GetDpiForWindow`.

## Ce qui n'a pas pu être vérifié sur le poste

- **Compilation sous Mono (`mcs`)** : `mcs` / Mono 6 n'est pas installé sur le poste Windows de build (`0` avertissement vérifié sous `csc.exe` `/warn:4 /warnaserror+` et variables inutilisées contrôlées par `T95`, mais compilation `mcs` non exécutée).
- **Partage réseau SMB réel et horloge Windows avancée sur deux PC physiques** : l'isolation N1, les écritures refusées et l'inspection du conteneur déchiffré sont démontrées sur 2 profils `--root` distincts avec horloge simulée (`Clock.Now`) dans `T111`–`T114`, sans décaler physiquement l'horloge système de Windows de +30 jours sur deux machines distinctes reliées par SMB.
- **Sessions bureau réelles 125 % et 200 %** : vérifiées par l'audit de layout multi-DPI (`T108`, `T116`), tandis que les captures `PrintWindow` ont été effectuées à 100 % (96 DPI) et 150 % réel (144 DPI).
- **Impression physique et scanner** : aucun périphérique physique connecté ; les documents sont vérifiés en PDF et la réception sur fichiers.
- **Compilation de l'installeur Inno Setup** : `installer\Etabli.iss` est à jour (`1.0.3`) et vérifié par `T80`/`T124`, mais `ISCC.exe` n'est pas installé sur le poste ; la CI publie les assets portables + `Etabli.Tests.exe`.
- **Signature Authenticode et clé publique éditeur** : `LicenseCrypto.PublicKeyXml` reste volontairement vide et aucun certificat de signature n'est présent sur le poste.
