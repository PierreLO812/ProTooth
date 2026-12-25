# Établi et les données personnelles (RGPD) — note d'information

> **Note d'information, à valider juridiquement.** Ce document décrit les choix du logiciel Établi 1.1.0 ; il ne constitue pas un avis juridique. Chaque point est à **vérifier avec un conseil juridique ou votre fédération professionnelle (UNPPD)**.

## 1. Qui est responsable du traitement ?

Établi fonctionne **en local** : les données sont stockées sur vos postes et vos sauvegardes, dans un dossier que vous choisissez (local ou réseau), dans un **conteneur chiffré**. L'éditeur du logiciel n'héberge rien, ne reçoit rien et n'a aucun accès à vos données : le logiciel est hors ligne par défaut, sans télémétrie, et **aucune donnée n'est envoyée sur Internet**.

En conséquence, **vous** (le laboratoire) êtes le responsable du traitement des données de vos patients et de vos clients. L'éditeur n'est ni hébergeur ni sous-traitant de ces données : il ne voit jamais le contenu d'un dossier de données. Aucun hébergement de données de santé à distance n'est impliqué.

## 2. Données traitées et minimisation

Pour un patient, Établi enregistre : un **code patient unique** (`P-00001`, …), le cabinet rattaché, et — **facultativement** — initiales, nom, prénom, année de naissance. Le réglage *Confidentialité patient* (`code` ou `nom`, dans *Paramètres › Laboratoire*) permet de ne travailler que par code.

Le logiciel ne collecte **aucune donnée de sécurité sociale** (pas de numéro d'assurance maladie, aucune donnée de remboursement) et aucune donnée de santé au-delà des éléments de fabrication (dents, teintes, produits, matériaux, lots) nécessaires au travail et à la traçabilité réglementaire. Le périmètre exclu du logiciel est listé dans le `README.md`.

Les statistiques ne contiennent **aucune donnée nominative de patient**.

## 3. Base légale

- **Exécution du contrat** (art. 6-1-b RGPD) : les données de fabrication et de facturation nécessaires à la réalisation et à la facturation des travaux.
- **Obligation légale** (art. 6-1-c RGPD) : la conservation des dossiers de dispositifs médicaux sur mesure exigée par le règlement (UE) 2017/745 (voir `docs/mdr.md`, sections 2 et 3) — et, côté facturation, les obligations comptables.
- **Intérêt légitime / mesures de sécurité** : le journal d'audit interne (qui a fait quoi, quand), qui ne contient pas de données nominatives superflues.

Ces bases sont proposées à titre d'analyse du logiciel ; votre analyse de responsabilité (AIPD éventuelle) reste à faire **avec un conseil**.

## 4. Droits des personnes

### Accès et rectification

Depuis *Paramètres › RGPD*, la fonction **« Exporter le dossier du patient »** produit, dans un dossier que vous choisissez, un ZIP contenant le CSV des travaux du patient (numéros, cabinet, statut, dates, lignes, totaux) et **toutes ses pièces jointes déchiffrées**. C'est une sortie volontaire, en clair : manipulez-la avec soin et supprimez-la après usage. La rectification se fait par la modification de la fiche patient (nom, prénom, initiales, année de naissance) dans la page Clients.

### Effacement et anonymisation : limites pendant la conservation MDR

La fonction **« Anonymiser le patient »** efface le nom, le prénom et les initiales en conservant le code non nominatif. **Elle est refusée par le logiciel tant que la durée de conservation réglementaire d'un des travaux du patient n'est pas écoulée** (10 ans par défaut, 15 ans pour un produit implantable, à compter de la livraison — voir `docs/mdr.md`). Ce refus est volontaire : l'obligation légale de conservation **prime** sur le droit à l'effacement pendant la durée applicable. Ce point, comme l'ensemble de la présente note, est **à valider juridiquement** pour votre situation.

Après l'échéance, la purge (*Paramètres › RGPD*, gérant, confirmation tapée) supprime définitivement les dossiers MDR expirés — **jamais les factures**, qui relèvent de la conservation comptable.

## 5. Durées de conservation (réglées par le logiciel)

- Dossier MDR d'un travail : **10 ans** à compter de la livraison, **15 ans** si le produit est marqué implantable.
- Factures et pièces comptables : conservées sans suppression par le logiciel ; leur durée relève de vos obligations comptables (usuellement 10 ans) — à confirmer avec votre comptable.
- Journal d'audit : conservé dans le conteneur ; il alimente la preuve des actions et n'est pas purgé automatiquement.
- Sauvegardes : rotation automatique (7 quotidiennes, 4 hebdomadaires, 12 mensuelles) ; les sauvegardes sont **chiffrées** et **locales** — **aucune n'est envoyée sur Internet**. Leur création (« Sauvegarder maintenant »), leur **restauration** (gérant, confirmation tapée, sauvegarde de sécurité automatique avant restauration) et leur **export vers une clé USB ou un disque externe** relèvent de la **responsabilité du gérant** (voir `docs/installation.md`, §4) : c'est à lui de vérifier régulièrement qu'une sauvegarde existe et qu'elle se restaure.

## 6. Sécurité

- Données **chiffrées au repos, localement** : conteneur chiffré AES-256-CBC + HMAC-SHA256 (encrypt-then-MAC), clé maîtresse protégée par DPAPI et par la phrase de récupération de 12 mots ; pièces jointes chiffrées une à une ; rien en clair sur disque, même temporairement. **Aucune donnée n'est envoyée sur Internet** : le logiciel fonctionne en local, hors ligne, sans télémétrie.
- **Comptes à rôles** (gérant, secrétariat, technicien, lecture), verrouillage progressif après 5 échecs, verrouillage de session après inactivité (15 min par défaut, réglable, 0 = jamais).
- **Journal d'audit chaîné par hachage** : toute création, modification, annulation, signature, suppression, import/export est tracée ; la chaîne est vérifiable (*Paramètres › Journal d'audit*).
- Multi-postes : un seul poste écrit (verrou), les autres sont en lecture seule.

