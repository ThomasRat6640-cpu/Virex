// Base de règles hydrauliques de Virex. Une règle n'est jamais « toujours vraie » : elle porte son contexte, sa source et le test qui la prouve.
// On apprend les règles des guides, on ne recopie rien : chaque énoncé est reformulé en une ligne, avec l'identifiant de la source et sa page
// (sources hors dépôt, liste dans collab/thomas/AUDIT-HYDRO.md). La doctrine de Thomas passe avant les guides.
namespace Virex.Core.Hydro;

public enum Domaine { Commun, Chauffage, EauGlacee, Ecs, Pac, Bois, Solaire, SousStation, Vapeur }
public enum Nature { Dessin, Controle, Lecture }
public enum Gravite { Bloquant, Avertissement, Conseil }
public enum Origine { DoctrineThomas, Source, DivergenceEnAttente }

/// Une règle : id court et stable, domaine, contexte d'application, énoncé en une ligne, nature, gravité, origine, source (id R, page, édition), test.
public sealed record Regle(string Id, Domaine Domaine, string Contexte, string Enonce, Nature Nature, Gravite Gravite, Origine Origine, string Source, string Test);

/// Point où les sources divergent (entre elles ou avec la doctrine) : Virex applique le défaut, l'option est codée, Thomas tranche.
public sealed record Divergence(string Id, string Sujet, string Defaut, string Option, string Sources);

public static class Regles
{
    const string doctrine = "doctrine Thomas";
    static Regle R(string id, Domaine d, string ctx, string enonce, Nature n, Gravite g, Origine o, string src, string test) => new(id, d, ctx, enonce, n, g, o, src, test);

