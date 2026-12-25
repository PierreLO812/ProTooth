# Établi et le règlement (UE) 2017/745 (MDR) — note d'aide à la conformité

> **Note d'information, pas un conseil juridique.** Établi est un outil d'**aide à la conformité** : il produit des documents, conserve des traces et bloque certaines actions. Il ne rend pas votre laboratoire conforme à votre place, et il n'est pas lui-même un dispositif médical. Dans la déclaration de conformité, le **fabricant est votre laboratoire** — jamais l'éditeur du logiciel. Les points ci-dessous sont à **vérifier avec un conseil juridique ou votre fédération professionnelle (UNPPD)**, et avec le texte officiel du règlement.

## 1. Votre statut de fabricant

Les prothèses dentaires fabriquées sur prescription individuelle sont en général des **dispositifs médicaux sur mesure** au sens de l'article 2, paragraphe 3, du règlement (UE) 2017/745. Le laboratoire qui les fabrique assume les **obligations du fabricant** au titre de l'article 10, en particulier :

- mise en place d'un système de gestion des risques et d'une documentation technique ;
- **traçabilité** : tenue à jour des informations sur les dispositifs fabriqués (clients destinataires, patients, matériaux, lots) ;
- **procédure de vigilance** : signalement des incidents graves et actions correctives ;
- procédure d'enregistrement des **non-conformités** et des actions correctives.

Établi aide sur la traçabilité (travaux, matériaux, lots, déclarations), le registre des incidents et la production de la déclaration de conformité ; il n'exonère d'aucune de ces obligations.

## 2. Déclaration de conformité (Annexe XIII)

Pour chaque dispositif sur mesure, l'Annexe XIII du règlement prévoit l'établissement d'une **déclaration de conformité** dont le contenu est fixé par la section 1 de cette annexe : nom et adresse du fabricant, données d'identification du dispositif, patient destinataire, praticien prescripteur, conformité aux exigences générales de sécurité et de performance de l'Annexe I (avec mention des exigences non satisfaites en totalité et de leurs motifs), le cas échéant exigences couvertes par un organisme notifié.