Ces mesures sont celles du logiciel ; **vous restez responsable de vos postes, de votre réseau, de vos sauvegardes et de l'accès physique** aux machines (chiffrement du disque, antivirus, politique de mots de passe Windows, etc.).

## 7. Sous-traitance interne : production et pointage

Le logiciel distingue deux mécanismes :

- **Sous-traitance de fabrication** : une étape peut être confiée à un sous-traitant (nom, pays) ; cette information figure dans la déclaration de conformité, car le fabricant reste responsable. Vos relations contractuelles avec vos sous-traitants (dont les engagements de confidentialité) restent à établir par vos soins.
- **Pointage atelier** : les postes d'atelier ne connaissent **jamais le mot de passe d'un compte**. Chaque opérateur d'atelier est identifié par ses initiales et un **PIN à 4 chiffres**, et le poste d'atelier ne contient aucune donnée patient : il n'échange que des pointages chiffrés (démarrer, pause, terminer, problème) validés puis appliqués par le poste principal. Les pointages ne portent que le numéro de travail, l'opérateur, l'action et l'horodatage.

## 8. Échange avec les cabinets (`.dentpack`)

L'échange de bons de travail et de déclarations se fait par fichiers **signés**, éventuellement **scellés** (chiffrés pour le destinataire), sans serveur ni compte. Le nom du patient ne voyage scellé que si la clé publique du cabinet a été enregistrée après vérification téléphonique de l'empreinte. Le choix du canal de transmission (e-mail, clé USB, dossier partagé) et sa sécurité vous incombent.

## 9. Journal de plantage local

En cas d'erreur inattendue, Établi écrit un fichier texte horodaté dans le sous-dossier local `logs\crash-AAAAMMJJ-HHMMSS.txt` (consultable depuis *Paramètres › À propos*). Pour limiter les risques de fuite involontaire :

- le nom de la machine est **pseudonymisé** par empreinte courte (8 caractères hexadécimaux) ;
- le message d'exception est tronqué à **300 caractères** ;
- le lien d'assistance n'attache **aucun** fichier automatiquement (pas de paramètre `&attach=`).

**Le journal ne contient pas volontairement de données patient ; relisez-le avant envoi.** Comme le logiciel est hors ligne, aucun rapport n'est transmis sans votre action manuelle.

## 10. Ce que le logiciel ne fait pas

Le logiciel n'héberge aucune donnée à distance et n'agit pas comme sous-traitant de traitement ; les domaines hors périmètre (sécurité sociale, dossier médical partagé, etc.) sont listés dans le `README.md`.

---

**Rappel** : cette note décrit le comportement du logiciel, pas votre conformité. Les bases légales, les durées et l'articulation entre conservation MDR et droit à l'effacement sont **à valider juridiquement** — vérifiez avec un conseil juridique ou votre fédération professionnelle (UNPPD).