    public static readonly List<Regle> toutes =
    [
        // Doctrine de Thomas : les premières règles
        R("PROD-GAUCHE-DISTRIB-DROITE", Domaine.Commun, "tout schéma hydraulique", "La production est dessinée à gauche, la distribution à droite.", Nature.Dessin, Gravite.Conseil, Origine.DoctrineThomas, doctrine, "BriquesTests.ProductionAGauche"),
        R("BOUCLE-FERMEE", Domaine.Commun, "tout circuit hydraulique", "Toute boucle est fermée : aucun raccord d'organe ne reste libre.", Nature.Controle, Gravite.Bloquant, Origine.DoctrineThomas, doctrine, "VerificateurTests.BoucleFermee"),
        R("CONDUITE-APRES-DERNIER-PIQUAGE", Domaine.Commun, "tout circuit hydraulique", "Une conduite s'arrête au dernier piquage : pas de tronçon qui part dans le vide.", Nature.Controle, Gravite.Avertissement, Origine.DoctrineThomas, doctrine, "VerificateurTests.ConduiteApresDernierPiquage"),
        R("POMPE-CLAPET-REFOULEMENT", Domaine.Commun, "toute pompe, sauf pompe double monobloc à clapet intégré", "Un clapet anti-retour est collé au refoulement de chaque pompe.", Nature.Controle, Gravite.Bloquant, Origine.DoctrineThomas, doctrine, "VerificateurTests.PompeClapetRefoulement"),
        R("ISOLEMENT-EQUIPEMENT", Domaine.Commun, "pompe, générateur, ballon, échangeur, émetteur", "Une vanne est collée à chaque raccord d'équipement pour la maintenance (sauf sur la liaison de sécurité).", Nature.Controle, Gravite.Avertissement, Origine.DoctrineThomas, doctrine + " ; R14 p. 13 (2019)", "VerificateurTests.IsolementEquipement"),
        R("COULEURS-HYDRO", Domaine.Commun, "tout schéma hydraulique", "Couleurs : chauffage aller rouge, retour orange ; eau glacée aller violet, retour bleu foncé ; EF vert ; ECS rose ; récupération vert.", Nature.Dessin, Gravite.Conseil, Origine.DoctrineThomas, doctrine, "BriquesTests.CouleursHydro"),
        R("DECOUPLAGE-DEBIT-PRIMAIRE", Domaine.Commun, "découplage par bouteille, tampon 4 piquages ou ballon par départ", "Le débit primaire dépasse la somme des débits secondaires, même à charge partielle.", Nature.Controle, Gravite.Bloquant, Origine.DoctrineThomas, doctrine + " ; R1 p. 47 (2015)", "VerificateurTests.DecouplageDebitPrimaire"),
        R("DECOUPLAGE-SECONDAIRE-BOUCLE", Domaine.Commun, "découplage par ballon", "Le secondaire boucle sur son ballon : il en part et il y revient.", Nature.Dessin, Gravite.Conseil, Origine.DoctrineThomas, doctrine, "BriquesTests.SecondaireBoucleSurSonBallon"),

        // Sécurité, expansion, remplissage (R1 p. 60-71, R14, R16, R21) et décisions de Thomas
        R("SECU-SOUPAPE-PRESENTE", Domaine.Commun, "tout générateur en circuit fermé (et capteurs solaires)", "Chaque générateur a sa propre soupape de sécurité, même en cascade.", Nature.Controle, Gravite.Bloquant, Origine.Source, "R16 p. 15 et p. 49 (2019) ; R14 p. 13 (2019) ; décision Thomas pour la cascade", "VerificateurTests.SoupapePresente"),
        R("SECU-SOUPAPE-SANS-ISOLEMENT", Domaine.Commun, "tout générateur", "Aucun organe entre un générateur et sa soupape : seuls des tés.", Nature.Controle, Gravite.Bloquant, Origine.Source, "R16 p. 15 (2019) ; R14 p. 13 (2019) ; décision Thomas", "VerificateurTests.SoupapeSansIsolement"),
        R("SECU-VASE-PRESENT", Domaine.Commun, "circuit fermé avec générateur", "Un circuit fermé a un vase d'expansion (ou un maintien de pression).", Nature.Controle, Gravite.Bloquant, Origine.Source, "R1 p. 60 (2015)", "VerificateurTests.VasePresent"),
        R("SECU-VASE-ISOLEMENT", Domaine.Commun, "tout générateur, y compris isolé en cascade", "Chaque générateur reste relié à un vase : entre eux, seulement une vanne condamnée (cadenas ou sans poignée).", Nature.Controle, Gravite.Bloquant, Origine.Source, "R1 p. 61 (2015) ; décision Thomas (R1 p. 60-71 ne traite pas la cascade)", "VerificateurTests.VaseIsolement"),
        R("SECU-CASCADE-VASE-RELIE", Domaine.Chauffage, "cascade avec vannes par générateur", "Chaque générateur garde une liaison non fermable vers le vase commun ; option : un vase par générateur côté générateur.", Nature.Dessin, Gravite.Bloquant, Origine.DoctrineThomas, "décision Thomas (19/11/2026)", "BriquesTests.CascadeVaseRelie"),
        R("VASE-PURGE-CONTROLE", Domaine.Commun, "vase d'expansion fermé", "La vanne du vase a un robinet de vidange pour contrôler le gonflage sans dépose.", Nature.Controle, Gravite.Conseil, Origine.Source, "R1 p. 61 (2015)", "VerificateurTests.VasePurgeControle"),
        R("VASE-RETOUR-AMONT-POMPE", Domaine.Commun, "vase d'expansion fermé", "Le vase se pique de préférence sur le retour au générateur, en amont de la pompe.", Nature.Dessin, Gravite.Conseil, Origine.Source, "R1 p. 60 (2015) ; R16 p. 49 (2019)", "BriquesTests.VaseSurRetour"),
        R("VASE-VOLUME-CALCULE", Domaine.Commun, "vase d'expansion", "Le volume du vase vient du calculateur « Vase d'expansion » si le volume d'eau est connu, sinon « à calculer ».", Nature.Dessin, Gravite.Conseil, Origine.DoctrineThomas, "décision Thomas (19/11/2026)", "BriquesTests.VolumeVaseCalcule"),
        R("REGLAGE-PAR-DEFAUT", Domaine.Commun, "tarages et réglages usuels", "Un tarage ou un réglage usuel est écrit « valeur par défaut, à vérifier » ; jamais de puissance ni de HMT inventée.", Nature.Dessin, Gravite.Conseil, Origine.DoctrineThomas, "décision Thomas (19/11/2026)", "BriquesTests.ReglagesParDefaut"),
        R("REMPLISSAGE-DISCONNECTEUR", Domaine.Commun, "eau froide raccordée à un circuit de chauffage ou d'eau glacée", "L'eau froide n'entre dans un circuit fermé qu'à travers un disconnecteur.", Nature.Controle, Gravite.Bloquant, Origine.Source, "R21 p. 3 (2021) ; R16 p. 15 (2019)", "VerificateurTests.RemplissageDisconnecteur"),
        R("DISCONNECTEUR-ENSEMBLE", Domaine.Commun, "disconnecteur", "Le disconnecteur a une vanne et un filtre en amont, une vanne en aval (évacuation intégrée).", Nature.Controle, Gravite.Avertissement, Origine.Source, "R21 p. 3 (2021)", "VerificateurTests.DisconnecteurEnsemble"),
        R("PURGEUR-ET-VIDANGE", Domaine.Commun, "circuit fermé", "Le circuit a un purgeur d'air (point haut) et un robinet de vidange (point bas).", Nature.Controle, Gravite.Conseil, Origine.Source, "R16 p. 15 (2019)", "VerificateurTests.PurgeurEtVidange"),

        // Découplage (R1 p. 46-59)
        R("DECOUPLAGE-POMPES-SERIE", Domaine.Commun, "plusieurs pompes dans un même circuit", "Des pompes en série sans découplage se gênent : bouteille, tampon ou ballon entre elles.", Nature.Controle, Gravite.Avertissement, Origine.Source, doctrine + " ; R1 p. 46-47 (2015)", "VerificateurTests.PompesEnSerie"),
        R("DECOUPLAGE-DEBIT-PRODUCTION", Domaine.Commun, "PAC ou groupe froid derrière une distribution à vannes 2 voies", "Une production à débit constant derrière une distribution à débit variable demande un découplage.", Nature.Controle, Gravite.Avertissement, Origine.Source, "R1 p. 46 (2015)", "VerificateurTests.DebitProduction"),
        R("DECOUPLAGE-POMPES-DES-DEUX-COTES", Domaine.Commun, "tout découplage", "Un découplage implique une pompe côté production et une pompe côté distribution.", Nature.Dessin, Gravite.Conseil, Origine.Source, "R1 p. 47 (2015)", "BriquesTests.PompesDesDeuxCotes"),
        R("DECOUPLAGE-CONDENSATION", Domaine.Chauffage, "chaudière à condensation", "Un découplage remonte la température de retour d'une chaudière à condensation : à éviter si possible.", Nature.Controle, Gravite.Conseil, Origine.DivergenceEnAttente, "R1 p. 48 (2015)", "VerificateurTests.DecouplageCondensation"),
        R("BOUTEILLE-VERTICALE", Domaine.Commun, "bouteille de découplage", "La bouteille est verticale, raccords chauds en haut, froids en bas.", Nature.Dessin, Gravite.Conseil, Origine.Source, "R1 p. 49 (2015)", "BriquesTests.BouteilleVerticale"),
        R("TAMPON-2-PIQUAGES-TOPOLOGIE", Domaine.Commun, "ballon à deux piquages", "Un ballon à deux piquages en série ajoute du volume ; raccordé en dérivation, il peut découpler : on suit les liaisons.", Nature.Dessin, Gravite.Conseil, Origine.Source, "R1 p. 54-57 (2015)", "TopologieTests.SerieOuDerivation"),

        // Chaufferie et cascade (R1 p. 93-95)
        R("CASCADE-POMPE-CLAPET-PAR-GENERATEUR", Domaine.Chauffage, "générateurs en parallèle à circulateurs individuels", "Chaque générateur a sa pompe, son clapet, sa vanne d'équilibrage et ses vannes.", Nature.Dessin, Gravite.Conseil, Origine.Source, doctrine + " ; R1 p. 93 (2015)", "BriquesTests.CascadePompesIndividuelles"),
        R("CASCADE-POMPE-COMMUNE", Domaine.Chauffage, "générateurs en parallèle sans découplage", "Avec une pompe commune, chaque générateur a une vanne 2 voies tout ou rien et une vanne d'équilibrage ; pas pour les groupes froids.", Nature.Dessin, Gravite.Conseil, Origine.Source, "R1 p. 94-95 (2015)", "BriquesTests.CascadePompeCommune"),
        R("FICHE-GENERATEUR-DESSINE", Domaine.Commun, "schéma composé depuis une fiche", "Chaque générateur de la fiche est dessiné avec son vrai type, ou le cœur dit en clair pourquoi il ne l'est pas.", Nature.Controle, Gravite.Bloquant, Origine.DoctrineThomas, doctrine, "ComposeTestsHydro.ChaqueGenerateurEstDessine"),

        // Départs et régulation (R1, R16, R22)
        R("V3V-PORTS", Domaine.Commun, "vanne 3 voies de mélange", "La vanne 3 voies garde ses voies : A depuis l'aller, B depuis le retour, AB vers le circuit.", Nature.Controle, Gravite.Bloquant, Origine.Source, "R22 p. 7 (2024)", "VerificateurTests.V3VPorts"),
        R("V3V-PAS-EN-REPARTITION", Domaine.Commun, "vanne 3 voies de régulation", "Une vanne 3 voies de mélange ne sert pas de vanne de répartition (sauf modèle prévu pour).", Nature.Controle, Gravite.Avertissement, Origine.Source, "R22 p. 7 (2024)", "VerificateurTests.V3VRepartition"),
        R("V3V-POMPE-APRES", Domaine.Chauffage, "départ régulé par vanne 3 voies de mélange", "La pompe du départ est après la vanne 3 voies, côté circuit.", Nature.Dessin, Gravite.Conseil, Origine.DivergenceEnAttente, "R1 p. 95 (2015)", "BriquesTests.PompeApresV3V"),
        R("DEBIT-VARIABLE-SANS-PROTECTION", Domaine.Commun, "pompe à vitesse fixe et vannes 2 voies ou robinets thermostatiques", "Une pompe à vitesse fixe ne pousse pas contre des vannes 2 voies fermées : soupape différentielle, bipasse ou vitesse variable.", Nature.Controle, Gravite.Bloquant, Origine.Source, "R1 p. 33 (2015) ; R16 p. 16 (2019)", "VerificateurTests.DebitVariableSansProtection"),
        R("RADIATEUR-TE-REGLAGE", Domaine.Chauffage, "radiateur", "Radiateur : robinet thermostatique à l'entrée, té de réglage à la sortie, jamais de vanne d'équilibrage.", Nature.Dessin, Gravite.Conseil, Origine.DoctrineThomas, doctrine, "BriquesTests.RadiateurTeDeReglage"),
        R("PLANCHER-SECURITE-TEMPERATURE", Domaine.Chauffage, "départ plancher chauffant", "Un thermostat de sécurité à réarmement manuel sur le départ coupe la pompe du plancher.", Nature.Controle, Gravite.Bloquant, Origine.Source, "R16 p. 15 (2019)", "VerificateurTests.PlancherSecurite"),
        R("PLANCHER-V3V-SI-EAU-CHAUDE", Domaine.Chauffage, "plancher chauffant", "Le plancher a une vanne 3 voies de mélange si la production sort plus chaud que 45 °C ; derrière une PAC basse température, non.", Nature.Dessin, Gravite.Conseil, Origine.DoctrineThomas, doctrine, "BriquesTests.PlancherV3V"),

        // ECS (R1 p. 97-99, R3 p. 44-49, R14)
        R("ECS-GROUPE-SECURITE", Domaine.Ecs, "ballon d'eau chaude sanitaire", "L'eau froide entre dans le ballon par un groupe de sécurité (7 bar).", Nature.Controle, Gravite.Bloquant, Origine.Source, "R14 p. 21 (2019)", "VerificateurTests.EcsGroupeSecurite"),
        R("ECS-PRIORITE", Domaine.Ecs, "ballon chargé sans découplage", "La priorité ECS coupe vraiment le chauffage pendant la charge du ballon.", Nature.Dessin, Gravite.Conseil, Origine.DoctrineThomas, doctrine, "BriquesTests.PrioriteEcs"),
        R("ECS-BOUCLAGE", Domaine.Ecs, "bouclage d'eau chaude sanitaire", "Le bouclage revient au ballon par une pompe, un clapet et une vanne d'équilibrage.", Nature.Dessin, Gravite.Conseil, Origine.Source, "R3 p. 44-49", "BriquesTests.BouclageEcs"),

        // Eau glacée (R1, R8, R10)
        R("EG-BALLON-PAR-DEPART", Domaine.EauGlacee, "eau glacée à plusieurs départs", "Chaque départ d'eau glacée a son ballon froid ; option : une bouteille commune.", Nature.Dessin, Gravite.Conseil, Origine.DoctrineThomas, doctrine, "BriquesTests.BallonParDepart"),
        R("EG-POMPE-COMMUNE-DECONSEILLEE", Domaine.EauGlacee, "groupes froids en parallèle", "Des groupes froids en parallèle ont chacun leur pompe : la pompe commune ne garde pas leur débit constant.", Nature.Dessin, Gravite.Conseil, Origine.Source, "R1 p. 46 et p. 95 (2015)", "BriquesTests.GroupesPompesIndividuelles"),
        R("EG-FLUIDE-NON-DIT", Domaine.EauGlacee, "eau glacée", "Sans antigel demandé, le fluide reste de l'eau et la question est posée.", Nature.Dessin, Gravite.Conseil, Origine.DoctrineThomas, "décision Thomas (19/11/2026)", "ComposeTestsHydro.FluideNonDit"),

        // PAC (R1 p. 54-56, R12, R13)
        R("PAC-TAMPON", Domaine.Pac, "pompe à chaleur", "Un volume tampon garantit le débit et le temps de marche de la PAC si le réseau est trop petit.", Nature.Dessin, Gravite.Conseil, Origine.DivergenceEnAttente, "R1 p. 54-56 (2015) ; R12 p. 13 (2013) ; R13 p. 9 et p. 17 (2024)", "BriquesTests.PacTampon"),
        R("PAC-DIRECT-SI-DEMANDE", Domaine.Pac, "pompe à chaleur, découplage « aucun »", "Quand l'utilisateur dit « aucun découplage », la PAC alimente le circuit en direct.", Nature.Dessin, Gravite.Conseil, Origine.DoctrineThomas, "décision Thomas (19/11/2026)", "ComposeTestsHydro.PacDirect"),

        // Bois et granulés (R1 p. 93-94, R16, R17)
        R("BOIS-PROTECTION-RETOUR", Domaine.Bois, "chaudière à bûches", "Une vanne 3 voies anti-retour froid garde le retour chaudière chaud (au-dessus de 60 °C).", Nature.Controle, Gravite.Bloquant, Origine.Source, "R16 p. 14 (2019) ; R1 p. 93-94 (2015)", "VerificateurTests.BoisProtectionRetour"),
        R("GRANULES-PROTECTION-RETOUR", Domaine.Bois, "chaudière à granulés", "Anti-retour froid si la chaudière n'accepte pas un retour froid (parfois intégré à l'appareil).", Nature.Controle, Gravite.Avertissement, Origine.Source, "R17 p. 12-13 (2019)", "VerificateurTests.GranulesProtectionRetour"),
        R("BOIS-DECHARGE-THERMIQUE", Domaine.Bois, "chaudière à bûches en circuit fermé", "La chaudière à bûches a son serpentin de décharge thermique raccordé (eau froide, vanne thermique, égout).", Nature.Controle, Gravite.Bloquant, Origine.Source, "R16 p. 49 (2019)", "VerificateurTests.BoisDechargeThermique"),
        R("BOIS-TAMPON", Domaine.Bois, "chaudière à bûches", "La chaudière à bûches charge un ballon d'hydroaccumulation qui dissipe la chaleur même sans besoin.", Nature.Dessin, Gravite.Conseil, Origine.Source, "R1 p. 56 (2015)", "BriquesTests.BoisTampon"),
        R("CONDENSATION-RETOUR-FROID", Domaine.Chauffage, "chaudière à condensation", "Pas de protection retour sur une chaudière à condensation : un retour froid lui est favorable.", Nature.Dessin, Gravite.Conseil, Origine.Source, "R1 p. 48 (2015)", "BriquesTests.CondensationSansProtectionRetour"),

        // Solaire thermique (R14)
        R("SOLAIRE-SOUPAPE-ENTREE-CAPTEURS", Domaine.Solaire, "primaire solaire sous pression", "La soupape solaire est en entrée de capteurs, après la pompe et le clapet, sans vanne vers le circuit.", Nature.Dessin, Gravite.Conseil, Origine.Source, "R14 p. 13 (2019)", "BriquesTests.SolaireSoupape"),
        R("SOLAIRE-PURGEUR-POINT-HAUT", Domaine.Solaire, "primaire solaire", "Un purgeur solaire au point haut, une vanne à chaque raccord de ballon.", Nature.Dessin, Gravite.Conseil, Origine.Source, "R14 p. 13 (2019)", "BriquesTests.SolairePurgeur"),

        // Sous-station (R4 p. 36-42, R32)
        R("SST-REGULATION-PRIMAIRE", Domaine.SousStation, "sous-station d'échange", "Une vanne 2 voies de régulation au primaire règle la température de départ secondaire, avec ses sondes.", Nature.Controle, Gravite.Avertissement, Origine.Source, "R4 p. 36 (2026)", "VerificateurTests.SousStationRegulation"),
        R("SST-FILTRE-COMPTEUR", Domaine.SousStation, "sous-station d'échange", "Le primaire a ses vannes, un filtre et un compteur d'énergie.", Nature.Dessin, Gravite.Conseil, Origine.Source, "R4 p. 36 (2026) ; R32 p. 3", "BriquesTests.SousStation"),

        // Vapeur et condensats (R18, R19, R20)
        R("VAP-PURGE-LIGNE", Domaine.Vapeur, "collecteur et ligne de vapeur", "Une ligne de vapeur a un poste de purge (pot de purge et purgeur) à son point bas et en bout de ligne.", Nature.Controle, Gravite.Bloquant, Origine.Source, "R20 p. 1-2 ; R18 (Steam distribution)", "VerificateurTests.VapeurPurgeLigne"),
        R("VAP-ECHANGEUR-PURGEUR", Domaine.Vapeur, "échangeur vapeur/eau", "Un échangeur à vapeur évacue ses condensats par un purgeur.", Nature.Controle, Gravite.Bloquant, Origine.Source, "R18 (Condensate removal)", "VerificateurTests.VapeurEchangeurPurgeur"),
        R("VAP-CONDENSATS-RETOUR", Domaine.Vapeur, "condensats", "Les condensats reviennent à la bâche alimentaire, par gravité ou par une pompe de relevage.", Nature.Controle, Gravite.Bloquant, Origine.Source, "R19 p. 1 ; R18 (Condensate recovery)", "VerificateurTests.VapeurCondensatsRetour"),
        R("VAP-ALIMENTATION", Domaine.Vapeur, "chaudière vapeur", "La chaudière vapeur est alimentée depuis la bâche par une pompe alimentaire avec son clapet.", Nature.Dessin, Gravite.Conseil, Origine.Source, "R18 (The boiler house ; The feedtank)", "BriquesTests.Vapeur"),
        R("VAP-DETENTE", Domaine.Vapeur, "poste de détente vapeur", "Un poste de détente a ses vannes, un filtre en amont et une soupape en aval.", Nature.Dessin, Gravite.Conseil, Origine.Source, "R18 (Control applications)", "BriquesTests.Vapeur"),

        // Lecture : ce que l'IA doit savoir pour remplir la fiche (une ligne par règle, donnée par domaine)
        R("LIRE-DECOMPOSER", Domaine.Commun, "lecture d'un plan", "Décompose avant de compter : production à gauche, collecteurs au milieu, départs à droite, un par ligne.", Nature.Lecture, Gravite.Conseil, Origine.DoctrineThomas, doctrine, "SavoirTests.SavoirParDomaine"),
        R("LIRE-COULEURS", Domaine.Commun, "lecture d'un plan", "Couleurs : chauffage aller rouge, retour orange ; eau glacée aller violet, retour bleu foncé ; EF vert ; ECS rose ; récupération vert.", Nature.Lecture, Gravite.Conseil, Origine.DoctrineThomas, doctrine, "SavoirTests.SavoirParDomaine"),
        R("LIRE-SYMBOLES", Domaine.Commun, "lecture d'un plan", "Pompe = cercle et triangle (pompe double = deux cercles) ; vanne = deux triangles pointe contre pointe ; V3V = trois triangles ; ballon = cuve haute ; bouteille = cuve étroite.", Nature.Lecture, Gravite.Conseil, Origine.DoctrineThomas, doctrine, "SavoirTests.SavoirParDomaine"),
        R("LIRE-COMPTER", Domaine.Commun, "lecture d'un plan", "On compte les générateurs, le découplage, chaque départ et ses émetteurs ; pas les vannes, clapets, soupapes ni vases.", Nature.Lecture, Gravite.Conseil, Origine.DoctrineThomas, doctrine, "SavoirTests.SavoirParDomaine"),
        R("LIRE-NON-DIT", Domaine.Commun, "lecture d'un plan ou d'une description", "Ce qui n'est pas écrit ou dessiné reste « non dit » ; « aucun » si c'est dit (« sans tampon », « en direct »).", Nature.Lecture, Gravite.Conseil, Origine.DoctrineThomas, "décision Thomas (19/11/2026)", "SavoirTests.SavoirParDomaine"),
        R("LIRE-CHIFFRES", Domaine.Commun, "lecture d'un plan", "Une puissance, un régime ou un volume ne se recopie que s'il est écrit ; un texte illisible va dans les remarques.", Nature.Lecture, Gravite.Conseil, Origine.DoctrineThomas, doctrine, "SavoirTests.SavoirParDomaine"),
        R("LIRE-VASE-PAS-BALLON", Domaine.Ecs, "lecture d'un plan", "Un volume écrit près d'un vase n'est pas un ballon ; un ballon ECS reçoit l'EF (vert) et sort l'ECS (rose).", Nature.Lecture, Gravite.Conseil, Origine.DoctrineThomas, doctrine, "SavoirTests.SavoirParDomaine"),
        R("LIRE-EG-BALLON", Domaine.EauGlacee, "lecture d'un plan", "Groupe froid = rectangle à ventilateurs « GF » ; un départ derrière son ballon reste UN départ avec toutes ses batteries.", Nature.Lecture, Gravite.Conseil, Origine.DoctrineThomas, doctrine, "SavoirTests.SavoirParDomaine"),
        R("LIRE-BATTERIES", Domaine.EauGlacee, "lecture d'un plan", "Batterie = carré barré : « − » froide, « + » chaude ; une CTA ou un tunnel regroupe ses batteries.", Nature.Lecture, Gravite.Conseil, Origine.DoctrineThomas, doctrine, "SavoirTests.SavoirParDomaine"),
        R("LIRE-BOIS", Domaine.Bois, "lecture d'une description", "Bûches, plaquettes et granulés sont trois types différents : écris le mot lu.", Nature.Lecture, Gravite.Conseil, Origine.DoctrineThomas, doctrine, "SavoirTests.SavoirParDomaine"),
        R("LIRE-PAC", Domaine.Pac, "lecture d'une description", "PAC avec chaudière d'appoint = deux générateurs, une PAC et une chaudière ; écris la position du tampon si elle est dite.", Nature.Lecture, Gravite.Conseil, Origine.DoctrineThomas, doctrine, "SavoirTests.SavoirParDomaine"),
        R("LIRE-VAPEUR", Domaine.Vapeur, "lecture d'une description", "Vapeur : chaudière vapeur, bâche, détente, échangeur vapeur/eau, retour des condensats (gravitaire ou relevage).", Nature.Lecture, Gravite.Conseil, Origine.DoctrineThomas, doctrine, "SavoirTests.SavoirParDomaine"),
        R("LIRE-SOUS-STATION", Domaine.SousStation, "lecture d'une description", "Sous-station = échangeur alimenté par un réseau de chaleur ; le régime primaire s'écrit à part s'il est donné.", Nature.Lecture, Gravite.Conseil, Origine.DoctrineThomas, doctrine, "SavoirTests.SavoirParDomaine"),
    ];

