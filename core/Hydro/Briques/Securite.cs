// Briques de sécurité : soupape, vase (volume calculé ou « à calculer »), remplissage avec disconnecteur complet, câblage des thermostats.
using System.Text.Json.Nodes;
using static Virex.Core.PidGen;
using static Virex.Core.PidGen.SchemaGenerator;

namespace Virex.Core.Hydro;

public static partial class Briques
{
    /// Mention ajoutée à un tarage ou un réglage usuel (règle REGLAGE-PAR-DEFAUT).
    public const string defaut = "défaut, à vérifier";
    public static Org soupape(string tarage) => new Org.pique(SymbolKind.soupape, $"{tarage} · {defaut}");

    /// Volume du vase : calculateur « Vase d'expansion » du cœur quand le volume d'eau est connu, sinon « à calculer » (règle VASE-VOLUME-CALCULE).
    public static string volumeVase(double volumeEauL, double tmax, double tarage = 3)
    {
        if (volumeEauL <= 0) return "volume à calculer";
        var c = Catalog.calculator("chauf.vase-expansion");
        if (c == null) return "volume à calculer";
        var v = new Dictionary<string, Value> { ["modeV"] = Value.text("saisi"), ["v"] = Value.number(volumeEauL), ["tmax"] = Value.number(Math.Max(tmax, 20)), ["psv"] = Value.number(tarage) };
        var r = c.compute(new Inputs(v, c.fields));
        var k = r.keyResults.FirstOrDefault();
        return r.error == null && k != null ? $"{k.value} L (calculé, {Fmt.n(volumeEauL, 0)} L d'eau)" : "volume à calculer";
    }

