# Établi v1.0.3 — Journal de non-régression (Rouge → Vert)

Ce document recense chaque défaut ouvert de la revue v1.0.2 (§4 et §5) et chaque test associé (`T111`–`T124`), la preuve réelle d'échec **rouge** constatée sur `v1.0.2` (`6933c485c957f6b8c0f03e15db78023ae680e3c7`), et la validation **verte** sur `v1.0.3`.

---

## État de départ reproduit sur v1.0.2 (`6933c48`)

- Exécutable `dist\Etabli.exe` (`6933c48`) : `1 070 592` octets.
- Suite existante `T01–T110` sur `v1.0.2` : `201 519 assertions, 0 échec` (d'où la nécessité de nouveaux tests ciblés `T111–T124` pour révéler les régressions).

---

## Preuves Rouge sur `v1.0.2` (`6933c48` + `T111–T124`)

Extraits réels de l'exécution de `dist\Etabli.Tests.exe --only:T111` .. `T124` sur le commit `6933c48` (`v1.0.2`) :

```text
== T111 N1 isolation 2 postes multi-lancements ==
  [T111 Poste1-Lancement1] date=2027-01-16 | ClockAhead=True | ReadOnly=True | AcquiredLock=True | Status=Horloge en avance (16/01/2027) - lecture
  ECHEC: T111 Poste1-Lancement1 : poste en avance ne doit JAMAIS obtenir writer.lock
  [T111 Poste1-Lancement2] date=2027-01-16 | ClockAhead=False | ReadOnly=True | AcquiredLock=True | Status=Lecture seule : licence expirée
  ECHEC: T111 Poste1-Lancement2 : ClockAhead doit rester vrai
  ECHEC: T111 Poste1-Lancement2 : poste en avance ne doit JAMAIS obtenir writer.lock
  [T111 Conteneur déchiffré] TrialLastSeenUtc=2027-01-16 | Audits futurs=auth.login@2027-01-16T10:00:00Z, auth.login@2027-01-16T11:00:00Z
  ECHEC: T111 aucune entrée d'audit future dans le conteneur déchiffré (auth.login@2027-01-16T10:00:00Z, auth.login@2027-01-16T11:00:00Z) (attendu [0], eu [2])
  ECHEC: T111 TrialLastSeenUtc non avancé dans le futur (2027-01-16)
  [T111 Poste2-Normal] date=2026-12-17 | ClockAhead=False | ReadOnly=True | AcquiredLock=True | Status=Lecture seule : licence expirée
  ECHEC: T111 Poste2-Normal : poste à l'heure reste inscriptible
  ECHEC: T111 Poste2-Normal : mode trial maintenu (attendu [trial], eu [readonly])
  ...
27 assertions, 13 échec (EXIT:1)

== T112 N1 indices non fiables et base 1.0.2 polluee ==
  ECHEC: T112 audit non fiable et mtime futurs n'empêchent pas la détection ClockAhead
  ECHEC: T112 poste sain à J+1 ignore la date future non fiable (mode trial) (attendu [trial], eu [readonly])
  ECHEC: T112 poste sain à J+1 reste inscriptible
7 assertions, 3 échec (EXIT:1)

== T113 N1 sortie secours phrase et M5 ==
  ECHEC: T113 champs N1 (StationClocks et TrustedClock) présents
10 assertions, 1 échec (EXIT:1)

== T114 N1 alerte horloge en retard ==
  ECHEC: T114 LicenseState.ClockBehind et ClockBehindMessage existent
5 assertions, 1 échec (EXIT:1)

== T115 N3 DPI 150 strict 144 +/- 1 ==
  ECHEC: T115 RunShots150Real ne contient plus de repli simulé 1.5x
  ECHEC: T115 RunShots n'initialise plus sysDpi150=144 / usedReal150=true par défaut
  ECHEC: T115 LayoutAudit.IsStrict150Dpi(uint) présent
  ECHEC: T115 LayoutAudit.MeasureReal150DpiViaChild présent
4 assertions, 4 échec (EXIT:1)

== T116 N3 raccourcis barre laterale DPI ==
  ECHEC: T116 SidebarNavButton.ComputeLayoutMetrics présent (x36)
72 assertions, 36 échec (EXIT:1)

== T117 Durabilite WriteThrough et bascule bak ==
  ECHEC: T117 Store.AtomicWrite utilise FileOptions.WriteThrough et Flush(true)
5 assertions, 1 échec (EXIT:1)

== T118 Mode sombre applique a chaud ==
  ECHEC: T118 KPI fond sombre à chaud (#FFFFFF)
  ECHEC: T118 aucun contrôle resté en clair après bascule à chaud (...) (attendu [0], eu [58])
  ECHEC: T118 fiche travail ouverte passée en sombre à chaud (16) (attendu [0], eu [16])
  ECHEC: T118 paramètres passés en sombre à chaud (115) (attendu [0], eu [115])
10 assertions, 4 échec (EXIT:1)

== T119 Honnetete documentaire CHANGELOG et index ==
  ECHEC: T119 CHANGELOG.md contient la section 1.0.3
  ECHEC: T119 index.md liste les captures 150 %
  ECHEC: T119 docs/qa-screens/index.md mis à jour pour 1.0.3
5 assertions, 3 échec (EXIT:1)

== T120 UI U1 U2 U3 U8 titre Par Facturation statut ==
  ECHEC: T120 U1 @100% titre tient sans coupure (212 >= 213)
  ECHEC: T120 U2 colonne Par affiche le nom ou initiales (user-gerant)
  ECHEC: T120 U2 colonne Par ne montre pas le GUID brut
  ECHEC: T120 U2 utilisateur inconnu affiche '—' (unknown-guid-9999)
  ECHEC: T120 U3 @100% barre outils Facturation sur une seule ligne (deltaY=80)
  ECHEC: T120 U3 @150% barre outils Facturation sur une seule ligne (deltaY=118)
  ECHEC: T120 U3 GhostBtn a une bordure visible distincte du fond
  ECHEC: T120 U8 libellé complet avec 'lecture seule' (eu [Horloge en avance (16/01/2027) - lecture])
18 assertions, 8 échec (EXIT:1)

== T121 UI U4 U5 U6 U9 kanban KPI etats vides onglets ==
  ECHEC: T121 U4 colonne Kanban stylée (Kanban : Reçus..Prêts, x5)
  ECHEC: T121 U4 _stNom / _stPays encadré par UiFieldBox (x2)
  ECHEC: T121 U5 carte KPI #0..#3 affiche une icône GDI+ (x4)
  ECHEC: T121 U6 Reception/Clients/Delivery/Billing/Materials/CatalogPage EmptyStatePanel (x6)
  ECHEC: T121 U6 Réception : 'Créer un travail depuis ce fichier' désactivé sans sélection
  ECHEC: T121 U9 SettingsPage barre d'onglets sombre (#F0F0F0) & WorkForm TabControl
24 assertions, 20 échec (EXIT:1)

== T122 UI U7 erreurs bloquantes modales ==
  ECHEC: T122 U7 Ui.LastModalErrorMessage présent pour tracer les dialogues modaux
  ECHEC: T122 U7 erreur bloquante (OpenWorkByNumero introuvable) passe par Ui.Error modal (eu: '')
  ECHEC: T122 U7 aucun catch d'erreur bloquante n'utilise Ui.NotifyError (130 restants)
3 assertions, 3 échec (EXIT:1)

== T123 UI U10 contraste barre etat et carte Aujourdhui ==
  ECHEC: T123 U10 contraste barre d'état sombre 'Essai : 14 jours restants' >= 4.5:1 (eu 2,92)
  ECHEC: T123 U10 contraste barre d'état sombre 'Lecture seule (autre poste)' >= 4.5:1 (eu 2,06)
  ECHEC: T123 U10 @100% État du poste entièrement visible sans défilement/masquage (654 <= 583)
  ECHEC: T123 U10 @150% État du poste entièrement visible sans défilement/masquage (981 <= 457)
11 assertions, 4 échec (EXIT:1)

== T124 Version 1.0.3 et workflow CI ==
  ECHEC: T124 AppInfo.Version == 1.0.3 (attendu [1.0.3], eu [1.0.2])
  ECHEC: T124 AssemblyInfo.cs contient 1.0.3
  ECHEC: T124 installer/Etabli.iss contient 1.0.3
  ECHEC: T124 workflow vérifie ou configure 144 DPI
9 assertions, 4 échec (EXIT:1)
```

---

## Tableau récapitulatif (Rouge sur `v1.0.2` → Vert sur `v1.0.3`)

| Défaut / Exigence | Test(s) | Rouge sur `v1.0.2` (`6933c48`) | Vert sur `v1.0.3` |
| --- | --- | --- | --- |
| N1 isolation horloge 2 postes, 0 verrou/audit futur | `T111` | 13 échecs / 27 (`AcquiredLock=True`, `auth.login@2027-01-16`, Poste 2 `readonly`) | **VERT** (27/27, 0 échec) |
| N1 indices non fiables (`File.GetLastWriteTimeUtc`, audit 1.0.2) & récupération | `T112` | 3 échecs / 7 (`ClockAhead` masqué, Poste B `readonly`) | **VERT** (7/7, 0 échec) |
| N1 sortie de secours & conservation M5 | `T113` | 1 échec / 10 (`StationClocks`/`TrustedClock` absents) | **VERT** (12/12, 0 échec) |
| N1 alerte non bloquante « horloge en retard » | `T114` | 1 échec / 5 (`ClockBehind` absent) | **VERT** (7/7, 0 échec) |
| N3 contrôle DPI 150 % strict (144 ±1, échec à 96) | `T115` | 4 échecs / 4 (repli 1,5x & défauts 144/true présents) | **VERT** (10/10, 144 DPI mesuré ; échec prouvé à 96 DPI) |
| N3 raccourcis `Ctrl+1..9` & icônes barre latérale (100–200 %) | `T116` | 36 échecs / 72 (`ComputeLayoutMetrics` absent) | **VERT** (144/144, 0 échec) |
| §4.3 durabilité `AtomicWrite` (`WriteThrough` + `Flush(true)`) + `.bak` | `T117` | 1 échec / 5 (`WriteThrough` / `Flush(true)` absents) | **VERT** (5/5 + `T49` < 2,5 s) |
| §4.4 mode sombre à chaud (KPI contraste ≥ 4,5:1, 0 contrôle clair) | `T118` | 4 échecs / 10 (58+16+115 contrôles restés clairs, KPI `#FFFFFF`) | **VERT** (10/10, 0 contrôle clair) |
| §4.5 honnêteté documentaire (`CHANGELOG.md` + `docs/qa-screens/index.md`) | `T119` | 3 échecs / 5 (`1.0.3` absent) | **VERT** (38/38, 0 échec) |
| U1/U2/U3/U8 titre travail, colonne Par, Facturation 1 ligne, `lecture seule` | `T120` | 8 échecs / 18 (titre coupé, GUID brut, deltaY=80/118, libellé tronqué) | **VERT** (18/18, 0 échec) |
| U4/U5/U6/U9 kanban stylé, icônes KPI, états vides, onglets `UiTabControl` | `T121` | 20 échecs / 24 (`ListBox` brute, 0 icône KPI, 6 états vides manquants, `#F0F0F0`) | **VERT** (24/24, 0 échec) |
| U7 erreurs bloquantes / refus d'écriture en dialogue modal (`Ui.Error`) | `T122` | 3 échecs / 3 (130 `Ui.NotifyError` en `catch`) | **VERT** (3/3, 0 `Ui.NotifyError` bloquant) |
| U10 contraste barre d'état sombre ≥ 4,5:1 & carte « État du poste » visible | `T123` | 4 échecs / 11 (contrastes 2,92 / 2,06 ; carte 654>583 / 981>457) | **VERT** (11/11, 0 échec) |
| §8 version `1.0.3` & workflow CI strict (4 assets, 3 runs, 144 DPI) | `T124` | 4 échecs / 9 (`1.0.2`, workflow sans vérif 144 DPI) | **VERT** (9/9, 0 échec) |

---

## Adaptations volontaires de tests existants (`T01–T110`)

- `T80` (`tests/Tests_101_Release.cs`) : version cible mise à jour de `1.0.2` à `1.0.3` et dossier de captures vérifié sur `docs/qa-screens/1.0.3` (commenté `// 1.0.3 : ...`).
- `T110` (`tests/Tests_102_Ui.cs`) : version cible mise à jour de `1.0.2` à `1.0.3` et présence conjointe des sections `## 1.0.2` et `## 1.0.3` vérifiée dans `CHANGELOG.md` (commenté `// 1.0.3 : ...`).
