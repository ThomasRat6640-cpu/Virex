// Chaque règle de contrôle a deux tests : un schéma correct où elle ne dit rien, un schéma faux où elle se déclenche.
using Virex.Core;
using Virex.Core.Hydro;
using Xunit;
using static Outils;

public class VerificateurTests
{
    static void Correct(string fiche, string regle) => Assert.False(A(S(fiche), regle), $"{regle} se déclenche sur un schéma correct");
    static void Faux(string piege, string regle) => Assert.True(A(Piege(piege), regle), $"{regle} ne voit pas le piège « {piege} »");

    [Fact] public void BoucleFermee() { Correct(Simple, "BOUCLE-FERMEE"); Faux("raccord de radiateur libre", "BOUCLE-FERMEE"); }
    [Fact] public void ConduiteApresDernierPiquage() { Correct(Simple, "CONDUITE-APRES-DERNIER-PIQUAGE"); Faux("conduite après le dernier piquage", "CONDUITE-APRES-DERNIER-PIQUAGE"); }
    [Fact] public void PompeClapetRefoulement()
    {
        Correct(Simple, "POMPE-CLAPET-REFOULEMENT"); Faux("clapet absent au refoulement", "POMPE-CLAPET-REFOULEMENT");
        // Pompe double monobloc à clapet intégré : pas de clapet extérieur exigé
        var s = S("""{"generateurs":[{"type":"chaudiere gaz","kW":24,"pompe_double":"monobloc clapet integre"}],"decouplage":"aucun","circuits":[{"emetteur":"radiateur","nombre":3}]}""");
        Assert.Contains(s.items, i => i.kind == SymbolKind.pompeDouble && i.info.Contains("clapet intégré"));
        Assert.False(A(s, "POMPE-CLAPET-REFOULEMENT"));
    }
    [Fact] public void IsolementEquipement() { Correct(Plancher, "ISOLEMENT-EQUIPEMENT"); Correct(Tampon, "ISOLEMENT-EQUIPEMENT"); Faux("plancher sans vanne au retour", "ISOLEMENT-EQUIPEMENT"); }
    [Fact] public void SoupapePresente() { Correct(FicheCascade, "SECU-SOUPAPE-PRESENTE"); Faux("générateur sans soupape", "SECU-SOUPAPE-PRESENTE"); }
    [Fact] public void SoupapeSansIsolement()
    {
        Correct(Simple, "SECU-SOUPAPE-SANS-ISOLEMENT"); Correct(Froid, "SECU-SOUPAPE-SANS-ISOLEMENT");
        Faux("vanne entre la chaudière et sa soupape", "SECU-SOUPAPE-SANS-ISOLEMENT");
        Faux("vanne entre le groupe froid et sa soupape", "SECU-SOUPAPE-SANS-ISOLEMENT");
    }
    [Fact] public void VasePresent() { Correct(Simple, "SECU-VASE-PRESENT"); Faux("circuit fermé sans vase", "SECU-VASE-PRESENT"); }
    [Fact] public void VaseIsolement()
    {
        Correct(Simple, "SECU-VASE-ISOLEMENT"); Correct(FicheCascade, "SECU-VASE-ISOLEMENT"); Correct(Froid, "SECU-VASE-ISOLEMENT");
        Faux("vanne du vase non condamnée", "SECU-VASE-ISOLEMENT"); Faux("cascade sans conduite d'expansion", "SECU-VASE-ISOLEMENT");
    }
    [Fact] public void VasePurgeControle()
    {
        Correct(Simple, "VASE-PURGE-CONTROLE");
        var s = S(Simple); Supprimer(s, s.items.First(i => i.label == "Purge VE"));
        Assert.True(A(s, "VASE-PURGE-CONTROLE"));
    }
    [Fact] public void RemplissageDisconnecteur() { Correct(Simple, "REMPLISSAGE-DISCONNECTEUR"); Faux("eau froide sans disconnecteur", "REMPLISSAGE-DISCONNECTEUR"); }
    [Fact] public void DisconnecteurEnsemble() { Correct(Simple, "DISCONNECTEUR-ENSEMBLE"); Faux("disconnecteur sans filtre", "DISCONNECTEUR-ENSEMBLE"); }
    [Fact] public void PurgeurEtVidange()
    {
        Correct(Simple, "PURGEUR-ET-VIDANGE");
        var s = S(Simple); foreach (var p in s.items.Where(i => i.kind == SymbolKind.purgeur).ToList()) Supprimer(s, p);
        Assert.True(A(s, "PURGEUR-ET-VIDANGE"));
    }
    [Fact] public void PompesEnSerie() { Correct(Bouteille, "DECOUPLAGE-POMPES-SERIE"); Faux("pompes en série sans découplage", "DECOUPLAGE-POMPES-SERIE"); }
    [Fact] public void DebitProduction() { Correct(PacDirect, "DECOUPLAGE-DEBIT-PRODUCTION"); Faux("PAC en direct sans soupape différentielle", "DECOUPLAGE-DEBIT-PRODUCTION"); }
    [Fact] public void DecouplageCondensation()
    {
        Assert.True(A(S(Condensation), "DECOUPLAGE-CONDENSATION"));
        Assert.False(A(S(Condensation.Replace("\"circuits\"", "\"decouplage\":\"aucun\",\"circuits\"")), "DECOUPLAGE-CONDENSATION"));
    }
    [Fact]
    public void DecouplageDebitPrimaire()
    {
        var s = S(Bouteille);
        Assert.False(A(s, "DECOUPLAGE-DEBIT-PRIMAIRE"));
        var t = new Topologie(s);
        var debit = PidCalc.SchemaCalc.compute(s).pompes.GroupBy(p => p.pompe.id).ToDictionary(g => g.Key, g => g.Sum(x => x.debit));
        var ok = Verificateur.debitsDecouplage(s, t, debit).Single();
        Assert.True(ok.primaire > ok.secondaire);
        // Primaire réduit de moitié : il ne couvre plus les secondaires (retour inverse)
        var prim = s.items.First(i => i.label == "P prim").id;
        debit[prim] /= 2;
        var faux = Verificateur.debitsDecouplage(s, t, debit).Single();
        Assert.True(faux.primaire < faux.secondaire);
    }
    [Fact] public void V3VPorts() { Correct(Plancher, "V3V-PORTS"); Faux("vanne 3 voies aux voies inversées", "V3V-PORTS"); }
    [Fact] public void V3VRepartition() { Correct(Plancher, "V3V-PAS-EN-REPARTITION"); Faux("vanne 3 voies de mélange en répartition", "V3V-PAS-EN-REPARTITION"); }
    [Fact] public void DebitVariableSansProtection() { Correct(Bouteille, "DEBIT-VARIABLE-SANS-PROTECTION"); Correct(Simple, "DEBIT-VARIABLE-SANS-PROTECTION"); Faux("pompe fixe contre des robinets thermostatiques", "DEBIT-VARIABLE-SANS-PROTECTION"); }
    [Fact] public void PlancherSecurite() { Correct(Plancher, "PLANCHER-SECURITE-TEMPERATURE"); Faux("thermostat de plancher non câblé", "PLANCHER-SECURITE-TEMPERATURE"); Faux("plancher sans thermostat de sécurité", "PLANCHER-SECURITE-TEMPERATURE"); }
    [Fact] public void EcsGroupeSecurite() { Correct(Simple, "ECS-GROUPE-SECURITE"); Faux("ballon ECS sans groupe de sécurité", "ECS-GROUPE-SECURITE"); }
    [Fact] public void BoisProtectionRetour() { Correct(Buches, "BOIS-PROTECTION-RETOUR"); Faux("bûches sans protection retour", "BOIS-PROTECTION-RETOUR"); }
    [Fact] public void GranulesProtectionRetour() { Correct(Granules, "GRANULES-PROTECTION-RETOUR"); Faux("granulés sans protection retour", "GRANULES-PROTECTION-RETOUR"); }
    [Fact] public void BoisDechargeThermique() { Correct(Buches, "BOIS-DECHARGE-THERMIQUE"); Faux("bûches sans décharge thermique", "BOIS-DECHARGE-THERMIQUE"); }
    [Fact] public void SousStationRegulation() { Correct(FicheSousStation, "SST-REGULATION-PRIMAIRE"); Faux("sous-station sans régulation primaire", "SST-REGULATION-PRIMAIRE"); }
    [Fact] public void VapeurPurgeLigne() { Correct(FicheVapeur, "VAP-PURGE-LIGNE"); Faux("collecteur vapeur sans purgeur", "VAP-PURGE-LIGNE"); }
    [Fact] public void VapeurEchangeurPurgeur() { Correct(FicheVapeur, "VAP-ECHANGEUR-PURGEUR"); Faux("échangeur vapeur sans purgeur", "VAP-ECHANGEUR-PURGEUR"); }
    [Fact] public void EchangeurSecondaireBoucle() { Correct(FicheVapeur, "ECH-SECONDAIRE-BOUCLE"); Correct(FicheSousStation, "ECH-SECONDAIRE-BOUCLE"); Faux("secondaire d'échangeur vapeur sans pompe", "ECH-SECONDAIRE-BOUCLE"); Faux("secondaire d'échangeur vapeur ouvert", "ECH-SECONDAIRE-BOUCLE"); }
    [Fact] public void VapeurCondensatsRetour() { Correct(FicheVapeur, "VAP-CONDENSATS-RETOUR"); Faux("condensats qui ne reviennent pas", "VAP-CONDENSATS-RETOUR"); }

