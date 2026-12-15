# Contribuer à Établi

Merci de vouloir contribuer. Le projet est petit et volontairement sans dépendance : ces quelques règles permettent de le garder compilable partout et vérifiable.

## Compiler et tester

```
build.cmd
```

- Le compilateur est celui livré avec Windows : `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`. Aucun Visual Studio, aucun SDK supplémentaire requis.
- **Contrainte absolue : 0 erreur, 0 avertissement.** La compilation se fait avec `/warn:4 /warnaserror+`. Si votre contribution produit un avertissement, corrigez-la, ne la masquez pas.
- Chaque fichier `src\*.cs` ajouté doit être inscrit dans **`app.rsp` ET `tests.rsp`** (chemins avec antislashs), car les tests compilent toutes les sources.
- Les tests (`tests\`, exécutable autonome `dist\Etabli.Tests.exe`) doivent être **écrits et passés** avant toute fusion : lancez `build.cmd` puis `dist\Etabli.Tests.exe` (code de sortie non nul en cas d'échec). Un test qui échoue n'est jamais supprimé ni affaibli : on corrige le code.
- Les sources sont en **UTF-8 avec BOM**.

## C# 5 uniquement

Le code doit rester compilable par le `csc.exe` du .NET Framework 4. Sont **interdits** (introduits en C# 6 et suivants) :

- l'interpolation de chaînes : `$"..."`
- les opérateurs conditionnels null : `a?.b`, `a?[i]`
- `nameof`
- les membres à corps d'expression : `=> ` pour méthodes, propriétés, constructeurs, accesseurs
- les propriétés auto en lecture seule ou avec initialiseur : `public int X { get; }`, `public int X { get; } = 3;`
- les initialiseurs d'index : `new Dictionary<string,int> { ["k"] = 1 }`
- `out var` / `out int x` en ligne dans un appel
- les tuples et les fonctions locales
- `catch ... when (...)`
- `using static`

Écrivez comme le reste du dépôt : `int x; if (!int.TryParse(s, out x)) ...`, `private int _x; public int X { get { return _x; } }`, etc.

## Aucune dépendance

- **Pas de NuGet, pas de DLL tierce, pas de composant natif.** Références autorisées uniquement : `System, System.Core, System.Drawing, System.Security, System.Windows.Forms, System.Web.Extensions, System.Xml`.
- Pas d'accès réseau dans le code applicatif (le logiciel est hors ligne par défaut ; la vérification facultative de mise à jour est désactivée et n'envoie rien).
- Pas d'IA clinique, pas de fonction de diagnostic, pas de connecteur propriétaire : le périmètre exclu est listé dans le README (section « Ce que le logiciel ne fait PAS ») et dans `PROMPT_V1.md` §1.5.

## Règles de codage

- **Toute écriture passe par le `Store`** : première ligne `EnsureCan("<permission>")`, puis modification, `Audit(...)`, `Save()`. Jamais d'écriture directe dans `Data.*` depuis l'interface. Le `Store` est une classe partielle répartie en `Store*.cs` par module.
- **Identifiants persistés en ASCII** : jamais d'accent, jamais d'espace, jamais de caractère non ASCII dans un **nom de champ** de classe persistée (les valeurs, elles, peuvent être en français). Leçon héritée de versions précédentes de la famille de logiciels.
- **L'argent en entiers** : montants en centimes (`long`), taux de TVA en points de base (`int`, 2000 = 20 %), quantités de stock en millièmes (`long`, 1000 = 1 unité). Jamais de `double` pour de l'argent.
- **Interface en français** : tous les libellés visibles sont en français, avec accents ; les messages d'erreur sont clairs, sans trace de pile.
- Un fichier par responsabilité dans `src\` ; pas de `TODO`/`FIXME` laissés dans le code livré.
- En-tête de licence en première ligne de chaque source : `// Établi — AGPL-3.0`.

## Documentation

Si votre changement touche le comportement visible, mettez à jour `docs/guide.md` et `docs/raccourcis.md`. Ne promettez jamais dans la documentation une fonction qui n'est pas dans le code : vérifiez dans `src\` avant d'écrire.

## Licence

Vos contributions sont soumises à la **AGPL-3.0** du projet (voir `LICENSE`). En soumettant une contribution, vous acceptez cette licence pour votre code.
