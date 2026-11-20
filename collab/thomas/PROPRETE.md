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
