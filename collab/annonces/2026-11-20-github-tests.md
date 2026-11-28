# Tests GitHub en panne : facturation du compte de Thomas (20/11/2026)

**Ce qui se passe.** Depuis le 20/11, aucune vérification GitHub ne démarre, sur toutes les PR (y compris la 32 d'Ethan
et les 34 à 36 d'Enzo). Message de GitHub sur chaque job :
« The job was not started because recent account payments have failed or your spending limit needs to be increased. »
Le code n'y est pour rien : chaque PR reçoit juste un mail « Run failed ».

**Thomas : à faire sur github.com** (seul le propriétaire du dépôt peut le faire)
- Réglages du compte → « Billing & plans » : régler le paiement en échec ou relever la limite de dépenses de GitHub Actions.
- Puis, sur chaque PR ouverte : « Re-run all jobs ».

**Pour consommer moins (PR d'Enzo `enzo/ci-linux`)**
- La vérification ne lance plus que `dotnet test core.tests`, sous Linux, comme le dit déjà `CLAUDE.md`. Avant, elle tournait
  sur des machines Windows (2 fois plus chères) et sur macOS pour `main` (10 fois plus cher).
- Un nouveau commit sur une PR annule le test encore en cours ; un test bloqué s'arrête au bout de 15 minutes.
- L'app Windows n'est plus compilée par GitHub : Enzo ou Ethan la compilent chez eux avant chaque PR (règle de `CLAUDE.md`).

**Pour ne plus recevoir ces mails** (chacun) : github.com → Settings → Notifications → « Actions » : décocher les mails,
ou ne garder que « Only notify for failed workflows ».
