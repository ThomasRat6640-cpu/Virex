# Climat : DJU et température de base, rapport de validation (01/12/2026)

Données : ERA5-Land par Open-Meteo (`models=era5_land`), heures du 01/01/1991 au 25/11/2026, aucun jour manquant
sur Perpignan (vérifié aussi sur les 6 autres villes). Points au centre des villes, altitude du modèle de terrain
(Perpignan 42 m, Paris 36 m, Strasbourg 142 m, Madrid 666 m, Berlin 37 m, Rome 58 m, Stockholm 24 m).
Contains modified Copernicus Climate Change Service information.

## 1. DJU chauffage base 18, France

| Ville | Référence COSTIC | COSTIC 2016-2025 | COSTIC 1991-2020 | Tmin/Tmax 2016-2025 | Tmin/Tmax 1991-2020 |
|---|---|---|---|---|---|
| Perpignan | 1460 | 1453 (−0,5 %) | 1679 (+15,0 %) | 1390 (−4,8 %) | 1611 (+10,3 %) |
| Paris | 2249 | 2360 (+4,9 %) | 2577 (+14,6 %) | 2276 (+1,2 %) | 2495 (+10,9 %) |
| Strasbourg | 2755 | 2628 (−4,6 %) | 2857 (+3,7 %) | 2552 (−7,4 %) | 2784 (+1,1 %) |

La période et la station des références ne sont pas connues. Les dix dernières années collent mieux à Perpignan et
Paris, pas à Strasbourg. Les tests (`ClimatTests.DjuCosticSurDonneesReelles`) comparent le COSTIC 2016-2025 avec une
tolérance de 6 % : **période et tolérance choisies après avoir vu les écarts**. Ce test surveille la non-régression,
il ne prouve pas la justesse. Pour la prouver : DJU publiés d'une station, avec leur période.

## 2. Contrôle Eurostat (nrg_chddr2_a, régions NUTS 3, mise à jour du 08/05/2026)

Même convention des deux côtés : chauffage 18 − Tm si Tm ≤ 15 °C ; froid Tm − 21 si Tm ≥ 24 °C.
Virex calcule un point (centre-ville) ; Eurostat donne la moyenne d'une région, à partir d'une autre source (JRC AGRI4CAST).

### Chauffage

| Région | 1991-2020 Virex / Eurostat | écart | 2016-2025 Virex / Eurostat | écart |
|---|---|---|---|---|
| Madrid (ES300) | 1976 / 1919 | +3,0 % | 1775 / 1753 | +1,2 % |
| Berlin (DE300) | 3047 / 2933 | +3,9 % | 2758 / 2640 | +4,5 % |
| Rome (ITI43) | 1471 / 1487 | −1,1 % | 1289 / 1315 | −2,0 % |
| Stockholm (SE110) | 3895 / 3966 | −1,8 % | 3637 / 3736 | −2,6 % |
| Paris (FR101) | 2408 / 2153 | +11,9 % | 2201 / 2017 | +9,1 % |
| Bas-Rhin (FRF11) | 2705 / 2677 | +1,1 % | 2485 / 2450 | +1,4 % |
| Pyrénées-Orientales (FRJ15) | 1543 / 2335 | −33,9 % | 1320 / 2046 | −35,5 % |

Pyrénées-Orientales : la région compte la montagne, le point est Perpignan en plaine. Paris : cause probable,
la chaleur de la ville que la maille de 9 km voit mal (non vérifié).

### Froid

| Région | 1991-2020 Virex / Eurostat | 2016-2025 Virex / Eurostat |
|---|---|---|
| Madrid | 312 / 300 (+4 %) | 444 / 405 (+10 %) |
| Berlin | 32 / 44 (−27 %) | 52 / 60 (−13 %) |
| Rome | 259 / 243 (+6 %) | 406 / 382 (+6 %) |
| Stockholm | 1 / 2 | 2 / 4 |

Les écarts relatifs de Berlin et Stockholm portent sur de très petites sommes.

## 3. Température de base : percentile ERA5-Land 1991-2020 et valeur française

| Ville | 99,6 % | 99 % | NF P 52-612/CN (reprise) | écart du 99,6 % |
|---|---|---|---|---|
| Perpignan | −0,7 | +0,5 | −5 | +4,3 K |
| Paris | −4,6 | −3,2 | −5 | +0,4 K |
| Strasbourg | −7,2 | −5,1 | −15 | +7,8 K |

L'estimation est **moins froide** que la valeur française. Avec H = 200 W/K et 20 °C à l'intérieur, Strasbourg donne
5,4 kW avec l'estimation contre 7,0 kW avec la valeur normative (−22 %). Hors de France, où il n'y a pas encore de
table, une puissance tirée de l'estimation peut donc être trop faible par rapport à la règle du pays.
Causes possibles (non vérifiées) : définitions différentes, lissage de la maille de 9 km, marge de la norme.
Autres villes (99,6 %) : Madrid −2,4 ; Berlin −10,3 ; Rome −0,6 ; Stockholm −12,4 °C.

## 4. Table normative française : à vérifier

- La norme n'a pas été lue. Valeurs reprises de pages publiques : puissance-radiateur.fr/temperatures-de-base et
  toutelaclim.com (départements) ; toutelaclim.com, leguideduchauffage.fr, vie-durable.org (grille d'altitude).
- 93 départements remplis. 06, 35 et 42 vides (sources en désaccord) : l'estimation s'affiche.
- Cases d'altitude absentes d'au moins une source : vides. La base −6 n'a pas de colonne : valeur jusqu'à 200 m seulement.
- puissance-radiateur.fr donne une autre correction d'altitude (par tranches de 100 m, ex. −12 à 500 m pour la base −10,
  contre −13 dans la grille retenue).
- Non appliqués : littoral, îles, exceptions locales ; outre-mer absent.
- La règle du projet « on ne recopie aucun tableau » est à arbitrer pour cette table.

## 5. Choix et limites

- Altitude : l'adresse du module solaire ne donne que latitude et longitude. L'altitude vient automatiquement du
  Copernicus DEM (Open-Meteo), sans saisie, puis passe en paramètre `elevation` (aucune seconde correction).
- Jours : heure locale fixe arrondie sur la longitude, sans heure d'été.
- Open-Meteo gratuit : usage non commercial, limites de débit. Version commerciale : écrire un fournisseur CDS
  (`IFournisseurClimat`). CDS fonctionne par demandes différées de fichiers : l'appel pourra devoir être adapté.
- Les derniers mois d'ERA5-Land peuvent être provisoires et ne sont pas redemandés ensuite. Froid 2026 à Perpignan
  (base 18) : 1108 DJU contre 777 sur 2016-2025, non recoupé avec une autre source.
- Pas encore fait : écran Windows, note PDF du climat, tables des autres pays.
