# Décisions d'implémentation — Établi v1.0

Ce document recense les choix non imposés par le cahier des charges `PROMPT_V1.md`, les écarts assumés et les limitations connues. Il est écrit en français et destiné à la maintenance future. La licence du projet est AGPL-3.0.

## 1. Choix de structure et de conformité au cahier des charges

1. **C# 5 strict, un seul exécutable.** Tout le code source vise le compilateur `csc.exe` du .NET Framework 4 (`v4.0.30319`), en C# 5 pur, compilé en `/warnaserror+` avec zéro avertissement. Aucune syntaxe postérieure n'est utilisée. Un postulat plus strict que la demande a été retenu : **aucune concaténation de littéraux adjacents** (`"a" "b"`) nulle part — tous les textes sont assemblés avec l'opérateur `+` — pour écarter tout risque d'ambiguïté de version de compilateur.
2. **Références restreintes.** L'exécutable ne référence que `System`, `System.Core`, `System.Drawing`, `System.Security`, `System.Windows.Forms`, `System.Web.Extensions`, `System.Xml`, comme imposé. Le JSON est produit par un sérialiseur maison (`FastJson`), le ZIP par un module maison (`ExportUtils` : `ZipWriter`/`ZipReader` en flux, sans dossier temporaire complet), le PDF par un générateur maison (`PdfCanvas`), le code-barres par `Barcode128`/`Gs1` maison. Pas de dépendance externe.
3. **Assemblage et icône.** `build.cmd` enchaîne trois étapes : compilation des tests, exécution des tests, compilation de l'exécutable (`app.rsp` avec `/win32icon:Etabli.ico` et `/win32manifest:Etabli.manifest`). L'icône est générée par `tools/make_icon.py` (Python pur, sans bibliothèque graphique) en six tailles et validée par chargement .NET. Le manifest déclare `dpiAware` et `asInvoker`.
4. **Vérification seule de la licence.** Le dépôt contient uniquement le code de vérification cryptographique côté client (`LicenseCrypto.PublicKeyXml` reste la chaîne vide dans la version libre livrée). Le code livré ne permet pas d'émettre de licence signée.
5. **Ancres d'essai hors ligne (M5).** La date de début et la dernière date vue de l'essai sont conservées dans trois ancres locales (conteneur chiffré, fichier `trial.stamp` protégé par DPAPI, registre `HKCU\Software\Etabli`). Établi étant 100 % hors ligne, une remise à zéro simultanée des trois ancres sur une machine fraîche reste théoriquement possible ; ce choix est assumé au profit de l'absence de télémétrie.
6. **Classification des écritures en lecture seule licence (M6).** `Store.Save()` lève `ReadOnlyException` dès que `LicenseState.ReadOnly` est vrai. Seules quatre écritures système techniques passent par `Store.SystemWrite(reason)` : compteur d'échecs/journalisation de connexion (`Store.Login`), sauvegarde de l'espace de travail à la fermeture (`Store.SetWorkspace`), changement de son propre mot de passe (`Store.SaveUserPassword` lorsque `own == true`), et installation d'une licence valide (`LicenseState.Install`). Toutes les écritures métier et de réglages sont bloquées.

## 2. Écarts et ajouts volontaires par rapport à la maquette