    [Fact] public void VaseSupplementaire() { Correct(Simple, "SECU-VASE-ISOLEMENT"); Faux("générateur qui charge seul le ballon sans vase", "SECU-VASE-ISOLEMENT"); }
    [Fact] public void VaseEchangeur() { Correct(FicheVapeur, "SECU-VASE-ECHANGEUR"); Correct(FicheSousStation, "SECU-VASE-ECHANGEUR"); Faux("échangeur vapeur sans vase au secondaire", "SECU-VASE-ECHANGEUR"); }
    [Fact] public void EtatsVannes()
    {
        Correct(Simple, "SECU-ETATS-VANNES"); Correct(FicheCascade, "SECU-ETATS-VANNES"); Correct(Froid, "SECU-ETATS-VANNES");
        var v = V(Piege("clapet inversé entre la chaudière et son vase")).Where(c => c.Regle == "SECU-ETATS-VANNES").ToList();
        // Arrêté, ses vannes ouvertes : l'expansion passe par le reste de la boucle. Isolé : le clapet inversé le coupe de son vase.
        Assert.DoesNotContain(v, c => c.Message.Contains("arrêté")); Assert.Contains(v, c => c.Message.Contains("isolé"));
        // Une cascade sans conduite d'expansion : chaque générateur isolé perd son expansion
        Assert.Contains(V(Piege("cascade sans conduite d'expansion")), c => c.Regle == "SECU-ETATS-VANNES" && c.Message.Contains("isolé"));
    }
    [Fact] public void PuissanceACalculer() { Correct(Simple, "PUISSANCE-A-CALCULER"); Faux("émetteurs sans puissance", "PUISSANCE-A-CALCULER"); }