    /// Remplissage : eau froide, vanne, filtre, disconnecteur, vanne de remplissage, jusqu'au té du vase (règles REMPLISSAGE-DISCONNECTEUR, DISCONNECTEUR-ENSEMBLE).
    public static void remplissage(B b, UUID te, double y)
    {
        if (b.s.item(te) is not { } nv) return;
        const double pas = 42;
        var x0 = nv.x - 5 * pas - 20;
        var ef = b.put(SymbolKind.eauFroide, x0, y, label: "EF");
        var (fr, _, _) = b.chaine(new Ref(ef, 0), x0 + 20, y, Dir.droite, [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.filtre), new Org.o(SymbolKind.disconnecteur), new Org.o(SymbolKind.vanneNF, "Remplissage")], PipeRole.ef, pas: pas);
        // Arrivée verticale sous le té : la ligne de remplissage ne longe aucun autre tuyau
        if (Math.Abs(y - nv.y) > 1) { var nc = b.noeud(nv.x, y); b.link(fr, new Ref(nc, 0), PipeRole.ef); b.link(new Ref(nc, 0), new Ref(te, 0), PipeRole.ef); }
        else b.link(fr, new Ref(te, 0), PipeRole.ef);
    }

    /// Thermostat de sécurité du plancher : relié à la pompe de son circuit (ou à la pompe principale), qu'il coupe (règle PLANCHER-SECURITE-TEMPERATURE).
    public static void cablerAquastats(B b)
    {
        var t = new Topologie(b.s);
        foreach (var aq in b.s.items.Where(i => i.kind == SymbolKind.aquastat).ToList())
        {
            if (t.relies(aq).Any(Topologie.estPompe)) continue;
            var pompes = t.atteints(aq, [0], x => Topologie.fonction(x) != Fonction.Decouplage && !Topologie.estGenerateur(x) && Topologie.fonction(x) != Fonction.Emission && x.kind != SymbolKind.vanne3V)
                .Where(Topologie.estPompe).ToList();
            var p = pompes.FirstOrDefault() ?? b.s.items.FirstOrDefault(Topologie.estPompe);
            if (p == null) continue;
            var q = b.port(new Ref(aq.id, 1));
            b.link(new Ref(aq.id, 1), new Ref(p.id, 2), PipeRole.signal, bend: q.x + 14);
            if (!aq.info.Contains("réarmement")) aq.info = (aq.info == "" ? "" : aq.info + ", ") + "réarmement manuel, coupe la pompe";
        }
    }

    /// Vase commun d'une production en parallèle : une conduite d'expansion, qu'aucune vanne ne coupe, relie chaque générateur (côté générateur
    /// de ses vannes) au vase, posé à gauche sous le générateur le plus bas avec sa vanne condamnée et sa purge (décision Thomas, R1 p. 61).
    public static UUID vaseCommun(B b, List<UUID> tes, string info, PipeRole role, UUID? retourInstallation = null, bool dessus = false)
    {
        var tri = tes.Select(id => b.s.item(id)!).OrderByDescending(i => i.y).ToList();
        for (int i = 0; i < tri.Count - 1; i++) expansion(b, tri[i].id, tri[i + 1].id, role);
        UUID nv;
        if (dessus)
        {
            // Au-dessus du générateur le plus haut, vase vers le haut : rien ne passe sur les générateurs
            var haut = tri[0]; var (xe, y0) = (haut.x, haut.y + 130);   // au-dessus de la ligne aller des générateurs
            nv = b.noeud(xe, y0); expansion(b, haut.id, nv, role);
            var vc = b.put(SymbolKind.vanne, xe, y0 + 30, rot: 90, info: "condamnée (cadenas)"); b.link(new Ref(nv, 0), new Ref(vc, 0), role);
            var m = b.noeud(xe, y0 + 54); b.link(new Ref(vc, 1), new Ref(m, 0), role);
            var pg = b.put(SymbolKind.vanneNF, xe + 30, y0 + 54, label: "Purge VE", info: "contrôle du gonflage"); b.link(new Ref(m, 0), new Ref(pg, 0), role);
            var ve = b.put(SymbolKind.vase, xe, y0 + 88, info: info); b.link(new Ref(m, 0), new Ref(ve, 0), role);
        }
        else
        {
            var bas = tri[^1];
            var y0 = bas.y - 60; var xe = bas.x;
            nv = b.noeud(xe, y0); expansion(b, bas.id, nv, role);
            var vc = b.put(SymbolKind.vanne, xe - 30, y0, rot: 180, info: "condamnée (cadenas)"); b.link(new Ref(nv, 0), new Ref(vc, 0), role);
            var m = b.noeud(xe - 54, y0); b.link(new Ref(vc, 1), new Ref(m, 0), role);
            var pg = b.put(SymbolKind.vanneNF, xe - 54, y0 - 30, rot: 270, label: "Purge VE", info: "contrôle du gonflage"); b.link(new Ref(m, 0), new Ref(pg, 0), role);
            var ve = b.put(SymbolKind.vase, xe - 88, y0, rot: 90, info: info); b.link(new Ref(m, 0), new Ref(ve, 0), role);
        }
        // Le vase commun est aussi piqué sur le retour côté installation (De Dietrich MCA p. 28 §6.7)
        if (retourInstallation is { } ri) expansion(b, nv, ri, role);
        b.piquageVase = nv;
        return nv;
    }
    /// Conduite d'expansion : sans débit (longue dans le calcul pour qu'aucun chemin ne la prenne), ignorée comme branche du circuit.
    public static void expansion(B b, UUID a, UUID z, PipeRole role)
    {
        var id = b.link(new Ref(a, 0), new Ref(z, 0), role);
        var p = b.s.pipes.First(x => x.id == id);
        p.label = "Expansion"; p.longueur = 30; p.indice = false;
    }

    /// Ajoute une phrase sur une pompe (vitesse variable, double…), sans doublon.
    public static void info(SchemaItem it, string texte) { if (!it.info.Contains(texte)) it.info = it.info == "" ? texte : it.info + ", " + texte; }
}
