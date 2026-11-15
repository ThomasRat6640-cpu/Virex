# Conversations d'Enzo avec son Claude

Résumé des séances, du plus ancien au plus récent.

## Séance 1 — arrivée sur le projet (14/11/2026)
- Demande : vérifier l'invitation GitHub reçue de Thomas et analyser l'application.
- Fait :
  - invitation vérifiée (vrai mail GitHub) puis acceptée par Enzo ;
  - lecture complète du dépôt : app locale, aucune connexion réseau, scripts de compilation sains ;
  - dépôt cloné sur le PC d'Enzo, branche `enzo/installation`, espace `collab/enzo/` et ligne dans le tableau.
- Limite : PC Windows, donc pas de compilation ni de selftest de ce côté.

## Séance 2 — passage au cœur C# (15/11/2026)
- Demande : appliquer le nouveau CLAUDE.md envoyé par Thomas (cœur C# commun + interface Windows WinUI 3).
- Fait :
  - portage web TypeScript commencé la veille supprimé (inutile avec le cœur C#) ;
  - SDK .NET 8 installé ; `main` fusionné dans `enzo/installation` (conflit du tableau résolu) ;
  - `dotnet test core.tests` : 128 tests réussis ; app Windows compilée (Release, win-x64, 0 erreur).
- Outils optionnels conseillés par Thomas (REA, Console skills) : pas installés pour l'instant, à vérifier avant.
- Suite : démarrer l'interface Windows sur une branche `enzo/…`.
