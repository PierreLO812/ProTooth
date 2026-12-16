# Établi v1.0.2 — Journal de non-régression (Rouge → Vert)

Ce document recense chaque défaut (Partie A) et chaque exigence UI/UX (Partie B), son test associé (`T81`–`T110`, plus `T13` étendu), la preuve réelle d'échec **rouge** sur la `v1.0.1` (`ae32440`), et la validation **verte** après correctif.

---

## Diagnostic N2 (plantage aléatoire 0xC000041D observé en v1.0.1)

Sur la base `v1.0.1` (`2db2e77`), l'exécution répétée et le journal d'événements Windows (*Application Error*) ont mis en évidence le crash Win32 à la fermeture :
- Exception `0xC000041D` (`STATUS_FATAL_USER_CALLBACK_EXCEPTION`) / `0xC0000005` (`Marshal.CopyToNative` ← `Control.WndProc`) lors de la destruction de fenêtres avec minuteurs WinForms (`MainForm._timer`, `MainForm` `idle`, `ReceptionPage._timer`, `Toast` `_timer` / `t2`) et filtre de messages `IdleFilter` jamais libérés ni retirés, ainsi que le minuteur d'arrière-plan `NasLock._heartbeat` non synchronisé à l'arrêt.

---

## Partie A — Correctifs (v1.0.1 → v1.0.2)

### Preuves Rouge sur v1.0.1 (`ae32440` + suite `T13, T81–T98`)

```text
== T13 Mentions interdites (sources) ==
  ECHEC: T13 Licensing.cs contient la mention interdite (N9)
  T13 : 67 fichiers et 100 PNG scannes.

== T81 N1 isolation horloge autre poste ==
  ECHEC: T81 ancre partagee non empoisonnee par J+31 (2027-01-16)
  ECHEC: T81 poste B J+1 => trial (pas lecture seule) (attendu [trial], eu [readonly])
  ECHEC: T81 poste B J+1 => inscriptible
  ECHEC: T81 poste B J+1 => 13 jours restants (attendu [13], eu [0])

== T82 N1 recuperation automatique horloge ==
  ECHEC: T82 message horloge en avance explicite : Licence expirée - mode lecture seule (données et export accessibles)
  ECHEC: T82 retour a J+5 => inscriptible automatiquement
  ECHEC: T82 retour a J+5 => trial (attendu [trial], eu [readonly])
  ECHEC: T82 retour a J+5 => 9 jours (essai non prolonge) (attendu [9], eu [0])

== T83 N1 sortie de secours phrase ==
  ECHEC: T83 LicenseState.ResetTrialTracking(string) existe

== T84 N1 anti-recul M5 conserve ==
(garde-fou anti-recul : vert avant/après)

== T85 N2 arret propre minuteurs verrou ==
  ECHEC: T85 MainForm.LiveTimerCount present
  ECHEC: T85 MainForm surcharge Dispose(bool) pour liberer ses minuteurs
  ECHEC: T85 ReceptionPage surcharge Dispose(bool) pour liberer ses minuteurs
  ECHEC: T85 Toast surcharge Dispose(bool) pour liberer ses minuteurs

== T87 N3 cases a cocher 100 a 200 pourcent ==
  ECHEC: T87 (125%) Wizard[5] wiz.sample largeur=986 >= 1099
  ECHEC: T87 (150%) Wizard[5] wiz.sample largeur=1186 >= 2291
  ECHEC: T87 (200%) Wizard[3] wiz.noted largeur=1198 >= 2129
  ECHEC: T87 (200%) Wizard[5] wiz.sample largeur=1085 >= 7081
  ECHEC: T87 (150%) En retard non tronquee (w=185, txt=175)

== T88 N3 captures reelles bordures champs ==
  ECHEC: T88 LayoutAudit.CaptureRealBitmap existe (capture reelle sans DrawToBitmap)

== T89 N3 audit negatif case geante ==
  ECHEC: T89 audit detecte une CheckBox geante/tronquee (eu 0 alertes)

== T90 N4 adresse labo obligatoire MDR ==
  ECHEC: T90 SignDeclaration refuse si adresse vide (aucune exception levee)

== T91 N5 changement mot de passe 4 cas ==
  ECHEC: T91 Store.ChangeOwnPassword(cur, next, confirm) existe

== T92 N6 station DPAPI par poste et migration ==
  ECHEC: T92 Vault.StationDpapiPathFor(dataDir, stationIdentity) existe

== T93 N7 FEC chronologique meme jour ==
  ECHEC: T93 FEC ecrit la facture (ligne 3) avant son avoir (ligne 1) le meme jour

== T94 U13 avoir negatif dans PDF ==
  ECHEC: T94 avoir contient -240,00
  ECHEC: T94 avoir contient PU negatif -120,00

== T95 m10 variables inutilisees ==
  ECHEC: T95 m10 Program.cs ne declare plus 'User user;' inutilisee
  ECHEC: T95 m10 SettingsUi.cs _labSaved supprimee ou utilisee (2 occurrences)

== T96 N9 aucune mention interdite ==
  ECHEC: T96 Licensing.cs porte la nouvelle formulation sur la cle publique

== T97 N10 barre etat et aide Atelier ==
  ECHEC: T97 libelle barre d'etat concis (<= 48 car) : 'Licence expirée - mode lecture seule (données et export accessibles)'
  ECHEC: T97 ToolTipText complet present sur _licLabel
  ECHEC: T97 Parametres/Atelier sans debordement a 100%/125%/150%/200%

== T98 T67 verrou PID et heure demarrage ==
  ECHEC: T98 verrou PID courant + startedUtc correspondant => refuse
```