    /// Points à trancher par Thomas : le défaut appliqué par Virex, l'autre solution codée en option.
    public static readonly List<Divergence> aTrancher =
    [
        new("DIV-EG-BOUTEILLE", "Eau glacée : ballon par départ ou bouteille commune", "un ballon par départ (doctrine)", "fiche « decouplage »: « bouteille » → une bouteille commune", "R1 p. 46-49 ; R8 p. 12-18 ; R10"),
        new("DIV-PAC-TAMPON", "Ballon tampon de PAC : 4 piquages, sortie ou retour", "tampon 4 piquages (découplage, doctrine)", "« tampon 2 piquages » en sortie de PAC (R1 p. 55, R12) ou « tampon retour » en série sur le retour (R13)", "R1 p. 55-56 ; R12 p. 13 ; R13 p. 9 et p. 17"),
        new("DIV-POMPE-DEPART-RETOUR", "Pompe sur le départ ou sur le retour", "au départ, après la vanne 3 voies ; sur le retour pour les groupes froids", "position libre dans l'éditeur", "R1 p. 95"),
        new("DIV-POMPE-DOUBLE", "Pompe double monobloc ou deux pompes simples", "pompe double suivie d'un clapet (doctrine : clapet collé à chaque refoulement)", "« pompe_double »: « monobloc clapet intégré » → pas de clapet extérieur ; certains maîtres d'ouvrage interdisent les pompes doubles", "R24 (notice TP/TPD) ; R26 p. 10"),
        new("DIV-V3V-REPARTITION", "Vanne 3 voies en répartition", "mélange seulement (R22)", "« vanne »: « 3 voies repartition » dessinée avec un avertissement si le modèle n'est pas prévu pour", "R22 p. 7"),
        new("DIV-BALLON-2-PIQUAGES", "Ballon 2 piquages : volume en série ou découplage en dérivation", "4 piquages pour découpler (doctrine)", "« tampon 2 piquages » en série ; la topologie dit s'il est en série ou en dérivation", "R1 p. 54-57 ; R16 ; R17"),
        new("DIV-RETOUR-FROID", "Retour froid : bon pour la condensation, dangereux pour le bois", "protection retour sur bûches (bloquant) et granulés (avertissement), jamais sur condensation", "—", "R1 p. 48 et p. 93-94 ; R16 p. 14 ; R17 p. 12"),
        new("DIV-DEBIT-CONSTANT", "Débit constant : pas toujours mauvais", "pompes à vitesse variable sur les départs à vannes 2 voies", "soupape différentielle ou vanne 3 voies (débit constant)", "R1 p. 33 ; R2 p. 37-41 ; R3"),
        new("DIV-CONDENSATION-DECOUPLAGE", "Découplage derrière une chaudière à condensation", "bouteille si plusieurs départs pompés (doctrine primaire/secondaire), avec un conseil", "« decouplage »: « aucun » → pas de bouteille, retour froid à la chaudière", "R1 p. 48"),
        new("DIV-CASCADE-VASE", "Cascade : vase commun ou vase par générateur", "vase commun avec une liaison non fermable par générateur (décision Thomas)", "« vase_par_generateur »: true → un petit vase côté générateur", "décision Thomas ; R1 p. 60-71 ne traite pas ce cas"),
        new("DIV-CASCADE-VANNE-MOTORISEE", "Cascade à pompes individuelles : vanne motorisée par générateur", "arrêt de la pompe et clapet (doctrine)", "vanne 2 voies tout ou rien par générateur", "R1 p. 93"),
        new("DIV-EMETTEURS-PROVISOIRES", "Puissance des émetteurs non donnée", "valeurs provisoires annoncées (1 500 W par radiateur, 4 kW par plancher, 10 kW par batterie) pour que les débits existent", "laisser à 0 : pas de débit, ni DN, ni HMT", "décision Thomas « jamais de puissance inventée »"),
        new("DIV-COULEUR-VAPEUR", "Couleurs vapeur, condensats et solaire", "vapeur rouge sombre, condensats brun, solaire comme le chauffage", "à choisir par Thomas", "doctrine muette"),
        new("DIV-PAC-ECS", "ECS d'une PAC : depuis le tampon ou par vanne d'inversion", "charge depuis le secondaire du tampon par une pompe", "vanne d'inversion en sortie de PAC", "R12 ; R13"),
    ];

    public static Regle get(string id) => toutes.First(r => r.Id == id);
    public static IEnumerable<Regle> controles => toutes.Where(r => r.Nature == Nature.Controle);
}
