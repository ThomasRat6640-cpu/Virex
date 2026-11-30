# Fiches de contrôle des schémas électriques (pour Ethan)

Ethan, tu vérifies le résultat, pas le code. Pour chaque fiche : saisis le cas dans Virex, regarde la réponse,
puis coche une case : **OK** (c'est juste), **faux** (c'est faux), **à voir** (tu as un doute). Écris une phrase si besoin.

Où saisir :
- **Unifilaire** : onglet « Unifilaire de tableau », tape la phrase, puis « Dessiner ».
- **Tableau réalisé** : onglet « Tableau réalisé », ajoute les appareils un par un (repère, circuit, calibre,
  sensibilité, type, section, « sous » quel différentiel).

La réponse s'affiche dans les alertes et dans la note de calcul (tableau « Vérification des règles »).
Trois niveaux : **Erreur** (règle confirmée), **Avertissement** (règle probable), **Contrôle impossible** (donnée qui manque,
ou règle non confirmée). « À calculer » : Virex refuse de dimensionner le départ.

Toutes les règles et leurs sources : `core/Elec/Regles.cs` et `docs/elec/nf-c-15-100-regles-virex.md`.
Les réponses ci-dessous ont été vérifiées dans le cœur le 30/11/2026, pas encore dans la fenêtre Windows.

Base commune du tableau réalisé (« 2 ID ») : **ID1** interrupteur différentiel 40 A, 30 mA, type A ;
**ID2** interrupteur différentiel 40 A, 30 mA, type A. On ajoute ensuite les disjoncteurs de la fiche.

---

## Domaine et puissance

### VX-DOM-001 — Logement seulement
- **Règle** : Virex ne vérifie que le logement ; une chaufferie, un local froid ou du tertiaire sont « non couverts ».
- **Source** : NF C 15-100-1 (août 2024), domaine ; aucune partie dédiée à la chaufferie trouvée.
- **Cas** : onglet « Câblage de chaufferie », exemple « Chaudière gaz 24 kW, 2 circuits radiateurs… ».
- **Virex doit répondre** : dans les remarques de la note, « Chaufferie : non couvert. Virex ne vérifie que le logement. (VX-DOM-001) ».
  Les alimentations du tableau sont toutes « à calculer ».
- [ ] OK  [ ] faux  [ ] à voir — Remarque :

### VX-PUI-001 — Pas de puissance, pas de départ
- **Règle** : sans puissance (ou sans puissance de plaque signalétique pour une PAC, une clim, un compresseur), le départ est « à calculer ».
- **Source** : décision de Thomas du 30/11/2026 ; la norme ne donne aucune valeur par défaut.
- **Cas 1** (unifilaire) : `Tableau mono 9 kVA, pompe garage`
- **Virex doit répondre** : « Q1 Pompe : puissance non donnée, départ à calculer. » Pas de calibre ni de section dessinés.
- **Cas 2** (unifilaire) : `Tableau mono 9 kVA, PAC 6 kW extérieur`
- **Virex doit répondre** : « Q1 Pompe à chaleur : puissance de la plaque signalétique non donnée, départ à calculer. »
  Avec `PAC 6 kW plaque extérieur`, le départ est dessiné.
- [ ] OK  [ ] faux  [ ] à voir — Remarque :

## Sections et protections

