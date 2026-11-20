# Propreté des schémas hydrauliques

Mesure automatique : `core/Hydro/Proprete.cs` (`Dessin.mesurer`). Ce sont des remarques de dessin, jamais des bloquants hydrauliques.
Note de gêne = croisements sur piquage ×5 + tuyaux sur organe ×4 + diagonales ×5 + chevauchements ×3 + textes chevauchés ×2 + allers sous retours ×3 + coudes en trop ×2 + croisements.

## Règles de dessin appliquées
- Tout en traits horizontaux et verticaux ; aucun trait en biais.
- Aller au-dessus du retour sur les collecteurs de chauffage ; production à gauche, distribution à droite (doctrine Thomas).
- Un croisement ne se pose jamais sur un piquage ; un tuyau ne traverse pas un organe.
- Vidange du ballon tampon à l'horizontale ; arrivée de remplissage par le haut, en vertical.
- Eau glacée : vase commun au-dessus des groupes ; la conduite d'expansion passe entre la soupape et la vanne.
- Vapeur : récepteurs en éventail, condensats qui descendent sous chaque échangeur jusqu'au collecteur ; appoint de la bâche par le dessus.
- ECS avec bouclage : le manomètre EF est retiré de la chaîne (il tombait sur la pompe de bouclage).

## Tableau avant / après (pire en haut, d'après la note après)

