# Rapport d'assurance qualité — Établi v1.0

Ce document rend compte des méthodes **et des résultats réels** de la passe de qualité de la v1.0 (§14 du cahier des charges) : sorties de `build.cmd`, nombre d'assertions, et ce qui n'a pas pu être exécuté sur le poste de build.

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

Rien n'est reporté : les 17 modules du cahier des charges sont livrés et couverts par la suite de tests. Les limitations connues (éditeur de tournées absent, pas de suppression pour tarifs/paliers/kits/modèles, etc.) sont listées dans `docs/decisions.md` §4.

## Chaîne de build

- Compilateur : `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe` (C# 5 strict).
- `build.cmd` : étapes application puis tests (`/warn:4 /warnaserror+ /optimize+ /codepage:65001`), étape de signature facultative via `ET_SIGN_CERT` / `ET_SIGN_PASSWORD` (non exécutée : pas de certificat sur le poste).
- Résultat réel de la dernière passe (recopié de la sortie du compilateur, zéro erreur et zéro avertissement) :

```
csc.exe @app.rsp
Microsoft (R) Visual C# Compiler version 14.8.10001.0
for C# 5
Copyright (C) Microsoft Corporation. All rights reserved.
```

- Sorties : `dist\Etabli.exe` (956 928 octets, < 2 Mo, portable, icône 6 tailles, manifeste `dpiAware`/`asInvoker`) et `dist\Etabli.Tests.exe` (même base + suite).
- 52 fichiers sources + `tests\Tests.cs`, tous UTF-8 **avec BOM**. Un seul module externe ajouté à la passe de tests : `src\FastJsonReader.cs` (lecteur compilé du conteneur, voir `docs/decisions.md` §3.1), référencé dans `app.rsp`, `tests.rsp` et `tests-check.rsp`.

## Tests d'acceptation (T01–T54)

Suite autonome dans `tests\Tests.cs` (4 400 lignes) : mini-framework d'assertions, horloge injectée (`Clock.Now` fixée au 2026-03-10 10:00), aucun `%APPDATA%` réel touché, code de sortie non nul si échec. Exécution réelle de la dernière passe complète :

Sortie réelle de la dernière passe complète, exécutée sur le build officiel `dist\Etabli.Tests.exe` :

```
160439 assertions, 0 échec
```

avec notamment les mesures de performance T49 (jeu complet : 20 000 travaux, 60 000 lignes, 100 000 entrées d'audit) :

```
T49 FastJsonWriter.Serialize : 1134 ms (56349 Kio JSON)
T49 AesBox.Encrypt           : 463 ms
T49 Save                     : 1836 ms
T49 Load                     : 2566 ms
T49 memoire de travail       : 247 Mo
```

Tous les seuils du cahier des charges sont tenus : sauvegarde < 2,5 s, ouverture < 3 s, recherche < 100 ms (index en mémoire reconstruit après écriture), mémoire < 400 Mo, `Etabli.exe` < 2 Mo, aucune pile réseau hors le module de licence, aucun fichier hors la liste §3.1 dans le dossier de données, mentions interdites absentes des sources (T13) et de l'interface (T51).

Deux itérations ont été nécessaires : la première passe (156 262 assertions, 22 échecs) a révélé des écarts documentés dans `docs/decisions.md` §3 (5 défauts produit, 17 défauts de test), tous corrigés avant livraison.

## Fumées graphiques (réelles, non scriptées)

Les scripts `tools\smoke-wizard.ps1` (assistant de premier lancement piloté au clavier, phrase de récupération lue par UI Automation) et `tools\smoke-workflow.ps1` (relance, connexion, fenêtre principale, fermeture propre) sont livrés. Ils n'ont **pas** pu être menés à terme sur le poste de build : le pilotage `SendKeys` de l'assistant a détourné le focus du terminal (frappes émises vers la fenêtre au premier plan) et l'expérience a été interrompue. Ce qui a été vérifié manuellement avant l'arrêt :

- l'exécutable démarre et affiche l'assistant de premier lancement (fenêtre observée) ;
- la fenêtre « déjà ouvert » du mutex apparaît correctement en cas de seconde instance ;
- la configuration `boot.cfg` est créée au premier lancement avec le dossier par défaut.

Le parcours complet de l'assistant (6 étapes, validation de la phrase, connexion) est couvert au niveau domaine par T44, et la construction de tous les écrans par T45 ; les scripts de fumée restent fournis pour être rejoués sur un poste de test dédié.

## Ce qui n'a pas pu être vérifié sur le poste

- **DPI 150 %** : manifeste `dpiAware` livré, aucun écran haute densité disponible pour le test visuel.
- **Impression réelle et scanner** : aucun périphérique ; les documents sont produits en PDF (imprimables via un lecteur PDF) et l'import de scan est testé par fichiers.
- **Compilation du programme d'installation** : `installer\Etabli.iss` (Inno Setup 6) est fourni mais Inno Setup n'est pas installé ; la voie portable est la voie recommandée.
- **Rotation de sauvegardes sur un vrai NAS** : testée sur disque local (les mécanismes de verrou et de dossier réseau sont identiques).
- **Visionneuse 3D au-delà du seuil de décimation** (60 000 triangles) : testée sur jeux STL/PLY/OBJ de taille modérée.
- **Signature de code** (Authenticode) : pas de certificat ; l'étape existe dans `build.cmd` et s'active par variable d'environnement.

## Vérifications manuelles conseillées avant mise en production

1. Parcourir l'assistant de premier lancement sur un poste Windows 10 et 11 vierges (les scripts de fumée peuvent être rejoués : `powershell -ExecutionPolicy Bypass -File tools\smoke-wizard.ps1` puis `tools\smoke-workflow.ps1`).
2. Imprimer une fiche de travail et une facture depuis un lecteur PDF.
3. Connecter le dossier de données à un vrai partage réseau et vérifier le message « lecture seule » sur le second poste.
4. Redimensionner la fenêtre en DPI 150 % et vérifier le rendu des grilles.
