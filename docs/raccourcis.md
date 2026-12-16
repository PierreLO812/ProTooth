# Raccourcis clavier et saisie rapide

Établi est conçu pour être piloté au clavier. Cette page décrit les raccourcis **exactement tels qu'ils sont implémentés** dans `src/MainForm.cs` et `src/QuickEntry.cs`. La même liste est rappelable dans le logiciel par `F1`.

## Raccourcis globaux (fenêtre principale)

| Raccourci | Action |
|---|---|
| `Ctrl+1` à `Ctrl+9` | Accès direct aux 9 premiers modules de la barre latérale (Aujourd'hui à Facturation) |
| `Ctrl+N` | Saisie rapide d'un nouveau travail |
| `Ctrl+K` | Palette de commandes groupée (Pages, Actions dont bascule thème clair/sombre, Travaux, Clients) |
| `Ctrl+F` | Page Travaux, curseur dans la recherche |
| `Ctrl+M` | Page Production (« ma file » de l'opérateur connecté) |
| `Ctrl+L` | Page Matériaux (le champ de scan de lot y est en haut) |
| `Ctrl+Z` | Annuler le **dernier changement de statut** (un seul niveau, confirmation, action auditée) |
| `Ctrl+P` | Imprimer la fiche courante (onglet de travail actif : PDF du bon de travail) |
| `Ctrl+Tab` / `Ctrl+Maj+Tab` | Onglet suivant / précédent |
| `Ctrl+W` | Fermer l'onglet de travail actif |
| `Ctrl+Maj+T` | Rouvrir le dernier onglet de travail fermé |
| `F5` | Rafraîchir l'onglet actif et la barre d'état |
| `F11` | Basculer le plein écran (fenêtre maximisée sans bordure) |
| `Ctrl+,` | Paramètres |
| `F1` | Aide (liste des raccourcis) |
| `Échap` | Fermer l'onglet de travail actif ; dans un dialogue : annuler/fermer |

Remarques honnêtes :

- `Ctrl+L` ouvre la **page Matériaux** ; le scan de lot (GS1 ou numéro) se fait dans son champ dédié, validé par `Entrée`.
- Dans la fiche travail, le bouton de modification de ligne s'appelle « Modifier (F2) » ; la modification s'effectue par ce bouton ou par double-clic sur la ligne (aucune touche `F2` globale n'est interceptée dans cette version).
- `Entrée` ouvre l'élément sélectionné dans les listes et grilles (travaux, résultats de la palette).

## Onglets de travail : détacher et rattacher

- **Glisser** un onglet de travail hors de la fenêtre principale le **détache** en fenêtre autonome (même session, mêmes données). Le clic droit sur l'onglet propose aussi « Détacher dans une fenêtre » et « Fermer l'onglet (Ctrl+W) ».
- Dans la fenêtre détachée, le bouton **« Rattacher à la fenêtre principale »** ramène la fiche dans les onglets ; `Échap` ferme la fenêtre.
- L'état des onglets ouverts est **mémorisé par utilisateur** et restauré à la prochaine session.

## Session

- Après le délai d'inactivité configuré (*Paramètres › Laboratoire* › « Verrouillage de session après », 15 minutes par défaut, 0 = jamais), la session se verrouille : seule une re-authentification (utilisateur + mot de passe) la déverrouille.
- Verrouillage immédiat depuis la palette de commandes (`Ctrl+K` › « Verrouiller la session maintenant »).

## Saisie rapide (`Ctrl+N`) : la grammaire

La saisie rapide crée un travail complet en une ligne de texte. L'analyse est **insensible à la casse et aux accents** ; les jetons sont séparés par des espaces. L'aperçu s'actualise à chaque frappe ; `Entrée` crée le travail, `Tab` le crée **et** ouvre sa fiche, `Échap` annule. La validation est bloquée tant qu'il reste une erreur ou une ambiguïté (par exemple plusieurs cabinets correspondent).

Exemple : `dupont @martin 36 zir A2 +37 +38 pont zir B1 liv=+7j #essayage prévu`
⇒ patient Dupont, cabinet Martin, 3 couronnes zircone (36, 37, 38) teinte A2 + un pont (37-38, une ligne « ensemble ») teinte B1, livraison dans 7 jours calendaires, note « essayage prévu ».

| Élément | Syntaxe | Détails |
|---|---|---|
| Cabinet | `@martin` ou `cab=martin` | Préfixe du nom ; s'il y a plusieurs candidats, une liste déroulante les propose ; aucun candidat ⇒ erreur |
| Patient | mots libres **avant** la première dent | `P-00123` (code exact) ou nom ; inconnu ⇒ le patient sera créé avec un nouveau code |
| Dents (FDI) | `36`, `36,37`, `36-38` | Adulte : 11-18, 21-28, 31-38, 41-48. Temporaires : 51-55, 61-65, 71-75, 81-85. Une plage doit rester dans le même quadrant et être croissante (`36-48` est refusé) |
| Dent ajoutée | `+37` | Ajoute la dent au produit courant |
| Produit | code ou alias du catalogue | `zir`, `cc`, `pont`… Le **dernier** produit nommé s'applique aux dents qui suivent ; des dents saisies avant le produit lui sont rattachées. Selon le produit : une ligne par dent, ou une seule ligne « ensemble » (pont, châssis) avec quantité = nombre d'éléments |
| Teinte | `A2`, `B1`, `A3.5`, `C4`, `D2`… (Vita Classical), `2M2` (3D-Master), `BL1` à `BL4` (Bleach) | S'applique au groupe courant |
| Matériau | alias résolu (`zir`, `emax`, `cmc`, `pmma`, `resine`, `titane`, `cocr`… selon votre table de matériaux) | Mot inconnu placé après des dents : conservé en texte libre |
| Quantité | `x2` ou `*2` | S'applique au groupe courant ; sans produit, refusé |
| Urgent | `!` | Drapeau urgent |
| Notes | `#` puis le texte | Tout ce qui suit `#` |
| Dates | `liv=…` (livraison), `ess=…` (essayage) | `+7j` (7 jours calendaires), `+7jo` (7 jours ouvrés), `24/12` (prochaine occurrence), `2026-12-24`, `lun`…`dim` (prochain jour) |

Sans `liv=`, la date de livraison promise est calculée depuis le délai du produit le plus long de la commande, en **jours ouvrés** (week-ends et 11 jours fériés français calculés, Pâques comprise).

Tout jeton non reconnu est **signalé**, jamais ignoré silencieusement.

## Champs de scan (validés par `Entrée`)

- **Page Matériaux** : un code GS1 (brut avec séparateur, préfixe `]d2`/`]C1`, ou lisible `(01)…(10)…(17)…`) sélectionne le lot, propose la réception d'un lot inconnu d'un matériau connu, ou sélectionne le matériau par GTIN. Un simple numéro de lot sélectionne le lot correspondant.
- **Page Livraisons** : un numéro de travail ouvre sa fiche ; un numéro de BL sélectionne le bon.
- **Poste d'atelier** (`Etabli.exe --atelier`) : opérateur (initiales) + PIN à 4 chiffres, puis scan ou saisie du numéro de travail, `Entrée`, puis Démarrer / Pause / Terminé / Problème.

## Divers

- Palette de commandes (`Ctrl+K`) : résultats groupés (**Pages**, **Actions**, **Travaux**, **Clients**), flèches `↑`/`↓` pour naviguer (les en-têtes de groupe sont sautés automatiquement), `Entrée` pour exécuter, `Échap` pour fermer ; permet aussi de basculer le thème clair / sombre.
- Page Réception : rafraîchissement automatique toutes les 15 secondes (et `F5`).
- La boîte d'aide `F1` renvoie vers cette page pour le détail.