| Fiche | Note avant | Note après | Croisements | Sur piquage | Tuyau sur organe | Diagonales | Chevauchements | Textes chevauchés | Aller sous retour |
|---|---|---|---|---|---|---|---|---|---|
| 17-eau-glacee-2-groupes-3-departs | 92 | 34 | 16→13 | 0→0 | 9→0 | 0→0 | 4→0 | 5→3 | 6→5 |
| 05-cascade-3-quatre-departs | 26 | 23 | 11→11 | 0→0 | 0→0 | 0→0 | 1→0 | 0→0 | 4→4 |
| s10-eau-glacee-bouteille-commune | 22 | 19 | 7→7 | 0→0 | 0→0 | 0→0 | 1→0 | 0→0 | 4→4 |
| s04-pac-releve-chaudiere | 23 | 16 | 5→5 | 0→0 | 3→2 | 0→0 | 1→0 | 0→0 | 1→1 |
| 11-pac-radiateurs-ecs | 23 | 16 | 3→3 | 0→0 | 3→2 | 0→0 | 1→0 | 1→1 | 1→1 |
| c04-cta-4-tubes | 76 | 15 | 6→3 | 0→0 | 9→0 | 0→0 | 5→0 | 5→3 | 3→2 |
| 16-eau-glacee-1-groupe-ventilos | 73 | 15 | 7→4 | 0→0 | 9→0 | 0→0 | 4→0 | 3→1 | 4→3 |
| c03-tunnel-4-batteries | 73 | 15 | 7→4 | 0→0 | 9→0 | 0→0 | 4→0 | 3→1 | 4→3 |
| 18-froid-et-chaud | 74 | 13 | 6→3 | 0→0 | 9→0 | 0→0 | 5→0 | 4→2 | 3→2 |
| s11-vapeur-relevage | 58 | 13 | 5→4 | 1→0 | 5→0 | 0→0 | 6→1 | 2→0 | 2→2 |
| 10-pac-releve-chaudiere | 20 | 13 | 5→5 | 1→1 | 1→0 | 0→0 | 1→0 | 0→0 | 1→1 |
| s05-pac-geothermie-plancher-direct | 19 | 12 | 2→2 | 1→1 | 1→0 | 0→0 | 1→0 | 1→1 | 1→1 |
| s06-buches-tampon-solaire | 17 | 10 | 2→2 | 0→0 | 2→1 | 0→0 | 1→0 | 2→2 | 0→0 |
| 12-granules-tampon-ecs-solaire | 17 | 10 | 2→2 | 0→0 | 2→1 | 0→0 | 1→0 | 2→2 | 0→0 |
| 21-fioul-aerothermes-pompes-doubles | 13 | 10 | 2→2 | 0→0 | 0→0 | 0→0 | 1→0 | 1→1 | 2→2 |
| s09-sous-station-ecs-bouclage | 21 | 10 | 4→4 | 0→0 | 2→0 | 0→0 | 1→0 | 3→3 | 0→0 |
| 20-ecs-collective-bouclage | 20 | 9 | 3→3 | 0→0 | 2→0 | 0→0 | 1→0 | 3→3 | 0→0 |
| 15-sous-station-3-departs-ecs | 16 | 9 | 7→7 | 0→0 | 1→0 | 0→0 | 1→0 | 1→1 | 0→0 |
| 01-chaudiere-radiateurs-ecs | 15 | 8 | 3→3 | 0→0 | 1→0 | 0→0 | 1→0 | 1→1 | 1→1 |
| s07-granules-radiateurs | 15 | 8 | 2→2 | 0→0 | 2→1 | 0→0 | 1→0 | 1→1 | 0→0 |
| 19-vapeur-echangeur | 17 | 8 | 1→2 | 0→0 | 2→0 | 0→0 | 1→1 | 1→0 | 1→1 |
| 13-bois-buches-tampon | 10 | 7 | 1→1 | 0→0 | 1→1 | 0→0 | 1→0 | 1→1 | 0→0 |
| c02-deux-cta-un-depart | 9 | 6 | 1→1 | 0→0 | 0→0 | 0→0 | 1→0 | 1→1 | 1→1 |
| 07-radiateurs-v3v-et-plancher | 9 | 6 | 1→1 | 0→0 | 0→0 | 0→0 | 1→0 | 1→1 | 1→1 |
| 08-cta-sans-decouplage | 9 | 6 | 1→1 | 0→0 | 0→0 | 0→0 | 1→0 | 1→1 | 1→1 |
| s02-cascade-circulateurs-individuels | 8 | 5 | 5→5 | 0→0 | 0→0 | 0→0 | 1→0 | 0→0 | 0→0 |
| 04-cascade-2-bouteille-cta-ecs | 12 | 5 | 5→5 | 0→0 | 1→0 | 0→0 | 1→0 | 0→0 | 0→0 |
| c01-cta-chaude-et-froide | 66 | 5 | 4→1 | 0→0 | 9→0 | 0→0 | 5→0 | 4→2 | 1→0 |
| 03-chaudiere-deux-departs-rad | 12 | 5 | 3→3 | 0→0 | 1→0 | 0→0 | 1→0 | 1→1 | 0→0 |
| s08-solaire-autovidangeable | 8 | 4 | 0→0 | 0→0 | 1→0 | 0→0 | 0→0 | 2→2 | 0→0 |
| s01-cascade-circulateur-commun | 7 | 4 | 4→4 | 0→0 | 0→0 | 0→0 | 1→0 | 0→0 | 0→0 |
| 06-chaudiere-tampon-4-piquages | 7 | 4 | 2→2 | 0→0 | 0→0 | 0→0 | 1→0 | 1→1 | 0→0 |
| s12-plancher-melange | 6 | 3 | 1→1 | 0→0 | 0→0 | 0→0 | 1→0 | 1→1 | 0→0 |
| 22-cascade-2-pac-tampon-plancher | 5 | 2 | 2→2 | 0→0 | 0→0 | 0→0 | 1→0 | 0→0 | 0→0 |
| 14-chauffe-eau-solaire-seul | 6 | 2 | 0→0 | 0→0 | 1→0 | 0→0 | 0→0 | 1→1 | 0→0 |
| s03-pac-tampon-2-piquages-sortie | 17 | 2 | 0→0 | 0→0 | 3→0 | 0→0 | 1→0 | 1→1 | 0→0 |
| 09-pac-plancher-direct | 3 | 0 | 0→0 | 0→0 | 0→0 | 0→0 | 1→0 | 0→0 | 0→0 |
| 02-condensation-plancher-seul | 3 | 0 | 0→0 | 0→0 | 0→0 | 0→0 | 1→0 | 0→0 | 0→0 |

## Tests (`core.tests/ComposeTests.cs`, `PropreteTests`)
- 0 diagonale sur toutes les fiches (tenu).
- 0 chevauchement de tronçons, sauf 1 toléré en vapeur (collecteur de condensats).
- Plafonds (à faire baisser, jamais monter) : au plus 1 croisement sur piquage, 2 tuyaux sur organe, 3 textes chevauchés, note 34.

## Reste à reprendre (écarts avec la demande « 0 partout »)
- Croisement sur piquage : 10-pac-releve-chaudiere et s05-pac-geothermie (1 chacun).
- Tuyau sur organe : s04 et 11 (PAC + ECS, la V3V directionnelle), bois et granulés (vidange / décharge).
- Textes : 1 à 3 repères qui se touchent sur l'eau glacée, l'ECS avec bouclage et les CTA.
- Eau glacée : l'aller passe sous le retour sur les départs (choix de la brique actuelle, collecteurs verticaux). **À trancher par Thomas** : garder ou inverser.
- Cascades 05 et s10 : 11 et 7 croisements simples (avec pont), lisibles mais nombreux.

