# Régression v1.1.0 — rouges réels sur v1.0.4, verts sur v1.1.0

Ce journal consigne, pour chaque point du cahier des charges v1.1.0, la sortie **réelle** des tests : d'abord exécutés sur le code **v1.0.4 non modifié** (tag `v1.0.4`, commit `e86f87f`, worktree Git séparé), puis sur le code **v1.1.0** intégré.

Méthode : le fichier de tests `tests/Tests_110_Clock.cs` (T131, T132) a été copié tel quel dans un worktree Git détaché sur le tag `v1.0.4`, compilé avec le même `csc.exe` .NET 4 (`/warn:4 /warnaserror+`, 0 erreur 0 avertissement), puis exécuté (`--only:T131`, `--only:T132`). Aucune source applicative 1.0.4 n'a été modifiée pour obtenir le rouge.

---

## §3.1 — Faux « Horloge en avance » le lundi en multi-postes pendant l'essai (défaut moyen, priorité n° 1)

| Test | Défaut couvert | Rouge sur `v1.0.4` (`e86f87f`) | Vert sur `v1.1.0` |
|---|---|---|---|
| `T131` | Absence réelle vendredi → lundi (J+3), puis J+10 et J+30 sans activité intermédiaire : un poste avec historique local jamais bloqué, poste neuf admis dans la tolérance inter-postes | `32 assertions, 21 échec` (`EXIT=1`) | `32 assertions, 0 échec` |
| `T132` | N1 ×4 (non-régression), poste fautif seul en premier (alerte claire, pas d'empoisonnement définitif, phrase de récupération = nettoyage immédiat même session, reprise normale poste remis à l'heure), M5, essai épuisé insensible à l'horloge | `57 assertions, 8 échec` (`EXIT=1`) | `57 assertions, 0 échec` |

### Extraits réels du rouge (v1.0.4)

T131 — le lundi (J+3), poste 2 avec historique local ET poste 3 neuf sont bloqués « Horloge en avance » alors que rien ne prouve une avance :

```
== T131 poste2 lundi == ClockAhead=True | Mode=readonly | Jours=0 |
  Status=Horloge en avance (21/12/2026) - lecture seule
  - T131 poste 2 lundi J+3 : aucun ClockAhead
  - T131 poste 2 lundi J+3 : mode trial (attendu [trial], eu [readonly])
  - T131 poste 2 lundi J+3 : 11 jours restants (attendu [11], eu [0])
  - T131 poste 2 J+10 : aucun ClockAhead
  - T131 poste 2 J+30 : statut sans mention d'horloge
    (Horloge en avance (17/01/2027) - lecture seule)
T131 : 32 assertions, 21 échec
```

T132 — cas du poste fautif seul en premier : sur v1.0.4 le poste sain **adopte** la date future du poste fautif (pas même de lecture seule), et la sortie de secours **refuse** de nettoyer :

```
  ECHEC: T132 cas 5 poste sain : lecture seule (date de début future)
  ECHEC: T132 cas 5 poste sain : incohérence d'horloge signalée
  ECHEC: T132 cas 5 : alerte claire (date future, vérifier Windows ou phrase de récupération)
  ECHEC: T132 cas 5 : ResetTrialTracking nettoie la date future (plus de refus)
    -> L'horloge actuelle (17/12/2026) est antérieure au début d'essai
       enregistré (16/01/2027).
  ECHEC: T132 cas 5 : début d'essai nettoyé à J0 (attendu [2026-12-17], eu [2027-01-16])
T132 : 57 assertions, 8 échec
```

### Vert sur v1.1.0 (extraits réels)

```
  [T131 poste3 lundi] ClockAhead=False | Mode=trial | Jours=11
  [T131 poste2 J+30] ClockAhead=False | Mode=readonly | Jours=0 |
    Status=Lecture seule : licence expirée
T131 Absence reelle vendredi lundi J+3 J+10 J+30 : 3899 ms, echecs: 0
32 assertions, 0 échec

  [T132 poste sain J0] Mode=readonly | Inconsistent=True | AlerteFutur=True
  [T132 poste fautif remis à l'heure] ClockAhead=False | Mode=trial | Jours=14
T132 N1 empoisonnement recuperation M5 essai epuise : 5845 ms, echecs: 0
57 assertions, 0 échec
```

