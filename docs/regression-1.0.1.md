# Journal de non-régression — Établi v1.0.1

Ce document consigne, pour chaque défaut corrigé dans la v1.0.1, le test de non-régression exécuté **d'abord en échec (rouge)** sur la base v1.0.0 (`efd674b`), puis **en réussite (vert)** après application du correctif.

| Défaut | Test | Sortie d'échec réelle (rouge sur 1.0.0) | Sortie de réussite (vert en 1.0.1) |
|---|---|---|---|
| B1 | T55 | `ECHEC: T55 PasswordIssue(Fictif-Labo-2026!) non null` ; `EXCEPTION: System.NullReferenceException` dans `Etabli.FirstRunWizard.UpdateStrength()` (`15 assertions, 7 échec`) | `T55 B1 PasswordIssue : 12886 ms, echecs: 0` (`25 assertions, 0 échec`) |