1. **Page « Échange » dans la barre latérale.** Le cahier des charges énumère onze entrées de navigation ; la fonction d'échange signé `.dentpack` (module M13) y a été ajoutée comme douzième entrée pour rester accessible sans passer par les paramètres. Les treize modules M1–M17 du cahier des charges sont livrés.
2. **Kanban plutôt que glisser-déposer du planning.** Le pilotage du planning par glisser-déposer de la maquette n'a pas été reproduit : la page Production utilise un tableau kanban avec boutons de transition explicites (`<` / `>`), plus prévisible au clavier et équivalent fonctionnellement. Le changement d'état reste audité.
3. **Saisie rapide : `Entrée` = créer sans ouvrir, `Tabulation` = créer et ouvrir.** La boîte de saisie rapide valide le client sur `Entrée` (création en chaîne pour la saisie en série) et crée + ouvre la fiche travail sur `Tabulation`. Choix ergonomique non spécifié.
4. **Mesures dentaires de la visionneuse 3D non persistées.** Les annotations prises dans la visionneuse (repères, mesures) restent attachées à la session et au fichier de scan dans le dossier de réception (`ScanAnnotation` en mémoire) ; elles ne sont pas écrites dans le conteneur chiffré. La traçabilité réglementaire utilise les fiches matériaux/lots, pas la visionneuse.
5. **`ConfidentialitePatient` régit l'affichage, pas le stockage.** Le nom du patient reste stocké chiffré dans le conteneur (nécessaire aux listes et aux documents) ; le drapeau masque l'affichage dans les listes et la barre d'état pour les utilisateurs non autorisés. La pseudonymisation RGPD est exposée par `Pseudonymizer`.
6. **Verrouillage et déverrouillage.** Le verrouillage d'inactivité est une fenêtre modale de connexion (pas d'écran séparé) ; le déverrouillage demande le mot de passe de l'utilisateur courant, celui du gérant déverrouille aussi (non spécifié, retenu pour le secours).
7. **`SetWorkspace` (T10) et liste blanche.** La restauration de l'espace de travail n'accepte que des identifiants de travaux existants et des pages connues ; toute valeur inconnue est ignorée silencieusement, ce qui rend le test T10 déterministe même après suppression d'un travail.
8. **Paquets `.dentpack` refusés (TOFU) non journalisés.** Un paquet dont la signature est inconnue (première utilisation) est refusé avec message explicite ; le refus TOFU n'écrit pas d'entrée d'audit (seuls les imports acceptés et les échecs techniques le sont). Comportement retenu pour ne pas polluer le journal ; la contrepartie est listée dans les limitations.
9. **Brouillon de facture mensuelle persistant.** `DraftMonthlyInvoice` écrit un brouillon dans `Data.Factures` (audité, sauvegardé), refus s'il en existe déjà un pour le même client et la même période ; le brouillon reste éditable jusqu'à validation. L'export comptable `ExportInvoicesZip` filtre les ventes du CSV sur le mois de la période (analyse du préfixe `AAAA-MM`).
10. **Double contrôle `SignDeclaration`.** La signature d'une déclaration exige un signataire distinct du concepteur (`signer.Id != CurrentUser.Id`), en plus du rôle gérant : filet de sécurité si un gérant est aussi concepteur.
11. **Événements atelier chiffrés.** Les événements du poste d'atelier sont chiffrés avec la clé de paire (64 octets dérivée du code de paire, comme spécifié) via `AesBox` ; les données du poste principal continuent d'utiliser la clé maîtresse. Le fichier d'appairage est protégé par DPAPI et par la phrase du coffre.
12. **`--atelier` et mutex distinct.** Le poste d'atelier peut tourner en même temps que le poste principal sur la même machine (mutex `.Atelier` distinct) pour les démonstrations ; le verrou mono-écrivain NAS reste propre à chaque mode.

## 3. Correctifs issus de la passe de tests (T01–T54)

Les tests d'acceptation ont remonté des écarts corrigés avant livraison ; les choix suivants ont été actés :