---

# Refonte du dessin (20/11/2026, branche thomas/dessin-propre)

Mesure refaite (`core/Hydro/Proprete.cs`) : points posés sur un croisement (faux piquages), tuyaux sur un symbole, obliques, chevauchements,
tuyaux de plus de 2 coudes, textes qui se chevauchent, textes sur un trait ou un symbole, aller sous retour, régulation sur un tuyau ou un symbole,
batteries raccordées autrement que par le dessous. Les croisements entre tuyaux sont tous dessinés avec un pont (sur le tuyau horizontal).
« Avant » = code de `main` mesuré avec la nouvelle mesure, repères à leur ancienne place (au-dessus ou à droite du symbole, détail compris).

Note de gêne = faux piquage ×5 + tuyau sur organe ×4 + oblique ×5 + chevauchement ×3 + textes ×2 + texte sur trait ×2 + aller sous retour ×3
+ régulation ×2 + batterie ×4 + coudes ×2 + croisements ÷ 4.

## Galerie (10 schémas, `collab/thomas/galerie/`)

| Schéma | Note avant | Note après | Faux piquage | Tuyau sur organe | Oblique | Chevauchement | Textes chevauchés | Texte sur trait | Aller sous retour | Régulation sur tuyau | Batterie mal raccordée | Tuyau > 2 coudes |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| g01-chaudiere-2-cta | 34 | 0 | 0→0 | 0→0 | 0→0 | 0→0 | 1→0 | 6→0 | 0→0 | 2→0 | 4→0 | 0→0 |
| g02-froid-tampon-2-cta | 41 | 1 | 0→0 | 0→0 | 0→0 | 0→0 | 2→0 | 10→0 | 0→0 | 0→0 | 4→0 | 0→0 |
| g03-cta-4-tubes | 78 | 1 | 0→0 | 0→0 | 0→0 | 0→0 | 3→0 | 14→0 | 2→0 | 3→0 | 8→0 | 0→0 |
| g04-tunnel-4-batteries | 70 | 1 | 0→0 | 0→0 | 0→0 | 0→0 | 1→0 | 10→0 | 3→0 | 3→0 | 8→0 | 0→0 |
| g05-vapeur-2-echangeurs | 48 | 0 | 0→0 | 0→0 | 0→0 | 1→0 | 0→0 | 15→0 | 2→0 | 4→0 | 0→0 | 0→0 |
| g06-cascade-bouteille-3-departs | 51 | 3 | 0→0 | 0→0 | 0→0 | 0→0 | 1→0 | 14→0 | 0→0 | 6→1 | 2→0 | 0→0 |
| g07-pac-tampon-plancher-ecs | 49 | 7 | 0→0 | 2→1 | 0→0 | 0→0 | 3→0 | 12→0 | 1→1 | 4→0 | 0→0 | 0→0 |
| g08-aerothermes-ventilos | 112 | 1 | 0→0 | 0→0 | 0→0 | 0→0 | 1→0 | 12→0 | 5→0 | 7→0 | 14→0 | 0→0 |
| g09-sous-station | 37 | 1 | 0→0 | 0→0 | 0→0 | 0→0 | 2→0 | 9→0 | 0→0 | 3→0 | 2→0 | 0→0 |
| g10-solaire-ecs-individuel | 28 | 0 | 0→0 | 0→0 | 0→0 | 0→0 | 2→0 | 7→0 | 0→0 | 5→0 | 0→0 | 0→0 |

## Toutes les fiches de `core.tests/fiches/` (pire avant en haut)

