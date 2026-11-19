# Audit hydraulique de Virex — phase 0

> **Mise à jour du 19/11/2026 (refonte, branche `thomas/hydro-refonte`)** : les défauts D1 à D17 sont corrigés ou rangés dans « À trancher ».
> Les 22 fiches donnent un schéma sans bloquant : voir `audit-hydro/AVANT-APRES.md`. Règles et vérificateur : `core/Hydro/`.

Date : 19/11/2026. Branche : `thomas/hydro-audit`. Aucun code modifié.

## Comment l'audit a été fait
- 22 fiches écrites à la main, une par montage courant : `collab/thomas/audit-hydro/fiches/`.
- Chaque fiche passe directement par le cœur, sans l'IA : `Virex --snapshot <dossier> --fiche '<json>'`.
- Images et sorties texte : `collab/thomas/audit-hydro/avant/` (une image et un `.txt` par fiche).
- Point de départ : `dotnet test core.tests` = **152 réussis, 0 échec**.
- Les règles citées avec une page ont été relues dans la source. Les autres portent « source à chercher » : elles seront vérifiées dans la phase du domaine.

## Le résultat en 5 lignes
1. Les montages simples de chauffage sont **bien dessinés** : production à gauche, clapet collé à chaque pompe, soupape avant la première vanne, vase sur le retour avec vanne cadenassée, remplissage avec disconnecteur.
2. Le contrôle actuel (`controler`) n'a **rien signalé sur les 22 schémas**. 13 ont pourtant une erreur de fond.
3. Le défaut le plus grave : le cœur **change le type de générateur sans prévenir** (chaudière dessinée en PAC, bois en granulés, vapeur en eau chaude, chaudière supprimée à côté d'un groupe froid).
4. Deuxième défaut grave : partout où il y a des batteries (CTA, aérothermes, ventilos), **une pompe à vitesse fixe pousse contre des vannes 2 voies** sans bipasse ni pression différentielle.
5. En eau glacée, **une vanne sépare le groupe froid de sa soupape**, et le vase du ballon est isolable par une vanne simple.

## Verdict par fiche

| N° | Montage | Verdict | Défauts (voir la liste D1 à D17) |
|---|---|---|---|
| 01 | Chaudière, 6 radiateurs, ECS 150 L | Bon | D5, D8, D14 (priorité ECS) |
| 02 | Chaudière condensation, plancher seul | À revoir | D6, D9 (bouteille ajoutée d'office) |
| 03 | Chaudière, 2 départs radiateurs, ECS | Bon | D5, D8 |
| 04 | Cascade 2 chaudières, bouteille, radiateurs + CTA, ECS | À revoir | D2 (CTA), D5, D8, D15 |
| 05 | Cascade 3 chaudières, 4 départs | Faux | D2, D6, D13, D15 |
| 06 | Chaudière fioul, tampon 4 piquages | À revoir | D5, D6 |
| 07 | Radiateurs avec V3V + plancher | Bon | D5, D6 |
| 08 | Chaudière + 2 CTA sans découplage | Faux | D2, D15 (croisement) |
| 09 | PAC, plancher en direct demandé | Faux | D9, D10, D6, D15 |
| 10 | PAC + relève chaudière, ECS | Faux | D3 (chaudière dessinée en PAC), D14, D15 |
| 11 | PAC, radiateurs basse température, ECS | À revoir | D14 (ECS de PAC) |
| 12 | Granulés, tampon, ECS solaire | Faux | D4, D8 |
| 13 | Bois bûches, tampon | Faux | D3 (écrit « granulés »), D4 |
| 14 | Chauffe-eau solaire seul | Faux | D3 (chaudière inventée), D14 |
| 15 | Sous-station, 3 départs, ECS 1000 L | Faux | D11, D2 (CTA) |
| 16 | Eau glacée, 1 groupe, ventilos | Faux | D1, D2, D7, D8 |
| 17 | Eau glacée, 2 groupes, 3 départs | Faux | D1, D2, D7, D8 |
| 18 | Groupe froid + chaudière | Faux | D3 (chaudière supprimée, batteries chaudes en eau glacée), D1, D7 |
| 19 | Vapeur + échangeur vapeur/eau | Faux | D3 (dessiné en eau chaude 70/55) |
| 20 | ECS collective avec bouclage | À revoir | D14 (bouclage absent, signalé) |
| 21 | Fioul, aérothermes, pompes doubles | Faux | D2, D12, D13 |
| 22 | Cascade 2 PAC, tampon, plancher | À revoir | D10, D6, D15 |

Bilan : **3 bons, 6 à revoir, 13 faux**.

## Ce qui est juste aujourd'hui
- Production à gauche, distribution à droite, sur tous les schémas.
- Clapet collé au refoulement de chaque pompe (contrôlé par le cœur).
- Chaudière, PAC et sous-station : soupape piquée **avant** la première vanne du départ.
- Cascade : une pompe de charge, un clapet et des vannes par générateur ; débit primaire partagé au prorata des puissances.
- Vase sur le retour, en amont de la pompe, avec une vanne cadenassée (conforme à R1 p. 60-61).
- Débit primaire supérieur à la somme des secondaires sur tous les schémas avec découplage.
- Eau glacée : chaque départ boucle sur son ballon (doctrine), stratification respectée (froid en bas, retour en haut).
- V3V de mélange : la pompe est au départ, après la vanne ; le retour arrive sur la 3e voie.
- Radiateurs : robinet thermostatique à l'entrée, té de réglage à la sortie (règle de Thomas).
- Soupape différentielle quand une pompe fixe alimente des radiateurs sans découplage (R1 p. 33).
- ECS : groupe de sécurité, réducteur de pression, mitigeur.
- Puissances non données : valeurs provisoires annoncées comme telles.
- La mention « Schéma de principe : à valider par un professionnel avant exécution » est dans le cartouche DXF (`PidDxf.cs`, elle peut être désactivée par le modèle de cartouche).

## Les défauts, du plus grave au moins grave

**D1. Vanne entre le groupe froid et sa soupape** (16, 17, 18).
Ordre dessiné sur le départ du groupe : vanne, thermomètre, puis soupape. Fermer la vanne laisse le groupe sans soupape.
Règle : aucun organe entre un générateur et sa soupape. Sources : R14 p. 13 (2019) ; R16 p. 15 (2019).
Règle proposée : `SECU-SOUPAPE-SANS-ISOLEMENT`, bloquant.

**D2. Pompe à vitesse fixe contre des vannes 2 voies** (04, 05, 08, 15, 16, 17, 18, 21).
Chaque batterie a une V2V motorisée. Sa pompe, ou la pompe du générateur, n'a ni bipasse, ni soupape différentielle, ni variation de vitesse annoncée. Quand les V2V ferment, la pompe tourne vanne fermée.
Source : R1 p. 33 (2015) pour la soupape différentielle sur un réseau à vannes 2 voies alimenté à vitesse constante. Le reste (pompe à vitesse variable, V3V de répartition) : R1 p. 72-85, à lire en phase 3.
Règle proposée : `DEBIT-VARIABLE-SANS-PROTECTION`, bloquant.

**D3. Le type de générateur change sans prévenir.**
- 10 : PAC + chaudière → 2 PAC (« PAC 2 24 kW »). Le cœur prend le type du premier générateur pour tous.
- 13 : bois bûches → écrit « chaudière granulés ».
- 14 : chauffe-eau solaire seul → une chaudière est inventée (le générateur par mots sait faire « chauffe-eau seul », la composition non).
- 18 : groupe froid + chaudière → la chaudière disparaît ; les « batteries chaudes » sont dessinées en batteries froides sur l'eau glacée.
- 19 : chaudière vapeur → chaudière eau chaude 70/55 avec soupape 3 bar.
Règle proposée : `FICHE-GENERATEUR-NON-DESSINE`, bloquant : tout générateur de la fiche est dessiné tel quel, ou le cœur le dit en clair.

**D4. Aucune protection retour sur bois et granulés** (12, 13).
Le cœur traite bois et granulés comme une chaudière gaz : pas de vanne anti-retour froid, pas de décharge thermique.
Source : R16 p. 14 (2019) : retour gardé au-dessus de 60 °C pour éviter la condensation acide dans l'appareil à bûches. Granulés : R17 à lire en phase 8.
Inverse à garder : ne pas l'exiger sur une chaudière à condensation (divergence 7, R4 non téléchargé).
Règle proposée : `BOIS-PROTECTION-RETOUR`, bloquant pour le bois bûches.

**D5. Disconnecteur seul sur le remplissage** (tous les schémas avec remplissage).
Dessiné : eau froide → disconnecteur → vanne de remplissage. Manquent la vanne amont et le filtre à tamis.
Source : R21 p. 3 (2021) : vanne et filtre avec robinet de rinçage en amont, vanne en aval. Le modèle de la fiche a l'entonnoir d'évacuation intégré.
Règle proposée : `DISCONNECTEUR-ENSEMBLE`, avertissement.

**D6. Thermostat de sécurité du plancher non câblé** (02, 05, 06, 07, 09, 22).
L'aquastat 55 °C est posé, mais aucune liaison ne coupe la pompe.
Source : R16 p. 15 (2019) : thermostat de sécurité obligatoire sur le départ plancher, à réarmement manuel, indépendant de la régulation.
Règle proposée : `PLANCHER-SECURITE-TEMPERATURE`, bloquant.

**D7. Vase d'eau glacée isolable par une vanne simple** (16, 17, 18).
En chauffage, la vanne du vase est cadenassée. En eau glacée, la vanne entre ballon et vase est une vanne ordinaire. Il manque aussi, partout, le robinet de vidange du vase pour contrôler le gonflage.
Source : R1 p. 61 (2015) : vanne d'isolement autorisée sur le raccordement du vase, poignée ôtée en dehors des mesures, avec un robinet de vidange.
Règle proposée : `SECU-VASE-ISOLEMENT`, bloquant (vanne non condamnée) ; `VASE-PURGE-CONTROLE`, conseil.

**D8. Des chiffres posés sans calcul.**
- Vase : 0,6 L par kW (ex. 270 L en 05, 144 L en 17).
- Ballon ECS : puissance d'échange fixée à 80 % de 20 kW maximum.
- Eau glacée : eau glycolée 30 % mise d'office.
- Tarages 3, 4, 6, 7 bar, réducteur 3 bar, aquastat 55 °C, mitigeur 50 °C.
Ce sont des valeurs usuelles, mais la doctrine dit « jamais inventées ». À trancher avec toi : les garder comme « valeur par défaut, à vérifier » écrite sur le schéma, ou les laisser vides.

**D9. La fiche ne distingue pas « aucun découplage » et « rien dit »** (02, 09).
- 09 : « PAC, plancher en direct, découplage aucun » → tampon 4 piquages et V3V ajoutés.
- 02 : un seul plancher derrière une chaudière → bouteille ajoutée car il y a une V3V.
Le cœur choisit sa doctrine même quand l'utilisateur a dit le contraire. Il faut une valeur « non dit » dans la fiche (phase E).

**D10. V3V de mélange derrière une PAC basse température** (09, 22).
La PAC produit déjà 35 ou 40 °C ; la V3V et l'aquastat 55 °C n'apportent rien. À confirmer dans R12 (phase 7).

**D11. Sous-station incomplète** (15).
Primaire réduit à deux vannes : pas de vanne de régulation primaire, pas de compteur d'énergie, pas de filtre, échangeur non câblé à la régulation. Les tuyaux primaires sortent en DN 10 × 1 (débit nul dans le calcul). Sources : R4 p. 36-42 (non téléchargé), R32 (fiche d'essais) à lire en phase 10.

**D12. Pompe double mal représentée** (21).
Un seul cercle avec « ×2 » dans le repère. Le texte « pompe double : 2 pompes en parallèle… » chevauche les repères voisins. Pas de différence entre pompe double monobloc (clapet intégré) et deux pompes simples avec deux clapets. R24 non téléchargé.

**D13. Un départ de N batteries reçoit N pompes** (05, 21).
La fiche dit « 1 départ aérothermes, 3 aérothermes ». Le cœur dessine 3 pompes, une par aérotherme. Ce n'est pas ce qui est décrit.

**D14. ECS à reprendre.**
- 01, 14 : « priorité ECS » par une V2V sur la branche du ballon, sans couper le chauffage : la priorité n'est pas réelle. Le cœur le signale déjà « à valider ».
- 14 : la V2V de priorité alimente un ballon sans autre circuit.
- 20 : bouclage non dessiné (signalé).
- 10, 11 : ECS de la PAC chargée depuis le secondaire du tampon. À confirmer dans R12 et R13 (phase 7).

**D15. Défauts de dessin.**
- Cascade (05, 10, 22) : les repères des vannes de retour s'écrivent sur la ligne de départ. On croit voir une vanne entre le générateur et sa soupape.
- 08 : la vanne de retour d'une CTA tombe pile sur la conduite aller, sans pont de croisement : on croit à un raccord.
- 09, 10 : la vidange du tampon se superpose au tuyau de retour.
- 05 : le texte « 3 bar » de la soupape chevauche le repère du tuyau.
- 21 : texte de la pompe double sur les repères voisins.

**D16. Couleurs.**
- ECS : la couleur du trait est rose, mais la légende dit « rouge foncé » et le DXF utilise la couleur 1 (rouge).
- Pas de rôle « récupération » (vert) dans `PipeRole`.
- Solaire : tracé en rouge et orange comme le chauffage (la doctrine ne dit rien : à décider).

**D17. Le contrôle actuel est trop court.**
`SchemaGenerator.controler` vérifie 4 choses : clapet au refoulement, raccord libre, présence d'un vase, présence d'une soupape. Il ne regarde ni le sens, ni l'ordre des organes, ni le type de générateur. Il ne voit aucun des défauts D1 à D14.

## Autres constats sur le code
- `PidSymbols.cs` compte **57 symboles**, pas 67 comme dit dans la mission.
- `PidCalc.groupes` traite la 3e voie de la V3V à part : le mélange n'est pas calculé.
- Le cœur limite à 4 générateurs, 8 départs froids, 16 radiateurs, 4 planchers ou batteries par départ.
- Pas de symbole vapeur (bâche, détendeur vapeur, purgeur vapeur, pot de purge, pompe de relevage).

## Les sources

Toutes sont dans `~/Virex-sources/` (hors dépôt), avec le texte extrait des PDF à côté (`.txt`).

**Téléchargées (PDF)** : R1, R2, R3, R9, R11 (guide), R12, R13, R14, R15, R16, R17, R21, R23 (guide Danfoss), R25, R26, R27 (sujet + correction), R29 (fiche élève), R31, R32 (fiche), R33 (fiche), De Dietrich MCA, PROFEEL PAC (rapport), Caleffi Hydraulique n° 3.
Note : les PDF de Pro'Réno ont changé d'adresse (`media.proreno.fr` au lieu de `www.proreno.fr`). Les liens de la mission donnent une erreur 404.

**Pages web gardées en HTML** : R6, R10, R18, R30, R28 (page seule).

**Enregistrés à la main par Thomas depuis Safari (19/11)** : R4, R8, R22 (PDF Belimo), R19, R20 (pages TLV en PDF), R24 (page produit + notice TP/TPD en français ; 9 autres notices Grundfos rangées dans `R24/autres/`).
La notice TP/TPD ne dit pas en texte que le clapet est intégré à la pompe double : à vérifier sur ses figures en phase 3.

**Pas téléchargé** : les archives `.zip` de R28 et R29 (plans d'examen), utiles seulement pour la phase finale.

## Proposition : emplacement des fichiers

Un dossier `core/Hydro/`, dans le même projet `Virex.Core.csproj` (rien à changer côté Windows ni dans `build_native.sh`).

| Fichier | Contenu |
|---|---|
| `core/Hydro/Regles.cs` | La base de règles : une ligne C# par règle. |
| `core/Hydro/Topologie.cs` | Graphe du schéma : sens, fonction de chaque organe, circuits, boucles, série ou dérivation. |
| `core/Hydro/Verificateur.cs` | Applique les règles de contrôle à n'importe quel schéma, rend la liste des constats. |
| `core/Hydro/Briques/*.cs` | Une brique par famille : `Production.cs`, `Decouplage.cs`, `Departs.cs`, `Securite.cs`, `Ecs.cs`, `EauGlacee.cs`, `Pac.cs`, `Bois.cs`, `Solaire.cs`, `SousStation.cs`, `Vapeur.cs`. |
| `core/Hydro/Fiche.cs` | La fiche élargie et sa lecture tolérante (sortie de `PidCompose.cs`). |
| `core/IaSavoir.cs` | Reste à sa place, découpé par domaine. |
| `core.tests/Hydro/` | `ReglesTests.cs`, `TopologieTests.cs`, `VerificateurTests.cs`, `BriquesTests.cs`, `PiegesTests.cs`. |
| `core.tests/fiches/` | Les fiches de l'audit, devenues des tests. |

`PidCompose.composer` et `SchemaGenerator.controler` gardent leur signature et appellent le nouveau code.

## Proposition : format d'une règle

Une classe C# plutôt qu'un JSON embarqué. Raisons : le compilateur vérifie les noms, le test lié est trouvé par son nom, et rien à charger au démarrage.

```csharp
public sealed record Regle(
    string Id,              // "SECU-SOUPAPE-SANS-ISOLEMENT" : court, stable
    Domaine Domaine,        // Commun, Chauffage, EauGlacee, Ecs, Pac, Bois, Solaire, Vapeur, SousStation
    string Contexte,        // "tout générateur en circuit fermé"
    string Enonce,          // une ligne, nos mots
    Nature Nature,          // Dessin, Controle, Lecture
    Gravite Gravite,        // Bloquant, Avertissement, Conseil
    Origine Origine,        // DoctrineThomas, Source, DivergenceEnAttente
    string Source,          // "R14 p. 13 (2019) ; R16 p. 15 (2019)" ou "doctrine Thomas"
    string Test);           // "VerificateurTests.SoupapeSansIsolement"
```

Le constat rendu par le vérificateur :

```csharp
public sealed record Constat(string Regle, Gravite Gravite, string Organe, string Message, string Source);
```

Exemple de première règle, tirée de ta doctrine :
`POMPE-CLAPET-REFOULEMENT` — Commun — toute pompe — « Un clapet anti-retour est collé au refoulement de chaque pompe » — Contrôle — Bloquant — doctrine Thomas.

Un test vérifiera que chaque règle a une source ou « doctrine Thomas », et que son test existe.

## La règle de sécurité (validée par Thomas le 19/11/2026)

« Vanne collée à chaque équipement » ne doit pas couper un générateur de sa sécurité. Ce que disent les sources :
- **Soupape** : aucune vanne entre l'appareil et sa soupape ; soupape piquée tout près, sur le départ (R16 p. 15). Même règle en solaire : aucune vanne sur le tuyau qui relie la soupape au circuit (R14 p. 13).
- **Vase** : une vanne d'isolement est autorisée sur son raccordement, pour contrôler le gonflage, avec un robinet de vidange ; la poignée est ôtée en dehors des mesures (R1 p. 61, qui cite NF EN 12828 et NF DTU 65.11).

Règle proposée :
1. Entre un générateur et sa soupape : **aucun organe**. Bloquant.
2. Entre un générateur et son vase : seulement une vanne **condamnée** (cadenassée ou sans poignée) avec un robinet de vidange. Toute autre vanne : bloquant.
3. Les vannes d'isolement du générateur se posent **après** le piquage de la soupape.

Cascade, décision de Thomas (19/11/2026) : chaque générateur reste relié à un vase, même isolé.
- Défaut : vase commun sur le retour collecteur. Chaque générateur garde une liaison vers lui qu'on ne peut pas fermer (pas de vanne, ou vanne condamnée). Ses vannes d'isolement ne coupent pas cette liaison.
- Option : un petit vase par générateur, côté générateur des vannes, pour pouvoir l'isoler entièrement.
- Une soupape par générateur, toujours.
- Règle proposée : `SECU-CASCADE-VASE-RELIE`, bloquant (origine : doctrine Thomas). Les cascades 05, 10 et 22 ne la respectent pas aujourd'hui : la vanne de retour de chaque générateur le coupe du vase commun.
