// Briques d'eau chaude sanitaire : raccordement sanitaire du ballon (groupe de sécurité, réducteur, vannes, mitigeur), bouclage, finitions des pompes.
using static Virex.Core.PidGen;
using static Virex.Core.PidGen.SchemaGenerator;

namespace Virex.Core.Hydro;

public static partial class Briques
{
    /// Sanitaire du ballon : eau froide par vanne, réducteur et groupe de sécurité (R14 p. 21) ; sortie ECS par une vanne puis le mitigeur ;
    /// bouclage en option (pompe, clapet, vanne d'équilibrage, vannes, retour au ballon par son piquage de bouclage, R3 p. 44-49).
    public static void sanitaire(B b, UUID bal, double bx, Comprehension c, bool bouclage)
    {
        var pEF = b.port(new Ref(bal, 3));
        var pECS = b.port(new Ref(bal, 2));
        var ef = b.put(SymbolKind.eauFroide, bx + 290, pEF.y, rot: 180, label: "EF réseau");
        var (fin, _, _) = b.chaine(new Ref(ef, 0), bx + 270, pEF.y, Dir.gauche, bouclage ? [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.detendeurPression, "RP 3 bar")] : [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.detendeurPression, "RP 3 bar"), new Org.pique(SymbolKind.manometre)], PipeRole.ef, pas: 30);
        foreach (var rp in b.s.items.Where(i => i.label == "RP 3 bar")) rp.info = defaut;
        var nMit = b.noeud(bx + 140, pEF.y);
        b.link(fin, new Ref(nMit, 0), PipeRole.ef);
        var gs = b.put(SymbolKind.groupeSecu, bx + 84, pEF.y, rot: 180, label: "GS 7 bar");
        b.link(new Ref(nMit, 0), new Ref(gs, 0), PipeRole.ef);
        b.link(new Ref(gs, 1), new Ref(bal, 3), PipeRole.ef);
        var vs = b.put(SymbolKind.vanne, bx + 62, pECS.y);
        b.link(new Ref(bal, 2), new Ref(vs, 0), PipeRole.ecs);
        var mt = b.put(SymbolKind.mitigeur, bx + 140, pECS.y + 50, label: "Mitigeur", info: $"50 °C · {defaut}");
        b.link(new Ref(vs, 1), new Ref(mt, 0), PipeRole.ecs);
        b.link(new Ref(nMit, 0), new Ref(mt, 2), PipeRole.ef);
        var pu = b.put(SymbolKind.puisage, bx + (bouclage ? 340 : 230), pECS.y + 50, label: "Vers les points de puisage");
        if (bouclage)
        {
            var nP = b.noeud(bx + 300, pECS.y + 50);
            b.link(new Ref(mt, 1), new Ref(nP, 0), PipeRole.ecs);
            b.link(new Ref(nP, 0), new Ref(pu, 0), PipeRole.ecs);
            var yB = b.port(new Ref(bal, 7)).y;
            var q = b.noeud(bx + 300, yB); b.link(new Ref(nP, 0), new Ref(q, 0), PipeRole.ecs);
            var v1 = b.put(SymbolKind.vanne, bx + 276, yB, rot: 180); b.link(new Ref(q, 0), new Ref(v1, 0), PipeRole.ecs);
            var ta = b.put(SymbolKind.vanneTA, bx + 244, yB, rot: 180, label: "TA bouclage"); b.link(new Ref(v1, 1), new Ref(ta, 0), PipeRole.ecs);
            var pb = b.put(SymbolKind.pompe, bx + 212, yB, rot: 180, label: "P bouclage"); b.link(new Ref(ta, 1), new Ref(pb, 0), PipeRole.ecs);
            var cl = b.put(SymbolKind.clapet, bx + 180, yB, rot: 180); b.link(new Ref(pb, 1), new Ref(cl, 0), PipeRole.ecs);
            var v2 = b.put(SymbolKind.vanne, bx + 44, yB, rot: 180); b.link(new Ref(cl, 1), new Ref(v2, 0), PipeRole.ecs);
            b.link(new Ref(v2, 1), new Ref(bal, 7), PipeRole.ecs);
            b.s.item(pb)!.info = "débit de bouclage à calculer";
        }
        else b.link(new Ref(mt, 1), new Ref(pu, 0), PipeRole.ecs);
        var sb = b.put(SymbolKind.sonde, bx + 24 + 16, b.port(new Ref(bal, 6)).y, rot: 270, label: "S ballon");
        b.link(new Ref(bal, 6), new Ref(sb, 0), PipeRole.ecs);
    }

    /// Pompes : vitesse variable quand des vannes 2 voies ou des robinets thermostatiques font varier le débit et qu'aucun bipasse ne reste ouvert
    /// (R1 p. 33, R16 p. 16) ; pompe double : une en secours, ou monobloc à clapet intégré quand aucun clapet ne la suit.
    public static void finirPompes(B b)
    {
        var t = new Topologie(b.s);
        foreach (var p in b.s.items.Where(Topologie.estPompe))
        {
            if (p.kind == SymbolKind.pompeDouble)
                info(p, t.liaisons(p, 1).Any(l => l.vers.kind == SymbolKind.clapet) ? "une en secours" : "monobloc, clapet intégré");
            if (Topologie.vitesseVariable(p) || t.liaisons(p, 0).Count == 0 || t.liaisons(p, 1).Count == 0) continue;
            if (!Verificateur.boucleePermanente(t, p)) info(p, "vitesse variable (Δp constant)");
        }
    }
}