| Schéma | Note avant | Note après | Faux piquage | Tuyau sur organe | Oblique | Chevauchement | Textes chevauchés | Texte sur trait | Aller sous retour | Régulation sur tuyau | Batterie mal raccordée | Tuyau > 2 coudes |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 17-eau-glacee-2-groupes-3-departs | 140 | 3 | 0→0 | 0→0 | 0→0 | 0→0 | 3→0 | 19→0 | 5→0 | 7→0 | 16→0 | 0→0 |
| 05-cascade-3-quatre-departs | 98 | 10 | 0→0 | 0→0 | 0→0 | 0→0 | 1→0 | 19→0 | 4→2 | 10→1 | 6→0 | 0→0 |
| s10-eau-glacee-bouteille-commune | 97 | 1 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 12→0 | 4→0 | 6→0 | 12→0 | 0→0 |
| c04-cta-4-tubes | 78 | 1 | 0→0 | 0→0 | 0→0 | 0→0 | 3→0 | 14→0 | 2→0 | 3→0 | 8→0 | 0→0 |
| 18-froid-et-chaud | 76 | 1 | 0→0 | 0→0 | 0→0 | 0→0 | 2→0 | 14→0 | 2→0 | 3→0 | 8→0 | 0→0 |
| 16-eau-glacee-1-groupe-ventilos | 70 | 1 | 0→0 | 0→0 | 0→0 | 0→0 | 1→0 | 10→0 | 3→0 | 3→0 | 8→0 | 0→0 |
| c03-tunnel-4-batteries | 70 | 1 | 0→0 | 0→0 | 0→0 | 0→0 | 1→0 | 10→0 | 3→0 | 3→0 | 8→0 | 0→0 |
| 21-fioul-aerothermes-pompes-doubles | 54 | 0 | 0→0 | 0→0 | 0→0 | 0→0 | 1→0 | 8→0 | 2→0 | 3→0 | 6→0 | 0→0 |
| s11-vapeur-relevage | 54 | 0 | 0→0 | 0→0 | 0→0 | 1→0 | 0→0 | 18→0 | 2→0 | 4→0 | 0→0 | 0→0 |
| s06-buches-tampon-solaire | 52 | 4 | 0→0 | 1→1 | 0→0 | 0→0 | 3→0 | 16→0 | 0→0 | 5→0 | 0→0 | 0→0 |
| 12-granules-tampon-ecs-solaire | 52 | 4 | 0→0 | 1→1 | 0→0 | 0→0 | 3→0 | 16→0 | 0→0 | 5→0 | 0→0 | 0→0 |
| c01-cta-chaude-et-froide | 46 | 0 | 0→0 | 0→0 | 0→0 | 0→0 | 2→0 | 12→0 | 0→0 | 1→0 | 4→0 | 0→0 |
| s04-pac-releve-chaudiere | 42 | 8 | 0→0 | 2→1 | 0→0 | 0→0 | 1→0 | 9→0 | 1→1 | 5→0 | 0→0 | 0→0 |
| 04-cascade-2-bouteille-cta-ecs | 39 | 1 | 0→0 | 0→0 | 0→0 | 0→0 | 1→0 | 9→0 | 0→0 | 5→0 | 2→0 | 0→0 |
| s05-pac-geothermie-plancher-direct | 37 | 5 | 0→0 | 0→0 | 0→0 | 0→0 | 3→0 | 8→0 | 1→1 | 6→1 | 0→0 | 0→0 |
| s02-cascade-circulateurs-individuels | 37 | 3 | 0→0 | 0→0 | 0→0 | 0→0 | 1→0 | 12→0 | 0→0 | 5→1 | 0→0 | 0→0 |
| 15-sous-station-3-departs-ecs | 37 | 1 | 0→0 | 0→0 | 0→0 | 0→0 | 2→0 | 9→0 | 0→0 | 3→0 | 2→0 | 0→0 |
| 06-chaudiere-tampon-4-piquages | 36 | 2 | 0→0 | 0→0 | 0→0 | 0→0 | 2→0 | 13→0 | 0→0 | 3→1 | 0→0 | 0→0 |
| 07-radiateurs-v3v-et-plancher | 35 | 5 | 0→0 | 0→0 | 0→0 | 0→0 | 2→0 | 10→0 | 1→1 | 4→1 | 0→0 | 0→0 |
| c02-deux-cta-un-depart | 35 | 0 | 0→0 | 0→0 | 0→0 | 0→0 | 1→0 | 5→0 | 1→0 | 2→0 | 4→0 | 0→0 |
| 08-cta-sans-decouplage | 35 | 0 | 0→0 | 0→0 | 0→0 | 0→0 | 1→0 | 5→0 | 1→0 | 2→0 | 4→0 | 0→0 |
| 10-pac-releve-chaudiere | 34 | 4 | 0→0 | 0→0 | 0→0 | 0→0 | 1→0 | 7→0 | 1→1 | 7→0 | 0→0 | 0→0 |
| 22-cascade-2-pac-tampon-plancher | 34 | 2 | 0→0 | 0→0 | 0→0 | 0→0 | 1→0 | 12→0 | 0→0 | 4→1 | 0→0 | 0→0 |
| 11-pac-radiateurs-ecs | 33 | 7 | 0→0 | 2→1 | 0→0 | 0→0 | 2→0 | 7→0 | 1→1 | 2→0 | 0→0 | 0→0 |
| s09-sous-station-ecs-bouclage | 33 | 1 | 0→0 | 0→0 | 0→0 | 0→0 | 4→0 | 10→0 | 0→0 | 2→0 | 0→0 | 0→0 |
| 19-vapeur-echangeur | 32 | 0 | 0→0 | 0→0 | 0→0 | 1→0 | 0→0 | 11→0 | 1→0 | 2→0 | 0→0 | 0→0 |
| s03-pac-tampon-2-piquages-sortie | 30 | 2 | 0→0 | 0→0 | 0→0 | 0→0 | 2→0 | 11→0 | 0→0 | 2→1 | 0→0 | 0→0 |
| 01-chaudiere-radiateurs-ecs | 29 | 3 | 0→0 | 0→0 | 0→0 | 0→0 | 2→0 | 7→0 | 1→1 | 4→0 | 0→0 | 0→0 |
| s07-granules-radiateurs | 28 | 4 | 0→0 | 1→1 | 0→0 | 0→0 | 2→0 | 9→0 | 0→0 | 1→0 | 0→0 | 0→0 |
| 20-ecs-collective-bouclage | 28 | 0 | 0→0 | 0→0 | 0→0 | 0→0 | 4→0 | 8→0 | 0→0 | 2→0 | 0→0 | 0→0 |
| s12-plancher-melange | 28 | 0 | 0→0 | 0→0 | 0→0 | 0→0 | 2→0 | 9→0 | 0→0 | 3→0 | 0→0 | 0→0 |
| 14-chauffe-eau-solaire-seul | 28 | 0 | 0→0 | 0→0 | 0→0 | 0→0 | 2→0 | 7→0 | 0→0 | 5→0 | 0→0 | 0→0 |
| s08-solaire-autovidangeable | 26 | 0 | 0→0 | 0→0 | 0→0 | 0→0 | 3→0 | 5→0 | 0→0 | 5→0 | 0→0 | 0→0 |
| 02-condensation-plancher-seul | 26 | 0 | 0→0 | 0→0 | 0→0 | 0→0 | 1→0 | 10→0 | 0→0 | 2→0 | 0→0 | 0→0 |
| s01-cascade-circulateur-commun | 21 | 1 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 5→0 | 0→0 | 5→0 | 0→0 | 0→0 |
| 13-bois-buches-tampon | 20 | 4 | 0→0 | 1→1 | 0→0 | 0→0 | 1→0 | 7→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| 09-pac-plancher-direct | 20 | 2 | 0→0 | 0→0 | 0→0 | 0→0 | 1→0 | 6→0 | 0→0 | 3→1 | 0→0 | 0→0 |
| 03-chaudiere-deux-departs-rad | 18 | 0 | 0→0 | 0→0 | 0→0 | 0→0 | 2→0 | 5→0 | 0→0 | 2→0 | 0→0 | 0→0 |

