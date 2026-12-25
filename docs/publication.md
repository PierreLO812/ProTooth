# Publication et vente (guide éditeur)

Ce document s'adresse à l'éditeur qui prépare la mise en vente d'Établi.
Il ne contient **aucun secret** : la clé d'émission des licences ne figure ni
dans le dépôt, ni dans la documentation, ni dans les captures ou le journal
des builds. Toute la mécanique décrite ici utilise des outils standard
(Windows, PowerShell), jamais un outil intégré au logiciel.

## 1. Créer la paire de clés des licences (hors du dépôt)

Les fichiers `.etlic` remis aux clients sont signés. La vérification se fait
dans le logiciel avec la **clé publique** ; la signature se fait chez
l'éditeur avec l'autre moitié de la paire, qui ne quitte jamais votre poste.

Ouvrez PowerShell et créez une paire RSA-2048 dédiée :

```powershell
$rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider(2048)
[IO.File]::WriteAllText("etabli-pubkey.xml",  $rsa.ToXmlString($false))  # clé publique : à fournir au build
[IO.File]::WriteAllText("etabli-privkey.xml", $rsa.ToXmlString($true))  # à conserver hors du dépôt
$rsa.Clear()
```

Règles de conservation :

- `etabli-pubkey.xml` n'est pas secrète : c'est elle qu'on injecte au build.
- `etabli-privkey.xml` signe les licences vendues. Conservez-en **deux
  copies chiffrées** (par exemple deux clés USB dans deux lieux différents),
  jamais sur un dépôt Git, jamais sur un service en ligne.
- En cas de perte, aucune licence nouvelle ne pourra être émise pour les
  versions déjà distribuées : il faudrait livrer une mise à jour avec une
  nouvelle paire. En cas de doute sur la compromission, créez une nouvelle
  paire et publiez une nouvelle version.

## 2. Fournir la clé publique au build (CI)

`build.cmd` régénère avant chaque compilation le fichier
`src/Generated/PublisherKey.g.cs` (ignoré par Git, jamais commité). Quatre
variables d'environnement, toutes facultatives :

| Variable              | Rôle                                                        |
|-----------------------|-------------------------------------------------------------|
| `ET_LICENSE_PUBKEY_FILE` | chemin d'un fichier contenant la clé publique au format XML .NET (une ligne) |
| `ET_PUBLISHER_NAME`   | nom de l'éditeur affiché (À propos, installeur)             |
| `ET_SUPPORT_EMAIL`    | adresse de support (bouton « Contacter le support »)       |
| `ET_BUY_URL`          | page d'achat (bouton « Acheter une licence »)               |

Sans variable (ou si le fichier est absent), la valeur reste **vide** et le
build réussit quand même : la version obtenue refuse proprement toute
licence et fonctionne en essai de 14 jours. Les boutons « Acheter une
licence » et « Contacter le support » n'apparaissent que si l'URL ou
l'adresse est renseignée — aucun lien n'est jamais inventé.

Exemple d'étape CI (GitHub Actions, Windows) :

```yaml
- name: Ecrire la cle publique de verification (depuis un secret)
  shell: powershell
  run: |
    [IO.File]::WriteAllText("pubkey.xml", "${{ secrets.ET_LICENSE_PUBKEY_XML }}")

- run: build.cmd
  env:
    ET_LICENSE_PUBKEY_FILE: pubkey.xml
    ET_PUBLISHER_NAME: AMELO 1927
    ET_SUPPORT_EMAIL: contact@amelo1927.com
    ET_BUY_URL: https://www.example.fr/acheter
```

Le secret `ET_LICENSE_PUBKEY_XML` contient le contenu XML de
`etabli-pubkey.xml` (pas un chemin). La clé publique n'est pas un secret
cryptographique, mais la stocker en secret évite de la confondre avec une
version obsolète. Le fichier généré n'est jamais commité.

## 3. Émettre un fichier .etlic (test ou client)

Un fichier `.etlic` est un fichier texte de trois lignes :

1. l'en-tête `ETABLI-LICENSE-1` ;
2. la charge utile : JSON encodé en base64 (UTF-8) ;
3. la signature : RSA-SHA256 de la charge utile JSON, encodée en base64.

Champs du JSON :

| Champ       | Exemple             | Rôle                                            |
|-------------|---------------------|-------------------------------------------------|
| `LicenseId` | `L-2026-0001`       | référence unique, tenez un registre             |
| `Cabinet`   | `Laboratoire X SARL` | **raison sociale exacte** saisie par le client dans Paramètres › Laboratoire |
| `Plan`      | `standard`          | offre souscrite                                 |
| `Expiry`    | `2027-03-10`        | date de fin de validité (AAAA-MM-JJ)            |
| `IssuedAt`  | `2026-03-10`        | date d'émission (AAAA-MM-JJ)                   |

