// Vérificateur de froid : trois niveaux de réponse — erreur certaine, avertissement, contrôle impossible (la donnée qui manque est dite).
// Chaque contrôle tourne dans chaque phase où il a un sens (comme « générateur isolé » en hydraulique).
namespace Virex.Core.Froid;

public sealed record ConstatFroid(string Regle, Niveau Niveau, string Organe, string Message, string Source, Phase? Phase = null, string? DonneeManquante = null);

public static class VerificateurFroid
{
    public static List<ConstatFroid> verifier(Schema s, FicheFroid? f = null)
    {
        var o = new List<ConstatFroid>();
        if (s.kind != SchemaKind.frigorifique) return o;
        void C(string regle, Niveau n, SchemaItem? it, string msg, Phase? ph = null, string? manque = null) { var r = ReglesFroid.get(regle); o.Add(new ConstatFroid(regle, n, it?.label ?? "", msg, r.Source, ph, manque)); }
        var fluide = Fluides.get(s.fluide) ?? f?.Fluide;
        var topo = new TopologieFroid(s);

        // Fluide non dit : les contrôles qui en dépendent sont impossibles (décision Thomas, 20/11/2026)
        if (fluide == null)
            C("FR-FLUIDE-DIT", Niveau.ControleImpossible, null, f?.fluideInconnu is { } fi ? $"Fluide {fi} inconnu de la table interne : contrôles liés au fluide impossibles." : "Contrôle impossible : fluide non dit.", manque: "fluide");

        // Ammoniac : aucun tronçon en cuivre
        if (fluide?.Famille == Famille.NH3)
            foreach (var p in s.pipes.Where(p => p.role != PipeRole.signal && Assistant.norm(p.materiau).Contains("cuivre")))
                C("FR-NH3-CUIVRE", Niveau.ErreurCertaine, null, $"{p.label} : tuyauterie en cuivre dans un circuit à l'ammoniac (acier).");

        // Fluide inflammable : limite de charge selon le local
        if (fluide is { Inflammable: true })
        {
            var charge = f?.chargeKg; var vol = f?.volumeLocalM3;
            if (charge == null || vol == null)
                C("FR-A2L-CHARGE", Niveau.ControleImpossible, null, $"{fluide.Nom} ({fluide.Classe}) : limite de charge non vérifiable, {(charge == null && vol == null ? "charge et volume du local" : charge == null ? "charge de fluide" : "volume du local")} non dits.", manque: charge == null ? (vol == null ? "charge, volume du local" : "charge") : "volume du local");
            else if (ReglesFroid.limitesA2L.TryGetValue(fluide.Id, out var lim))
            {
                var c = charge.Value / Math.Max(vol.Value, 0.001);
                if (c > lim.qlav) C("FR-A2L-CHARGE", Niveau.Avertissement, null, $"{fluide.Nom} : {Fmt.n(c, 3)} kg/m³ > QLAV {Fmt.n(lim.qlav, 3)} : deux mesures de sécurité (ventilation, détection avec vannes d'isolement…).");
                else if (c > lim.qlmv) C("FR-A2L-CHARGE", Niveau.Avertissement, null, $"{fluide.Nom} : {Fmt.n(c, 3)} kg/m³ > QLMV {Fmt.n(lim.qlmv, 3)} : une mesure de sécurité (ventilation, ou détection avec vannes d'isolement).");
            }
            else
                C("FR-A2L-CHARGE", Niveau.ControleImpossible, null, $"{fluide.Nom} : pas de limite de charge dans la table interne pour ce fluide ; à vérifier selon la norme en vigueur.", manque: "limite de charge du fluide");
        }

        var phases = Etats.phases(s, f);
        // Pump-down demandé : électrovanne liquide et pressostat BP qui commande le compresseur
        if (f?.pumpDown == true)
        {
            var ev = s.items.Where(i => i.kind == SymbolKind.electrovanne).ToList();
            var evLiquide = ev.Where(i => s.pipes.Any(p => (p.from == i.id || p.to == i.id) && topo.phases.TryGetValue(p.id, out var ph) && ph == PhaseFluide.LiquideHP)).ToList();
            var bp = s.items.Where(i => i.kind == SymbolKind.pressostat && s.pipes.Any(p => (p.from == i.id || p.to == i.id) && topo.phases.TryGetValue(p.id, out var ph) && !TopologieFroid.hp(ph))).ToList();
            var commande = bp.Any(pr => s.pipes.Any(p => p.role == PipeRole.signal && (p.from == pr.id || p.to == pr.id) && new[] { p.from, p.to }.Any(id => s.item(id)?.kind is { } k && (k == SymbolKind.compresseur || k == SymbolKind.regulateur))));
            if (evLiquide.Count == 0) C("FR-PUMPDOWN", Niveau.ErreurCertaine, null, "Pump-down demandé : pas d'électrovanne sur la ligne liquide.", Phase.PumpDown);
            else if (bp.Count == 0) C("FR-PUMPDOWN", Niveau.ErreurCertaine, null, "Pump-down demandé : pas de pressostat basse pression.", Phase.PumpDown);
            else if (!commande) C("FR-PUMPDOWN", Niveau.ErreurCertaine, bp[0], $"{bp[0].label} : le pressostat basse pression n'arrête pas le compresseur (aucune liaison) ; le pump-down ne s'achève pas.", Phase.PumpDown);
        }

        // Liquide emprisonné : dans chaque phase où des organes sont fermés
        var dejaVus = new HashSet<string>();
        foreach (var ph in phases.Where(p => ReglesFroid.get("FR-LIQUIDE-EMPRISONNE").Etats.Contains(p)))
            foreach (var t in topo.liquideEmprisonne(Etats.fermes(s, ph)))
            {
                var cle = string.Join(",", t.OrderBy(x => x)); if (!dejaVus.Add(cle)) continue;
                var noms = string.Join(", ", s.pipes.Where(p => t.Contains(p.id)).Select(p => p.label));
                C("FR-LIQUIDE-EMPRISONNE", Niveau.Avertissement, null, $"Liquide enfermé entre deux organes fermés en {Etats.nom(ph)} ({noms}) : pas de soupape sur ce tronçon.", ph);
            }
        return o.OrderBy(c => c.Niveau).ToList();
    }
}
