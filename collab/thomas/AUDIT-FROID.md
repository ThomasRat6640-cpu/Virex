# Audit du froid (B0, 20/11/2026)

Virex tel qu'il est sur `main` après la PR 41. 14 fiches écrites à la main (15 avec les deux variantes du tunnel chocolat),
dessinées sans IA par le générateur à partir du texte (`--snapshot --pid "<texte>"`).
Images et fiches : `collab/thomas/galerie-froid/avant/` ; textes aussi dans `core.tests/fiches-froid/`.

## Ce que le cœur sait faire aujourd'hui

- **Un seul circuit frigorifique**, codé en dur dans `PidGen.frigo()` : un compresseur, un pressostat HP, un séparateur d'huile,
  un condenseur, un réservoir, un filtre déshydrateur, un voyant, une électrovanne, un détendeur, un évaporateur, une sonde et un
  pressostat BP. Toujours le même, quelle que soit la demande : il prend seulement la puissance (5 kW par défaut) et le fluide.
- **Déclenchement** par mots-clés (`chambre froide`, `frigorifique`, `détente directe`, `compresseur`, `r32`, `r410`, `r134`, `r290`, `r744`).
  Sans l'un de ces mots, la demande part dans l'hydraulique, même pour une chambre froide.
- **Fluides connus** (`PidCalc.Fluides.frigorigenes`) : R32, R410A, R134a, R290, R744 (sous-critique), R1234ze. Propriétés figées
  pour dimensionner les lignes. Un fluide inconnu devient **R32 sans le dire**.
- **Symboles « Froid »** (11) : compresseur, condenseur, évaporateur, détendeur, filtre déshydrateur, voyant, réservoir, pressostat,
  électrovanne, séparateur d'huile, groupe froid (eau glacée).
- **Calculateurs** (`core/Froid.cs`) : bilan de chambre froide rapide et détaillé (`froid.chambre-rapide`, `froid.chambre-detail`).
  C'est la source de la puissance quand elle n'est pas donnée ; elle n'est pas encore reliée au schéma.
- **Rien d'autre** : pas d'enceinte, pas d'états (production, dégivrage, pump-down, arrêt), pas de contrôle frigorifique (le
  vérificateur `core/Hydro/` ne regarde que l'hydraulique), pas de règle sourcée de froid, pas de test de froid en dehors des
  références P&ID (un seul schéma frigorifique dedans).

## Défauts communs à tous les schémas DX

1. **Le fluide demandé est perdu** : R449A, R513A, R454C, R455A ne sont pas connus, le schéma dit R32 sans prévenir. R717 (NH3)
   et le CO2 transcritique ne sont pas représentables (R744 seulement « sous-critique »).
2. **Repères en collision** : évaporateur et électrovanne ont le même préfixe « EV » ; après numérotation : « EV1 1 » et « EV1 2 ».
3. **Détendeur sans bulbe ni égalisation** : rien ne dit s'il est thermostatique ou électronique ; pas de bulbe sur l'aspiration en
   sortie d'évaporateur, pas d'égalisation externe.
4. **Pressostats et sonde non reliés** : la sonde « S1 » et les pressostats BP/HP ne commandent rien (pas de liaison au compresseur,
   pas de régulateur). Le pump-down n'est donc pas représenté, même quand l'électrovanne et le pressostat BP sont là.
5. **Pas de vannes d'arrêt** frigorifiques (aspiration, refoulement, liquide), pas de soupape sur le réservoir.
6. **HP et BP mal placées** : refoulement en haut à droite, liquide en bas, aspiration en haut à gauche ; l'évaporateur (utilisation)
   est à gauche et la production à droite, à l'inverse de la doctrine (production à gauche, utilisations à droite). Pas de rails
   liquide / aspiration.
7. **Couleurs** : refoulement rouge, liquide orange, aspiration bleue ; pas de convention pour gaz chauds, aspiration humide, huile ;
   pas de légende de convention.
