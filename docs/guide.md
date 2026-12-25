# Guide utilisateur d'Établi

Ce guide décrit l'utilisation d'Établi 1.1.0, écran par écran, **tel que le logiciel est implémenté**. Il ne comporte pas de captures ; les libellés cités entre guillemets sont ceux des boutons et des champs de l'interface. Pour l'installation, l'option `--root` et le premier lancement, voir `docs/installation.md` et le `README.md` ; pour les raccourcis et la grammaire de saisie rapide, `docs/raccourcis.md` ; pour la licence, les sauvegardes et le multi-postes, les sections dédiées en fin de guide.

## Prise en main : la fenêtre principale

La fenêtre principale se compose de :

- une **barre latérale** repliable à icônes vectorielles : Aujourd'hui, Travaux, Production, Réception, Clients, Catalogue, Matériaux, Livraisons, Facturation, Stats, Échange, Paramètres ;
- un **en-tête** affichant le titre du module, les **onglets des fiches de travail ouvertes** (titre `TR-…`, fermeture par croix ou `Ctrl+W`), la recherche globale (`Ctrl+K`) et la pastille utilisateur ;
- une **barre d'état** sur une seule ligne : état de la licence (info-bulle détaillée au survol ; en cas d'horloge en avance ou en retard détectée, libellé explicite avec passage local en lecture seule si en avance), état du verrou d'écriture (bouton « Demander la main » visible si un autre poste écrit et que l'horloge locale est saine), utilisateur connecté et rôle, dossier de données, compteur d'alertes.

Un travail s'ouvre dans son propre onglet depuis n'importe quelle liste (double-clic ou `Entrée`). Plusieurs travaux peuvent être ouverts et modifiés simultanément. **Glisser un onglet de travail hors de la fenêtre le détache** en fenêtre autonome (ou clic droit › « Détacher dans une fenêtre ») ; le bouton « Rattacher à la fenêtre principale » le ramène. `Ctrl+W` ferme l'onglet actif, `Ctrl+Maj+T` rouvre le dernier fermé ; l'ensemble des onglets ouverts est mémorisé par utilisateur et restauré à la prochaine session. Les notifications de succès et d'information s'affichent en **toasts** discrets en bas à droite sans voler le focus ; les erreurs bloquantes et refus d'écriture s'affichent en **dialogue modal** explicite.

Les raccourcis globaux : `Ctrl+1..9` (accès direct aux 9 premiers modules), `Ctrl+N` (saisie rapide), `Ctrl+K` (palette de commandes), `Ctrl+F` (recherche de travaux), `Ctrl+M` (production), `Ctrl+L` (matériaux), `Ctrl+Z` (annulation du dernier changement de statut, avec confirmation), `Ctrl+P` (impression de la fiche active), `Ctrl+,` (paramètres), `F5` (rafraîchir), `F11` (plein écran), `F1` (aide).

La palette de commandes (`Ctrl+K`) affiche des résultats **groupés** (**Pages**, **Actions**, **Travaux**, **Clients**) avec le raccourci associé à droite : navigation vers chaque page, « Nouveau travail (saisie rapide) », « Basculer thème clair / sombre » (appliqué à chaud sans redémarrage), « Sauvegarde immédiate », « Vérifier la chaîne d'audit », « Verrouiller la session maintenant », « Aide et raccourcis », et recherche directe de travaux et clients (`Entrée` ouvre).

## Aujourd'hui

La page d'accueil est un tableau de bord **entièrement calculé** à partir de vos données : rien n'y est inventé. Quatre **cartes KPI** avec icône vectorielle en haut résument l'essentiel (*À livrer aujourd'hui*, *En retard*, *Essayages du jour*, *Factures en retard*), suivies des cartes détaillées. Un double-clic sur une ligne de travail ouvre la fiche correspondante ; `F5` rafraîchit, et la page se recalcule automatiquement toutes les 30 secondes.

Cartes détaillées affichées :

