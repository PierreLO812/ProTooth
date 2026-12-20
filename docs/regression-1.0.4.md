# Établi v1.0.4 — Journal de non-régression (Rouge → Vert)

Ce document recense chaque défaut ouvert de la revue v1.0.3 (§3.1–§3.4) et chaque test associé (`T125`–`T130`), la preuve réelle d'échec **rouge** constatée sur `v1.0.3` (`71a9dcbf8aa9752b8bd48c6cb37c537e0131e02f`), et la validation **verte** sur `v1.0.4`.

---

## État de départ reproduit sur v1.0.3 (`71a9dcb`)

- `v1.0.3` (`71a9dcb`) présentait 6 défauts non couverts par `T01–T124`, révélés par `T125–T130` (tests compilés et exécutés à l'identique contre le source `71a9dcb`, avec initialisation harnais `Store.UiAlerts = new List<string>()` retirée de `ResetState`).

---

## Preuves Rouge sur `v1.0.3` (`71a9dcb` + `T125–T130`)

Extraits réels de l'exécution de `dist\Etabli.Tests.exe --only:T125` .. `--only:T130` sur `71a9dcb` (`v1.0.3`) :

```text
== T125 Absence reelle +3 +10 +30 essai et licence ==
  ECHEC: T125 J+3 essai : ClockAhead doit être faux
  ECHEC: T125 J+3 essai : ClockInconsistent doit être faux
  ECHEC: T125 J+3 essai : mode trial (attendu [trial], eu [readonly])
  ECHEC: T125 J+3 essai : poste inscriptible
  ECHEC: T125 J+3 essai : verrou écrivain acquis (L'horloge de ce poste semble en avance (20/12/2026). Corrigez la date et l'heure de Windows puis relancez Établi.)
  EXCEPTION: Etabli.ReadOnlyException: L'horloge de ce poste semble en avance (20/12/2026). Corrigez la date et l'heure de Windows puis relancez Établi.
   à Etabli.Store.EnsureWritable(String action)
   à Etabli.Store.SaveClient(Client c)
T125 Absence reelle +3 +10 +30 essai et licence : 703 ms, echecs: 6
7 assertions, 6 échec
EXIT:1

== T126 Sortie de secours depuis ClockAhead ==
  ECHEC: T126 ResetTrialTracking autorisé depuis ClockAhead avec phrase valide -> L'horloge de ce poste semble en avance (27/12/2026). Corrigez la date et l'heure de Windows puis relancez Établi.
  ECHEC: T126 même session : ClockAhead effacé
  ECHEC: T126 même session : ClockInconsistent effacé
  ECHEC: T126 même session : ReadOnly effacé
  ECHEC: T126 même session : mode trial conservé (4 jours restants) (attendu [trial], eu [readonly])
  ECHEC: T126 même session : 4 jours restants sans rallonge (attendu [4], eu [0])
  ECHEC: T126 même session : verrou écrivain acquis
  ECHEC: T126 réinitialisation auditée
  EXCEPTION: Etabli.ReadOnlyException: L'horloge de ce poste semble en avance (27/12/2026). Corrigez la date et l'heure de Windows puis relancez Établi.
T126 Sortie de secours depuis ClockAhead : 1845 ms, echecs: 9
16 assertions, 9 échec
EXIT:1

== T127 Alertes reelles dans MainForm sans init harnais ==
  ECHEC: T127 Store.UiAlerts initialisé par Store sans intervention du harnais
  ECHEC: T127 M5 barre d'état affiche compteur alerte ('')
  ECHEC: T127 M5 carte État du poste affiche 'en retard'
  ECHEC: T127 Store.UiAlerts non null après ResetState (date incohérente)
  ECHEC: T127 date incohérente barre d'état affiche compteur alerte ('')
  ECHEC: T127 date incohérente carte État du poste affiche 'incohérente'
  ECHEC: T127 Store.UiAlerts non null après ResetState (verrou)
  ECHEC: T127 verrou autre poste barre d'état affiche compteur alerte ('')
  ECHEC: T127 verrou autre poste carte État du poste affiche 'POSTE-RIVAL'
T127 Alertes reelles dans MainForm sans init harnais : 2389 ms, echecs: 9
16 assertions, 9 échec
EXIT:1

== T128 Login sans verrou ne modifie pas data.etdb ==
  ECHEC: T128 data.etdb inchangé après échec login sans verrou (attendu [76cded116fd62a7d7153c9c71377b8a9cd16a191a7c17b03523441f070f1eaab], eu [40c5cd6007f7a9834b400a0a200b05ef2994884cfa519094286c5c8ed4d423b6])
  ECHEC: T128 aucune entrée d'audit auth.fail écrite sans verrou (attendu [1], eu [2])
  ECHEC: T128 data.etdb inchangé (hash SHA-256 identique) après login sans verrou (attendu [76cded116fd62a7d7153c9c71377b8a9cd16a191a7c17b03523441f070f1eaab], eu [1fdbce3843fa5db2e984e2b02a2e2214c684c296014d30146e62599d0e3af4b6])
  ECHEC: T128 nombre d'entrées d'audit en mémoire inchangé (attendu [1], eu [3])
  ECHEC: T128 nombre d'entrées d'audit déchiffrées sur disque inchangé (attendu [0], eu [3])
T128 Login sans verrou ne modifie pas data.etdb : 1047 ms, echecs: 5
7 assertions, 5 échec
EXIT:1

== T129 Format Mois et dialogue Phrase de recuperation ==
  ECHEC: T129 sélecteur Mois au format MM/yyyy ou MMMM yyyy (eu Custom / 'dd/MM/yyyy')
  ECHEC: T129 texte du sélecteur Mois sans jour du mois ('17/12/2026')
  ECHEC: T129 sélecteur Mois affiche 12/2026 (attendu [12/2026], eu [17/12/2026])
  ECHEC: T129 titre explicite du dialogue ('Réinitialiser le suivi de dates') (attendu [Phrase de récupération], eu [Réinitialiser le suivi de dates])
T129 Format Mois et dialogue Phrase de recuperation : 1564 ms, echecs: 4
9 assertions, 4 échec
EXIT:1

== T130 Non-regression N1 2 postes et M5 alerte ==
  ECHEC: T130 M5 Store.UiAlerts non null sans init du harnais
  ECHEC: T130 M5 J+16 => courtoisie (attendu [grace], eu [readonly])
  ECHEC: T130 M5 J-30 => courtoisie maintenue (essai non rallongé) (attendu [grace], eu [trial])
  ECHEC: T130 M5 J-30 => jours restants inchangés (0) (attendu [0], eu [14])
  ECHEC: T130 M5 barre d'état affiche compteur alerte ('')
  ECHEC: T130 M5 carte État du poste affiche 'en retard'
T130 Non-regression N1 2 postes et M5 alerte : 1585 ms, echecs: 6
29 assertions, 6 échec
EXIT:1
```

---

## Preuves Vert sur `v1.0.4`

Extraits réels de `dist\Etabli.Tests.exe --only:T125` .. `--only:T130` sur `v1.0.4` :

```text
== T125 Absence reelle +3 +10 +30 essai et licence ==
T125 Absence reelle +3 +10 +30 essai et licence : 2056 ms, echecs: 0
35 assertions, 0 échec

== T126 Sortie de secours depuis ClockAhead ==
T126 Sortie de secours depuis ClockAhead : 1482 ms, echecs: 0
16 assertions, 0 échec

== T127 Alertes reelles dans MainForm sans init harnais ==
T127 Alertes reelles dans MainForm sans init harnais : 3125 ms, echecs: 0
25 assertions, 0 échec

== T128 Login sans verrou ne modifie pas data.etdb ==
T128 Login sans verrou ne modifie pas data.etdb : 1331 ms, echecs: 0
7 assertions, 0 échec

== T129 Format Mois et dialogue Phrase de recuperation ==
T129 Format Mois et dialogue Phrase de recuperation : 1471 ms, echecs: 0
9 assertions, 0 échec

== T130 Non-regression N1 2 postes et M5 alerte ==
T130 Non-regression N1 2 postes et M5 alerte : 1651 ms, echecs: 0
32 assertions, 0 échec
```

---

## Tableau récapitulatif (Rouge sur `v1.0.3` → Vert sur `v1.0.4`)

| Défaut / Exigence | Test(s) | Rouge sur `v1.0.3` (`71a9dcb`) | Vert sur `v1.0.4` |
| --- | --- | --- | --- |
| §3.1 Absence réelle +3/+10/+30 j (essai & licence) & ancres `\|SUSPECT` | `T125` | 6 échecs / 7 (`ClockAhead` à J+3, `ReadOnlyException`) | **VERT** (35/35, 0 échec) |
| §3.2 Sortie de secours depuis `ClockAhead` (même session) | `T126` | 9 échecs / 16 (`ResetTrialTracking` refusé, `ReadOnlyException`) | **VERT** (16/16, 0 échec) |
| §3.3 Alertes réelles dans `MainForm` sans init harnais (M5, date incohérente, verrou perdu) | `T127` | 9 échecs / 16 (`Store.UiAlerts == null`, 0 alerte affichée) | **VERT** (25/25, 0 échec) |
| §3.4.1 Login sans verrou n'écrit rien dans `data.etdb` | `T128` | 5 échecs / 7 (SHA-256 modifié, +1 `auth.fail`, +2 audits sur disque) | **VERT** (7/7, 0 échec) |
| §3.4.2 & §3.2 UI Sélecteur Mois (`MM/yyyy`) & dialogue `Phrase de récupération` (100 % / 150 %) | `T129` | 4 échecs / 9 (`dd/MM/yyyy` → `17/12/2026`, titre `Réinitialiser le suivi de dates`) | **VERT** (9/9, 0 échec) |
| §4 Non-régression N1 (2 postes J+30 x4) & M5 (J-30 sans rallonge + alerte affichée) | `T130` | 6 échecs / 29 (`Store.UiAlerts == null`, faux `readonly` J+16, alerte absente) | **VERT** (32/32, 0 échec) |

---

## Adaptations volontaires de tests existants (`T01–T124`)

Les adaptations suivantes ont été nécessaires pour refléter strictement la séparation entre poste sain et postes distincts ou la nouvelle version cible, sans affaiblir aucune assertion :

- `T80` (`tests/Tests_101_Release.cs`) : version cible mise à jour de `1.0.3` à `1.0.4` et captures vérifiées dans `docs/qa-screens/1.0.4` (`// 1.0.4 : ...`).
- `T81`, `T82` (`tests/Tests_102_Fixes.cs`) et `T111`, `T112` (`tests/Tests_103_Fixes.cs`) : séparation des dossiers locaux `Boot.RootDir` entre le poste initial à J0 et le poste fautif à J+30 afin de tester un vrai scénario multi-postes N1 distinct d'une absence mono-poste (`// 1.0.4 : ...`).
- `T110` (`tests/Tests_102_Ui.cs`), `T119` & `T124` (`tests/Tests_103_Fixes.cs`) : mise à jour de la version cible `1.0.4` et du répertoire courant `docs/qa-screens/1.0.4/` tout en conservant les vérifications sur les sections `## 1.0.2`, `## 1.0.3` et `## 1.0.4` du `CHANGELOG.md` (`// 1.0.4 : ...`).
- `tests/Tests.cs` (`ResetState`) : suppression de `Store.UiAlerts = new List<string>();` remplacé par `Store.ClearAlerts();` afin que le harnais n'initialise jamais `Store.UiAlerts` à la place de l'application.
