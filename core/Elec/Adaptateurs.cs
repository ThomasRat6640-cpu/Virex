// Passerelles vers le vérificateur : l'unifilaire (Elec), le tableau réalisé (Tableau) et le câblage de chaufferie (Cablage)
// sont traduits en une même Installation, vérifiée par les mêmes règles. Rien n'est inventé : ce qui n'est pas connu reste vide.
namespace Virex.Core.Electrique;

public static class Adaptateurs
{
    /// Unifilaire proposé par Virex. L'AGCP différentiel 500 mA type S est le choix que Virex dessine (proposition, pas un relevé).
    public static Installation depuis(ElecTableau t, ElecResultats r) => new()
    {
        tri = r.tri, abonnement = t.abonnement,
        agcp = new Agcp { calibre = r.branchement, sensibilite = 500, type = "S", sectionAlim = t.sectionAlim, longueurAlim = t.longueurAlim },
        neuf = t.neuf, paratonnerre = t.paratonnerre, ligneAerienne = t.ligneAerienne, nk = t.nk, aq2 = t.aq2, securitePersonnes = t.securitePersonnes,
        parafoudre = r.parafoudre,
        modules = r.modules, modulesCoffret = r.rangees * Elec.modulesParRangee,
        ddrs = r.groupes.Select(g => new Ddr { repere = g.repere, calibre = g.calibre, sensibilite = 30, type = g.type }).ToList(),
        circuits = r.groupes.SelectMany(g => g.lignes.Select(l => new Circuit
        {
            repere = l.repere, usage = Normes.usageDe(l.type.id), application = Elec.nom(l), pieces = l.circuit.pieces,
            puissance = l.circuit.puissance > 0 ? l.circuit.puissance : null, plaque = l.circuit.plaque, tri = l.circuit.tri,
            calibre = l.calibre, section = l.section, courbe = l.courbe, ddr = g.repere, variateur = l.circuit.variateur,
            mode = l.type.id == "ve" ? "3" : "", rdcdd = l.circuit.rdcdd ? true : null,
            prises = l.type.id == "prises" ? l.circuit.prises : null, aCalculer = l.aCalculer,
        })).ToList(),
    };

    /// Tableau relevé tel que posé : les différentiels et disjoncteurs différentiels sont les DDR, chaque disjoncteur un circuit.
    public static Installation depuis(TableauReel t, TableauResultats r)
    {
        static double Num(string s) => double.TryParse(s.Replace(',', '.').Replace("mm²", "").Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0;
        var x = new Installation { releve = true, tri = t.tri, modules = r.modules, modulesCoffret = r.rangees * Math.Max(1, t.modulesParRangee) };
        foreach (var d in r.departs.Where(d => d.famille.differentiel))
            x.ddrs.Add(new Ddr { repere = d.appareil.repere, calibre = d.appareil.calibre, sensibilite = d.appareil.sensibilite, type = d.appareil.typeDiff });
        foreach (var d in r.departs.Where(d => d.famille.id is "disjoncteur" or "disjDiff"))
            x.circuits.Add(new Circuit
            {
                repere = d.appareil.repere, usage = Normes.usageDuTexte(d.appareil.circuit), application = d.appareil.circuit, pieces = d.appareil.circuit,
                calibre = d.appareil.calibre, section = Num(d.appareil.section), courbe = d.appareil.courbe, ddr = d.protectionDiff?.repere ?? "",
                tri = d.appareil.poles is "3P" or "3P+N" or "4P",
            });
        if (r.departs.Any(d => d.famille.id == "parafoudre")) x.parafoudre = "?";
        return x;
    }

    /// Chaufferie : hors du domaine vérifié (logement seul).
    public static Installation depuis(CablageInstallation _) => new() { local = Local.Chaufferie };
}