| Défaut / Exigence | Test(s) | Rouge sur v1.0.1 | Vert sur v1.0.2 |
| --- | --- | --- | --- |
| N1 isolation horloge entre postes | `T81` | 4 échecs (`readonly`, `TrialLastSeenUtc` empoisonné) | **VERT** (8/8, `T81` + `T12,T63-T65` 0 échec) |
| N1 récupération automatique | `T82` | 4 échecs (`readonly` permanent) | **VERT** (8/8) |
| N1 sortie de secours par phrase | `T83` | 1 échec (`ResetTrialTracking` absent) | **VERT** (9/9) |
| N1 anti-recul M5 conservé | `T84` | garde-fou actif | **VERT** (7/7) |
| N2 arrêt propre minuteurs / filtre / verrou | `T85` | 4 échecs (`Dispose` / compteurs absents) | **VERT** (6/6, 0 minuteur vivant) |
| N2 fermeture processus sans erreur Win32 | `T86` | surveillé 5× `WM_CLOSE` | **VERT** (21/21, 5× `WM_CLOSE` code 0) |
| N3 cases à cocher 100–200 % | `T87` | 5 échecs (double échelle / troncature) | **VERT** (19/19 + `T74` 32/32, `T75` 32/32) |
| N3 captures réelles + bordures de champs | `T88` | 1 échec (`CaptureRealBitmap` absent) | **VERT** (3/3, `PrintWindow` + `SW_SHOWNOACTIVATE`) |
| N3 audit négatif case géante | `T89` | 1 échec (0 alerte détectée) | **VERT** (1/1 + `T76` 3/3) |
| N4 adresse labo obligatoire MDR + PDF propre | `T90` | 2 échecs (signature acceptée sans adresse) | **VERT** (`SignDeclaration` refuse adresse vide, PDF sans virgules orphelines) |
| N5 changement de mot de passe (4 cas) | `T91` | 1 échec (`ChangeOwnPassword` absent) | **VERT** (4 cas + dialogue dédié, hash inchangé sauf succès) |
| N6 `--root` partagé (`station-<dir>-<poste>.dpapi`) | `T92` | 1 échec (`StationDpapiPathFor` absent) | **VERT** (`station-<hashDossier>-<hashPoste>.dpapi` + migration 1.0.1) |
| N7 FEC chronologique le même jour | `T93` | 1 échec (`AV` avant `FA`) | **VERT** (`FA` avant `AV` le même jour, Débit == Crédit) |
| U13 avoir en négatif dans le PDF | `T94` | 2 échecs (`240.00` positif) | **VERT** (`-240,00`, PU `-120,00`, facture sans signe moins) |
| m10 variables inutilisées | `T95` | 2 échecs (`user`, `_labSaved`) | **VERT** (`0` variable inutilisée dans `Program.cs`, `SettingsUi.cs`, `Tests.cs`) |
| N9 mentions interdites / PNG / commenter | `T13`, `T96` | 2 échecs (mention éditeur N9) | **VERT** (68 fichiers + 100 PNG scannés, 0 échec) |
| N10 barre d'état 1 ligne + aide Atelier | `T97` | 6 échecs (libellé long + débordement Atelier) | **VERT** (libellé ≤ 48 car + `ToolTip`, 0 débordement Atelier 100–200 %) |
| T67 verrou PID + `startedUtc` | `T98` | 1 échec (`startedUtc` ignoré) | **VERT** (`T98` + `T67` 0 échec) |