**Ce que fait le logiciel** : depuis la fiche du travail (onglet « Dossier MDR ») ou la page Matériaux, il construit un instantané figé à partir du travail, de ses lignes, des lots utilisés et des sous-traitants, pré-remplit les **caractéristiques spécifiques** à partir des lignes du travail (champ **obligatoire** à la signature), enregistre et affiche la **date de la déclaration** sur le document, propose un texte de déclaration par défaut **paramétrable** (*Paramètres › Laboratoire*), exige la **signature par ré-authentification** du responsable MDR ou du gérant, numérote chaque déclaration (`DC-AAAA-NNNNN-v1`), conserve chaque version (une correction crée une version `-v2` avec motif, l'ancienne reste consultable et marquée « remplacée »), génère le PDF (avec découpe des textes longs et pagination automatique sur plusieurs pages si nécessaire) et en enregistre l'empreinte SHA-256. La livraison d'un travail sur mesure sans déclaration signée est bloquée (forçage possible au gérant, avec motif audité).

**Champs obligatoires** : la signature est refusée si un champ obligatoire manque, et le message **liste exactement les champs manquants** (depuis la version 1.1.0). Sont obligatoires :

- le **fabricant** : raison sociale et **adresse complète de votre laboratoire** — jamais l'éditeur du logiciel —, ainsi que le numéro d'enregistrement ANSM s'il est renseigné ;
- le **patient destinataire** : identifié par son **code pseudonymisé** ou par son nom, selon votre réglage de confidentialité ;
- le **praticien prescripteur** (et son RPPS) ;
- la **description du dispositif** : numéro du travail, désignation, dents, quantités et caractéristiques prescrites ;
- les **matériaux** : pour chacun, fabricant, référence, **numéro de lot** et **marquage CE** (la génération est refusée si un matériau déclaré « traçable » n'a pas de lot) ;
- la **date** de la déclaration ;
- la **signature** du responsable.

**Fiche de traçabilité** : le logiciel produit aussi la **fiche de traçabilité patient** en PDF, à remettre avec le dispositif : cabinet, code patient, désignation, dents, matériaux **avec leurs lots**, site de fabrication, date, numéro de la déclaration et mention de conservation.

**Ce que le logiciel ne fait pas** : il ne valide pas juridiquement le texte ni la conformité réelle du dispositif. L'avertissement affiché à la signature — « Texte fourni à titre d'aide ; il appartient au fabricant de le valider (voir docs/mdr.md) » — doit être pris au sérieux : faites relire votre texte et votre pratique par un conseil.

## 3. Conservation des dossiers

Le règlement prévoit que la déclaration et la documentation associée sont conservées **10 ans** après la mise sur le marché du dispositif (**15 ans** pour les dispositifs implantables). Établi applique cette règle :

- durée par produit : 10 ans par défaut, 15 ans si le produit est marqué « Implantable » (fiche produit), calculée **à compter de la livraison** du travail ;
- pendant la durée : suppression et anonymisation refusées (l'obligation légale prime sur la demande d'effacement, voir `docs/rgpd.md`) ;
- après échéance : purge possible par le gérant (*Paramètres › RGPD*), avec confirmation tapée, opération auditée et **sans restauration possible** ; les factures ne sont jamais touchées.

Vérifiez l'adéquation de ces durées avec votre situation, notamment si vous livrez des dispositifs implantables.

## 4. Article 18 : carte d'implant

L'article 18 (carte d'implantation / carte d'implant) ne s'applique **pas** aux couronnes, obturations, appareils orthodontiques ni aux gouttières : Établi ne gère pas de carte d'implant dans cette version. Le drapeau « Implantable » du produit existe et pilotera le traitement le jour où un produit en relève ; à vérifier avec votre conseil avant de l'activer sur un produit qui en relèverait effectivement.

## 5. Registre et déclaration d'activité auprès de l'ANSM

En droit français, les fabricants de dispositifs sur mesure doivent s'enregistrer et déclarer leur activité auprès de l'**ANSM** (Agence nationale de sécurité du médicament et des produits de santé) — code de la santé publique, articles **L. 5211-3-1** et **R. 5211-6 à R. 5211-8**.

**Établi ne déclare rien et ne transmet rien** aux autorités : il n'existe aucune liaison logicielle avec l'ANSM ni avec Eudamed. Les champs *N° d'activité ANSM* et *Date de déclaration ANSM* (*Paramètres › Laboratoire*) ne sont qu'un **rappel affiché sur la déclaration**. L'enregistrement, la déclaration et leur mise à jour vous incombent. De même, les incidents graves sont à déclarer **par vos soins** sur le portail de l'ANSM : le logiciel ne les télétransmet pas.

## 6. TVA

L'article **261-4-1° du CGI** exonère de TVA la livraison des prothèses et appareillages dentaires aux praticiens pour leurs patients. Cette exonération **ne s'étend pas** à tous vos produits : en particulier, les **appareils d'orthodontie** et les **gouttières d'alignement** relèvent du régime normal.

Dans Établi, le régime de TVA est un paramètre **par produit** (Exonéré 261-4-1° CGI / Normal 20 %, 10 %, 5,5 % / Franchise 293 B du CGI), avec un régime par défaut réglable ; la facture applique le régime ligne par ligne et imprime la mention correspondante. **Vérifiez le régime retenu pour chaque famille de produits avec votre comptable** avant d'émettre des factures.

## 7. Facturation et facturation électronique

Établi produit des factures avec les mentions d'usage (identité des parties, numérotation séquentielle, dates, TVA par ligne et par taux, échéance, pénalités de retard, indemnité forfaitaire de recouvrement — textes paramétrables), des avoirs en négatif, un journal des ventes CSV, un export **FEC** et une archive ZIP mensuelle des PDF. Le FEC est généré à partir des factures et avoirs du logiciel : **à contrôler avec votre comptable**.

La **facturation électronique obligatoire** s'approche : selon le calendrier légal en vigueur, la **réception** de factures électroniques est exigée des entreprises depuis le **1er septembre 2026**, et l'**émission** le sera à partir du **1er septembre 2027** pour les PME. La version 1.1.0 **ne produit pas** de facture au format Factur-X ni ne dépose de fichier sur une plateforme agréée : ces fonctions sont prévues pour une version 1.x, et le calendrier précis (profils, formats, plateformes) est **à vérifier avec votre comptable ou l'UNPPD selon votre situation**.

## 8. Ce qu'Établi ne fait pas

Pour le périmètre exclu du logiciel (sécurité sociale, dossier médical partagé, nomenclatures de remboursement, fonctions d'analyse clinique automatisée, portails web ou mobiles, connecteurs propriétaires, CAO/FAO, comptabilité complète, paie), reportez-vous à la section **« Ce que le logiciel ne fait PAS »** du `README.md`. En particulier : Établi n'établit **aucun diagnostic**, n'analyse pas cliniquement vos scans et ne propose pas de conception automatique ; il ne traite **aucune donnée de sécurité sociale**.

## 9. Données personnelles

Le traitement des données de patients (base légale, minimisation par code patient, limites de l'effacement pendant la conservation MDR, absence d'hébergement de santé) est détaillé dans `docs/rgpd.md`.

---

**Rappel final** : cette note décrit ce que fait le logiciel et rappelle des textes de référence ; elle ne vaut ni avis juridique ni affirmation de conformité de votre laboratoire. Chaque point est à vérifier avec un conseil juridique ou votre fédération professionnelle (UNPPD).