- **À livrer aujourd'hui** et **À livrer demain** : travaux dont la date promise correspond, non livrés ;
- **En retard** : date promise dépassée, travail non livré ;
- **Essayages du jour** : travaux marqués « en essayage » avec essayage prévu ce jour ;
- **Travaux sans tâche planifiée** : travaux actifs sans aucune tâche de production ;
- **Dossiers MDR incomplets** : travaux sur mesure sans déclaration de conformité signée (y compris ceux livrés par forçage gérant) ;
- **Lots périmés**, **Lots périmant sous 30 jours**, **Stock sous le seuil**, **Lots rappelés** (avec motif) ;
- **BL livrés non facturés** ;
- **Factures en retard** (avec montant et date d'échéance) ;
- **État du poste** : sauvegarde du jour (OK ou à faire), état de la licence, du verrou d'écriture, et alertes générales du logiciel.

Utilisation type : commencer la journée ici, traiter les alertes critiques (retards, lots, MDR incomplets), puis basculer en Production.

## Clients et praticiens

La page combine une liste de cabinets à gauche (recherche instantanée par nom ou ville) et une fiche détaillée à droite.

- **Nouveau cabinet / Modifier** : nom (obligatoire), contact, téléphone, email, adresses de facturation et de livraison distinctes, code postal, ville, SIRET, remise de facturation (en %), délai de paiement (jours), notes.
- **Dupliquer** : copie la fiche pour un cabinet proche ; la **clé de confiance n'est jamais copiée** — le nouveau cabinet devra être rattaché à sa propre clé d'échange.
- **Désactiver** : confirmation par saisie du nom du cabinet puis **motif consigné dans le journal d'audit**. Un cabinet ayant un historique est désactivé, pas supprimé ; ses données restent consultables et facturables.

La fiche affiche en permanence le **solde dû** (créances) du cabinet. Trois onglets la complètent :

- **Travaux** : historique complet (numéro, patient, statut, réception, livraison promise, livraison réelle) ; double-clic pour ouvrir la fiche travail ;
- **Praticiens** : prescripteurs rattachés au cabinet (nom, RPPS) — ajout et modification ; le RPPS figure sur la déclaration de conformité ;
- **Patients** : liste des patients du cabinet (code, initiales, nom, prénom, année de naissance), recherche, ajout et modification. Chaque patient est identifié par un **code unique** attribué automatiquement (`P-00001`, `P-00002`…) ; nom, prénom, initiales et année de naissance sont **facultatifs** et le réglage *Confidentialité patient* (`code` ou `nom`) permet de travailler uniquement par code. Le logiciel ne demande **aucune donnée de sécurité sociale**. Un rapprochement automatique (par code exact ou par nom) refuse la création d'un doublon.

## Travaux

### Créer un travail : la saisie rapide (`Ctrl+N`)

C'est le chemin le plus court : une ligne de texte décrit tout le travail, avec un **aperçu en direct** (cabinet, patient, dates, lignes, erreurs). `Entrée` crée le travail ; `Tab` le crée **et** ouvre sa fiche ; `Échap` annule. La validation est bloquée tant qu'il reste une erreur ou une ambiguïté (par exemple plusieurs cabinets correspondent — une liste déroulante permet alors de choisir).

Exemple complet : `dupont @martin 36 zir A2 +37 +38 pont zir B1 liv=+7j #essayage prévu`
⇒ patient Dupont (rapproché par nom pour le cabinet Martin, sinon créé), 3 couronnes zircone unitaires (36, 37, 38) teinte A2, un pont (une ligne « ensemble », quantité 2), livraison promise 7 jours plus tard, note « essayage prévu ». Le prix de chaque ligne est **figé à la création** (tarif client sinon tarif catalogue).

Grammaire résumée (détail dans `docs/raccourcis.md`) : `@nom` ou `cab=nom` pour le cabinet ; mots libres avant la première dent pour le patient (`P-00123` ou nom) ; dents FDI (listes `36,37`, plages `36-38` même quadrant, `+37` ajoute au produit courant) ; produit par code ou alias ; teintes Vita Classical / 3D-Master (`2M2`) / Bleach (`BL1`) ; `x2` quantité ; `!` urgent ; `liv=` et `ess=` pour les dates (`+7j`, `+7jo` ouvrés, `24/12`, `2026-12-24`, `lun`) ; `#` notes. Tout jeton non reconnu est **signalé**, jamais ignoré.

### La liste des travaux

Recherche instantanée (numéro, cabinet, patient, produit, lot, dent), filtre par statut (Reçu, Planifié, En cours, Contrôle, Prêt, Livré, Facturé, Annulé), case **En retard**, bouton « Nouveau travail (Ctrl+N) ». La grille est virtualisée : elle reste fluide avec plusieurs dizaines de milliers de travaux. La colonne « retard » signale en rouge les dates promises dépassées.

### La fiche travail

L'en-tête rappelle le numéro, le cabinet, le patient, le statut, l'éventuel essayage, les dates (réception, livraison promise et réelle), l'état du dossier MDR, et la mention « ARCHIVÉ » le cas échéant.

**Boutons de statut** : seules les transitions autorisées s'affichent — Planifier, Démarrer, Contrôle, Prêt, Livrer, Facturer (avance d'un cran dans l'ordre reçu → planifié → en cours → contrôle → prêt → livré → facturé). Particularités :

- **Contrôle → En cours** est permis (retouche après contrôle qualité non conforme) ;
- **Livré → En cours** est interdit : utilisez **Refait…** (un travail `livré` affiche ce bouton) — la **cause est obligatoire**, les lignes sont copiées, un nouveau numéro lié au premier est créé ;
- **Annuler…** : motif obligatoire, possible seulement depuis Reçu / Planifié / En cours / Contrôle ;
- **Parti en essayage / Retour d'essayage** : indicateur indépendant avec date d'essayage prévue (affichée sur Aujourd'hui) ;
- un travail **facturé** ou **archivé** est en lecture seule (hormis les notes) ;
- si une transition est bloquée par un **dossier MDR incomplet**, le message l'explique ; seul le **gérant** peut forcer, avec un motif audité, et la déclaration reste signalée « incomplète » sur Aujourd'hui.

**Impressions PDF** : « Imprimer le bon » (A4 : Code 128 du numéro, cabinet, patient selon le réglage, schéma dentaire, lignes, instructions, dates), « Étiquette » (100×50 mm, Code 128), « Fiche production » (étapes et cases à cocher pour l'atelier). `Ctrl+P` sur l'onglet actif produit le bon.

Onglets internes :

- **Lignes** : « Ajouter une ligne » (produit résolu par code ou alias avec prix affiché en direct, ou **désignation libre « à qualifier »** sans prix — typiquement une ligne reçue d'un cabinet à rattacher plus tard au catalogue) ; « Modifier » et « Retirer » ; dents choisies sur le **schéma dentaire cliquable** (32 dents adultes / 20 temporaires via la case « Dents temporaires (enfant) ») ; teinte, matériau, quantité, notes. En bas : **instructions du praticien** et **notes internes**, enregistrées par le bouton dédié.
- **Production** : « Générer les tâches » (depuis les modèles d'étapes des produits), Démarrer / Terminer (chronométrage), « Affecter… » (techniciens actifs), « Contrôle qualité… », « Sous-traiter… » (nom et pays, repris dans la déclaration).
- **Matériaux / lots** : liste des lots utilisés sur le travail ; « Utiliser un lot (FEFO) » applique le lot de péremption la plus proche à la ligne sélectionnée (un autre lot exige un motif), décrémente le stock et journalise le mouvement.
- **Dossier MDR** : voir le module dédié.
- **Fichiers** : voir « Réception des scans ».
- **Livraison** : bons de livraison rattachés ; « Envoyer la déclaration au cabinet… » et « Envoyer un statut… » produisent des paquets signés **enregistrés sur votre disque** (le logiciel n'envoie aucun e-mail).
- **Historique** : trace d'audit du travail (date, utilisateur, action, détail).

`Ctrl+Z` annule le **dernier changement de statut** (un seul niveau, confirmation, action auditée).

## Catalogue

Cinq onglets, accès en écriture réservé aux rôles autorisés (gérant) :

- **Produits** : code, libellé, famille (prothèse fixe, amovible, implantologie, orthodontie, gouttières, réparations, autre), **prix HT** (euros ; 0,00 € tant que vous ne l'avez pas fixé), taux de TVA (20, 10, 5,5, 0 %), **régime** (Exonéré 261-4-1° CGI, Normal, Franchise 293 B, Autre), unité de facturation (**par dent** ou **par ensemble** — pont, châssis), délai standard en heures (sert au calcul de la date promise), alias de saisie rapide (séparés par des virgules), et les cases **Dispositif sur mesure** (déclenche l'exigence de déclaration) et **Implantable (conservation 15 ans)**. « Désactiver » retire le produit de la saisie sans toucher à l'historique. Le bouton **Catalogue d'exemple** ajoute environ 25 produits courants à 0,00 € (aucun produit existant n'est modifié) ; **Export CSV** exporte tout le catalogue.
- **Tarifs clients** : choisissez le cabinet ; la liste compare prix catalogue et prix spécial (« Tarif spécial ») ; « Définir / modifier un tarif » enregistre le prix du cabinet pour le produit choisi.
- **Paliers de remise** : remise en % au-delà d'un seuil de chiffre d'affaires HT, pour un client donné ou pour tous les clients.
- **Kits** : libellé, matériaux du kit (avec quantité), modèles d'étapes inclus ; un produit lié à un kit en propose les matériaux et étapes à la production.
- **Modèles d'étapes** : pour chaque produit : ordre d'exécution, libellé, poste (CAO, Usinage / fraisage, Impression, Céramique, Finition, Contrôle, Expédition), durée indicative en minutes, case « Sous-traitable ». Les tâches de production sont générées à partir de ces modèles.

L'**import CSV** (clients, prescripteurs, catalogue, matériaux, lots) se fait par *Paramètres › Import de reprise*, avec aperçu sans écriture et import atomique (voir Administration).

## Production

La page s'organise en trois zones :

- **Vue Kanban** (en haut) : cinq colonnes — Reçus, Planifiés, En cours, Contrôle, Prêts — avec compteurs ; chaque travail affiche cabinet, date promise et mention URGENT ; double-clic pour ouvrir la fiche.
- **Ma file d'opérateur** (à gauche) : les tâches de l'utilisateur connecté (travail, étape, poste, statut à faire / en cours / fait, échéance, durée estimée en minutes). Boutons **Démarrer** et **Terminer** (le chronométrage enregistre la durée réelle), **Contrôle qualité…**, affectation à un opérateur (techniciens et gérant actifs), sous-traitance (nom + pays, bouton « Confier »), et **génération des tâches** d'un travail choisi dans la liste des travaux actifs.
- **Retards prévisionnels** et **Charge des opérateurs** (à droite) : les retards prévisionnels comparent la somme des durées restantes des tâches au temps disponible avant la date promise ; la charge compare les heures affectées à la capacité de **8 h/jour** et affiche « Surcharge » en rouge le cas échéant. (Les durées viennent des modèles d'étapes ; à défaut, 30 minutes par tâche.)

**Contrôle qualité** : sur une tâche de poste « Contrôle », le dialogue liste les points de contrôle définis sur le produit (à défaut : teinte validée, points de contact, occlusion, marge, aspect de surface, dimensions), un résultat (**Conforme**, **Non conforme**, **Retouche**) et la case « Créer une non-conformité (incident) si non conforme » (cochée par défaut). Un contrôle **non conforme** remet le travail **en cours** de fabrication et, si la case est cochée, crée l'incident dans le registre qualité.

La sous-traitance d'une étape (nom, pays) alimente la déclaration de conformité : le fabricant n'est pas toujours le lieu de fabrication.

## Réception des scans et fichiers

### Boîte de réception

La page Réception surveille le dossier configuré dans *Paramètres › Laboratoire* (« Dossier de réception des scans ») : scanner, règle de messagerie, clé USB — tout ce qui y dépose des fichiers. Elle se rafraîchit automatiquement toutes les 15 secondes (bouton « Actualiser (F5) ») ; un fichier encore en cours d'écriture est ignoré jusqu'au passage suivant — jamais d'import partiel.

Pour chaque fichier :

- **« Créer un travail depuis ce fichier »** (ou double-clic) : ouvre la saisie rapide pré-remplie avec le nom du fichier ; la réception est fixée à aujourd'hui ; le nom est analysé par la grammaire pour proposer cabinet et patient ;
- **« Associer à un travail… »** : sélecteur de travaux avec recherche (numéro, cabinet, patient).

Après import, le fichier est **chiffré** dans le dossier de données, puis **déplacé vers `_importes`** ou **supprimé**, selon le réglage « Fichiers inbox après import » — jamais supprimé avant un import vérifié (SHA-256 calculé à l'import).

### Pièces jointes d'un travail (onglet Fichiers)

- **« Ajouter un fichier… »** : sélection multiple ; chaque pièce est chiffrée, empreinte SHA-256, et **versionnée** : recharger un fichier du même nom crée une nouvelle version, les précédentes sont conservées.
- **« Visionneuse 3D »** : STL (binaire ou ASCII), PLY, OBJ. Orbite, zoom, pan, fil de fer, **mesure de distance en millimètres** (bouton « Mesurer (mm) », deux clics sur le maillage), effacement des mesures, **capture PNG**, et **comparaison côte à côte** de la version sélectionnée avec la version précédente du même fichier. Un fichier tronqué ou invalide produit un message clair, jamais de plantage. L'affichage est décimé à 60 000 triangles pour rester fluide.
- **« Ouvrir (temporaire) »** : déchiffre la pièce le temps de l'ouvrir ; les fichiers temporaires sont nettoyés à la fermeture.
- **« Exporter pour la CAO… »** : copie **en clair** la pièce sélectionnée vers un dossier que vous choisissez, après avertissement « contenu non chiffré » ; pensez à supprimer ces copies après usage. Les sorties de votre CAO (STL, PLY, ZIP) se réimportent par « Ajouter un fichier… ». Aucune intégration propriétaire de scanner ou de CAO n'existe dans cette version.

## Matériaux et lots

### Gestion du stock

- **Champ de scan** (en haut de l'onglet, validé par `Entrée`) : un code **GS1** — brut (séparateur GS, préfixe `]d2` ou `]C1`) ou lisible `(01)…(10)…(17)…` — identifie le matériau par GTIN et le lot (AI 10) avec sa péremption (AI 17). Un lot connu est sélectionné ; un **lot inconnu d'un matériau connu** propose sa réception immédiate ; un simple numéro de lot sélectionne le lot correspondant. Les avertissements de lecture (GTIN dont la clé est fausse, etc.) sont affichés.
- **Matériaux** : liste filtrable par libellé, référence ou fabricant ; colonnes : fabricant, référence, libellé, marquage CE, stock (somme des lots « ok »), seuil. Fiche : libellé, fabricant, référence, GTIN, indication, unité (g, ml, unité, pièce, cm), **seuil d'alerte**, marquage CE, **traçable** (lot exigé sur les lignes pour la déclaration), actif.
- **Lots** du matériau sélectionné : numéro, péremption, quantité, statut (OK, Quarantaine, Rappelé — en couleur), date de réception. Le libellé **FEFO** affiche en permanence le **lot proposé** : péremption la plus proche, état OK, non périmé. Un lot périmé, en quarantaine ou rappelé est **refusé** à l'utilisation.
- **Réceptionner…** : numéro de lot unique pour le matériau, péremption (facultative), quantité.
- **Ajuster…** : mouvement **justifié** (Entrée, Correction, Perte) sur le lot sélectionné ; la quantité d'un lot n'est **jamais** modifiée directement.
- **Rappeler le lot…** (permission dédiée, gérant) : motif obligatoire et confirmation ; le lot passe à « rappelé », un **incident qualité est ouvert automatiquement**, et le logiciel calcule la **liste exacte des travaux concernés** — numéro, cabinet, code patient, date de livraison, y compris **dans les archives annuelles**. La liste s'exporte en CSV pour prévenir les cabinets.
- **Étiquette (PDF)** : Code 128 du numéro de lot, matériau et péremption.
- **Alertes stock** (en bas) : lots périmés, périmant sous 30 jours, matériaux sous le seuil ; double-clic pour sélectionner l'élément.

## Dossier MDR (déclaration et traçabilité)

Le dossier MDR concerne chaque travail comportant au moins un produit marqué **« Dispositif sur mesure »**. Établi fournit une **aide à la conformité** au règlement (UE) 2017/745 — l'avertissement affiché en permanence le rappelle : « Texte fourni à titre d'aide ; il appartient au fabricant de le valider (voir docs/mdr.md). » Le contexte réglementaire est détaillé dans `docs/mdr.md`.

Où le trouver : onglet **« Dossier MDR »** de la fiche travail, ou page **Matériaux › MDR / conformité**, qui liste les travaux sur mesure sans déclaration (« à générer avant livraison » ; « livré — dossier incomplet » en rouge pour les forçages) et, pour le travail sélectionné, l'état des lots tracés manquants.

1. **Générer la déclaration** : l'instantané est construit depuis le travail, ses lignes, les **lots utilisés** et les sous-traitants : fabricant et sites de fabrication (*Paramètres › Laboratoire*), identification des dispositifs (numéro, désignation, dents, quantités), matériaux avec fabricant/référence/lot/marquage CE, patient (code ou nom selon le réglage), praticien et RPPS, caractéristiques prescrites, déclaration d'usage exclusif du patient, conformité aux exigences générales de sécurité et de performance (Annexe I) avec champ libre « exigences non satisfaites en totalité + motifs ». **Refus si un matériau « traçable » n'a pas de lot** : le message liste les manques.
2. **Signer** : ré-authentification obligatoire (identifiant + mot de passe) du **responsable MDR** désigné dans les paramètres ou du gérant. Numéro `DC-AAAA-NNNNN-v1`, PDF généré puis chiffré, empreinte SHA-256 enregistrée, tout est audité.
3. **Corriger** : une nouvelle signature crée une **version suivante** (`-v2`) avec **motif obligatoire** ; la version précédente reste consultable, marquée « remplacée ». Rien n'est jamais écrasé.
4. **Fiche de traçabilité** : PDF d'information à remettre avec le dispositif — cabinet, code patient, désignation, dents, matériaux **avec lots**, site de fabrication, date, numéro de déclaration, mention de conservation.
5. **Conservation** : 10 ans par défaut, **15 ans** pour un produit implantable, à compter de la livraison. Pendant la durée : ni suppression ni anonymisation (l'obligation légale prime — voir `docs/rgpd.md`) ; après échéance : purge par le gérant dans *Paramètres › RGPD* (confirmation tapée « PURGER », jamais les factures, sans restauration possible).
6. **Livraison** : un travail sur mesure ne passe pas à « Livré » sans déclaration signée ; le forçage gérant (motif audité) reste signalé sur Aujourd'hui.

## Livraisons et tournées

- **Filtre des bons de livraison** : un filtre visible en haut de liste (**« Tous »**, « À livrer », « Livrés » — « Tous » par défaut) et un compteur permettent de retrouver immédiatement aussi bien les bons en attente que les bons déjà livrés.
- **Créer un BL** : choisir le cabinet, cocher les travaux à statut **« Prêt »** (liste triée par date promise), « Créer le BL » — numéro `BL-AAAA-NNNNN`, lignes avec prix figés.
- **Livraison du bon sélectionné** : mode *Remise en main propre* (champ « Remis à »), *Transporteur* (nom, n° de suivi — aucun lien automatique, **aucun appel à un transporteur**), ou *Tournée* (tournée enregistrée). « Appliquer le mode » enregistre ; « Imprimer le BL » produit le PDF ; **« Livrer »** passe les travaux à « livré » avec la date réelle — après contrôle du dossier MDR (le forçage gérant est décrit au module Travaux).
- **Tournée du jour** : choisir la tournée et le jour ; le compteur indique les bons et les travaux à livrer ; **« Feuille de route (PDF) »** imprime les arrêts et colis du jour.
- **Barre « Scan / n° »** : scannez ou tapez un numéro de travail (ouvre la fiche) ou de BL (sélectionne le bon).

Les BL livrés non facturés apparaissent sur Aujourd'hui et alimentent la facturation mensuelle. Le mode « Tournée » suppose qu'une tournée existe dans les données ; à défaut, utilisez « Remise » ou « Transporteur ».

## Facturation

- **Brouillon du mois** : choisir le cabinet et le mois facturé ; le logiciel regroupe les BL livrés non facturés du mois et affiche un aperçu (lignes, HT, TVA, TTC). Deux issues : **Émettre** — la facture `FA-AAAA-NNNNN` devient **immuable** et les lignes des travaux facturés sont verrouillées — ou abandonner (rien n'est enregistré). « Émettre la sélection » émet une facture restée en brouillon.
- **Avoir…** : uniquement sur une facture **émise** ; montant HT (borné par le solde encore créditable de la facture) et motif obligatoires ; numéro `AV-…` lié à la facture. Les avoirs sont stockés et affichés en **montants négatifs** (`-… €`), se déduisent du solde de la facture et du chiffre d'affaires, et s'inscrivent dans le FEC et le CSV des ventes.
- **TVA** : calculée ligne par ligne (arrondi au centime), totaux par taux affichés sous la liste ; régimes : exonéré (article 261-4-1° du CGI, mention sur facture), normal (20 / 10 / 5,5 %), franchise (293 B du CGI). **Vérifiez le régime de chaque famille de produits avec votre comptable** (orthodontie et gouttières : régime normal).
- **Règlement…** : cabinet, montant, mode (chèque, virement, CB, espèces, autre), référence ; **imputation automatique** sur les factures les plus anciennes. « Contre-passer le règlement » (motif obligatoire) annule son effet en trace — un règlement n'est **jamais supprimé**.
- **Imprimer** : PDF de la facture émise, avec les mentions paramétrables (pénalités de retard — texte par défaut, indemnité forfaitaire de recouvrement 40 € par défaut, escompte, catégorie d'opération, échéance calculée selon le délai du client).
- **Relance PDF** : courrier de relance d'une facture émise impayée — **à envoyer par vos soins**, le logiciel n'envoie rien.
- **Factures en retard** : liste, reste dû, total des créances, détail par cabinet (également sur Aujourd'hui et sur la fiche client).
- **Exports comptables** : **Ventes CSV** (période au choix, y compris les avoirs en négatif), **FEC** (fichier des écritures, journal des ventes `VT`, équilibré débit/crédit, comptes auxiliaires `Client.Code` sur 411, ventilation TVA par taux — « à contrôler avec votre comptable »), **ZIP des factures du mois** (PDF + CSV de la période). La facturation électronique normée (Factur-X, dépôt sur plateforme agréée) n'est pas incluse dans cette version — voir `docs/mdr.md`.

Le statut de paiement (payée, partielle, impayée) et le solde de chaque client sont calculés en permanence.

## Statistiques

Choisissez la période : ce mois, ce trimestre, cette année ou les 12 derniers mois. La page affiche :

- **Travaux par mois et statut** : reçus, actifs, prêts, livrés, en retard (livraison réelle après date promise) ;
- un **graphique à barres** dessiné par le logiciel : chiffre d'affaires HT par mois, factures émises, **avoirs déduits en rouge** ;
- **Top cabinets** : les 10 premiers par chiffre d'affaires HT, avec nombre de factures ;
- **Indicateurs et charge à venir** : délai moyen réception → livraison (en jours), travaux en retard, livraisons promises dans les 7 jours, charge à venir (tâches à faire et heures estimées), tâches en cours ;
- **Rapport qualité** : choix de l'année et du trimestre, export PDF du registre des incidents.

Aucune donnée nominative de patient n'entre dans les statistiques.

## Échange dentpack avec les cabinets

L'échange avec un cabinet (équipé de ToothVibe ou de tout logiciel implémentant le même format) se fait par **fichiers signés** `.dentpack` — sans compte, sans serveur : le fichier voyage par e-mail, clé USB ou dossier partagé. Le logiciel enregistre les paquets sur votre disque et **n'envoie jamais lui-même** de courriel.

- **Mon identité d'échange** : « Générer l'identité » (paire RSA-2048), puis « Exporter la clé (.dentkey) » — à transmettre aux cabinets avec l'**empreinte**, affichée par groupes de caractères pour être comparée **à voix haute au téléphone**. « Régénérer » (gérant) invalide la confiance de tous les cabinets : à réserver aux cas de compromission.
- **Clé du cabinet (.dentkey)** : importez la clé publique du cabinet ; elle est affichée sur sa fiche (« Clé de confiance ») et permet le **scellement** des paquets contenant un nom de patient.
- **Paquet conformité** et **Paquet statut** : depuis la page Échange ou l'onglet Livraison d'un travail ; le statut transmissible (reçu, en production, au contrôle, prêt, livré) et un message de 500 caractères maximum. Le paquet conformité contient la déclaration PDF et la fiche de traçabilité.
- **Importer un paquet reçu** : vérifications automatiques — signature RSA, empreinte SHA-256 et taille de **chaque** fichier, expiration, anti-rejeu, chemins hostiles refusés. Au **premier contact**, l'empreinte de l'émetteur s'affiche en grand : comparez-la au téléphone avant « Faire confiance et rattacher » (au cabinet concerné) ; sinon « Refuser ». Si la clé d'un cabinet connu a **changé** : alerte rouge bloquante « CLÉ MODIFIÉE — risque d'usurpation » ; seul le gérant peut enregistrer la nouvelle empreinte, après vérification, action auditée.
- Un paquet `workorder` crée un travail **Reçu** (origine dentpack) : lignes rapprochées du catalogue **par alias** (sinon ligne libre « à qualifier » — **aucun prix n'est repris du paquet**), patient rapproché par code sinon créé, scans stockés chiffrés. Une référence externe déjà connue propose la **mise à jour** du travail existant plutôt qu'un doublon.
- **Journal des échanges** : chaque import et export avec son résultat (importé, refusé, exporté) et l'empreinte de la clé concernée.

## Archives

La **clôture annuelle** (*Paramètres › Archives*) déplace vers `archive-AAAA.etdb` — conteneur chiffré **en lecture seule** — les travaux **livrés depuis plus de 12 mois** (réglable : « Archivage des travaux livrés depuis (mois) ») **et facturés** de l'année choisie, avec leurs lignes, tâches, utilisations de lots, déclarations et pièces. Ils sont remplacés dans le conteneur principal par un **index minimal** : la recherche continue de les trouver, les rappels de lot continuent de les couvrir, et leur ouverture charge l'archive à la demande — tout y reste **consultable et imprimable** (déclarations, fiches de traçabilité), rien n'y est modifiable. Les factures, BL, règlements, utilisateurs et le journal d'audit restent dans le conteneur principal.

L'opération est **atomique** : « Simuler (rien n'écrit) » compte les travaux concernés ; « Archiver maintenant » écrit et vérifie le nouvel archive **avant** de retirer quoi que ce soit du conteneur principal — en cas d'interruption, rien ne change. Les archives sont incluses dans les sauvegardes. Objectif pratique : garder un conteneur principal léger et une ouverture rapide après des années d'activité.

## Pointage atelier

Le mode **poste d'atelier** se lance par `Etabli.exe --atelier` (même exécutable ; créez un raccourci avec cet argument) sur un poste ou une tablette Windows dédié. Il est volontairement minimaliste et **n'accède jamais** aux données — ni conteneur, ni mot de passe maître.

1. Sur le poste principal, le gérant : *Paramètres › Atelier* — « Définir le PIN du technicien sélectionné… » (**PIN à 4 chiffres**, jamais le mot de passe du compte), puis « Exporter le fichier de jumelage… » (`atelier.etpair`, phrase de protection d'au moins 8 caractères, confirmation).
2. Sur le poste d'atelier : premier lancement → écran **Jumelage** : choisir le fichier `.etpair`, saisir la phrase, « Jumeler ce poste ». Le jumelage est mémorisé, protégé par DPAPI pour ce poste Windows.
3. Utilisation : bouton d'**opérateur** (initiales), **PIN**, scan ou saisie du **numéro de travail** (`Entrée`), puis **Démarrer / Pause / Terminé / Problème**. Le statut en bas confirme chaque pointage (« Transmission au poste principal dans les 30 s »). `Échap` quitte, `F11` bascule le bord de la fenêtre.
4. Le poste écrivain **ingère** les événements toutes les 30 secondes : validation **avant** application — MAC du message, opérateur actif, travail existant, transition légale, anti-rejeu par identifiant unique. Valide : « Démarrer » passe le travail en cours, « Terminé » au contrôle, « Problème » ouvre un incident ; « Pause » est journalisée. Invalide : le fichier part dans `events\_rejetes` avec un fichier explicatif, une alerte s'affiche sur le poste principal, et **rien** n'est appliqué partiellement.
5. **Révoquer l'opérateur…** (ou régénérer la clé) invalide les jumelages existants : refaites le jumelage des postes d'atelier.

Un seul poste d'atelier peut tourner par machine Windows (message explicite sinon).

## Qualité et incidents

Le registre qualité vit dans **Matériaux › MDR / conformité** (partie droite) :

- **Nouvel incident…** : type (Réclamation, Non-conformité, Incident, Autre), gravité (À évaluer, Mineure, Majeure, Grave), description (obligatoire), mesures. Les non-conformités de contrôle qualité et les rappels de lot **ouvrent automatiquement** un incident.
- **Clôturer…** : enregistre les mesures prises et la date de clôture ; l'incident clôturé reste consultable.
- **Rapport trimestriel** : année et trimestre au choix, « Exporter le PDF… » (également depuis la page Stats).

Le logiciel **ne déclare rien** aux autorités : les incidents graves sont à déclarer par vos soins sur le portail de l'ANSM (voir `docs/mdr.md`).

## Licence et essai

L'état de votre licence est visible en permanence dans la barre d'état et en détail dans **Paramètres › Licence** :

- **Essai** : « Essai : N jours restants » — **14 jours**, sans carte bancaire ni engagement, toutes les fonctions disponibles.
- **Période de courtoisie** : à l'issue de l'essai, « Période de courtoisie : N jours » — toutes les fonctions restent actives pendant **15 jours**, avec un rappel discret à l'ouverture (un dialogue poli par session et une alerte visible dans la carte « État du poste » de la page Aujourd'hui).
- **Lecture seule** : ensuite, « Lecture seule - vos données restent consultables et exportables » — vous pouvez toujours consulter, imprimer, exporter et sauvegarder vos données ; seules les modifications sont refusées. Rien n'est verrouillé contre vous.
- **Licence active** : « Licence active jusqu'au jj/mm/aaaa ».

**Activer une licence** : depuis *Paramètres › Licence*, deux façons — collez le contenu du fichier de licence reçu de l'éditeur dans la zone prévue puis « Activer », ou « Importer un fichier .etlic… ». En cas de problème, le message indique précisément la cause (fichier illisible ou tronqué, licence invalide, licence expirée, licence prévue pour un autre site). Le tarif — **29,90 € HT par mois et par site, essai de 14 jours sans carte bancaire** — et les coordonnées de l'éditeur figurent sur le même écran ; les boutons « Acheter une licence » et « Contacter le support » n'apparaissent que si l'éditeur les a configurés.

**Horloge modifiée sur un poste** (réservé au gérant) : si la date Windows d'un poste a été modifiée — en avance, ou reculée pour tenter de rallonger l'essai —, le logiciel le détecte : le poste passe en lecture seule, ou une alerte claire s'affiche invitant à **vérifier la date Windows des postes ou à utiliser la phrase de récupération**. Reculer l'horloge ne redonne jamais de jours d'essai. Le gérant rétablit la situation depuis *Paramètres › Licence › Réinitialiser le suivi de dates…* : le logiciel demande la **phrase de récupération de 12 mots**, nettoie les dates erronées et rend le poste inscriptible immédiatement, dans la même session, sans perte de données — une fois la date Windows remise à l'heure, tout redevient normal.

## Sauvegardes et restauration

Les sauvegardes sont **chiffrées** et **locales** : aucune n'est envoyée sur Internet. Elles se créent automatiquement (quotidienne à l'ouverture du poste écrivain et à la fermeture, hebdomadaire le lundi, mensuelle le 1er ; rotation des 7 dernières quotidiennes, 4 hebdomadaires et 12 mensuelles), et à la demande via **Paramètres › Sauvegardes** :

- **« Sauvegarder maintenant »** : crée une sauvegarde immédiate, visible dans la liste (fichier, type, date, taille).
- **« Restaurer… »** (gérant, sur le poste écrivain) : restaure la sauvegarde sélectionnée après une **confirmation tapée** (saisie du nom du fichier). Le logiciel vérifie d'abord l'intégrité de la sauvegarde, **crée une sauvegarde de sécurité de l'état actuel**, puis remplace les données et **recharge tout immédiatement, sans redémarrage**. Fermez les autres postes avant de restaurer.
- **« Exporter une sauvegarde vers… »** : copie une sauvegarde vers une clé USB ou un disque externe — le réflexe recommandé contre le vol, l'incendie ou la panne de disque.
- Le dossier des sauvegardes est réglable (*Paramètres › Laboratoire*) ; choisissez si possible un volume distinct du dossier de données.

La sauvegarde et la restauration relèvent de la **responsabilité du gérant** : testez une restauration dès la première semaine d'utilisation — une sauvegarde jamais restaurée n'est pas une garantie.

## Multi-postes : qui écrit ?

Sur un dossier de données partagé (NAS ou serveur de fichiers), **un seul poste écrit à la fois** :

- le poste qui détient le verrou d'écriture affiche « Poste écrivain » ; tous les autres s'ouvrent en **lecture seule** — consultation, recherche, impression et exports restent possibles, les écritures sont refusées avec un message clair ;
- le bouton **« Demander la main »** de la barre d'état tente de récupérer le verrou (le détenteur doit fermer Établi ou attendre l'expiration du verrou, 2 minutes) ;
- si le dossier réseau devient inaccessible en cours de session, le poste passe en lecture seule : aucune perte silencieuse, aucune écriture partielle ;
- en cas d'**horloge incohérente d'un poste** (date Windows modifiée), une **alerte claire** s'affiche et invite à **vérifier la date Windows des postes** ou à utiliser la phrase de récupération ; le poste concerné reste lecteur tant que son heure n'est pas corrigée. Une absence simple entre deux utilisations (un week-end, des vacances) ne déclenche jamais cette alerte.


## Administration et RGPD

La page **Paramètres** regroupe dix onglets :

- **Laboratoire** : identité (raison sociale, forme juridique, capital, SIRET, adresse, code postal, ville, téléphone, email), **n° et date de déclaration d'activité ANSM** — *simple rappel affiché sur la déclaration, aucune transmission —***, responsable MDR (identifiant utilisateur autorisé à signer), dossier de réception des scans, régime de TVA par défaut, textes de facturation (pénalités de retard, indemnité de recouvrement — 40 € par défaut —, escompte, catégorie d'opération par défaut), conservation par défaut (années), confidentialité patient (`code` ou `nom`), délai de paiement par défaut, **verrouillage de session** (minutes, 0 = jamais), délai d'archivage (mois), dossier des sauvegardes, traitement des fichiers inbox après import (`deplacer` ou `supprimer`), et la grille des **sites de fabrication** (nom, adresse, pays) reprise dans la déclaration de conformité.
- **Utilisateurs** : « Nouvel utilisateur… » (identifiant, nom affiché, rôle — technicien, secrétariat, lecture ou gérant —, initiales techniques, mot de passe avec jauge), « Changer le mot de passe… », « Désactiver… » (impossible sur son propre compte), « Mon mot de passe… » (dialogue dédié avec vérification du mot de passe actuel et confirmation). Les droits sont appliqués par la couche domaine : un rôle non autorisé voit les boutons désactivés **et** l'action refusée au niveau des données. Cinq échecs de connexion verrouillent temporairement le compte (délai progressif).
- **Sauvegardes** : liste des sauvegardes chiffrées (fichier, type, date, taille), « Sauvegarder maintenant », « Restaurer… » (gérant sur poste écrivain, confirmation tapée du nom de fichier, **sauvegarde de sécurité automatique avant restauration**, rechargement en direct sans redémarrage ; fermez les autres postes) et « Exporter une sauvegarde vers… » (clé USB ou disque externe ; toutes les sauvegardes restent locales, aucune n'est envoyée sur Internet). Rotation : 7 quotidiennes, 4 hebdomadaires (lundi), 12 mensuelles (le 1er) ; sauvegarde quotidienne à l'ouverture du poste écrivain et à la fermeture. Voir la section « Sauvegardes et restauration ».
- **Licence** : état exact de la licence (« Essai : N jours restants », « Période de courtoisie : N jours », « Lecture seule - vos données restent consultables et exportables », ou « Licence active jusqu'au jj/mm/aaaa »), tarif (29,90 € HT par mois et par site, essai de 14 jours sans carte bancaire puis **15 jours de courtoisie** puis lecture seule — **données et exports toujours accessibles**), activation en collant le contenu du fichier de licence ou via « Importer un fichier .etlic… » (messages d'erreur précis en français), coordonnées de l'éditeur (support) ; « Réinitialiser le suivi de dates… » (gérant uniquement, avec la phrase de récupération de 12 mots, en cas d'horloge décalée) ; boutons « Acheter une licence » et « Contacter le support » affichés seulement si l'éditeur les a configurés. Voir la section « Licence et essai ».
- **Journal d'audit** : filtre instantané (action, utilisateur, détail), « Vérifier la chaîne » (chaque entrée hache la précédente — une altération est détectée et localisée), « Exporter (CSV)… » (sortie volontaire).
- **RGPD** : « Exporter le dossier du patient (CSV + pièces déchiffrées)… » — ZIP contenant le CSV des travaux du patient et toutes ses pièces, dans un dossier choisi (sortie en clair : à manipuler avec soin) ; « Anonymiser le patient… » — efface nom, prénom et initiales, **refusé tant que la conservation MDR court** (l'obligation légale prime) ; « Purger les données MDR arrivées à échéance… » (gérant, confirmation tapée, jamais les factures). Voir `docs/rgpd.md`.
- **Archives** : clôture annuelle (voir module Archives).
- **Import de reprise** : fichier CSV de clients, prescripteurs, catalogue, matériaux ou lots ; séparateur `;` ou `,`, UTF-8 ou ANSI détectés, décimales à la virgule ; **aperçu sans écriture** avec rapport d'erreurs exportable ; l'import est **atomique** (tout ou rien) et audité.
- **Atelier / Affichage** : choix du thème d'interface par poste (**Clair**, **Sombre**, **Système**, appliqué à chaud et mémorisé localement), PIN des techniciens, révocation, export du fichier de jumelage (voir Pointage atelier).
- **À propos** : version et **éditeur** (support), licence **AGPL-3.0 avec le texte complet**, bouton « Consulter les sources » (code source), mention **« aucune donnée n'est envoyée sur Internet : le logiciel fonctionne en local, hors ligne, sans télémétrie »**, rappel que le logiciel ne traite aucune donnée de sécurité sociale, **journal des plantages** local (registre consultable).

Rappels d'exploitation : le verrou d'écran suit le délai configuré (verrouillage immédiat possible par la palette) ; la fermeture de l'application sauvegarde (si activé), libère le verrou d'écriture et nettoie les fichiers temporaires ; sur un poste non écrivain, le bouton **« Demander la main »** de la barre d'état tente de récupérer le verrou (le détenteur doit fermer Établi ou attendre l'expiration, 2 minutes).
