# Schémathèque hydraulique (partie C, 20/11/2026)

Un montage type par domaine, écrit en fiche JSON dans `core.tests/fiches/`, composé par le cœur sans IA, puis comparé aux sources.
Chaque fiche passe sans bloquant (`FichesAuditTests`) et sous les plafonds de propreté (`PropreteTests`, voir `PROPRETE.md`).
Sources : identifiants R de `AUDIT-HYDRO.md`, fichiers dans `~/Virex-sources/` (hors dépôt). Rien n'est recopié : une règle = une ligne reformulée.
Doctrine de Thomas par défaut ; les écarts avec une source restent en option dans `Regles.aTrancher`.

| Domaine | Fiche | Montage | Source et page | Écart avec la source | Décision |
|---|---|---|---|---|---|
| Chauffage, cascade | s01-cascade-circulateur-commun | 2 chaudières, un circulateur commun, vase commun sur le retour | R1 p. 94-95 (2015) ; De Dietrich MCA p. 25, p. 28 §6.5-6.7 | Doctrine : clapet par générateur | Défaut doctrine, pompe commune en option |
| Chauffage, cascade | s02-cascade-circulateurs-individuels | Une pompe et un clapet par chaudière, bouteille | R1 p. 93 (2015) ; De Dietrich MCA p. 28 | Aucun | Défaut |
| PAC | s03-pac-tampon-2-piquages-sortie | PAC, tampon 2 piquages en sortie | R1 p. 54-56 (2015) ; R12 p. 13 ; R13 p. 9, 17 | Tampon : divergence DIV-PAC-TAMPON | Défaut doctrine (tampon) |
| PAC + appoint | s04-pac-releve-chaudiere | PAC relevée par chaudière, ECS par V3V directionnelle avant tampon | RAGE PAC p. 20 (V3V ECS) | Aucun sur la V3V | Défaut V3V (partie B) |
| PAC géothermie | s05-pac-geothermie-plancher-direct | Géothermie sur plancher, sans tampon (demandé) | R13 p. 17 (2024) | Direct seulement si demandé | PAC-DIRECT-SI-DEMANDE |
| Bois bûches | s06-buches-tampon-solaire | Bûches, tampon, solaire, protection retour, décharge thermique | R16 p. 14, p. 49 (2019) ; R1 p. 56 | Aucun | Défaut |
| Granulés | s07-granules-radiateurs | Granulés sur radiateurs, protection retour | R17 p. 10-13 (2019) | Décharge : avertissement, pas bloquant | GRANULES-DECHARGE-THERMIQUE (avertissement) |
| Solaire | s08-solaire-autovidangeable | Capteurs autovidangeables : réservoir de vidange, ni vase, ni clapet, ni purgeur | R14 p. 15-18 (2019) | Clapet : DIV-AUTOVIDANGEABLE-CLAPET | **À trancher par Thomas** |
| Sous-station + ECS | s09-sous-station-ecs-bouclage | Échangeur, régulation primaire, ECS avec bouclage | R4 p. 36 (2026) ; R32 p. 3 ; R3 p. 44-49 | Aucun | Défaut |
| Eau glacée | s10-eau-glacee-bouteille-commune | 2 groupes, bouteille commune au lieu d'un ballon par départ | R1 p. 46, 95 (2015) | Doctrine : un ballon par départ | Option, dite dans les hypothèses |
| Vapeur | s11-vapeur-relevage | Chaudière vapeur, poste de purge, échangeurs, condensats vers la bâche | R18 ; R19 p. 1 ; R20 p. 1-2 | Relevage non dessiné en organe propre | Manque noté |
| Plancher | s12-plancher-melange | Plancher sur V3V de mélange, sécurité de température | R16 p. 15 (2019) | Aucun | Défaut |
| CTA | c01 à c04 | 2 batteries chaude + froide, 2 CTA sur un départ, tunnel 4 batteries, CTA 4 tubes | Doctrine Thomas (vanne collée, découplage) | Aucun | Défaut |

## Pièges SOCOL 2016 (montages proscrits)
Quatre montages interdits sont codés en contrôles et en tests faux (`VerificateurTests.SocolProscrits`) :
SOL-EF-ENTREE (p. 35), SOL-BOUCLAGE-BALLON-SOLAIRE (p. 37), SOL-APPOINT-AU-DESSUS (p. 39), SOL-APPOINT-EAU-MORTE (p. 41).

## Briques corrigées pendant la partie C
- Eau glacée : vase commun au-dessus des groupes, collecteurs décalés pour laisser passer l'expansion ; ligne de compte rendu pour la bouteille commune.
- Vapeur : récepteurs en éventail, soupape et vase du secondaire, condensats descendants, appoint par le dessus.
- Solaire : variante autovidangeable.
- ECS : chaîne EF (vanne, réducteur 3 bar, manomètre hors bouclage).
- Sécurité : remplissage en arrivée verticale, vase commun « dessus ».

## Manques (non couverts, à faire)
- Vapeur : pompe de relevage des condensats et bâche en charge non dessinées comme organes propres.
- Solaire collectif à plusieurs ballons et échangeur extérieur : pas de fiche.
- Récupération de chaleur sur groupe froid (désurchauffeur) : pas de brique.
- Hydroaccumulation bois avec plusieurs tampons en série : non testée.
- Les pages précises des sources R18 (Spirax, web) n'existent pas : on cite la section.
