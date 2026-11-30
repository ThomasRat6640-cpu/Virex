# Audit des schémas électriques (30/11/2026)

Base : `main` au commit 4032108. Aucun code modifié.

## Méthode et limites
- Lu : `core/Elec.cs`, `ElecApi.cs`, `ElecCablage.cs`, `TableauRealise.cs`, les calculateurs « Tableau électrique » et « Sélectivité
  des différentiels », les dessins Windows (unifilaire, câblage, tableau réalisé), `ElecViews.swift`, `ElecBridge.swift`.
- Essayé : une copie du cœur, avec des textes et des tableaux pièges. « Reproduit » = vu dans la sortie. « Lu » = vu dans le code seulement.
- `dotnet test core.tests` : 479 réussis. Aucun ne couvre les défauts ci-dessous.
- **Pas fait** : dessins non regardés en image, interfaces non cliquées, app Windows non compilée.
- **Normes** : le texte de la NF C 15-100 n'a pas été consulté. Les exigences citées viennent du code de Virex et de connaissances
  générales. À vérifier sur l'édition applicable avant de les coder (le dépôt signale lui-même une révision 2024).

## Verdict
La base est saine : calcul dans le cœur, hypothèses affichées, mention « schéma de principe ».
Mais le moteur peut sortir un schéma faux **sans le dire**. Il n'y a pas, comme en hydraulique et en froid, de règles sourcées
ni de vérificateur avec pièges. En l'état, les schémas ne sont pas à diffuser comme fiables.

## A. Bloquant : protection ou câble faux (tout est reproduit)

| N° | Défaut | Preuve | Où |
|----|--------|--------|----|
| A1 | Câble sous-dimensionné. Au-delà de 125 A, la section reste bloquée à 50 mm². | Four 40 kW : C200 avec 3G50, alors que la table du code limite 50 mm² à 125 A. L'alerte parle seulement des 63 A. | `Elec.cs` 144-148 |
| A2 | La borne de recharge partage son différentiel avec d'autres circuits. Un différentiel dédié par point de charge est attendu. | Borne, plaque, lave-linge et PAC sous le même ID1. | `Elec.cs` 171-183 |
| A3 | « VE 11 kW » n'est pas reconnu : classé « autre », donc pas de règle borne (ni type A, ni section mini). | Circuit nommé « Ve ». | mots-clés, `Elec.cs` 99 |
| A4 | Ni 2 différentiels au minimum, ni type A obligatoire. Le calculateur « Tableau électrique » de Virex les exige (selon la surface) : l'app se contredit. | « éclairage, 4 prises » : un seul différentiel, type AC, note « ok ». | `Elec.cs` 171-183 |
| A5 | Tableau réalisé : un différentiel 300 mA compte comme la protection 30 mA. | ID 300 mA + prises : aucune alerte. | `TableauRealise.cs` 169, 191 |
| A6 | Photo : des valeurs non lues sont inventées (30 mA, courbe C par défaut). C'est contraire à « rien n'est inventé ». | IA qui répond sensibilité 0 : le tableau affiche 30 mA, sans alerte. Calibre et type vides : aucune alerte. | `TableauRealise.cs` 134-135 |
| A7 | Câblage : PAC, compresseur et groupe froid reçoivent toujours 3G2,5 et 16 A en monophasé, quelle que soit la puissance. | « GF 150 kW » : disjoncteur 16 A. | `ElecCablage.cs` 504-511 |

A6, nuance : la courbe par défaut ne s'affiche que si un calibre est saisi ensuite ; le 30 mA s'affiche tout de suite.

## B. Important : résultat trompeur (reproduit, sauf mention)

- **B1. Calibres monophasés appliqués au triphasé.** Borne 11 kW tri (IB 15,9 A) : C40 et 5G10. Chauffe-eau 3 kW tri (4,3 A) : C20.
- **B2. Les négations sont ignorées.** « pas de climatisation, sans VMC » ajoute la climatisation et la VMC.
- **B3. « Ballon tampon 500 L » devient un chauffe-eau électrique de 3 000 W.** Le cœur l'écrit en hypothèse, mais le circuit est faux.
- **B4. Abonnement non contrôlé.** 36 kVA monophasé : branchement à 180 A, sans refus.
- **B5. Différentiel sous le calibre d'un disjoncteur aval.** Tri 9 kVA : ID 25 A avec un C80 dessous, aucune alerte dédiée.
- **B6. Type A détecté par morceau de mot.** « Prises espace repas » contient « pac » : fausse alerte (`TableauRealise.cs` 204).
- **B7. Rangée trop pleine non signalée.** 18 modules sur une rangée de 13 : le résumé compte 2 rangées, mais les étiquettes
  restent toutes en rangée 1.
