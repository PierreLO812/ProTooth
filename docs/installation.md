# Installation et exploitation

Ce document décrit les configurations prises en charge par Établi 1.1.0 : installation en un clic, poste seul, multi-poste avec dossier de données sur NAS, poste d'atelier, option `--root`, sauvegarde/restauration en direct, et les procédures de secours (mot de passe perdu, phrase de récupération perdue). Le premier lancement (assistant en six étapes, phrase de récupération) est décrit dans le `README.md`.

Dans tous les cas : Windows 10/11, .NET Framework 4.x actif (inclus dans Windows), aucun droit administrateur nécessaire. Les données sont chiffrées (AES-256) dans le dossier que vous choisissez, et aucune donnée n'est envoyée sur Internet.

## 1. Poste seul

1. Installez avec le programme d'installation `Etabli-Setup-1.1.0.exe` (double-clic, voir §8), ou copiez `Etabli.exe` (version portable) dans un dossier.
2. Lancez-le : l'assistant de premier lancement demande le **dossier des données** — acceptez l'emplacement proposé (`%APPDATA%\Etabli` par défaut) ou choisissez-en un autre. Rien n'est écrit sur le disque avant le clic final sur « Terminer » à l'étape 6.
3. Notez la **phrase de récupération de 12 mots** à l'étape 4 : elle est affichée une seule fois — conservez-la précieusement sur papier, hors de l'ordinateur. C'est la seule façon de rouvrir vos données sur un nouveau poste (et le seul recours du gérant en cas d'horloge modifiée sur un poste, voir §2).

