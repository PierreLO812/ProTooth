# Conteneurs de test (fixtures)

Ce dossier contient deux dossiers de données Établi **entièrement fictifs**.
Le laboratoire s'appelle « Laboratoire Exemple » ; les cabinets, patients,
prescripteurs, numéros et montants sont inventés. **Aucune donnée réelle**
n'est présente.

## Rôle

Les tests de migration et d'audit des montants (T133, T134) ouvrent ces
conteneurs pour vérifier qu'Établi 1.1.0 relit sans perte des données
écrites par les versions 1.0.x, et que les sommes restent exactes au
centime.

| Dossier | Conteneur | Chiffrement | Version du format | Contenu |
|---|---|---|---|---|
| `v1.0.0` | `data.etdb` | ET1 version 1 (format écrit par Établi 1.0.0) | 1 | 2 cabinets, 2 patients, 3 travaux, 2 bons de livraison livrés, 1 facture émise (TVA 5,5 %, remise 5 %, cas d'arrondi 172,425 → 172 centimes), 2 déclarations signées, 1 règlement partiel |
| `v1.0.4` | `data.etdb` | ET1 version 2 (format écrit par Établi 1.0.2 à 1.0.4) | 1 | plus riche : 2 cabinets, 3 patients, 4 travaux, 2 taux de TVA (5,5 % et 20 %), remise client, cas d'arrondi (809,875 → 810), 2 factures, 1 avoir, 2 règlements partiels, matériaux tracés avec lots, 3 déclarations signées |

Les deux conteneurs portent `Version: 1` (la version de format écrite par
toutes les 1.0.x). Établi 1.1.0 écrit la version 2 et migre ces conteneurs
automatiquement, après avoir créé une copie de sécurité
`data.etdb.premigration-<horodatage>` dans le même dossier.

## Clés de test publiques

Ces conteneurs sont chiffrés avec des **clés de test publiques**, commises
exprès dans le dépôt. Elles ne protègent aucune donnée réelle : elles
existent seulement pour que les tests (et n'importe qui) puissent ouvrir
les fichiers.

- `v1.0.0/key.etk` + `v1.0.0/passphrase.txt` : clé historique de la fixture
  d'origine (utilisée aussi par le test T66). Le déverrouillage se fait par
  la phrase de récupération ; le blob DPAPI contenu dans `key.etk` ne se
  lit que sur le poste qui a généré le fichier.
- `v1.0.4/key.etk` + `v1.0.4/passphrase.txt` : clé dédiée, générée par
  `GenFixture.cs` (voir ci-dessous). Phrase :
  `laboratoire exemple cle de test publique conteneur fictif sans donnee reelle`.
  Clé maîtresse : 32 octets `(3 + 7×i) mod 256`, soit
  `03 0a 11 18 1f 26 2d 34 3b 42 49 50 57 5e 65 6c 73 7a 81 88 8f 96 9d a4 ab b2 b9 c0 c7 ce d5 e8`.

Déverrouillage en code :

```csharp
Vault.UnlockWithPassphrase(dossierFixture, File.ReadAllText(... "passphrase.txt").Trim());
```

## Régénération (procédure reproductible)

Les conteneurs sont produits par `tests/fixtures/GenFixture.cs`, qui rejoue
le vrai parcours du logiciel (création des travaux, statuts, déclarations
signées, bons de livraison, facturation, avoir, règlements) avec des dates
fictives fixes (septembre à novembre 2025), puis écrit le conteneur au
format de la version visée :

1. Lancer `build.cmd` une première fois si `src\Generated\PublisherKey.g.cs`
   n'existe pas encore (fichier généré, ignoré par git).
2. Ouvrir une invite de commandes dans le dossier racine du dépôt et
   lancer :

   ```
   tests\fixtures\generate-fixture.cmd
   ```

   Le script compile `tests/fixtures/GenFixture.cs` avec les sources du
   dépôt (`csc.exe` du .NET Framework 4, mêmes options que le projet) puis
   exécute le générateur. Compilation manuelle équivalente :

   ```
   cmd /c C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /t:exe /out:GenFixture.exe /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Security.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:System.Xml.dll /codepage:65001 /warn:4 /warnaserror+ /optimize+ src\*.cs src\Generated\PublisherKey.g.cs tests\fixtures\GenFixture.cs /main:Etabli.Fixtures.GenFixture
   ```

Résultat :

- `v1.0.0/data.etdb` est réécrit au format ET1 version 1 (une seule clé pour
  le chiffrement et le contrôle d'intégrité, IV déterministe pour un
  résultat reproductible) ; `key.etk`, `passphrase.txt`, `files/` et
  `backup.etbak` sont conservés tels quels.
- `v1.0.4/data.etdb`, `key.etk`, `passphrase.txt` et `files/` sont réécrits
  au format ET1 version 2 (le format écrit depuis la 1.0.2).

Le JSON de données est sérialisé avec `Version: 1` et sans les membres
apparus après la 1.0.4, comme un conteneur écrit par une 1.0.x. Les
identifiants (GUID) et empreintes sont générés à chaque exécution : relancer
l'outil produit un conteneur équivalent mais pas identique octet par octet.

## Arrondi des montants

Convention unique du logiciel (déjà celle des 1.0.x) : tous les montants sont
des centimes entiers (`long`), la TVA en points de base (`int`,
5,5 % = 550). L'arrondi est **demi-supérieur au centime, ligne par ligne**
(puis total) : par exemple une ligne HT de 3300 centimes à 5,5 % donne
181,5 centimes arrondis à 182. La somme des lignes, les totaux de la
facture et les écritures FEC du FEC sont égaux au centime près (T134).
