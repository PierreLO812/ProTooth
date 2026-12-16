# Journal des modifications

## 1.0.1 — 16/12/2026

Correctif de stabilisation et d'interface après la 1.0.0 (assistant de premier lancement, chiffrement multi-postes, PDF WinAnsi, comptabilité/FEC, restauration à chaud, refonte de tous les écrans 100 % et 150 % DPI).

### Corrigé

- **Assistant — mot de passe maître (B1)** : validation de la robustesse du mot de passe corrigée (ne rejette plus les mots de passe forts contenant des chiffres et symboles) et jauge en direct protégée contre toute exception.
- **Assistant — finalisation et catalogue d'exemple (B2)** : l'ouverture de la session gérant se fait avant l'installation du catalogue d'exemple, les initiales techniques sont conservées, et une erreur en cours de finalisation ne laisse plus de compte orphelin bloquant une seconde tentative.
- **Assistant — création différée du coffre (B3)** : le dossier de données n'est plus écrit avant le clic final sur « Terminer » ; un abandon aux étapes 1 à 5 ne laisse aucun fichier orphelin ni état bloqué.
- **Documents PDF WinAnsi (B4)** : tous les octets supérieurs ou égaux à 128 et les caractères spéciaux (`\`, `(`, `)`) sont encodés en échappement octal conforme, éliminant les libellés tronqués ou corrompus dans les factures, BL, déclarations MDR et étiquettes.
- **Restauration de sauvegarde en direct (B5)** : la restauration recharge immédiatement le conteneur en mémoire sans nécessiter de redémarrage, vérifie l'archive avant toute modification, rejette les chemins hostiles, crée un instantané de sécurité avant remplacement et ne supprime jamais les pièces référencées, archivées ou récentes (< 24 h).
- **Exports comptables FEC et ventes CSV (M1)** : code client auxiliaire `CompAuxNum` généré et stable (`C00001`, …), avoirs passés en sens comptable inverse (Crédit 411 / Débit 701 / Débit 445710), totaux équilibrés débit = crédit, ventes CSV avec avoirs en négatif.
- **Avoirs et arrondis (M2, m4)** : interdiction d'émettre un avoir sur un avoir ou dépassant le montant restant de la facture d'origine, passage automatique de la facture au statut « avoirée » (exclue des relances), arrondi half-up cohérent sur les remises.
- **Contrôle d'accès à la restauration (M3)** : la restauration exige un utilisateur gérant authentifié et un poste détenteur du verrou d'écriture ; l'intégrité cryptographique de l'archive est vérifiée avant déchiffrement.
- **Période de courtoisie de 15 jours et pluriels (M4, m8)** : ajout de la période de courtoisie de 15 jours après les 14 jours d'essai avant passage en lecture seule, et accord grammatical correct des jours restants dans la barre d'état.
- **Ancres d'essai et détection de recul d'horloge (M5)** : cohérence vérifiée sur trois ancres locales (conteneur, fichier DPAPI, registre utilisateur) avec passage en lecture seule en cas d'horloge incohérente.
- **Verrouillage en lecture seule licence (M6)** : `Store.Save()` refuse toute écriture métier en mode lecture seule (`ReadOnlyException`) ; seules les écritures techniques autorisées (connexion, espace de travail, changement de son propre mot de passe, installation de licence) restent possibles.
- **Clé locale par poste et chiffrement v2 (M7)** : la clé DPAPI est enregistrée dans un fichier local par poste et compte Windows (la phrase de récupération n'est demandée qu'une seule fois sur un nouveau poste) ; normalisation tolérante de la phrase (casse/espaces), sel aléatoire sans biais et enveloppe `AesBox` v2 avec taille chiffrée authentifiée.
- **Verrou mono-écrivain atomique (M8)** : acquisition atomique via `FileMode.CreateNew` et détection fiable d'une seconde instance sur la même machine tant que le processus détenteur est actif.
- **Conteneur illisible protégé (M9)** : un conteneur corrompu ou chiffré avec une mauvaise clé bascule immédiatement en état protégé sans jamais écraser le fichier sur disque, et propose la récupération depuis une sauvegarde.
- **Déclaration MDR Annexe XIII (M10)** : caractéristiques prescrites pré-remplies depuis les lignes du travail et obligatoires à la signature, date de déclaration enregistrée, retour à la ligne et pagination multi-pages des PDF.
- **Anti-rejeu `.dentpack` sur paquets refusés (M11)** : un paquet précédemment refusé (clé changée, erreur de rattachement) reste ré-importable après approbation de la clé ; seuls les imports acceptés alimentent l'anti-rejeu.
- **Quantité par dent, travail facturé et tâches d'exemple (m1, m2, m3)** : décompte automatique du nombre de dents FDI distinctes sur les produits facturés « par dent », désactivation de l'ajout/retrait de lignes sur un travail facturé, et modèles d'étapes installés avec le catalogue d'exemple pour que la génération des tâches fonctionne dès le premier jour.
- **Écriture atomique de `boot.cfg` et ergonomie (m5, m6, m7, m9, m10, m11)** : remplacement atomique sans suppression préalable de `boot.cfg`, utilisation de `Path.Combine` pour le dossier par défaut, fenêtres de connexion centrées sur l'écran, journal de plantage pseudonymisé (nom de machine haché, message tronqué à 300 caractères, mention prudente, retrait de `&attach=`), suppression des variables inutilisées et harmonisation de la documentation.
- **Refonte complète de l'interface WinForms (U1–U14)** : nouvel empilement déterministe `Ui.Stack` / `Ui.Form` éliminant tous les chevauchements et ordres inversés (assistant 6 étapes, connexion, phrase de récupération, poste d'atelier, fiche travail, page Aujourd'hui, barre latérale, réglages), boutons `FlatButton` auto-dimensionnés sans ellipse, barres d'outils fluides, visionneuse 3D plein cadre en vue simple avec centrage automatique, filtre visible « Tous / À livrer / Livrés » dans Livraisons, avoirs affichés en négatif et colonnes de grilles dimensionnées sans troncature à 100 % et 150 % DPI.

### Ajouté

- **Option en ligne de commande `--root <dossier>`** : permet de fixer un dossier racine dédié (usage portable, profils multiples, tests).
- **Suite de non-régression et harnais de layout (T55–T80)** : vérification automatique de tous les écrans et onglets à 100 % et 150 % DPI (avec test négatif T76), parcours UI en processus T77–T79 (dont aller-retour `.dentpack` entre deux profils indépendants) et contrôle de cohérence de version T80.
- **Fumée graphique UI Automation sans vol de focus (`tools/smoke-ui.ps1`)** : pilote `Etabli.exe` sans aucune frappe synthétique ni activation de fenêtre (assistant 6 étapes, connexion, 12 pages, création client/travail, relance et persistance).

## 1.0.0

Première version publiée. C# 5 / .NET Framework 4.x, WinForms, exécutable unique portable, interface entièrement en français, local-first, hors ligne par défaut, aucune dépendance externe. Toutes les données sont chiffrées au repos (conteneur AES-256-CBC + HMAC-SHA256, pièces chiffrées une à une).

### Noyau et sécurité

- Conteneur de données chiffré `data.etdb` (écriture atomique tmp + `.bak`), clé maîtresse protégée par DPAPI (par poste) **et** par une phrase de récupération de 12 mots (PBKDF2-SHA256, 310 000 itérations) ; déverrouillage par phrase sur un autre poste.
- Chaîne d'audit hachée : chaque entrée hache la précédente ; vérification de la chaîne depuis *Paramètres › Journal d'audit* et la palette de commandes ; journal filtrable et exportable en CSV.
- Droits par rôle (gérant, secrétariat, technicien, lecture) appliqués dans la couche domaine, pas seulement dans l'interface ; verrouillage de compte progressif après 5 échecs de connexion ; verrouillage de session après inactivité (15 min par défaut, réglable).
- Verrou mono-écrivain `writer.lock` (battement de cœur 30 s, reprise d'un verrou orphelin au-delà de 2 min) : un seul poste écrit, les autres sont en lecture seule claire avec bouton « Demander la main » ; coupure réseau en cours de session ⇒ passage en lecture seule, jamais de perte silencieuse.
- Sauvegardes chiffrées quotidiennes, à la fermeture, hebdomadaires et mensuelles, rotation 7/4/12 ; restauration vérifiée avec instantané de sécurité préalable ; dossier de sauvegarde paramétrable.
- Aucune donnée de santé n'est jamais écrite en clair sur le disque ; les sorties (PDF, CSV, exports) sont des actions volontaires de l'utilisateur.

### M1 — Aujourd'hui

Page d'accueil entièrement calculée (aucune donnée inventée) : livraisons du jour et du lendemain, retards, essayages du jour, travaux sans tâche planifiée, dossiers MDR incomplets, lots périmés et périmant sous 30 jours, stock sous le seuil, lots rappelés, BL livrés non facturés, factures en retard, état de la sauvegarde du jour, du verrou et de la licence. Chaque ligne de travail s'ouvre d'un double-clic.

### M2 — Clients, praticiens et patients

- Cabinets : fiche complète (coordonnées, adresses de facturation et de livraison, SIRET, remise de facturation, délai de paiement, notes), recherche instantanée, duplication (la clé de confiance n'est jamais copiée), désactivation avec motif audité (suppression possible seulement sans historique).
- Historique par cabinet : travaux, solde dû, praticiens prescripteurs (nom, RPPS), patients.
- Patients identifiés par un **code unique** (`P-00001`, `P-00002`, …) ; nom, prénom, initiales et année de naissance facultatifs selon le réglage de confidentialité (`code` ou `nom`). Aucune donnée de sécurité sociale n'est saisie.

### M3 — Travaux

- Création par **saisie rapide** (`Ctrl+N`) : une ligne de texte décrit cabinet, patient, produits, dents, teintes, dates ; analyse en direct avec aperçu ; `Entrée` crée, `Tab` crée et ouvre la fiche, `Échap` annule. Exemple : `dupont @martin 36 zir A2 +37 +38 pont zir B1 liv=+7j`.
- Numérotation `TR-AAAA-NNNNN` sans trou, par année ; date de livraison promise calculée par défaut (réception + délai du produit le plus long, en jours ouvrés, 11 jours fériés français calculés, Pâques par l'algorithme de Meeus/Jones/Butcher).
- Statuts : reçu → planifié → en cours → contrôle → prêt → livré → facturé ; retour contrôle → en cours (retouche) ; `livré → en cours` interdit (création d'un **refait** lié avec cause obligatoire) ; annulation motivée depuis reçu/planifié/en cours/contrôle ; indicateur d'essayage indépendant.
- Fiche travail : lignes (produit du catalogue ou ligne libre « à qualifier », dents FDI via schéma dentaire cliquable adulte/enfant, teintes Vita Classical / 3D-Master / Bleach, matériau, quantité), tâches, matériaux et lots utilisés, dossier MDR, fichiers, livraison, historique ; impressions PDF du bon de travail, de l'étiquette (Code 128 du numéro, 100×50 mm) et de la fiche de production.
- Livraison bloquée si le dossier MDR d'un produit sur mesure est incomplet ; forçage possible par le gérant uniquement, avec motif audité (déclaration signalée « incomplète » sur Aujourd'hui).
- Recherche globale instantanée (numéro, cabinet, patient, produit, lot, dent), grille virtualisée adaptée à de gros volumes.

### M4 — Catalogue, tarifs et kits

Produits (famille, prix HT saisi par le laboratoire, taux et régime de TVA dont exonération article 261-4-1° du CGI et franchise 293 B, unité par dent ou par ensemble, délai standard, alias de saisie rapide, drapeaux dispositif sur mesure et implantable) ; tarifs par cabinet ; paliers de remise par client ou généraux ; kits (matériaux suggérés + modèles d'étapes) ; modèles d'étapes par produit (poste, durée, sous-traitable) ; export CSV ; catalogue d'exemple d'environ 25 produits courants à prix 0,00 €.

### M5 — Production

Vue Kanban des travaux par statut avec compteurs ; « ma file » de l'opérateur connecté (démarrer / terminer avec durée enregistrée) ; affectation à un technicien ; sous-traitance d'une étape (nom, pays — alimente la déclaration) ; contrôle qualité avec points de contrôle par produit (conforme / non conforme / retouche), le non conforme remet le travail en fabrication et peut ouvrir une non-conformité ; retards prévisionnels (durées restantes vs date promise) et charge des opérateurs (capacité 8 h/jour, alerte de surcharge). Génération des tâches depuis les modèles d'étapes du produit.

### M6 — Fichiers et visionneuse 3D

- Pièces jointes par travail, chiffrées, avec SHA-256 et **versionnement** (même nom = nouvelle version, les précédentes sont conservées) ; ouverture temporaire déchiffrée nettoyée à la fermeture.
- Visionneuse 3D logicielle (GDI+, sans OpenGL) pour STL binaire/ASCII, PLY et OBJ : orbite, zoom, pan, fil de fer, **mesure de distance en millimètres** (deux clics), effacement des mesures, capture PNG, décimation d'affichage à 60 000 triangles, comparaison côte à côte d'une version avec la précédente. Fichier invalide ou tronqué ⇒ message clair, jamais de plantage.
- Boîte de réception : dossier surveillé (scanner, mail enregistré, clé USB), liste des nouveaux fichiers, création d'un travail depuis le fichier (pré-remplissage de la saisie rapide) ou association à un travail existant ; après import vérifié, déplacement vers `_importes` ou suppression selon le réglage — jamais de suppression avant import vérifié.
- Export « pour la CAO » : copie en clair des fichiers choisis vers un dossier désigné, avec avertissement « contenu non chiffré ». Aucune intégration propriétaire de scanner ou de logiciel de CAO (voir README).

### M7 — Matériaux et lots

Matériaux (fabricant, référence, GTIN, indication, marquage CE, traçabilité exigée, seuil d'alerte, unité) ; réception de stock par saisie ou **scan GS1** (AI 01 GTIN, 10 lot, 17 péremption, 21 série ; formes brutes ou lisibles) ; **FEFO** (le lot proposé est celui de péremption la plus proche, en état « ok » et non périmé ; lots périmés, en quarantaine ou rappelés refusés ; choix d'un autre lot avec motif) ; sorties de stock liées aux travaux, mouvements justifiés (entrée, correction, perte) — jamais de modification directe d'une quantité ; alertes de péremption (périmé, moins de 30 jours) et de seuil ; étiquettes de lot en PDF (Code 128) ; **rappel de lot** : liste exacte des travaux, cabinets, patients (codes) et dates concernés — y compris dans les archives annuelles — exportable en CSV, et incident qualité ouvert automatiquement.

### M8 — Documents imprimés

Bon de travail A4 (Code 128 du numéro, cabinet, patient selon réglage, schéma dentaire, lignes, instructions, dates), étiquette de colis 100×50 mm, fiche de production atelier, bon de livraison, feuille de route de tournée. Tous les PDF sont produits par le logiciel (WinAnsi, accents français corrects), sans dépendance.

### M9 — Dossier MDR (aide à la conformité)

Pour chaque travail contenant au moins un produit marqué « dispositif sur mesure » : **déclaration de conformité** construite selon l'Annexe XIII du règlement (UE) 2017/745 (fabricant, sites de fabrication, sous-traitants, identification des dispositifs, matériaux avec fabricant/référence/lot/marquage CE, patient par code ou nom, praticien et RPPS, caractéristiques prescrites, exigences non satisfaites et motifs, texte légal paramétrable) ; refus de génération si un matériau tracé n'a pas de lot ; **signature par ré-authentification** du responsable MDR ou du gérant ; versions successives avec motif, l'ancienne restant consultable « remplacée » ; PDF chiffré avec empreinte SHA-256 enregistrée ; **fiche de traçabilité patient** en PDF ; conservation 10 ans par défaut, 15 ans pour les produits implantables, à compter de la mise sur le marché (livraison), avec blocage des suppressions pendant la durée et purge gérant après échéance (jamais les factures). Avertissement permanent : « Texte fourni à titre d'aide ; il appartient au fabricant de le valider (voir docs/mdr.md). » Aucune déclaration automatique aux autorités.

### M10 — Livraisons et tournées

Bons de livraison regroupant les travaux prêts d'un même cabinet (`BL-AAAA-NNNNN`) ; modes remise en main propre, transporteur (nom, n° de suivi — aucun appel à un transporteur) ou tournée ; passage à « livré » avec contrôle du dossier MDR et forçage gérant motivé ; impression du BL et de la feuille de route d'une tournée pour un jour donné ; scan d'un numéro de travail ou de BL au clavier.

### M11 — Facturation

Facturation mensuelle par cabinet : brouillon avec aperçu détaillé, émission immuable (`FA-AAAA-NNNNN`), corrections par **avoir lié** (`AV-…`, montant et motif) ; TVA calculée ligne par ligne (régimes exonéré 261-4-1° du CGI, normal 20/10/5,5 %, franchise 293 B), totaux par taux ; mentions légales de facture (identité du laboratoire et du client, numérotation séquentielle, dates, catégorie d'opération, TVA, échéance, pénalités de retard et indemnité forfaitaire de recouvrement — textes paramétrables) ; règlements avec imputation automatique ou manuelle et contre-passation motivée (jamais de suppression) ; relances : liste des factures échues et courrier PDF **à envoyer par vos soins** ; statut de paiement et solde client calculés ; exports comptables : journal des ventes CSV, **FEC** 18 colonnes (à contrôler avec votre comptable) et archive ZIP mensuelle des factures (PDF + CSV). Pas de facturation électronique normée dans cette version (voir `docs/mdr.md` et `docs/decisions.md`).

### M12 — Archives annuelles

Clôture annuelle avec simulation préalable : les travaux livrés depuis plus de 12 mois (réglable) et facturés partent dans `archive-AAAA.etdb` chiffré en lecture seule, remplacés par un index minimal ; ils restent consultables et imprimables (déclarations, fiches), couverts par la recherche et les rappels de lots ; factures, BL, règlements, utilisateurs et audit restent dans le conteneur principal ; opération atomique (en cas d'interruption, rien ne change).

### M13 — Pointage atelier

Mode poste léger `Etabli.exe --atelier` (même exécutable, plein écran) : jumelage par fichier `atelier.etpair` protégé par une phrase (PBKDF2) exporté depuis *Paramètres › Atelier* ; opérateurs identifiés par leurs initiales et un **PIN à 4 chiffres** (jamais le mot de passe du compte) ; scan ou saisie du numéro de travail puis Démarrer / Pause / Terminé / Problème. Le poste d'atelier **n'écrit jamais** dans le conteneur : chaque action produit un événement chiffré (AES + HMAC) dans `events\<POSTE>\`, ingéré par le poste écrivain toutes les 30 s avec validation complète (MAC, opérateur actif, travail existant, transition légale, anti-rejeu) ; un événement invalide est rejeté sans application partielle et signalé. Révocation d'un opérateur ou régénération de la clé : les jumelages précédents deviennent invalides.

### M14 — Échange signé avec les cabinets (`.dentpack`)

Identité d'échange RSA-2048 par installation, clé publique exportée en `.dentkey`, **empreinte** SHA-256 affichée par groupes à comparer à voix haute au téléphone ; paquets signés (RSA PKCS#1 v1.5 / SHA-256) pour le bon de travail reçu du cabinet, la déclaration de conformité et les statuts renvoyés ; **scellement** (RSA-OAEP + AES-256-CBC + HMAC, vérifié avant déchiffrement) dès que le nom du patient voyage ou que la clé du cabinet est connue ; import strict : vérification de signature, de SHA-256 et de taille de chaque fichier, expiration, anti-rejeu, chemins hostiles refusés (traversal, zip imbriqué, bombes), confiance explicite au premier contact (TOFU), **alerte bloquante en cas de clé modifiée** ; création d'un travail `recu` avec lignes mappées au catalogue par alias (aucun prix repris du paquet) et proposition de mise à jour si la référence externe existe déjà ; journal des échanges. Aucun compte, aucun serveur : le fichier voyage par e-mail, clé USB ou dossier partagé, et le logiciel n'envoie jamais lui-même de courriel.

### M15 — Statistiques

Période au choix (mois, trimestre, année, 12 derniers mois) : travaux par mois et par statut, chiffre d'affaires HT par mois (factures émises, avoirs déduits, graphique à barres intégré), top cabinets par chiffre d'affaires, délai moyen réception → livraison, travaux en retard, livraisons promises sous 7 jours, charge à venir (tâches et heures) ; rapport qualité trimestriel en PDF. Aucune donnée nominative de patient dans les statistiques.

### M16 — Qualité et incidents

Registre des incidents (réclamation, non-conformité, incident, autre ; gravité ; description ; mesures ; clôture) relié aux travaux et aux rappels de lots ; rapport trimestriel PDF ; aucun envoi automatique aux autorités — le logiciel affiche que les incidents graves sont à déclarer par vos soins sur le portail de l'ANSM.

### M17 — Administration, RGPD, reprise de données

- Import CSV de reprise (clients, prescripteurs, catalogue, matériaux, lots) : séparateur `;` ou `,`, UTF-8/ANSI détectés, décimales à la virgule, **aperçu sans écriture** avec rapport d'erreurs, import atomique tout-ou-rien, audité.
- Utilisateurs et rôles, changement de mot de passe, désactivation ; journal d'audit filtrable et exportable avec vérification de la chaîne.
- **Export RGPD d'un patient** : CSV de ses travaux + ZIP de ses pièces déchiffrées (dossier choisi, sortie volontaire) ; **anonymisation refusée tant que la durée de conservation MDR n'est pas écoulée** (l'obligation légale prime) ; purge des dossiers MDR arrivés à échéance, avec confirmation tapée, jamais les factures.
- Assistant de premier lancement (voir README) ; registre local de plantages consultable depuis « À propos » ; page « À propos » mentionnant la licence AGPL-3.0 et la disponibilité du code source.

### Interface

Coque à onglets avec barre latérale ; un onglet par travail ouvert, détachable en fenêtre autonome par glissement ou menu contextuel, rattachable ; navigation `Ctrl+Tab` ; palette de commandes `Ctrl+K` ; annulation à un niveau du dernier changement de statut (`Ctrl+Z`, audité) ; thème clair/sombre ; DPI-aware (100 %, 125 %, 150 %) ; espace de travail (onglets ouverts) mémorisé par utilisateur ; verrouillage de session après inactivité réglable.

### Licence du logiciel

Essai complet 14 jours sans carte bancaire, 15 jours de courtoisie, puis lecture seule — données et exports toujours accessibles. Tarif : 29,90 € par mois et par site. Code source sous AGPL-3.0.

### Note

Les modules sont livrés dans leur intégralité ; les choix non spécifiés par le cahier des charges sont consignés dans `docs/decisions.md`, la méthode et les résultats des tests dans `docs/QA.md`.
