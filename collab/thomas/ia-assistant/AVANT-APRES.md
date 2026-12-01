# Assistant IA de l'accueil : 10 questions types, avant / après

Commande : `Virex --ia "<question>"` (assistant de la barre d'accueil, modèle Qwen3.5 4B embarqué).
Avant : `main` du 19/11/2026. Après : branche `thomas/ia-assistant` (20/11/2026). Conversation : `Ia.discuter` sans historique, même code.

| # | Question | Avant | Après (`--ia`) | Après (conversation) |
|---|---|---|---|---|
| 1 | à quoi sert une bouteille de découplage | faux | juste | juste |
| 2 | à quoi sert un vase d'expansion | juste | juste | juste |
| 3 | à quoi sert une soupape de sécurité | juste | juste | juste |
| 4 | à quoi sert une vanne 3 voies | faux | juste | juste |
| 5 | à quoi sert un clapet anti-retour | juste | juste | juste |
| 6 | pourquoi mettre un ballon tampon sur une pompe à chaleur | à moitié | juste | juste |
| 7 | à quoi sert un désemboueur | faux | juste | juste |
| 8 | à quoi sert un disconnecteur | faux | juste | juste |
| 9 | à quoi sert un purgeur vapeur | faux | juste | juste |
| 10 | pourquoi le débit primaire doit être plus grand que le débit secondaire | faux | à moitié | à moitié |

Bilan : avant 3 justes sur 10 (et 1 à moitié) ; après 9 justes et 1 à moitié, sans aucun chiffre, dans les deux modes.
Q10 à moitié : l'idée est juste (retour inverse, l'eau de retour repart vers les émetteurs), mais l'assistant dit « la température de l'eau produite »
au lieu de « la température des départs », et la conversation ajoute « dégrade le rendement de la chaudière ».
Autre défaut, hors réponse : les calculateurs proposés ne sont pas toujours utiles (« Vase d'expansion » pour le tampon de PAC).

## Q1 : à quoi sert une bouteille de découplage

**Avant**

> Une bouteille de découplage sert à absorber les chocs thermiques et les vibrations pour protéger les équipements sensibles et éviter les bruits de fonctionnement.
> → Bouteille de découplage

**Après (`--ia`)**

> La bouteille de découplage rend indépendants le débit de production et les débits de distribution pour éviter que les pompes ne se gênent. Elle sert également à dégazer le circuit et à faire décanter les boues.
> → Bouteille de découplage

**Après (conversation)**

> La bouteille de découplage sert à rendre indépendants le débit primaire (venant de la production) et les débits secondaires (vers les emplacements). Cela permet aux pompes de ne pas se gêner et de fonctionner sans se bloquer. Elle sert aussi à dégazer le circuit et à faire décanter les boues.
> → chauf.bouteille-decouplage

## Q2 : à quoi sert un vase d'expansion

**Avant**

> Un vase d'expansion sert à absorber le volume d'eau qui augmente avec la température dans un circuit de chauffage ou solaire, évitant ainsi la rupture des tuyauteries.
> → Vase d'expansion
> → Vase d'expansion solaire

**Après (`--ia`)**

> Un vase d'expansion absorbe la dilatation de l'eau quand elle chauffe pour que la pression du circuit reste stable et évite l'ouverture de la soupape de sécurité. Son volume est déterminé en fonction de la température maximale et de la pression du système.
> → Vase d'expansion

**Après (conversation)**

> Un vase d'expansion sert à absorber la dilatation de l'eau quand elle chauffe dans un circuit fermé. Cela permet de maintenir la pression stable et d'éviter que la soupape de sécurité ne s'ouvre. Son volume est calculé selon la température maximale et la pression du circuit.
> → chauf.vase-expansion

## Q3 : à quoi sert une soupape de sécurité

**Avant**

> Une soupape de sécurité protège un circuit (eau, gaz, air) en se débloquant automatiquement si la pression dépasse une valeur limite définie, évitant ainsi une explosion ou une rupture.

**Après (`--ia`)**

> Une soupape de sécurité s'ouvre automatiquement si la pression dépasse son tarage pour rejeter l'eau ou la vapeur et protéger le générateur et le circuit. Elle doit être installée directement sur le générateur sans aucun élément intermédiaire.

**Après (conversation)**

> La soupape de sécurité s'ouvre si la pression dépasse son tarage pour rejeter l'eau ou la vapeur et protéger le générateur et le circuit. Elle doit toujours être directement reliée au générateur, sans intermédiaire, pour que la protection soit immédiate. C'est un élément obligatoire dans tout circuit hydraulique fermé.

## Q4 : à quoi sert une vanne 3 voies

**Avant**

> Une vanne 3 voies permet de diriger le fluide (eau chaude ou eau glacée) vers deux circuits différents ou de le couper, selon la position de la tige.
> → Kv de vanne et autorité

**Après (`--ia`)**

> Une vanne 3 voies de mélange permet de régler la température de départ d'un circuit en mélangeant l'eau de l'aller et l'eau du retour, tout en maintenant le débit constant.
> → Kv de vanne et autorité

**Après (conversation)**

> Une vanne 3 voies de mélange sert à régler la température de départ d'un circuit en mélangeant l'eau chaude de l'aller avec l'eau froide du retour. Elle est pilotée par la régulation pour s'adapter aux besoins (chauffage ou eau chaude sanitaire). Le débit du circuit reste constant, seul le mélange change.

## Q5 : à quoi sert un clapet anti-retour

**Avant**

> Un clapet anti-retour empêche le fluide de circuler dans le sens inverse, protégeant ainsi les pompes et les équipements contre les dommages dus au retour d'eau.

**Après (`--ia`)**

> Un clapet anti-retour ne laisse passer l'eau que dans un sens. Il est installé sur le refoulement de chaque pompe pour éviter que l'eau ne reparte à l'envers lorsque la pompe s'arrête, ce qui protège les équipements et évite les circulations parasites.

**Après (conversation)**

> Un clapet anti-retour ne laisse passer l'eau que dans un sens. Il est collé au refoulement de chaque pompe pour empêcher l'eau de repartir à l'envers quand la pompe s'arrête. Cela évite les circulations parasites et protège le réseau.

## Q6 : pourquoi mettre un ballon tampon sur une pompe à chaleur

**Avant**

> Un ballon tampon sert à lisser la production de la pompe à chaleur pour éviter les cycles courts, améliorer le rendement et permettre l'utilisation de la chaleur solaire ou de l'énergie excédentaire.
> → Vase d'expansion
> → Dimensionnement d'une PAC air/eau

**Après (`--ia`)**

> Un ballon tampon sur une pompe à chaleur garantit à la machine son débit minimal et un temps de marche suffisant pour éviter les cycles courts, surtout quand le réseau a peu d'eau. Il découple également la PAC des départs de chauffage pour optimiser son fonctionnement.
> → Vase d'expansion
> → Bouteille de découplage

**Après (conversation)**

> Un ballon tampon sur une PAC sert à garantir son débit minimal et à assurer un temps de marche suffisant, surtout quand le réseau a peu d'eau. Cela évite les cycles courts qui réduisent le rendement. En plus, il découple la PAC des départs d'eau variables.

## Q7 : à quoi sert un désemboueur

**Avant**

> Un désemboueur sert à éliminer les dépôts de calcaire et les impuretés qui s'accumulent dans les circuits de chauffage ou de refroidissement pour assurer un bon écoulement.

**Après (`--ia`)**

> Un désemboueur capte les boues (particules et oxydes de fer) qui circulent dans l'eau du circuit et les garde jusqu'à la vidange. Il protège ainsi le générateur, les pompes et les vannes, mais ne traite pas le calcaire dissous.

**Après (conversation)**

> Un désemboueur sert à capter les boues (particules et oxydes de fer) qui circulent dans l'eau du circuit et les garde jusqu'à la vidange. Il protège ainsi le générateur, les pompes et les vannes en évitant leur encrassement, mais il ne traite pas le calcaire dissous.

## Q8 : à quoi sert un disconnecteur

**Avant**

> Un disjoncteur (ou discontinueur) sert à couper le courant électrique en cas de surcharge ou de court-circuit pour protéger les installations et les personnes.
> → Puissance et intensité
> → Section de câble
> → Sélectivité des différentiels

**Après (`--ia`)**

> Un disconnecteur empêche l'eau polluée d'un circuit fermé de revenir dans le réseau d'eau potable, même si la pression chute. C'est une protection sanitaire, pas un appareil électrique.

**Après (conversation)**

> Un disconnecteur sur un circuit fermé sert à protéger la santé publique. Il empêche l'eau du circuit (polluée par boues, additifs ou antigel) de revenir dans le réseau d'eau potable, même si la pression du réseau chute. C'est une protection sanitaire, pas un appareil électrique.

## Q9 : à quoi sert un purgeur vapeur

**Avant**

> Un purgeur vapeur sert à évacuer l'air et les gaz non condensables du circuit de chauffage pour garantir un bon écoulement de l'eau chaude.

**Après (`--ia`)**

> Un purgeur vapeur évacue les condensats et l'air des réseaux de vapeur sans laisser passer la vapeur. Il se place aux points bas des lignes et à la sortie des échangeurs pour protéger le système.

**Après (conversation)**

> Un purgeur vapeur évacue l'eau (condensat) et l'air piégés dans un réseau de vapeur sans laisser passer la vapeur elle-même. Il se place aux points bas des lignes et à la sortie des échangeurs pour éviter que l'eau ne refroidisse ou ne bloque le système.

## Q10 : pourquoi le débit primaire doit être plus grand que le débit secondaire

**Avant**

> Le débit primaire doit être plus grand pour assurer un écoulement suffisant dans les grands collecteurs solaires et éviter l'échauffement excessif des fluides. Cela permet aussi de limiter les pertes de charge dans les circuits secondaires.
> → Circuit primaire solaire et circulateur
> → Simulation solaire heure par heure
> → Chauffe-eau solaire — production et couverture

**Après (`--ia`)**

> Le débit primaire doit être plus grand que la somme des débits secondaires pour éviter le retour inverse dans la bouteille de découplage. Si le débit primaire était trop faible, l'eau de retour remonterait vers les émetteurs, ce qui changerait la température de l'eau produite et réduirait l'efficacité du chauffage.
> → Bouteille de découplage

**Après (conversation)**

> Le débit primaire doit être plus grand que la somme des débits secondaires pour éviter le retour inverse dans la bouteille de découplage. Si le débit primaire était trop faible, l'eau de retour remonterait vers les émetteurs, changeant la température de départ et dégradant le rendement de la chaudière ou de la PAC.
> → chauf.bouteille-decouplage