    [Fact] public void GranulesDecharge()
    {
        // Granulés : avertissement (l'appareil coupe vite sa combustion) ; bûches : la décharge est dessinée, rien à dire
        Assert.Contains(V(S(Granules)), c => c.Regle == "GRANULES-DECHARGE-THERMIQUE" && c.Gravite == Gravite.Avertissement);
        Correct(Buches, "GRANULES-DECHARGE-THERMIQUE"); Correct(Buches, "BOIS-DECHARGE-THERMIQUE");
    }
    [Fact] public void SocolProscrits()
    {
        foreach (var (piege, regle) in new[] { ("eau froide arrivant hors du piquage bas", "SOL-EF-ENTREE"), ("bouclage revenant dans le stockage solaire", "SOL-BOUCLAGE-BALLON-SOLAIRE"),
                                               ("solaire en haut du ballon, appoint en bas", "SOL-APPOINT-AU-DESSUS"), ("solaire et appoint sur le même circuit", "SOL-APPOINT-EAU-MORTE") })
        { Correct(SolaireChaudiere, regle); Correct(ChauffeEauBouclage, regle); Faux(piege, regle); }
    }

    /// L'ancienne signature reste : liste de textes, vide sur un schéma juste.
    [Fact]
    public void AncienneSignatureGardee()
    {
        Assert.Empty(PidGen.SchemaGenerator.controler(S(Bouteille)));
        Assert.Contains(PidGen.SchemaGenerator.controler(Piege("clapet absent au refoulement")), m => m.Contains("clapet"));
        // Les constats sont triés : bloquants d'abord, et chacun porte sa source
        var v = V(Piege("générateur sans soupape"));
        Assert.Equal(Gravite.Bloquant, v[0].Gravite);
        Assert.All(v, c => Assert.False(string.IsNullOrWhiteSpace(c.Source)));
    }
}
