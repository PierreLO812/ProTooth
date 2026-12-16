# Journal de non-régression — Établi v1.0.1

Ce document consigne, pour chaque défaut corrigé dans la v1.0.1, le test de non-régression exécuté **d'abord en échec (rouge)** sur la base v1.0.0 (`efd674b`), puis **en réussite (vert)** après application du correctif.

| Défaut | Test | Sortie d'échec réelle (rouge sur 1.0.0) | Sortie de réussite (vert en 1.0.1) |
|---|---|---|---|
| B1 | T55 | `ECHEC: T55 PasswordIssue(Fictif-Labo-2026!) non null` ; `EXCEPTION: System.NullReferenceException` dans `Etabli.FirstRunWizard.UpdateStrength()` (`15 assertions, 7 échec`) | `T55 B1 PasswordIssue : 12886 ms, echecs: 0` (`25 assertions, 0 échec`) |
| B2 | T56 | `Echec de la configuration : Aucune session ouverte.` ; `25 produits (eu [0])` ; initiales perdues ; 2ᵉ `Finish` : `Un utilisateur existe déjà.` (`16 assertions, 6 échec`) | `T56 B2 Assistant complet : 9253 ms, echecs: 0` (`16 assertions, 0 échec`) |
| B3 | T57 | `abandon etape 1..4 : aucun fichier dans dataDir (trouve: ...\data\key.etk)` (`5 assertions, 4 échec`) | `T57 B3 Coffre differe : 7788 ms, echecs: 0` (`16 assertions, 0 échec`) |
| M7 | T66 | `phrase en MAJUSCULES + espaces doubles acceptee` ; `P2/P1 sans phrase (blob local)` ; `AesBox v2 (attendu [2], eu [1])` ; `chi2=17903.9` (`18 assertions, 6 échec`) | `T66 M7 Coffre par poste et crypto : 16923 ms, echecs: 0` (`21 assertions, 0 échec`) |
| m5, m7, m9, m10 | T73 | `Boot.Save ne supprime pas CfgPath avant remplacement` ; `DefaultRootDir utilise Path.Combine` ; `LoginForm CenterScreen` ; `PassphrasePrompt CenterScreen` (`15 assertions, 4 échec`) | `T73 m5-m7 Boot et CLI : 476 ms, echecs: 0` (`15 assertions, 0 échec`) |
| B4 | T58 | `octets bruts contiennent (\351) Tj pour 'é'` ; `table cp1252` (32 caractères) ; `DeclarationPdf contient DÉCLARATION DE CONFORMITÉ` (`84 assertions, 83 échec`) | `T58 B4 PDF octal WinAnsi : 1124 ms, echecs: 0` (`87 assertions, 0 échec`) |
| M10 | T69 | `Caracteristiques pre-remplies depuis les lignes` ; `SignDeclaration refuse si Caracteristiques vide (aucune exception levee)` ; débordement de largeur et absence de pagination (`5 assertions, 3 échec`) | `T69 M10 Declaration MDR et pagination : 2000 ms, echecs: 0` (`14 assertions, 0 échec`) |
| M1 | T60 | `CompAuxNum renseigne` ; `avoir au CREDIT 411000` ; `avoir au DEBIT 701000` ; `solde 701000 == CA net (attendu [10000], eu [34000])` ; `ExportSalesCsv avoir en negatif` (`12 assertions, 6 échec`) | `T60 M1 Export FEC et ventes : 1061 ms, echecs: 0` (`14 assertions, 0 échec`) |
| M2, m4 | T61 | `avoir sur un avoir refuse` ; `avoir 150 EUR refuse` ; `avoir cumule 60 + 41 EUR refuse` ; `statut 'avoirée' (eu [impayee])` ; `facture avoiree absente de OverdueInvoices` ; `(m4) remise 5% sur 110 cts (attendu [104], eu [105])` (`13 assertions, 8 échec`) | `T61 M2 m4 Avoirs et arrondis : 1311 ms, echecs: 0` (`23 assertions, 0 échec`) |
| m1 | T71 | `'36,37' sur UnitePar=dent -> Quantite = 2 (eu [1])` ; `'36-38 ; 11' -> 4 (eu [1])` ; `'51 52' -> 2 (eu [1])` (`6 assertions, 3 échec`) | `T71 m1 Quantite par dent : 431 ms, echecs: 0` (`6 assertions, 0 échec`) |
| m2, m3 | T72 | `(m3) GenerateTasks produit > 0 taches sur le catalogue d'exemple (eu 0)` ; `(m2) bouton 'Ajouter une ligne' desactive` ; `(m2) bouton 'Retirer' desactive` (`7 assertions, 3 échec`) | `T72 m2 m3 Travail facture et taches exemple : 968 ms, echecs: 0` (`7 assertions, 0 échec`) |