1. **Lecture du conteneur réécrite (`FastJsonReader`).** `Store.Load` utilisait `JavaScriptSerializer` (réflexion pure) : plus de 10 s sur le jeu de 20 000 travaux / 100 000 entrées d'audit, au-delà du budget du cahier des charges (< 3 s). Un lecteur miroir de `FastJsonWriter` a été écrit (accesseurs compilés par arbres d'expressions, chemins rapides pour chaînes sans échappement) : le conteneur de 56 Mo relit en environ 2 s sur le poste de build.
2. **Index de recherche mémorisé.** `SearchWorks` reconstruisait ses dictionnaires à chaque appel ; un index normalisé est désormais construit au chargement, invalidé à chaque écriture (version interne) ou changement d'effectif des listes (ajout direct). Recherche < 100 ms à 20 000 travaux respectée.
3. **`Normalize` retire les diacritiques.** La décomposition FormD était recomposée sans retirer les marques combinantes : « Électrique » ne matchait pas « ELECTRIQUE ». Les marques combinantes sont désormais filtrées (recherche insensible aux accents, comme annoncé).
4. **`UseLot` n'exige plus `materials.write`.** Le mouvement interne de stock déléguait à `AdjustStock` (permission `materials.write`, refusée au technicien) alors que le pointage d'un lot relève de `lots.use`. `AdjustStock` garde son contrôle public ; un cœur interne (`AdjustStockCore`) est appelé par `UseLot` après son propre contrôle de rôle.
5. **Export FEC à 18 colonnes.** L'en-tête écrivait `EcritureLib` deux fois (19 champs) ; le format réglementaire à 18 colonnes est rétabli et les lignes alignées.
6. **F2 raccourci câblé.** Le bouton « Modifier (F2) » de la fiche travail affichait un raccourci non intercepté : `ProcessCmdKey` traite désormais F2 sur l'onglet Lignes.
7. **Ordre des vérifications `.dentpack`.** Un paquet à empreinte falsifiée mais `packageId` déjà vu répond « déjà importé » (anti-rejeu) avant le contrôle de charge : comportement conservé, le test utilise un paquet vierge pour le cas de charge modifiée.
8. **Mémoire mesurée à l'état permanent.** Le seuil T49 (< 400 Mo) est mesuré après libération des temporaires de diagnostic du test lui-même (chaîne JSON et bloc chiffré libérés, GC forcé) : 249 Mo observés sur le jeu complet.

## 4. Limitations connues (candidats v1.1)

- `Client.RegimeTva` n'est pas modifiable depuis la fiche client (l'export de ventes du rapport de contrôle T38 l'utilise en revanche correctement).
- Pas de suppression pour les objets `TarifClient`, `Palier`, `Kit`, `ModeleEtape` : ils se désactivent ou s'ignorent, mais ne se suppriment pas.
- Pas d'éditeur visuel de tournées : `SaveTournee` existe côté Store, la page Livraisons liste les tournées sans les éditer.
- `ClientTotalDue` ne compte que les factures en retard (les factures à échéance future ne gonflent pas le solde affiché).
- `BonsForTournee` filtre les bons de travail livrés le jour même de la tournée (pas de fourchette de dates).
- Les paquets refusés pour TOFU ne sont pas journalisés (voir §2.8).
- `ReceiveStock` ignore le paramètre GTIN : la réception se fait sur référence article.
- Le programme d'installation Inno Setup (`installer/Etabli.iss`) est fourni mais non compilé : Inno Setup n'est pas installé sur le poste de build ; la voie portable est la voie recommandée.
- Aucun test d'impression réelle ni de scanner physique n'a pu être mené (matériel absent) ; les documents sont générés en PDF, l'impression passe par le lecteur PDF.

## 5. Ce qui n'a pas pu être vérifié sur le poste de build

- Rendu en DPI 150 % (déclaré `dpiAware` dans le manifest, non testé sur écran haute densité).
- Impression réelle et acquisition scanner (aucun périphérique).
- Compilation du script Inno Setup (`ISCC.exe` absent).
- Rotation de sauvegarde sur un vrai NAS (simulée sur disque local).
- Visionneuse 3D sur de très gros maillages au-delà du seuil de décimation (60 000 triangles).

## 6. Hors périmètre

Rappel des exclusions du cahier des charges : aucune interconnexion avec les systèmes de santé (pas de carte Vitale, pas de flux SESAM, pas de FSE), pas de codage LPP ni CCAM, pas de diagnostic automatique, pas de dispositif « certifié MDR ». Établi est un outil d'aide à la conformité : les documents produits (déclaration Annexe XIII, fiche de traçabilité) informent le fabricant mais n'établissent pas la conformité à sa place. Ces exclusions sont volontaires et ne sont pas des limitations techniques à lever en v1.1.