Correctif : règle `InterStationAheadDays = 7` + exigence d'absence d'ancre locale plausible (détail dans `docs/decisions.md` §7).

### Non-régressions horloge (toutes vertes sur v1.1.0)

`T81` (417 ms, 0 échec), `T83` (1804 ms, 0 échec), `T111` (3676 ms, 0 échec), `T112` (2387 ms, 0 échec), `T113` (1853 ms, 0 échec), `T114` (939 ms, 0 échec), `T125` (3137 ms, 0 échec), `T126` (2552 ms, 0 échec), `T127` (4206 ms, 0 échec), `T128` (1765 ms, 0 échec), `T129` (2626 ms, 0 échec), `T130` (2760 ms, 0 échec).

Adaptation unique `// 1.1.0` : **T82** (`tests/Tests_102_Fixes.cs`). Son assertion « message horloge en avance explicite » à J+31 incarnait l'ancienne règle qu'un saut de date est une avance ; la règle 1.1.0 traite ce cas (historique local, aucune écriture postérieure d'un autre poste) comme une absence : expiration normale en lecture seule à J+31, ancre partagée non empoisonnée. L'intention du test — aucune propagation de date future, récupération automatique au retour de l'horloge (J+5 → `trial`, 9 jours, inscriptible) — reste intégralement vérifiée et verte.

---

## §3.2 à §3.6 — fonctions commerciales nouvelles (tests nouveaux, pas de défaut 1.0.4 à montrer rouge)

Les chantiers §3.2 (installeur CI), §3.3 (licence/activation), §3.4 (sûreté des données, montants, MDR/FEC), §3.5 (à propos, mentions) et §3.6 (documentation) ajoutent des fonctions : leurs tests T133–T140 vérifient le comportement **1.1.0** et n'existent pas sur le code 1.0.4 (ils ne compilent pas avec les sources 1.0.4, qui n'ont ni `AboutUi`, ni `Fec`, ni l'écran Licence 1.1.0). Conformément au cahier des charges, le rouge-sur-1.0.4 s'applique aux défauts (§3.1 ci-dessus) ; les sorties réelles vertes de T133–T140 sont consignées dans les rapports de chantier et la suite complète.

| Test | Chantier | Vert v1.1.0 (extrait réel) |
|---|---|---|
| `T133` | §3.4 migrations sans perte | `81 assertions, 0 échec` — fixtures 1.0.0 et 1.0.4 ouvertes, entités identiques, sauvegarde pré-migration identique octet par octet, idempotence, clé inconnue conservée, conteneur corrompu intact |
| `T134` | §3.4 montants | `2 441 assertions, 0 échec` — aucun `double`/`float` monétaire (scan source + calcul réel), arrondi demi-supérieur, TVA 550/2000 pb, somme lignes = totaux = FEC au centime |
| `T135` | §3.2 installeur | `23 assertions, 0 échec` — source unique `AppInfo.Version`, métadonnées, `[UninstallDelete]` vide, `AssemblyFileVersion` = version |
| `T136` | §3.3 écran Licence | `18 assertions, 0 échec` — 4 états exacts, tarif, boutons masqués si vides |
| `T137` | §3.3 injection | `17 assertions, 0 échec` — licence de test acceptée, refus précis (autre cabinet, expirée, émise pour un autre logiciel, illisible), `PublicKeyXml == ""` sans variable |
| `T138` | §3.5/§3.6 chaînes interdites | `4 081 assertions, 0 échec` — 17 documents clients balayés, aucune mention interdite, aucun chemin personnel, aucun marqueur de travail restant ni GUID |
| `T139` | §3.5 MDR/FEC | `101 assertions, 0 échec` — liste exacte des champs manquants, FEC 18 colonnes, équilibré, numérotation continue |
| `T140` | §3.4 sauvegardes | `19 assertions, 0 échec` — sauvegarde à la demande, restauration avec confirmation tapée + instantané de sécurité, export horodaté identique octet par octet |

---

## Suite complète — 3 passes consécutives

`dist\Etabli.Tests.exe` (T01–T140), binaire final 1.1.0 (`ReleaseDate` 2026-12-25), même machine, horloge Windows réelle :

```
passe 1 : 223755 assertions, 0 échec   (EXIT=0)
passe 2 : 223755 assertions, 0 échec   (EXIT=0)
passe 3 : 223755 assertions, 0 échec   (EXIT=0)
```

Build correspondant (`build.cmd`, C# 5, `/warn:4 /warnaserror+`) : « Compilation reussie : dist\Etabli.exe et dist\Etabli.Tests.exe / Sans avertissement » ; `dist\Etabli.exe` = 1 107 456 octets (< 2 Mo).

Démarrage à froid (5 lancements `--root`, fenêtre détectée par UIA) : `1101,4 ; 820,1 ; 938,6 ; 839,2 ; 820,5 ms` — médiane **839,2 ms** (< 1,5 s).

Fumée UIA locale (`tools\smoke-ui.ps1`) : `=== FUMEE UIA REUSSIE en 41,3 s ===` (12 pages, création client + travail via saisie rapide, persistance confirmée après relance, 0 fichier imprévu, 0 crash). Mesure de focus : 17 changements détectés pendant les phases de saisie, **identiques sur l'exe v1.0.4 dans le même environnement le même jour** (le zéro de la v1.0.4 avait été mesuré sur un poste plus calme) : attribué à l'environnement du poste de mesure, pas au logiciel.

---

## Rejeu réel sur `dist\Etabli.exe --root` (horloge Windows réelle, 25/12/2026)

Méthode : bases fictives chiffrées préparées hors de l'application (laboratoire fictif « Labo Rejeu Fictif », identifiants fictifs), pilotage UI Automation sans vol de focus, ancre registre machine nettoyée avant chaque scénario, conteneur inspecté après exécution.

### S1 — vendredi → lundi (le défaut signalé en 1.0.4)

Base initialisée par le poste B le mardi 22/12/2026 (J-3), poste A **neuf** ouvert le vendredi 25/12/2026 :

```
v1.0.4 (exe réel, tag v1.0.4) :
  BARRE: Horloge en avance (25/12/2026) - lecture seule | Poste lecteur
         (horloge en avance) | Gerant Fictif - gérant | 2 alerte(s)
  WRITERLOCK: False
v1.1.0 (exe réel) :
  BARRE: Essai : 11 jours restants | Poste écrivain | Gerant Fictif - gérant |
         Données : donnees-partagees
  WRITERLOCK: True
  CONTIENT 'Essai : 11 jours restants': True
  CODE SORTIE: 0
  conteneur : TrialLastSeenUtc=2026-12-25 mis à jour, StationClocks=2 postes
```

### S2 — N1 : base gelée 30 jours, poste neuf l'ouvre

Base initialisée par le poste B le 25/11/2026 (J-30), poste A neuf ouvert le 25/12/2026 — le poste reste lecteur, rien n'est pollué :

```
v1.1.0 :
  BARRE: Horloge en avance (25/12/2026) - lecture seule | Poste lecteur
         (horloge en avance) | 1 alerte(s)
  WRITERLOCK: False
  conteneur : TrialStartedAt=2026-11-25, TrialLastSeenUtc=2026-11-25 (intact)
```

### S3 — base initialisée à une date future (poste fautif seul en premier, cas 5)

Base initialisée par le poste fautif le 24/01/2027 (futur), poste sain ouvert le 25/12/2026 :

```
v1.1.0 :
  BARRE: Horloge système incohérente - lecture seule | 2 alerte(s)
  CONTIENT 'incohérente': True
  conteneur : TrialStartedAt=2027-01-24 (intact), alerte « située dans le futur »
  (vérifier les dates Windows des postes ou utiliser la phrase de récupération)
```

Les données restent consultables et exportables ; les écritures utilisateur sont refusées (`EnsureWritable`), la phrase de récupération (Paramètres, gérant) nettoie la date future et rétablit l'écriture dans la même session (couvert par T132).

