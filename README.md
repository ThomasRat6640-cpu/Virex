<p align="center"><img src="Resources/logo/virex-icon-1024.png" width="160" alt="Logo Virex"></p>

# Virex

**Du calcul au schéma, tout le dimensionnement énergétique et fluidique.**

Application gratuite pour les professionnels de l'énergie : génie climatique, froid, solaire thermique et photovoltaïque,
électricité, enveloppe thermique. Mac et Windows, avec notes de calcul PDF, schémas P&ID, schémas électriques
et une IA embarquée qui fonctionne sans clé et sans internet. Seules la recherche d'adresse et les vues satellite et 3D
du photovoltaïque passent par internet, quand on s'en sert.

Par Thomas RAT, Enzo DEMAILLY et Ethan DILLY, Licence professionnelle TEFER.

## Ce que fait Virex
- **65 calculateurs** de l'énergie (dont l'acoustique, rangée avec l'isolation), chacun avec ses formules, ses vérifications et sa note de calcul PDF.
- **Schémas P&ID** : décrire l'installation (ou faire lire un plan papier par l'IA), Virex dessine le schéma selon la
  doctrine hydraulique, puis calcule les tronçons, les pertes de charge, la HMT des pompes et les vannes d'équilibrage.
  Export DXF avec cadre et cartouche.
- **Schémas électriques** (Windows) : unifilaire de tableau, câblage de chaufferie, tableau réalisé.
- **Solaire** : carte de l'ensoleillement, simulation heure par heure.
- **IA embarquée** (Qwen3.5 4B, moteur llama.cpp) : elle lit les plans, compose les schémas et répond sur l'accueil.
  Elle ne calcule rien : les chiffres viennent toujours des calculateurs.

## Installer
- **Mac** : `./build_app.sh` construit et installe `~/Applications/Virex.app`. `./make_dmg.sh <version>` fabrique le DMG à partager.
- **Windows** : `dotnet build windows/Virex.Windows/Virex.Windows.csproj -c Release -r win-x64`, ou l'installateur (`windows/make_installer.ps1`).
- **IA** : le modèle pèse 3,4 Go et n'est pas dans le dépôt. Le télécharger une fois avec `tools/telecharger_ia.sh` (Mac)
  ou `tools/telecharger_ia.ps1` (Windows) ; la construction de l'app le copie dedans.

## Pour les développeurs
Tout est expliqué dans [CLAUDE.md](CLAUDE.md) : architecture, commandes, règles de travail à trois.
