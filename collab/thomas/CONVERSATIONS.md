# Conversations de Thomas avec son Claude

Résumé des séances, du plus ancien au plus récent.

## Séance 1 — reprise et modules
- Demande : retrouver une session Claude Code interrompue dans le terminal et finir le travail.
- Fait : modules de calcul terminés, notes de calcul PDF.

## Séance 2 — air humide
- Demande : ajouter les diagrammes de l'air humide (enthalpique) pour chaque cas, comme sur le site d'origine.
- Fait : diagrammes tracés pour chaque calcul de traitement d'air.

## Séance 3 — cours de M. Dahbi, design
- Demande : rendre l'app plus lisible, dessiner les murs, poutres, escaliers… ; intégrer l'Excel de chambre froide du cours ; faire une app vraiment propre, à diffuser gratuitement à des professionnels.
- Fait : nouveau design, schémas de dimensionnement, module chambre froide du tableur.

## Séance 4 — accueil assistant, profil, projets
- Demande : menu principal avec une mini IA (« dimensionner une chambre froide », « tracer l'air humide », « créer un projet ») ; projets industriels, commerciaux ou particuliers ; onglet profil (infos perso obligatoires, entreprise facultative) ; menu latéral simple.
- Fait : accueil assistant, profil obligatoire, projets clients, menu simplifié.

## Séance 5 — solaire
- Demande : refaire le vieux logiciel solaire Windows (dossier solaire) avec les pratiques actuelles et anciennes encore valables ; normes hors des titres ; crédits « Thomas RAT et Enzo DEMAILLY, Licence Pro TEFER ».
- Fait : module solaire thermique, normes dans les références, crédits.

## Séance 6 — SimSol amélioré
- Demande : intégrer une version améliorée de SimSol2.
- Fait : simulation heure par heure (CESI et système combiné).

## Séance 7 — section Schémas P&ID
- Demande : schémas justes (soleil aligné, régulation, sondes, clapets, soupape, vanne 3 voies ECS) ; nouvelle section où l'on décrit son installation à la mini IA et qui dessine un P&ID, basé sur Hydraulique 2D ; tableaux de pertes de charge par tronçon (longueur, coudes…), vannes TA, HMT, partie frigo.
- Fait : section P&ID (texte → schéma, éditeur, tronçons, HMT, vannes TA, export DXF) ; schéma solaire refait.

## Séance 8 — P&ID niveau pro (14/11/2026)
- Demande : beaucoup d'erreurs dans les schémas ; mieux comprendre le métier de chauffagiste-hydraulicien ; mini IA plus pro ; schémas plus simples à modifier. Références : Hydraulique 2D, relevé de cotes, 3 photos d'installations.
- Fait :
  - lecture du texte morceau par morceau (planchers, CTA, radiateurs avec leur puissance) ;
  - indice et vannes d'équilibrage calculés à part pour le chauffage et pour l'ECS prioritaire ;
  - vanne 3 voies ouverte en voie directe au dimensionnement (la pompe primaire PAC est enfin calculée) ;
  - Kvs automatiques des vannes motorisées et d'équilibrage (eau glacée : HMT 59,6 → 5,2 mCE) ;
  - pied de colonne sous le collecteur avec pont, vase sur piquage avec vanne cadenassée ;
  - régulateur câblé à la chaudière, aux sondes et aux moteurs ;
  - repères lisibles ; 111 calculs, 0 échec.
- Reste : édition plus simple (poser un symbole sur un tuyau, ⌘Z), régulation en eau glacée, logique ECS à valider par Thomas.

## Séance 8 (suite) — diffusion et travail avec Enzo
- Demande : version Mac téléchargeable, version Windows si possible ; partager avec Enzo via un projet commun.
- Fait :
  - DMG universel (Apple Silicon + Intel) : `make_dmg.sh`, publié en release v1.0 ;
  - dépôt GitHub privé https://github.com/ThomasRat6640-cpu/CalculLibre ;
  - espace commun : `CLAUDE.md` (règles + arrivée d'Enzo), `collab/thomas/`, `collab/TABLEAU.md`.
- Windows : impossible sans refaire l'interface (SwiftUI = Mac seulement). À décider.
- Enzo invité comme collaborateur du dépôt.

## Séance 9 — cœur commun Mac / Windows (14/11/2026)
- Demande : deux apps (Mac pour Thomas, Windows pour Enzo) avec un cœur de calcul commun en C# .NET 8 ; tests d'équivalence avec le Swift ; interface Mac branchée sur le cœur ; projet WinUI 3 vide ; CLAUDE.md réécrit ; travail autonome sur une branche et pull request.
- Fait :
  - référence générée depuis le Swift (111 calculateurs, 2 331 cas ; 14 schémas P&ID, symboles, DXF) ;
  - 16 modules et le moteur P&ID portés en C# dans `core/` (convertisseur Swift → C# puis corrections) ; 128 tests réussis ;
  - app Mac : plus aucun calcul en Swift, appels au cœur (bibliothèque native embarquée) ; selftest 111/0 ; références régénérées par l'app identiques ;
  - `windows/` : projet WinUI 3 relié au cœur ; vérification automatique GitHub (tests du cœur sur Windows et macOS, compilation Windows) ;
  - CLAUDE.md : architecture, règle d'or, décision figée, outils Mac/Windows, « quand l'autre modifie quelque chose ».

## 2026-11-14 — Analyse REA de l'app livrée
- Demande : analyser l'app avec REA (binaires livrés) et proposer des corrections.
- Constats : app installée et DMG 1.0 antérieurs au passage au cœur C# ; le pont chargeait aussi en release une variable d'environnement et le chemin du dépôt (écrit dans le binaire) ; signature ad hoc sans runtime renforcé.
- Fait (branche thomas/release-coeur) : chemins de dev limités au build debug ; build_app.sh et make_dmg.sh vérifient le cœur embarqué, l'absence du chemin du dépôt et lancent le selftest depuis l'app finie ; version en paramètre. App 1.1 reconstruite (111 calculateurs, 0 échec) et DMG 1.1 fabriqué.
