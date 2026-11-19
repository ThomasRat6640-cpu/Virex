# Les 22 fiches de l'audit : avant et après la refonte

Fiches : `fiches/`. Images : `avant/` (phase 0) et `apres/` (refonte), avec la sortie texte du cœur à côté de chaque image.
Générées par `Virex --snapshot <dossier> --fiche '<json>'`, sans l'IA.

Bilan avant : 3 bons, 6 à revoir, 13 faux, et le contrôle ne voyait rien.
Bilan après : **0 bloquant sur les 22**. Un seul avertissement, voulu : fiche 02 (découplage refusé, deux pompes en série).

| N° | Montage | Avant | Après : ce qui a changé | Images |
|---|---|---|---|---|
| 01 | Chaudière, 6 radiateurs, ECS | bon | Priorité ECS réelle (2 vannes 2 voies), disconnecteur complet, vase entre la chaudière et sa vanne avec purge, vanne en sortie ECS, vidange | [avant](avant/01-chaudiere-radiateurs-ecs.png) · [après](apres/01-chaudiere-radiateurs-ecs.png) |
| 02 | Condensation, plancher seul, « aucun » découplage | à revoir | « aucun » respecté : pas de bouteille ; avertissement pompes en série ; thermostat câblé | [avant](avant/02-condensation-plancher-seul.png) · [après](apres/02-condensation-plancher-seul.png) |
| 03 | Chaudière, 2 départs radiateurs, ECS | bon | Pompes de départ à vitesse variable, vanne après chaque clapet | [avant](avant/03-chaudiere-deux-departs-rad.png) · [après](apres/03-chaudiere-deux-departs-rad.png) |
| 04 | Cascade 2 chaudières, CTA, ECS | à revoir | Vanne d'équilibrage par chaudière, conduite d'expansion, CTA : une pompe par départ | [avant](avant/04-cascade-2-bouteille-cta-ecs.png) · [après](apres/04-cascade-2-bouteille-cta-ecs.png) |
| 05 | Cascade 3 chaudières, 4 départs | faux | Aérothermes : une pompe par départ ; thermostat de plancher câblé ; vannes de retour de cascade verticales | [avant](avant/05-cascade-3-quatre-departs.png) · [après](apres/05-cascade-3-quatre-departs.png) |
| 06 | Fioul, tampon 4 piquages | à revoir | Vannes sur les piquages du tampon ; thermostat câblé | [avant](avant/06-chaudiere-tampon-4-piquages.png) · [après](apres/06-chaudiere-tampon-4-piquages.png) |
| 07 | Radiateurs V3V + plancher | bon | Thermostat câblé, vanne et vanne d'équilibrage au retour du plancher | [avant](avant/07-radiateurs-v3v-et-plancher.png) · [après](apres/07-radiateurs-v3v-et-plancher.png) |
| 08 | Chaudière + 2 CTA sans découplage | faux | Soupape différentielle en tête ; collecteur retour des CTA au-dessus de l'aller | [avant](avant/08-cta-sans-decouplage.png) · [après](apres/08-cta-sans-decouplage.png) |
| 09 | PAC, plancher en direct | faux | PAC en direct (« aucun » respecté), pas de vanne 3 voies à 35 °C | [avant](avant/09-pac-plancher-direct.png) · [après](apres/09-pac-plancher-direct.png) |
| 10 | PAC + relève chaudière | faux | Une PAC et une chaudière, chacune son symbole ; pompe commune et vanne tout ou rien par générateur | [avant](avant/10-pac-releve-chaudiere.png) · [après](apres/10-pac-releve-chaudiere.png) |
| 11 | PAC, radiateurs, ECS | à revoir | Inchangé sur le fond : l'ECS d'une PAC est dans « À trancher » | [avant](avant/11-pac-radiateurs-ecs.png) · [après](apres/11-pac-radiateurs-ecs.png) |
| 12 | Granulés, tampon, solaire | faux | Chaudière bois (granulés), vanne 3 voies anti-retour froid ; solaire : vanne au ballon, vidange | [avant](avant/12-granules-tampon-ecs-solaire.png) · [après](apres/12-granules-tampon-ecs-solaire.png) |
| 13 | Bûches, tampon | faux | Chaudière bûches, anti-retour froid, décharge thermique raccordée, hydroaccumulation | [avant](avant/13-bois-buches-tampon.png) · [après](apres/13-bois-buches-tampon.png) |
| 14 | Chauffe-eau solaire seul | faux | Plus de chaudière inventée : chauffe-eau seul | [avant](avant/14-chauffe-eau-solaire-seul.png) · [après](apres/14-chauffe-eau-solaire-seul.png) |
| 15 | Sous-station, 3 départs, ECS | faux | Primaire : filtre, vanne 2 voies de régulation, compteur d'énergie, débit primaire ; plus de DN 10 | [avant](avant/15-sous-station-3-departs-ecs.png) · [après](apres/15-sous-station-3-departs-ecs.png) |
| 16 | Eau glacée, 1 groupe | faux | Soupape avant la vanne ; vase relié par conduite d'expansion et vanne condamnée ; fluide eau + question | [avant](avant/16-eau-glacee-1-groupe-ventilos.png) · [après](apres/16-eau-glacee-1-groupe-ventilos.png) |
| 17 | Eau glacée, 2 groupes, 3 départs | faux | Idem 16 ; pompes de départ à vitesse variable | [avant](avant/17-eau-glacee-2-groupes-3-departs.png) · [après](apres/17-eau-glacee-2-groupes-3-departs.png) |
| 18 | Groupe froid + chaudière | faux | Les deux productions sur la même feuille, batteries chaudes côté chaud | [avant](avant/18-froid-et-chaud.png) · [après](apres/18-froid-et-chaud.png) |
| 19 | Vapeur + échangeur | faux | Bâche, pompe alimentaire et clapet, chaudière vapeur, collecteur, pot de purge, détente, échangeur et purgeur, condensats | [avant](avant/19-vapeur-echangeur.png) · [après](apres/19-vapeur-echangeur.png) |
| 20 | ECS collective, bouclage | à revoir | Bouclage dessiné : pompe, clapet, vanne d'équilibrage, retour au ballon | [avant](avant/20-ecs-collective-bouclage.png) · [après](apres/20-ecs-collective-bouclage.png) |
| 21 | Fioul, aérothermes, pompes doubles | faux | Symbole de pompe double, une pompe par départ | [avant](avant/21-fioul-aerothermes-pompes-doubles.png) · [après](apres/21-fioul-aerothermes-pompes-doubles.png) |
| 22 | Cascade 2 PAC, tampon, plancher | à revoir | Plancher sans vanne 3 voies (40 °C), vannes de cascade verticales | [avant](avant/22-cascade-2-pac-tampon-plancher.png) · [après](apres/22-cascade-2-pac-tampon-plancher.png) |

## Lecture par l'IA (Qwen3.5 4B embarquée, 19/11/2026)

Cinq descriptions libres, fiche remplie par l'IA puis schéma tracé par le cœur (`--snapshot … --fiche "<texte>"`) :

| Description | Fiche | Temps |
|---|---|---|
| 2 chaudières condensation 120 kW, bouteille, radiateurs, plancher, ECS 500 L avec bouclage | juste | 23 s |
| 2 groupes froids 300 kW 7/12, CTA 150 kW, 8 ventilos | juste (6 dessinés sur 8, c'est dit) | 14 s |
| PAC 14 kW sans tampon, plancher en direct, ECS 200 L | juste après correction de la consigne (« sans ballon tampon » = aucun) | 10 s |
| Chaudière vapeur 500 kW 8 bar, 2 échangeurs, condensats relevés | juste | 11 s |
| Chaudière bûches 30 kW, hydroaccumulation, 8 radiateurs | juste | 10 s |

Ce n'est pas encore le banc de lecture de la phase finale (plans Éduscol, taux mesuré par domaine).