8. **Puissance par défaut** : 5 kW si rien n'est dit (contraire à la règle « jamais de puissance inventée »).

## Fiche par fiche

| Fiche | Ce qui est juste | Ce qui manque | Ce qui est faux | Non représentable aujourd'hui |
|---|---|---|---|---|
| f01 positive DX, pump-down | boucle de base complète, électrovanne et pressostat BP présents | vannes d'arrêt, bulbe et égalisation externe, liaison pressostat BP → compresseur (pump-down), dégivrage naturel, enceinte | fluide R32 au lieu de R449A ; repères EV en collision | état « pump-down », enceinte |
| f02 négative, détendeur électronique | boucle de base | dégivrage électrique (résistances), porte et soupape d'équilibrage chauffées, réchauffage du sol, alarme personne enfermée, sondes d'ambiance et de dégivrage | détendeur dessiné sans distinction (électronique demandé) ; R32 | détendeur électronique, résistances, accessoires d'enceinte, états de dégivrage |
| f03 positive + négative + sas, deux compresseurs | — | 2 compresseurs, 3 évaporateurs, régulateurs de pression d'évaporation | un seul compresseur, un seul évaporateur, 4 kW | plusieurs évaporateurs sur un groupe, compresseurs en parallèle, régulateur de pression d'évaporation |
| f04 centrale positive | — | collecteurs, 4 compresseurs, retour d'huile, HP et BP flottantes, meubles | un compresseur, 5 kW par défaut, R32 au lieu de R513A | centrale, meubles frigorifiques, retour d'huile |
| f05 salle de travail double flux | — | tout le froid | dessinée en **chauffage** (chaudière, radiateur 5 kW) : aucun mot-clé froid reconnu | évaporateur double flux |
| f06 atmosphère contrôlée | boucle de base | enceinte étanche, azote, épuration CO2, soupape d'équilibrage | R32 | enceinte, raccords process |
| f07a tunnel chocolat indirect | groupe d'eau glycolée et tampon reconnus (hydraulique) | les 3 zones, le convoyeur | batteries remplacées par le départ par défaut | tunnel, zones |
| f07b tunnel chocolat DX | boucle de base | 3 évaporateurs, 3 détendeurs électroniques, convoyeur | un seul évaporateur | tunnel, zones |
| f08 tunnel surgélation NH3 pompé | — | tout | dessiné en **eau glacée** (bouteille de découplage d'eau, pompe d'eau) | NH3, bouteille BP, pompes de fluide frigorigène, gaz chauds, états du dégivrage |
| f09 entrepôt NH3 thermosiphon | boucle de base | bouteille séparatrice, thermosiphon, 4 évaporateurs, condenseur évaporatif | R32 à la place de NH3 ; 300 kW sur un seul évaporateur DX | NH3 noyé, condenseur évaporatif |
| f10 NH3 pompé, purges | boucle de base | vis + économiseur, pot d'huile, purgeur d'incondensables, double soupape, détection, ventilation, arrêt d'urgence | R32 ; un seul compresseur | tous les organes NH3 et de salle des machines |
| f11 cascade NH3/CO2 | — | tout | dessiné en **sous-station de chauffage** avec un radiateur de 400 000 W ; HMT 9 180 mCE | cascade, échangeur cascade, CO2 pompé |
| f12 supermarché CO2 transcritique | — | tout | dessiné en **hydraulique** ; HMT 370 mCE | transcritique, booster, vanne HP, réservoir flash, flash gas, parallèle, récupération |
| f13 groupe glycol R290 | — | groupe d'eau glycolée, 3 batteries | dessiné en DX R290 à un évaporateur (le mot « R290 » prend le dessus sur « eau glycolée ») | froid indirect avec groupe au propane |
| f14 positive A2L | — | tout le froid, détection, ventilation | dessiné en **chauffage** (chaudière, radiateur 5 kW) : « R454C » n'est pas un mot-clé | classe de sécurité, charge, volume du local, détection |