## Tenu par les tests (`PropreteTests`, fiches + galerie)
- 0 oblique, 0 point sur un croisement, 0 chevauchement, 0 texte qui en chevauche un autre, 0 texte sur un trait ou un symbole,
  toutes les batteries raccordées par le dessous ; aucun bloquant hydraulique sur la galerie.
- Plafonds (à faire baisser) : au plus 1 tuyau sur un organe, 1 liaison de régulation sur un tuyau, 2 allers sous un retour, note 12.

## Reste à reprendre
- PAC + ECS (11, s04, g07) : la descente de la V3V directionnelle vers le ballon passe sur la vidange du tampon ; la branche ECS passe sous la ligne retour (aller sous retour).
- Chaudière + ECS avec priorité (01, 10) et cascades (05) : la branche de charge du ballon passe sous la ligne retour.
- Bois, granulés (13, s06, s07, 12) : un tuyau sur le manomètre ou la vidange du tampon.
- Une liaison de régulation sur un tuyau dans quelques schémas (sonde de départ reliée au régulateur central, aquastat du plancher).
- Eau glacée : les piquages du ballon froid restent en bas (l'eau froide entre et sort en bas, stratification) : exception justifiée, non comptée.
- Les repères des tronçons (T12, DN…) sont posés par l'interface Mac, pas encore par le placement du cœur.

---

# Dessin propre, deuxième passe (20/11/2026, branche thomas/dessin-propre-2)

Nouveaux compteurs (`core/Hydro/Proprete.cs`) : croisement à l'intérieur d'un départ (même réseau ; un seul pont admis au niveau d'un rail,
quand plusieurs batteries partagent les rails d'un départ), chandelle de batterie avec plus d'un coude, organes hors de la chandelle droite,
marche d'escalier avant un piquage de bouteille, tampon ou collecteur, étiquettes de tronçons gênées, repères en double, lignes en double
dans la nomenclature, bloc « Rég » relié à moins de 2 éléments, CTA 4 tubes en caissons séparés. « Régulation sur tuyau » compte désormais
une liaison posée le long d'un tuyau ou sur un symbole ; un croisement à angle droit est permis (le régulateur central doit atteindre des
organes enfermés dans une boucle).

« Avant » = `main` après la PR 39, mesuré avec cette mesure. Les chandelles sont suivies depuis la batterie jusqu'au premier rail : le
croisement de la PR 39 dans g02 (tronc qui passe sur la ligne retour avant le rail) n'était pas compté par cette règle, il a été corrigé en le voyant.

## Galerie

| Schéma | Note avant | Note après | Croisement dans un départ | Chandelle > 1 coude | Organe hors chandelle | Marche | Étiquette gênée | Repère en double | Ligne de nomenclature en double | Rég < 2 liaisons | CTA 4 tubes séparée | Faux piquage | Tuyau sur organe | Chevauchement | Textes chevauchés | Texte sur trait | Aller sous retour | Régulation sur tuyau/symbole |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| g01-chaudiere-2-cta | 16 | 0 | 0→0 | 0→0 | 0→0 | 4→0 | 0→0 | 0→0 | 0→0 | 2→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| g02-froid-tampon-2-cta | 9 | 0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 2→0 | 0→0 | 2→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| g03-cta-4-tubes | 31 | 3 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 6→0 | 0→0 | 4→0 | 2→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| g04-tunnel-4-batteries | 11 | 1 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 1→0 | 0→0 | 4→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| g05-vapeur-2-echangeurs | 22 | 0 | 0→0 | 0→0 | 8→0 | 0→0 | 0→0 | 1→0 | 0→0 | 2→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| g06-cascade-bouteille-3-departs | 19 | 1 | 0→0 | 0→0 | 0→0 | 4→0 | 0→0 | 0→0 | 0→0 | 3→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| g07-pac-tampon-plancher-ecs | 19 | 7 | 0→0 | 0→0 | 0→0 | 2→0 | 0→0 | 1→0 | 0→0 | 2→0 | 0→0 | 0→0 | 1→1 | 0→0 | 0→0 | 0→0 | 1→1 | 0→0 |
| g08-aerothermes-ventilos | 27 | 1 | 0→0 | 0→0 | 0→0 | 4→0 | 0→0 | 0→0 | 0→0 | 7→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| g09-sous-station | 21 | 1 | 0→0 | 0→0 | 0→0 | 4→0 | 0→0 | 0→0 | 0→0 | 4→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| g10-solaire-ecs-individuel | 8 | 0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 1→0 | 0→0 | 3→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |

## Toutes les fiches

| Schéma | Note avant | Note après | Croisement dans un départ | Chandelle > 1 coude | Organe hors chandelle | Marche | Étiquette gênée | Repère en double | Ligne de nomenclature en double | Rég < 2 liaisons | CTA 4 tubes séparée | Faux piquage | Tuyau sur organe | Chevauchement | Textes chevauchés | Texte sur trait | Aller sous retour | Régulation sur tuyau/symbole |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 01-chaudiere-radiateurs-ecs | 9 | 7 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 3→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 1→1 | 0→2 |
| 02-condensation-plancher-seul | 2 | 0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 1→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| 03-chaudiere-deux-departs-rad | 14 | 0 | 0→0 | 0→0 | 0→0 | 4→0 | 0→0 | 0→0 | 0→0 | 1→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| 04-cascade-2-bouteille-cta-ecs | 19 | 1 | 0→0 | 0→0 | 0→0 | 4→0 | 0→0 | 0→0 | 0→0 | 3→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| 05-cascade-3-quatre-departs | 36 | 8 | 0→0 | 0→0 | 0→0 | 4→0 | 0→0 | 0→0 | 0→0 | 7→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 2→2 | 1→0 |
| 06-chaudiere-tampon-4-piquages | 10 | 0 | 0→0 | 0→0 | 0→0 | 2→0 | 0→0 | 1→0 | 0→0 | 1→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| 07-radiateurs-v3v-et-plancher | 19 | 9 | 0→0 | 0→0 | 0→0 | 4→0 | 0→0 | 0→0 | 0→0 | 1→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 1→1 | 1→3 |
| 08-cta-sans-decouplage | 4 | 0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 2→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| 09-pac-plancher-direct | 2 | 2 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 1→1 |
| 10-pac-releve-chaudiere | 10 | 4 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 3→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 1→1 | 0→0 |
| 11-pac-radiateurs-ecs | 19 | 7 | 0→0 | 0→0 | 0→0 | 2→0 | 0→0 | 1→0 | 0→0 | 2→0 | 0→0 | 0→0 | 1→1 | 0→0 | 0→0 | 0→0 | 1→1 | 0→0 |
| 12-granules-tampon-ecs-solaire | 24 | 6 | 0→0 | 0→0 | 0→0 | 2→0 | 0→0 | 3→0 | 0→0 | 4→0 | 0→0 | 0→0 | 1→1 | 0→0 | 0→0 | 0→0 | 0→0 | 0→1 |
| 13-bois-buches-tampon | 14 | 6 | 0→0 | 0→0 | 0→0 | 2→0 | 0→0 | 1→0 | 0→0 | 1→0 | 0→0 | 0→0 | 1→1 | 0→0 | 0→0 | 0→0 | 0→0 | 0→1 |
| 14-chauffe-eau-solaire-seul | 8 | 0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 1→0 | 0→0 | 3→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| 15-sous-station-3-departs-ecs | 21 | 1 | 0→0 | 0→0 | 0→0 | 4→0 | 0→0 | 0→0 | 0→0 | 4→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| 16-eau-glacee-1-groupe-ventilos | 11 | 1 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 1→0 | 0→0 | 4→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| 17-eau-glacee-2-groupes-3-departs | 23 | 2 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 2→0 | 0→0 | 8→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| 18-froid-et-chaud | 21 | 1 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 6→0 | 0→0 | 4→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| 19-vapeur-echangeur | 10 | 0 | 0→0 | 0→0 | 4→0 | 0→0 | 0→0 | 0→0 | 0→0 | 1→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| 20-ecs-collective-bouclage | 14 | 0 | 0→0 | 0→0 | 0→0 | 4→0 | 0→0 | 0→0 | 0→0 | 1→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| 21-fioul-aerothermes-pompes-doubles | 18 | 0 | 0→0 | 0→0 | 0→0 | 4→0 | 0→0 | 0→0 | 0→0 | 3→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| 22-cascade-2-pac-tampon-plancher | 12 | 0 | 0→0 | 0→0 | 0→0 | 2→0 | 0→0 | 1→0 | 0→0 | 1→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 1→0 |
| c01-cta-chaude-et-froide | 19 | 0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 5→0 | 0→0 | 2→0 | 1→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| c02-deux-cta-un-depart | 16 | 0 | 0→0 | 0→0 | 0→0 | 4→0 | 0→0 | 0→0 | 0→0 | 2→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| c03-tunnel-4-batteries | 11 | 1 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 1→0 | 0→0 | 4→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| c04-cta-4-tubes | 31 | 3 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 6→0 | 0→0 | 4→0 | 2→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| c05-cta-4-tubes-une-cta | 19 | 0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 5→0 | 0→0 | 2→0 | 1→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| c06-eau-glacee-tampon-3-cta | 11 | 1 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 2→0 | 0→0 | 3→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| s01-cascade-circulateur-commun | 7 | 1 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 3→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| s02-cascade-circulateurs-individuels | 17 | 1 | 0→0 | 0→0 | 0→0 | 4→0 | 0→0 | 0→0 | 0→0 | 2→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| s03-pac-tampon-2-piquages-sortie | 7 | 2 | 0→0 | 0→0 | 0→0 | 1→0 | 0→0 | 1→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 1→1 |
| s04-pac-releve-chaudiere | 18 | 8 | 0→0 | 0→0 | 0→0 | 2→0 | 0→0 | 1→0 | 0→0 | 1→0 | 0→0 | 0→0 | 1→1 | 0→0 | 0→0 | 0→0 | 1→1 | 0→0 |
| s05-pac-geothermie-plancher-direct | 9 | 5 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 2→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 1→1 | 1→1 |
| s06-buches-tampon-solaire | 24 | 6 | 0→0 | 0→0 | 0→0 | 2→0 | 0→0 | 3→0 | 0→0 | 4→0 | 0→0 | 0→0 | 1→1 | 0→0 | 0→0 | 0→0 | 0→0 | 0→1 |
| s07-granules-radiateurs | 16 | 6 | 0→0 | 0→0 | 0→0 | 2→0 | 0→0 | 1→0 | 0→0 | 2→0 | 0→0 | 0→0 | 1→1 | 0→0 | 0→0 | 0→0 | 0→0 | 0→1 |
| s08-solaire-autovidangeable | 8 | 0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 1→0 | 0→0 | 3→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| s09-sous-station-ecs-bouclage | 19 | 1 | 0→0 | 0→0 | 0→0 | 4→0 | 0→0 | 0→0 | 0→0 | 3→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| s10-eau-glacee-bouteille-commune | 27 | 1 | 0→0 | 0→0 | 0→0 | 4→0 | 0→0 | 0→0 | 0→0 | 7→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| s11-vapeur-relevage | 26 | 0 | 0→0 | 0→0 | 8→0 | 0→0 | 0→0 | 3→0 | 0→0 | 2→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |
| s12-plancher-melange | 14 | 0 | 0→0 | 0→0 | 0→0 | 4→0 | 0→0 | 0→0 | 0→0 | 1→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 | 0→0 |

## Tenu par les tests (`PropreteTests`, 50 schémas)
- 0 pour : oblique, faux piquage, chevauchement, textes, texte sur trait, batterie par le dessous, croisement dans un départ, coudes de
  chandelle, organes hors chandelle, marches, étiquettes gênées, repères et lignes de nomenclature en double, Rég incomplet, CTA 4 tubes.
- Plafonds : 1 tuyau sur un organe, 3 liaisons de régulation sur un tuyau ou un symbole, 2 allers sous un retour, note 12.

## Reste à reprendre
- Régulation : quelques liaisons passent encore sur un symbole quand aucune place libre n'existe entre la sonde et l'actionneur (07, 01).
- Tampon des PAC et du bois : la descente vers la vidange ou la V3V ECS touche un organe (11, s04, g07, 12, 13, s06, s07).
- Branche de charge ECS sous la ligne retour (01, 05, 10, 11, s04, s05, g07).
- Plusieurs batteries sur un même départ : chaque chandelle retour passe le rail aller du départ par un pont (inévitable avec deux rails sous les batteries).

---

# Finitions (20/11/2026, branche thomas/dessin-propre-3)
- CTA 4 tubes : une seule flèche d'air (celle du caisson, au-dessus) ; batterie froide puis chaude dans le sens de l'air ; chaque batterie
  à contre-courant (aller côté sortie d'air) ; un seul titre « CTA n — froid … / chaud … » ; repères BF1, BC1 dans le caisson.
- Production de chaud à droite de la production de froid, juste sous la partie froide ; régulateur central à gauche des générateurs.
- Organes des chandelles chaudes juste sous leur batterie (ils montent avec elle).
- Nouveaux compteurs, à 0 sur les 50 schémas : flèches d'air de sens différents dans un caisson ; organe d'une chandelle à plus de 300 de
  son piquage (la chandelle la plus chargée tient en 6 pas de 44 = 264, plus une marge).
- Reste : repères S3/S4 posés au-dessus du caisson avec un trait de rappel (g03) ; voir « À trancher » pour la branche ECS et la vidange.

## À trancher par Thomas
- Branche de charge ECS (PAC à V3V directionnelle, priorité ECS) : aujourd'hui sous la ligne retour (aller sous retour). Options :
  (a) par-dessus la ligne aller : elle croise alors toutes les chandelles des départs ; (b) ballon ECS posé sous la V3V, sous la ligne
  retour : une seule traversée verticale, mais l'ECS se retrouve sous la chaufferie ; (c) garder tel quel.
- Vidange du point bas du retour (PAC, bois) : la descente de la V3V ECS ou le bipasse anti-retour passe dessus. Proposition : déplacer
  la vidange au point bas sur un té dédié, hors de l'aplomb de la V3V.