Exemple PowerShell complet :

```powershell
$priv = [IO.File]::ReadAllText("etabli-privkey.xml")
$rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider
$rsa.FromXmlString($priv)

$info = [ordered]@{
    LicenseId = "L-2026-0001"
    Cabinet   = "Laboratoire Exemple SARL"
    Plan      = "standard"
    Expiry    = "2027-03-10"
    IssuedAt  = "2026-03-10"
}
$json   = ConvertTo-Json $info -Compress
$sha    = New-Object System.Security.Cryptography.SHA256CryptoServiceProvider
$enc    = [Text.Encoding]::UTF8
$payload = [Convert]::ToBase64String($enc.GetBytes($json))
$signature = [Convert]::ToBase64String($rsa.SignData($enc.GetBytes($json), $sha))

"ETABLI-LICENSE-1`n$payload`n$signature" | Out-File -Encoding utf8 "client-2026-0001.etlic"
$rsa.Clear()
```

Contrôles avant d'envoyer le fichier :

- le `Cabinet` doit correspondre à la raison sociale du client (la licence
  d'un autre cabinet est refusée à l'activation) ;
- `Expiry` est la date de fin convenue (29,90 € HT par mois et par site) ;
- après l'envoi, demandez au client de vérifier dans Paramètres › Licence
  l'état « Licence active jusqu'au jj/mm/aaaa - <cabinet> ».

Pour un essai interne, émettez simplement un `.etlic` de test avec votre
propre raison sociale et validez le parcours complet : activation, refus
d'une licence modifiée (un seul caractère changé suffit à la rendre
invalide), refus d'une licence expirée.

## 4. Encaisser et délivrer

1. Encaissement : virement, PSP ou tout moyen conforme à vos obligations.
2. Établissez le `.etlic` avec la raison sociale exacte fournie par le
   client et la date de fin correspondant au règlement.
3. Envoyez le fichier par courriel (le fichier n'est pas nominatif de
   patients : il ne contient que la raison sociale, le plan et les dates).
4. Le client active dans Paramètres › Licence : en collant le contenu du
   fichier ou en important directement le fichier `.etlic`.
5. Renouvellement : émettre un nouveau `.etlic` avec la même raison sociale
   et la nouvelle date de fin. Le client l'active de la même façon ; le
   dépassement de date bascule d'abord en période de courtoisie de 15 jours,
   puis en lecture seule (les données restent toujours consultables et
   exportables — jamais verrouillées).
6. Tenez le registre des `LicenseId` émis, des cabinets et des dates.

## 5. Signature Authenticode des exécutables (recommandée)

Si `ET_SIGN_CERT` (chemin du certificat) et `ET_SIGN_PASSWORD` sont
définis et que `signtool` est présent, `build.cmd` signe les exécutables
après compilation. Sans ces variables, l'étape est ignorée sans échec.

## 6. Checklist avant mise en vente

- [ ] Paire de clés créée, deux copies chiffrées hors du dépôt, test de
      restauration d'une copie effectué.
- [ ] Clé publique fournie au build (`ET_LICENSE_PUBKEY_FILE`) ; build sans
      variable vérifié (essai 14 jours, licences refusées proprement).
- [ ] `.etlic` de test activé : état « Licence active jusqu'au … - <cabinet> ».
- [ ] Refus vérifiés : fichier modifié, autre cabinet, licence expirée,
      fichier illisible — messages clairs.
- [ ] `ET_BUY_URL` renseigné et parcours de paiement testé (sinon le bouton
      « Acheter une licence » reste masqué).
- [ ] `ET_SUPPORT_EMAIL` renseigné et boîte surveillée.
- [ ] Signature Authenticode activée (`ET_SIGN_CERT`).
- [ ] Installeur testé : installation, mise à niveau par-dessus une version
      antérieure (données conservées), désinstallation (données conservées).
- [ ] Sauvegardes testées : sauvegarde manuelle, restauration avec
      confirmation tapée, export vers une clé USB.
- [ ] Sources publiées à l'adresse référencée par « Consulter les sources »
      (obligation AGPL-3.0) et texte complet de la licence accessible dans
      « À propos ».
- [ ] CHANGELOG et notes de version à jour, en français, sans promesse hors
      périmètre.