Bilan : **0 fiche juste**. 7 fiches donnent le même circuit DX à un évaporateur (souvent avec le mauvais fluide) ; 6 partent dans
l'hydraulique (dont 2 avec des HMT absurdes) ; 2 donnent un froid indirect incomplet.

## Proposition d'architecture B1 (à valider)

Même modèle que `core/Hydro/`, dans `core/Froid/`, en réutilisant ce qui existe (repères, nomenclature, régulation locale, propreté,
assemblage, briques hydrauliques pour le frigoporteur) au lieu de le recopier.

- **`Froid/Fluides.cs`** : table interne des fluides (R290, R744, R717, R455A, R454C, R449A, R513A, R1234ze, R404A, R134a, R32…)
  avec classe de sécurité (Bitzer Refrigerant Report 2023, p. 5-12), statut F-Gas 2024/573 (signalé, jamais refusé), propriétés pour
  les lignes. Plus de R32 par défaut silencieux : « fluide non dit » ou « fluide inconnu » dans la compréhension.
- **`Froid/Fiche.cs`** : la fiche B2 (fluide, architecture, enceintes, détente, dégivrage, condensation, BP/HP flottantes,
  récupération, charge et volume, puissance seulement donnée ou calculée par `froid.chambre-*`), chaque champ pouvant valoir
  « non dit ».
- **`Froid/Regles.cs`** : format des règles hydrauliques + fluide, couple huile/fluide, architecture, état concerné, nature
  (réglementaire, prescription fabricant liée à son matériel, recommandation), édition exacte.
- **`Froid/Topologie.cs`** : au-dessus de la topologie hydraulique (même graphe de raccords) : côté HP/BP, phase par tronçon (gaz HP,
  liquide HP, mélange BP, aspiration sèche, aspiration humide, gaz chauds, huile, frigoporteur), volumes isolables entre vannes,
  liquide emprisonnable.
- **`Froid/Etats.cs`** : états (production, pump-down, dégivrage par phases, arrêt, secours) ; pour chaque organe commandé, son état
  par phase ; une vue par état (même schéma, organes fermés grisés, flèches de sens de la phase).
- **`Froid/Verificateur.cs`** : trois niveaux — erreur certaine, avertissement, **contrôle impossible : donnée manquante** (avec la
  donnée qui manque). Chaque contrôle tourne dans chaque état concerné, comme « générateur isolé » en hydraulique.
- **`Froid/Briques/`** : groupe de condensation, centrale, poste DX, pump-down, poste noyé/pompé, bouteille BP, condenseurs, dégivrages,
  NH3, CO2, indirect (briques hydrauliques), enceinte (cadre autour des évaporateurs), tunnel.
- **Entrée** : `PidCompose.composer` choisit le froid quand la fiche a un fluide frigorigène ou des enceintes ; le générateur par
  mots-clés reconnaît aussi les fluides et les mots d'enceinte (« chambre positive », « négative », « tunnel », « salle de travail »).
- **Symboles** (B3) dans `PidSymbols.cs` + `Schema.swift` ; préfixes de repères distincts (évaporateur « EVA », électrovanne « EV »).
- **Couleurs** (B4) : convention proposée dans le prompt, portée aussi par le style de trait ; légende sur chaque plan.

Découpage en PR conforme au prompt : `thomas/froid-socle` (sans changer les dessins), puis `froid-dx`, `froid-nh3`, `froid-co2`,
`froid-indirect-tunnels`.

## Sources

Pas encore téléchargées dans `~/Virex-sources/froid/` (prévu au début de B1). Aucune règle de froid n'est écrite à ce stade.

## À trancher par Thomas (en plus de la liste B9)

- Préfixes de repères : « EVA » pour l'évaporateur et « EV » pour l'électrovanne ? (aujourd'hui les deux sont « EV »).
- Fluide non dit : faut-il demander (question dans la compréhension) ou proposer un fluide par défaut selon l'application ?
- Les 5 schémas qui partent aujourd'hui dans l'hydraulique : afficher un avertissement « demande de froid non reconnue » avant B1 ?