- **B8. Boucle d'amont acceptée** (ID1 sous ID2, ID2 sous ID1) : aucune alerte, et plus rien ne relie ces appareils à l'arrivée.
- **B9. Lien chaufferie vers tableau faux.** PAC + compresseur + groupe froid donnent 3 « pompes à chaleur » de 2 000 W,
  toujours en « mono 9 kVA ». Un compresseur interne à la PAC serait compté deux fois (lu).

## C. Dessin

- **C1. Amont en cascade mal dessiné** (reproduit dans les données, règle lue dans les 2 dessins). Sectionneur puis différentiel :
  le différentiel apparaît sous le sectionneur **et** dans une 2e colonne branchée directement sur l'arrivée. Le plan montre un câblage faux.
  Ce cas se saisit sur Mac (le sélecteur d'amont est proposé à tous les appareils). Sous Windows, il ne l'est pas pour un différentiel
  ou un sectionneur (lu, `TableauReelView.cs` 210) : le cas, comme la boucle B8, ne vient alors que d'un fichier ou de l'API.
- **C2. Appareil qui disparaît** (reproduit par l'API). Un disjoncteur placé sous un autre disjoncteur n'est dans aucune colonne.
  Le sélecteur Mac ne le permet pas : le cas vient surtout d'un fichier ou d'un appel d'API.
- **C3. Aquastat** (lu) : dessiné comme un câble parti du régulateur, alors que le texte dit « en série sur le circulateur ».
  La note parle toujours d'un plancher chauffant, et le circulateur concerné n'est pas désigné.
- **C4. Manques sur l'unifilaire** (lu) : pas de terre, pas de parafoudre, pas de différentiel de branchement, pas de cartouche
  ni de DXF. Hauteur fixe et une seule bande : un gros tableau devient très large, sans folios.

## D. Conception

1. **Règles dispersées** dans le code, sans identifiant, source précise, gravité ni piège. À aligner sur `core/Hydro/` et `core/Froid/` :
   `core/Elec/Regles.cs` + `Verificateur.cs`, à 3 niveaux (erreur certaine, avertissement, contrôle impossible).
2. **Une seule source de vérité** : `Elec`, `Tableau`, `Cablage` et le calculateur « Tableau électrique » doivent partager les mêmes règles.
3. **Pas de modèle d'arbre.** L'amont est un texte (le repère). Il faut un arbre vérifié (sans boucle, amont autorisé, profondeur libre),
   puis le dessiner récursivement.
4. **Mise en page en triple** : colonnes dans `ElecApi.cs` et `TableauDraw.cs`, dessins recopiés en C# et en Swift.
   La placer dans le cœur, comme `Reperes.cs`.
5. **Rien n'est « à calculer »** : une puissance absente prend une valeur par défaut. L'hydraulique, elle, refuse de l'inventer.
6. **Pas de référence** pour les schémas électriques (pas d'équivalent de `pid-reference.json` ni de fiches).
7. **Écart Mac** (lu) : sur l'unifilaire, pas de liste de circuits modifiable ; sur le câblage, ni tableau d'appareils ni catalogue ;
   pas d'enregistrement de projet vu sur la page.

## Ordre de correction proposé
1. **Lot 1, sécurité** : A1 à A7, avec un test piège par défaut.
2. **Lot 2, justesse** : B1 à B9.
3. **Lot 3, dessin** : arbre d'amont, C1 à C3.
4. **Lot 4, socle** : règles sourcées, vérificateur, fiches de référence.
5. **Lot 5, confort** : terre, parafoudre, cartouche, DXF, folios, parité Mac.

La zone électrique est celle d'Ethan : ouvrir une issue `[thomas]` avant de corriger, pour ne pas travailler en double.

## À trancher
- Édition de la NF C 15-100 visée, et domaine : logement seul, ou aussi tertiaire et chaufferie ?
- Au-delà de 63 A ou sans puissance connue : refuser le départ et écrire « à calculer » (conseillé), ou proposer une valeur ?