### VX-SEC-001 — Section et calibre selon l'usage
- **Règle** : éclairage 1,5 mm² / 16 A ; prises 1,5 / 16 A ou 2,5 / 20 A ; spécialisé et chauffe-eau 2,5 / 20 A ; autres 16 → 1,5, 20 → 2,5, 25 → 4, 32 → 6 ; borne 2,5 / 20 ou 10 / 40.
- **Source** : NF C 15-100-10 (août 2024), tableau 10-1F (numéro d'article à vérifier : 10.1.7.7.2 ou 10.1.4.7.2).
- **Cas** (tableau réalisé, base « 2 ID ») : Q1 disjoncteur, « Prises séjour », 20 A, section 1,5, sous ID1.
- **Virex doit répondre** : Erreur « Q1 Prises séjour : 20 A en 1,5 mm², il faut 2,5 mm². » Avec une section 2,5 : plus d'erreur.
- [ ] OK  [ ] faux  [ ] à voir — Remarque :

### VX-SEC-002 — Plaque de cuisson
- **Règle** : plaque monophasée 6 mm² et 32 A ; plaque triphasée 2,5 mm² et 20 A.
- **Source** : tableau 10-1F.
- **Cas** (tableau réalisé, base « 2 ID ») : Q1 disjoncteur, « Plaque de cuisson », 20 A, section 2,5, sous ID2.
- **Virex doit répondre** : Erreur « Plaque monophasée en 2,5 mm² / 20 A : il faut 6 mm² et 32 A au plus. »
- [ ] OK  [ ] faux  [ ] à voir — Remarque :

### VX-SEC-003 — Câble entre l'AGCP et le tableau
- **Règle** : AGCP 30 ou 45 A → 10 mm² ; 60 A → 16 mm² ; 90 A → 25 mm².
- **Source** : NF C 15-100-10, art. 10.1.7.3.2, tableau 10-1D.
- **Cas** : pas encore saisissable dans la fenêtre (section de la liaison non demandée). Contrôlé sur le cas de référence
  « maison-borne-pac » (60 A, 16 mm²) et par les tests du cœur.
- **Virex doit répondre** : sans section saisie, « Contrôle impossible : section de la liaison AGCP → tableau non dite ».
- [ ] OK  [ ] faux  [ ] à voir — Remarque :

### VX-SEC-004 — Nombre de prises par circuit
- **Règle** : 8 prises au plus en 16 A, 12 au plus en 20 A.
- **Source** : tableau 10-1F.
- **Cas** (unifilaire) : `Tableau mono 9 kVA, 20 prises séjour`
- **Virex doit répondre** : 2 circuits de prises en 20 A / 2,5 mm² (10 prises chacun), sans erreur.
- [ ] OK  [ ] faux  [ ] à voir — Remarque :

### VX-SEC-005 — Convecteurs et plancher chauffant
- **Règle** : convecteurs 3 500 / 4 500 / 5 750 / 7 250 W pour 1,5 / 2,5 / 4 / 6 mm² ; plancher 1 700 / 3 400 / 4 200 / 5 400 / 7 500 W pour 1,5 / 2,5 / 4 / 6 / 10 mm².
- **Source** : tableau 10-1F.
- **Cas** (unifilaire) : `Tableau mono 9 kVA, 3 radiateurs électriques 1,5 kW chambres`
- **Virex doit répondre** : un circuit « Chauffage électrique » de 4 500 W en 20 A / 2,5 mm².
- **Cas 2** (tableau réalisé) : Q1 « Radiateurs chambres », 20 A, 2,5, sous ID1 → « Contrôle impossible : puissance non relevée ».
- [ ] OK  [ ] faux  [ ] à voir — Remarque :

### VX-SEC-006 — Au-delà du tableau 10-1F : à calculer
- **Règle** : un départ que le tableau 10-1F ne couvre pas n'est pas dimensionné.
- **Source** : NF C 15-100-1, art. 523 (valeurs non lues) ; décision de Thomas du 30/11/2026.
- **Cas** (unifilaire) : `Tableau mono 12 kVA, pompe 9 kW garage`
- **Virex doit répondre** : « Q1 Pompe : au-delà du tableau 10-1F, départ à calculer. » Câble « à calculer » sur le schéma.
- [ ] OK  [ ] faux  [ ] à voir — Remarque :

### VX-CDT-001 — Chute de tension AGCP → tableau (avertissement)
- **Règle** : 2 % au plus : 10 mm² 33 m à 30 A, 22 m à 45 A ; 16 mm² 53 / 36 / 27 m ; 25 mm² 83 / 56 / 42 / 28 m.
- **Source** : tableau 10-1E (document de 2018, à revérifier sur l'édition 2024).
- **Cas** : pas encore saisissable dans la fenêtre (longueur de la liaison). Contrôlé par les tests du cœur (22 m : rien ; 23 m : avertissement).
- [ ] OK  [ ] faux  [ ] à voir — Remarque :

### VX-IZ-001 et VX-IZ-002 — Courant admissible
- **Règle** : seule la méthode de pose A1 (triphasé, PVC) a pu être lue : 2,5 mm² → 18 A, 4 mm² → 24 A… ; les autres poses donnent « contrôle impossible ».
- **Source** : NF C 15-100-1, art. 523, tableau 52.8A (extrait) ; les autres tableaux n'ont pas été lus.
- **Cas** : pas encore saisissable dans la fenêtre (mode de pose). Contrôlé par les tests du cœur : 11 kW, 16 A, 2,5 mm² en A1 : rien ; avec un facteur 0,70 : avertissement.
- [ ] OK  [ ] faux  [ ] à voir — Remarque :

## Différentiels

### VX-DDR-001 — Au moins 2 différentiels, 8 circuits au plus par différentiel
- **Règle** : 2 interrupteurs différentiels 30 mA au moins, quelle que soit la surface ; 8 circuits au plus sous chacun.
- **Source** : NF C 15-100-10, art. 10.1.7.7.3.2.
- **Cas** (tableau réalisé) : seulement ID1 (40 A, 30 mA, type A), et Q1 « Prises séjour » 16 A, 1,5, sous ID1.
- **Virex doit répondre** : Erreur « 1 différentiel(s) 30 mA : il en faut au moins 2. »
- **Cas 2** (unifilaire) : `Tableau mono 9 kVA, éclairage séjour, prises séjour` → Virex dessine 2 différentiels, sans erreur.
- **Cas 3** (unifilaire) : `Tableau mono 9 kVA, éclairage séjour` → 2 différentiels quand même, le deuxième vide (réserve).
- [ ] OK  [ ] faux  [ ] à voir — Remarque :

### VX-DDR-002 — Type A pour la plaque, le lave-linge et la borne
- **Règle** : ces circuits sont sous un différentiel de type A au moins (le type AC est refusé).
- **Source** : NF C 15-100-10, art. 10.1.7.7.3.2.
- **Cas** (tableau réalisé) : ID1 40 A 30 mA **type AC**, ID2 40 A 30 mA type A ; Q1 « Plaque de cuisson », 32 A, 6, sous ID1.
- **Virex doit répondre** : Erreur « Q1 Plaque de cuisson : sous ID1 de type AC, il faut un type A au moins. »
- [ ] OK  [ ] faux  [ ] à voir — Remarque :

### VX-DDR-003 — Calibre du différentiel
- **Règle** : calibre ≥ calibre de l'AGCP, ou ≥ 1 × ΣIn (chauffage, borne, chauffe-eau) + 0,5 × ΣIn (autres) en aval.
- **Source** : NF C 15-100-10, art. 10.1.7.7.3.2, tableau 10-1G.
- **Cas** (tableau réalisé) : ID1 **25 A** 30 mA type A, ID2 40 A 30 mA type A ; Q1 « Plaque » 32 A, 6, sous ID1 ; Q2 « Four » 20 A, 2,5, sous ID1.
- **Virex doit répondre** : Erreur « ID1 25 A : moins que l'AGCP (non dit) et que la somme pondérée en aval (26 A). »
- [ ] OK  [ ] faux  [ ] à voir — Remarque :

### VX-DDR-004 — 30 mA sur tous les circuits
- **Règle** : chaque circuit est sous un différentiel de 30 mA au plus ; un 300 mA ne le remplace pas.
- **Source** : NF C 15-100-10, art. 10.1.7.7.3.1 ; arrêté du 3 août 2016.
- **Cas** (tableau réalisé) : ID1 40 A **300 mA** type AC, ID2 40 A 30 mA type A ; Q1 « Prises séjour » 16 A, 1,5, sous ID1.
- **Virex doit répondre** : Erreur « Q1 Prises séjour : sous ID1 300 mA ; un 300 mA ne remplace pas le 30 mA. »
- [ ] OK  [ ] faux  [ ] à voir — Remarque :

### VX-DDR-005 — Prises et éclairage sur 2 différentiels
- **Règle** : les circuits de prises, et ceux d'éclairage, sont répartis chacun sous au moins 2 différentiels.
- **Source** : NF C 15-100-10, art. 10.1.7.7.3.2.
- **Cas** (tableau réalisé, base « 2 ID ») : Q1 « Prises séjour » 16 A, 1,5, sous ID1 ; Q2 « Prises chambre » 16 A, 1,5, sous ID1.
- **Virex doit répondre** : Erreur « Les 2 circuits de prises sont tous sous ID1 : les répartir sous au moins 2 différentiels. »
- [ ] OK  [ ] faux  [ ] à voir — Remarque :

### VX-DDR-006 — Type F pour une PAC à variateur (avertissement)
- **Règle** : en tête d'une PAC ou d'une clim à variateur : type F en monophasé, type B en triphasé.
- **Source** : NF C 15-100-1, art. 553.2.6.1 (obligatoire selon Legrand, recommandé selon Hager : à confirmer).
- **Cas 1** (unifilaire) : `Tableau mono 9 kVA, éclairage séjour, prises séjour, PAC 4 kW plaque inverter extérieur` → la PAC est sous un différentiel de type F, sans alerte.
- **Cas 2** (unifilaire) : `Tableau mono 9 kVA, éclairage séjour, prises séjour, PAC 4 kW plaque extérieur` → « Contrôle impossible : variateur de vitesse non dit, type F ou B à vérifier. »
- [ ] OK  [ ] faux  [ ] à voir — Remarque :

## Borne de recharge

### VX-IRVE-001 — Un différentiel par borne
- **Règle** : chaque point de charge a son circuit et son différentiel 30 mA, type A au moins.
- **Source** : NF C 15-100-7-722 (août 2024), art. 722.314.101, 722.411, 722.531.3.
- **Cas 1** (unifilaire) : `Tableau mono 12 kVA, éclairage séjour, prises séjour, borne 7,4 kW garage` → la borne a son propre différentiel, 40 A / 10 mm².
- **Cas 2** (tableau réalisé, base « 2 ID ») : Q1 « Prises garage » 16 A, 1,5, sous ID2 ; Q2 « Borne garage » 40 A, 10, sous ID2.
- **Virex doit répondre** (cas 2) : Erreur « Q2 Borne garage : ID2 protège aussi 1 autre(s) circuit(s) ; un différentiel dédié par point de charge. »
  (Virex dit aussi VX-DDR-003 : ID2 40 A pour 48 A pondérés en aval ; c'est juste.)
- [ ] OK  [ ] faux  [ ] à voir — Remarque :

### VX-IRVE-002 — Mode 3 : type B, ou type A avec RDC-DD
- **Règle** : en mode 3, différentiel de type B, ou type A (ou F) avec un dispositif qui coupe au-delà de 6 mA continu.
- **Source** : NF C 15-100-7-722, art. 722.531.3.
- **Cas** (unifilaire) : `Tableau mono 12 kVA, éclairage séjour, prises séjour, borne 7,4 kW garage` → « Contrôle impossible : dispositif 6 mA continu (RDC-DD) non dit ».
  Avec `borne 7,4 kW RDC-DD garage` : plus d'alerte sur la borne.
- [ ] OK  [ ] faux  [ ] à voir — Remarque :

### VX-IRVE-003 — Borne triphasée (avertissement)
- **Règle** : borne 11 kW triphasée (16 A) : 2,5 mm² / 20 A ; 22 kW (32 A) : 10 mm² / 40 A.
- **Source** : tableau 10-1F, appliqué au triphasé par déduction.
- **Cas** (unifilaire) : `Tableau tri 36 kVA, éclairage séjour, prises séjour, borne 11 kW tri garage`
- **Virex doit répondre** : borne en 20 A, câble 5G2,5, sans alerte de section.
- [ ] OK  [ ] faux  [ ] à voir — Remarque :

## Branchement

### VX-ABT-001 — 12 kVA au plus en monophasé neuf
- **Règle** : raccordement monophasé neuf jusqu'à 12 kVA ; 15 et 18 kVA seulement pour un site raccordé avant 2009 ; au-delà de 36 kVA : non couvert.
- **Source** : Enedis NMO-RAC_001E v2 (24/03/2025), § 3.1.1.
- **Cas** (unifilaire) : `Tableau mono 36 kVA, éclairage séjour`
- **Virex doit répondre** : Erreur « 36 kVA en monophasé : pas de raccordement monophasé au-delà de 12 kVA ; passer en triphasé. »
- [ ] OK  [ ] faux  [ ] à voir — Remarque :

### VX-ABT-002 — Réglage de l'AGCP (avertissement)
- **Règle** : 0,2 kVA par ampère en monophasé (9 kVA → 45 A), 0,6 kVA par ampère en triphasé (36 kVA → 60 A).
- **Source** : Enedis ; SéQuélec GP 05 (rapport déduit des exemples).
- **Cas** (unifilaire) : `Tableau tri 18 kVA, éclairage séjour` → AGCP 30 A dessiné.
- [ ] OK  [ ] faux  [ ] à voir — Remarque :

### VX-AGCP-001 — AGCP 500 mA type S
- **Règle** : en raccordement neuf, l'AGCP est différentiel 500 mA de type S.
- **Source** : NF C 14-100 ; Enedis/SéQuélec, fiche n°2 (« préconisé »).
- **Cas** : l'unifilaire dessine toujours un AGCP 500 mA type S. La date du raccordement n'est pas encore demandée dans la fenêtre.
- [ ] OK  [ ] faux  [ ] à voir — Remarque :

## Parafoudre

### VX-SPD-001 — Parafoudre obligatoire selon l'annexe 10A
- **Règle** : type 1 si paratonnerre ; type 2 si ligne aérienne et Nk > 25 en AQ2 (sauf analyse de risque), ou si la sécurité des personnes en dépend.
- **Source** : NF C 15-100-10, art. 10.1.7.7.4, annexe 10A.
- **Cas** : pas encore saisissable dans la fenêtre (paratonnerre, ligne aérienne, Nk). Sans ces données : « Contrôle impossible ».
  Le cas de référence « maison-borne-pac » (ligne aérienne, Nk = 30, AQ2) dessine un parafoudre de type 2 relié à la terre.
- [ ] OK  [ ] faux  [ ] à voir — Remarque :

## Schéma et tableau

### VX-SCH-001 — Contenu du schéma
- **Règle** : pour chaque circuit, le schéma donne la protection, le calibre, la sensibilité, la section, l'application et les pièces desservies.
- **Source** : NF C 15-100-10, art. 10.1.8.2.
- **Cas** (unifilaire) : `Tableau mono 9 kVA, éclairage, prises séjour`
- **Virex doit répondre** : Erreur « Le schéma ne donne pas les pièces desservies : Q1. » (l'éclairage n'a pas de pièce).
- [ ] OK  [ ] faux  [ ] à voir — Remarque :

### VX-RES-001 — 20 % de réserve (avertissement)
- **Règle** : le tableau garde au moins 20 % de modules libres.
- **Source** : NF C 15-100-10, art. 10.1.7.6 (source secondaire).
- **Cas** (tableau réalisé, base « 2 ID », 13 modules par rangée) : ajoute 9 disjoncteurs 16 A sur la rangée 1.
- **Virex doit répondre** : Avertissement « Réserve de 0 % : au moins 20 % de modules libres. »
- [ ] OK  [ ] faux  [ ] à voir — Remarque :

---

## Les plans AutoCAD à ouvrir

Bouton « Plan AutoCAD (DXF) » dans chaque onglet. À ouvrir dans AutoCAD :
- `core.tests/reference/elec/t3-simple-1.dxf`
- `core.tests/reference/elec/maison-borne-pac-1.dxf`
- `core.tests/reference/elec/tableau-realise-erreurs-1.dxf`

Pour chacun, vérifie : chaque appareil est un bloc (ELEC_DISJONCTEUR, ELEC_DIFFERENTIEL, ELEC_AGCP, ELEC_PARAFOUDRE,
ELEC_TERRE, ELEC_BORNE_IRVE, ELEC_DEPART…) ; un double-clic sur un bloc montre ses attributs (REPERE, CALIBRE, COURBE,
SENSIBILITE, TYPE, SECTION, CIRCUIT, PIECES) ; les calques commencent par ELEC- ; le cartouche est rempli.
- [ ] OK  [ ] faux  [ ] à voir — Remarque :
