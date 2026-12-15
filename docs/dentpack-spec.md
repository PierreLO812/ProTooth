# Spécification du format `.dentpack` — v1

Spécification autonome (« clean-room ») de l'échange signé entre un cabinet dentaire et un laboratoire de prothèse. Aucun compte, aucun serveur, aucun cloud : un paquet est un **fichier unique** qui voyage par e-mail, clé USB ou dossier partagé. Toute application qui implémente cette spécification peut échanger avec Établi (et réciproquement).

- Émetteur/récepteur : chacun possède une **paire de clés RSA 2048** (PKCS#1).
- Clé publique : exportée au format **`.dentkey`** (JSON) — voir §6.
- Identité d'une clé : son **empreinte** = SHA-256 hexadiscimale minuscule de `modulus || exponent` (big-endian), affichée par groupes de 4 caractères. La confiance vient de la comparaison de cette empreinte par un canal fiable (téléphone, en main propre), jamais du seul fichier.
- Version actuelle du format : `formatVersion` **1**.

## 1. Paquet signé (généralités)

Un paquet signé est une **archive ZIP** (entrées stockées sans compression, méthode 0) contenant exactement :

| Entrée | Rôle |
|---|---|
| `manifest.json` | Manifeste JSON (UTF-8), décrit le paquet, ses fichiers, sa charge utile |
| `signature.sig` | Signature RSA **PKCS#1 v1.5 / SHA-256** des octets exacts de `manifest.json` par la clé privée de l'émetteur |
| `sender.dentkey` | Clé publique de l'émetteur au format `.dentkey` (autodescription) |
| `payload/<fichier>` | Charge utile : une entrée par fichier annoncé dans le manifeste |

Le manifeste (champs, ordre libre) :

```json
{
  "format": "dentpack",
  "formatVersion": 1,
  "packageId": "11111111-2222-3333-4444-555555555555",
  "kind": "workorder",
  "createdUtc": "2026-01-15T10:00:00Z",
  "expiresUtc": "2027-01-15T00:00:00Z",
  "sender":     { "name": "…", "role": "cabinet", "siret": "…", "fingerprint": "…" },
  "recipient":  { "name": "…", "role": "labo",   "siret": "…", "fingerprint": "…" },
  "ref":        { "workNumber": "TR-2026-00001", "externalRef": "…" },
  "data":       { …selon kind, voir §3… },
  "files":      [ { "path": "ordonnance.txt", "name": "ordonnance.txt",
                    "type": "pdf", "size": 1234, "sha256": "…" } ]
}
```

Règles communes :

1. `format` doit valoir exactement `dentpack` ; `formatVersion` supérieur à 1 ⇒ refus (« version trop récente »).
2. `packageId` : GUID unique. **Anti-rejeu** : un `packageId` déjà importé est refusé définitivement.
3. `expiresUtc` (facultatif) : date UTC `AAAA-MM-JJTHH:MM:SSZ` ; paquet expiré ⇒ refus.
4. La signature porte sur les **octets exacts** de `manifest.json` (ne pas resérialiser avant vérification).
5. L'empreinte déclarée dans `sender.fingerprint` doit correspondre à la clé de `sender.dentkey` (cohérence).
6. Chaque entrée `files` : `path` sûr (voir §5), `size` exacte, `sha256` exact ; l'entrée `payload/<path>` doit exister ; doublons interdits.
7. **Confiance (TOFU)** : l'empreinte de l'émetteur doit être connue du récepteur (enregistrée via son `.dentkey`). Empreinte inconnue ⇒ refus avec décision explicite de l'utilisateur ; empreinte différente d'une clé connue ⇒ refus.
8. Vérification dans cet ordre, **avant toute écriture** : format → signature → cohérence d'empreinte → anti-rejeu → expiration → fichiers (chemins, tailles, empreintes) → confiance. Un paquet refuse n'écrit **rien**.

## 2. Kinds

Établi (laboratoire) **importe** `workorder` et **exporte** `conformity` (déclaration de conformité) et `status` (statut de travail).

### 2.1 `workorder` (cabinet → laboratoire)

`data` :

```json
{
  "practice":  { "name": "Cabinet Dupont" },
  "patient":   { "code": "P-00420", "name": "Martin Julie", "initials": "JM" },
  "lines": [
    { "description": "Couronne zircone", "teeth": "36", "shade": "A2",
      "material": "Zircone", "quantity": 1, "notes": "" }
  ],
  "dueDate": "2026-03-20",
  "fittingDate": "2026-03-18",
  "urgent": false,
  "instructions": "texte libre du praticien"
}
```

- `ref.externalRef` : référence unique du cabinet ; un paquet ultérieur portant le même `externalRef` met à jour le travail existant (ajout de fichiers en nouvelles versions) au lieu d'en créer un.
- Le prix n'est **jamais** lu dans le paquet : le laboratoire applique son propre catalogue.
- Création côté laboratoire : statut initial `recu`, pièce jointes chiffrées avec versions et SHA-256.

### 2.2 `conformity` (laboratoire → cabinet)

Déclaration de conformité Annexe XIII figée à la signature. `data` contient notamment : `workNumber`, `declarationNumber`, `version`, `manufacturer` (nom, adresse, SIRET), `sites` (sites de fabrication), `patientCode`, `devices` (identification des dispositifs : désignation, dents, quantité, matériaux avec fabricant/référence/lot), `signedUtc`, `retentionUntil`. La charge utile inclut le PDF de la déclaration.

### 2.3 `status` (laboratoire → cabinet)

`data` : `workNumber`, `externalRef`, `status` (texte), `promisedDate`, `message` (≤ 500 caractères). Aucune pièce jointe requise.

## 3. Variante scellée (`dentpack-sealed`)

Quand le laboratoire connaît la clé publique du cabinet destinataire, le paquet signé peut être **scellé** (chiffré) : le ZIP ne contient plus que :

| Entrée | Contenu |
|---|---|
| `sealed.json` | `{"format":"dentpack-sealed","formatVersion":1,"recipientFingerprint":"…","wrappedKey":"…(base64)…","iv":"…(base64)…","mac":"…(base64)…"}` |
| `payload.bin` | Chiffré AES-256-CBC (PKCS#7) du paquet signé interne |

Procédure de scellement :

1. Générer 64 octets aléatoires : 32 de clé **AES-256** + 32 de clé **HMAC-SHA256**.
2. `iv` : 16 octets aléatoires.
3. `cipher` = AES-256-CBC(iv, clé AES) du ZIP signé interne, padding PKCS#7.
4. `mac` = HMAC-SHA256(clé HMAC) sur `iv || cipher`.
5. `wrappedKey` = RSA-**OAEP (SHA-1)** de la clé 64 octets avec la clé publique du destinataire (256 octets pour RSA 2048).

Ordre de déscellement : déballer `wrappedKey` (clé privée), vérifier `mac` sur `iv||cipher` **avant** tout déchiffrement, déchiffrer, puis appliquer toutes les règles du paquet signé interne (§1).

## 4. Chemins sûrs (`payload/`)

Un `path` est accepté si et seulement si : non vide, pas de `..`, pas de `\`, pas de racine (`/`, `C:`), chaque segment non vide et différent des noms réservés Windows (`CON`, `PRN`, `AUX`, `NUL`, `COM1`–`COM9`, `LPT1`–`LPT9`, comparaison insensible à la casse, extension ignorée), taille de chaque nom raisonnable. Sinon refus (« chemin interdit »).

## 5. Format `.dentkey`

```json
{
  "format": "dentkey", "version": 1,
  "name": "Laboratoire Exemple", "role": "labo", "siret": "12345678900123",
  "publicKeyXml": "<RSAKeyValue>…</RSAKeyValue>",
  "fingerprint": "<SHA-256 hex de modulus||exponent>"
}
```

Un `.dentkey` ne contient **que** la clé publique. L'empreinte doit être comparée par un canal fiable ; un `.dentkey` dont l'empreinte déclarée ne correspond pas à la clé est refusé.

## 6. Vecteur de test exécutable

`docs/dentpack-vector.md` contient un paquet `workorder` complet encodé en base64 (entre les marqueurs `-----BEGIN DENTPACK BASE64-----` / `-----END DENTPACK BASE64-----`), la clé publique de test et son empreinte. La suite de tests (T42) régénère ce paquet, vérifie qu'il est identique octet par octet, vérifie la signature, l'importe par la voie publique et en contrôle le contenu : **la spécification est exécutable**. Un développeur tiers peut valider son implémentation contre ce vecteur.

## 7. Considérations de sécurité

- RSA 2048 minimum ; SHA-256 partout ; PKCS#1 v1.5 pour la signature (interopérabilité), OAEP pour l'enveloppement.
- Le récepteur applique les vérifications dans l'ordre du §1.8 **avant toute écriture** ; un paquet refusé n'a aucun effet.
- L'anti-rejeu empêche la soumission multiple d'un même paquet (le `packageId` est journalisé).
- Le scellement protège la confidentialité (données de santé) ; la signature assure l'authenticité et l'intégrité ; les deux se combinent (sceller un paquet signé).
- Tailles plafonnées et nombre d'entrées plafonnées côté lecteur ; entrées non stockées (compression) refusées.