Le dossier de données contient notamment : `data.etdb` (conteneur chiffré), `key.etk` (clé maîtresse protégée par la phrase de récupération), `files\` (pièces chiffrées), `backups\` (sauvegardes chiffrées), `license.etlic` (licence installée), `writer.lock` (verrou d'écriture, en multi-poste), `archive-AAAA.etdb` (archives annuelles, en lecture seule), `events\` (pointage atelier). L'apparence (clair / sombre / système) est mémorisée localement par poste (`%LOCALAPPDATA%\Etabli\ui-prefs.json`).

### Option en ligne de commande `--root <dossier>`

Depuis la version 1.0.1, vous pouvez lancer `Etabli.exe --root "D:\MonLabo"` (le dossier est créé automatiquement s'il n'existe pas ; les guillemets protègent les espaces). Cette option fixe le dossier racine où vivent `boot.cfg`, la clé DPAPI locale du poste (identifiée par le poste **et** le dossier de données depuis la 1.0.2 : `station-<hashDossier>-<hashPoste>.dpapi`) et, par défaut, les données — utile en mode portable, sur lecteur réseau partagé ou pour isoler plusieurs profils sur la même machine.

## 2. Multi-poste avec dossier réseau (NAS)

Plusieurs postes peuvent partager **le même dossier de données** sur un NAS ou un serveur de fichiers :

- **Un seul poste écrit à la fois** (verrou `writer.lock` acquis de façon atomique, battement de cœur toutes les 30 secondes). Les autres postes fonctionnent en **lecture seule** : consultation, recherche, impression et exports sont possibles ; toute écriture est refusée avec un message clair.
- La barre d'état indique « Poste écrivain » ou « Lecture seule (autre poste) » ; le bouton **« Demander la main »** tente de prendre le verrou (le détenteur doit fermer Établi ou attendre l'expiration du verrou, 2 minutes).
- Si le dossier réseau devient inaccessible en cours de session, le poste passe en lecture seule : aucune perte silencieuse, aucune écriture partielle.
- Le poste qui possède le verrou exécute la maintenance : sauvegardes planifiées, ingestion du pointage atelier.
- **Horloge système (clarifié en 1.1.0)** : une absence réelle entre deux utilisations (un week-end, des vacances — 3, 10 ou 30 jours) ne bloque jamais l'écriture : le temps écoulé sans activité ne prouve aucune avance d'horloge. Seul un **décalage réel entre les postes** déclenche le mode **Poste lecteur** (« Horloge en avance (jj/mm/aaaa) - lecture seule ») : le poste concerné n'écrit rien dans `data.etdb` et ne prend pas `writer.lock`. Il retrouve l'écriture dès que l'heure système est corrigée. Si un poste affiche une **alerte d'horloge incohérente** : **vérifiez la date et l'heure Windows de chacun des postes** (réglage automatique recommandé) ; en dernier recours, le gérant peut réinitialiser le suivi des dates depuis *Paramètres › Licence › Réinitialiser le suivi de dates…* avec la **phrase de récupération** (dialogue utilisable directement, effet immédiat dans la même session, sans perte de données).

Mise en place :

1. Créez le dossier de données sur le NAS (avec les droits d'écriture pour les postes concernés).
2. Sur le **premier poste**, lancez l'assistant et choisissez ce dossier (`\\serveur\partage\Etabli-data` par exemple). L'assistant crée le coffre et enregistre le dossier dans `%APPDATA%\Etabli\boot.cfg` (ligne `datafolder=…`).
3. Sur chaque **autre poste** (ou autre compte Windows) : avant le premier lancement, indiquez le même dossier de données dans le fichier `boot.cfg` du poste — soit en recopiant ce petit fichier depuis le premier poste, soit en créant `%APPDATA%\Etabli\boot.cfg` contenant la ligne `datafolder=\\serveur\partage\Etabli-data`. Lancez ensuite Établi : le logiciel demande la **phrase de récupération de 12 mots une seule fois**, enregistre la clé DPAPI locale propre à ce poste et ce compte Windows (dans le dossier racine local, sans jamais écraser le `key.etk` partagé), puis les lancements suivants ne redemandent plus la phrase.
4. **Avertissement** : ne lancez jamais l'assistant de premier lancement en pointant vers un dossier de données qui contient déjà une clé `key.etk` — sur un poste supplémentaire, passez toujours par `boot.cfg` puis la phrase de récupération.

Conseils : placez le dossier de sauvegardes sur un volume distinct du conteneur si possible (*Paramètres › Laboratoire* › « Dossier des sauvegardes ») ; testez la vitesse d'ouverture sur votre réseau avant de généraliser (le conteneur est conçu pour rester léger grâce aux archives annuelles).

## 3. Poste d'atelier (`--atelier`)

Un poste d'atelier (ou une tablette Windows) sert uniquement au pointage : il **n'accède jamais** aux données.

1. Sur le **poste principal** : *Paramètres › Atelier* — définissez un **PIN à 4 chiffres** pour chaque technicien qui pointe, puis **Exporter le fichier de jumelage** (`atelier.etpair`), protégé par une phrase d'au moins 8 caractères (confirmation demandée).
2. Sur le poste d'atelier : lancez `Etabli.exe --atelier` (créez un raccourci avec cet argument). Au premier démarrage, l'écran **Jumelage du poste d'atelier** demande le fichier `.etpair` et la phrase. Le jumelage est ensuite mémorisé pour ce poste (protégé par DPAPI).
3. Utilisation : bouton d'opérateur (initiales), PIN, scan ou saisie du numéro de travail, puis Démarrer / Pause / Terminé / Problème. Chaque action écrit un événement chiffré dans le dossier de données ; le poste écrivain les applique toutes les 30 secondes après validation.
4. Révocation d'un opérateur (*Paramètres › Atelier*) : ses pointages seront refusés ; refaites le jumelage des postes d'atelier.

À savoir : un seul poste d'atelier par machine Windows (protection par mutex) ; les événements invalides (MAC faux, opérateur révoqué, rejeu, travail inconnu, action illégale) sont déplacés dans `events\_rejetes` avec un fichier explicatif et une alerte sur le poste principal — rien n'est jamais appliqué partiellement.

## 4. Sauvegarde et restauration

Les sauvegardes sont **chiffrées** et contiennent le conteneur, les pièces `files\` et les archives annuelles.

- **Automatique** : sauvegarde quotidienne (à l'ouverture du poste écrivain), à la fermeture, hebdomadaire (lundi) et mensuelle (le 1er). Rotation : les **7** dernières quotidiennes, **4** hebdomadaires et **12** mensuelles sont conservées, les plus anciennes supprimées.
- **Manuelle** : *Paramètres › Sauvegardes* › « Sauvegarder maintenant », ou palette de commandes (`Ctrl+K`) › « Sauvegarde immédiate ».
- **Dossier** : par défaut `backups\` du dossier de données ; réglable (*Paramètres › Laboratoire*) — choisissez si possible un **volume différent** du dossier de données (un NAS distinct, un disque externe).
- **Export vers une clé USB** : *Paramètres › Sauvegardes* › « Exporter une sauvegarde vers… » copie la sauvegarde choisie vers une clé USB ou un disque externe. Toutes les sauvegardes restent **locales** : aucune n'est envoyée sur Internet.
- **Restauration en direct (sans redémarrage)** : réservée au **gérant** sur le **poste écrivain**. Sélectionnez la sauvegarde dans la liste, « Restaurer… », confirmez en tapant le nom du fichier. Avant tout remplacement, le logiciel vérifie l'intégrité cryptographique de l'archive (et l'absence de chemins hostiles), **crée un instantané de sécurité** de l'état actuel, remplace le conteneur, les pièces et les archives, puis **recharge immédiatement les données en mémoire et rafraîchit tous les écrans sans nécessiter de redémarrage**. Fermez néanmoins les autres postes avant de restaurer.

Recommandation : testez une restauration sur un poste de test après la première semaine d'utilisation ; une sauvegarde jamais restaurée n'est pas une garantie.

## 5. Perte du mot de passe d'un compte

Il n'existe pas de mot de passe universel ni de procédure de contournement.

- **Mot de passe d'un technicien / secrétariat / lecture** : le **gérant** le change depuis *Paramètres › Utilisateurs* › « Changer le mot de passe… ».
- **Votre propre mot de passe** : depuis *Paramètres › Utilisateurs* › « Mon mot de passe… » (dialogue dédié avec vérification du mot de passe actuel et confirmation ; reste possible en lecture seule licence).
- **Mot de passe du gérant** : c'est **un autre utilisateur gérant** qui le réinitialise de la même façon. Si le gérant est l'unique compte, créez dès l'installation un second compte gérant de secours (désactivé ou peu utilisé) pour couvrir ce cas — sans lui, personne ne peut réinitialiser le mot de passe.

## 6. Perte de la clé ou de la phrase de récupération

Le fonctionnement du coffre : la clé maîtresse de `key.etk` est protégée par la phrase de récupération de 12 mots (PBKDF2, 310 000 itérations, tolérante à la casse et aux espaces multiples) et, sur chaque poste/compte Windows ayant déjà déverrouillé le coffre, par une clé locale DPAPI stockée localement (sans écraser les autres postes).

- **Autre poste, autre compte Windows** : le logiciel demande la **phrase de récupération une seule fois**, enregistre la clé locale DPAPI pour ce poste et ce compte, puis **ne la redemande plus** aux lancements suivants.
- **Phrase perdue, poste déjà déverrouillé disponible** : les données continuent de s'ouvrir normalement via la clé locale DPAPI de ce poste. Recommandation dans ce cas : dès que possible, exportez ce que vous voulez conserver et refaites une installation propre en notant la nouvelle phrase. La phrase n'est **jamais** réaffichée.
- **Phrase perdue ET aucun poste déjà déverrouillé disponible** (disque mort, profil Windows supprimé, `key.etk` effacé) : **les données sont indéchiffrables**. C'est le but du chiffrement — ni l'éditeur ni aucun outil ne peut les rouvrir. D'où les deux règles :
  1. notez la phrase **sur papier**, hors de l'ordinateur et hors du local ;
  2. vérifiez que vos sauvegardes sont restaurables **régulièrement** (voir §4).

## 7. Portable depuis une clé USB ou un dossier réseau

`Etabli.exe` fonctionne depuis n'importe quel dossier, y compris amovible :

1. Copiez `Etabli.exe` sur la clé (avec `LICENSE` et, si vous voulez, le `README`).
2. Lancez-le depuis la clé (éventuellement avec `--root <dossier>` pour garder `boot.cfg` à côté de l'exécutable) ; à l'assistant, choisissez le dossier de données : un dossier **fixe** (recommandé : les données ne doivent pas voyager par accident) ou un dossier sur la clé (assurez-vous alors d'avoir des sauvegardes ailleurs — une clé USB n'est pas un stockage de confiance).

Les limites du mode portable sont celles de Windows : DPAPI est lié au compte et à la machine, donc un poste neuf demandera une fois la phrase de récupération ; et n'arrachez jamais la clé pendant que le logiciel écrit.

## 8. Programme d'installation (un clic)

L'installeur officiel `Etabli-Setup-1.1.0.exe` est publié avec chaque version, construit et vérifié avant publication (la version affichée vient du fichier de version du logiciel : une seule source) :

- installation **par utilisateur**, sans droits administrateur, dans `%LOCALAPPDATA%\Programs\Établi` ;
- si Établi est ouvert pendant l'installation, il est fermé proprement automatiquement ;
- icône de bureau facultative, groupe « Démarrer » toujours créé, langue française ;
- association facultative des extensions `.dentpack` et `.dentkey` (par utilisateur, clés `HKCU`) ; une tâche « Ne pas créer d'associations de fichiers » couvre le mode portable ;
- à la fin de l'installation, un message rappelle de sauvegarder la phrase de récupération affichée au premier lancement ;
- **la désinstallation ne supprime jamais les données** : `%APPDATA%\Etabli` et le dossier de données choisi sont conservés ; un message de fin de désinstallation le rappelle. Seule l'application est retirée.

Le script source `installer/Etabli.iss` (Inno Setup 6) se trouve dans le dépôt si vous préférez compiler l'installeur vous-même (le script attend `dist\Etabli.exe` — lancez `build.cmd` d'abord). Si vous distribuez l'installeur, signez-le avec votre certificat (`signtool`, cf. `build.cmd` et le `README`).

## 9. Mise à jour et désinstallation

- **Mise à jour depuis 1.0.x** : lancez le nouvel `Etabli-Setup-1.1.0.exe` par-dessus l'installation existante (même application) : le dossier de données choisi, `%APPDATA%\Etabli` et les raccourcis sont conservés, et Établi est fermé proprement s'il est ouvert. Un dossier de données créé en 1.0.0 à 1.0.4 s'ouvre en 1.1.0 **sans perte** ; une **sauvegarde de sécurité est créée automatiquement avant la migration**. En mode portable, remplacez simplement `Etabli.exe` par la nouvelle version. Le format du conteneur est versionné : si un jour un conteneur plus récent que le binaire est présent, le logiciel refuse les écritures (message clair) plutôt que de risquer une corruption ; dans le sens inverse, les migrations prévues s'appliquent au premier lancement. La vérification automatique de mise à jour est désactivée par défaut et n'envoie aucune donnée.
- **Désinstallation** : via le panneau Windows (installeur) ou en supprimant l'exécutable (portable). Dans les deux cas, **les données restent** — supprimez vous-même le dossier de données (et ses sauvegardes) si vous voulez réellement tout effacer, après avoir vérifié qu'aucune obligation de conservation ne s'y oppose (voir `docs/mdr.md` et `docs/rgpd.md`).
