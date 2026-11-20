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
        // Détente directe : bulbe, égalisation, détendeur électronique
        SchemaItem? autre(SchemaPipe p, string id) => s.item(p.from == id ? p.to : p.from);
        IEnumerable<SchemaPipe> liaisons(string id, bool signal = false) => s.pipes.Where(p => (p.from == id || p.to == id) && (p.role == PipeRole.signal) == signal);
        bool estEvap(SchemaItem? x) => x != null && (x.kind == SymbolKind.evaporateur || x.kind == SymbolKind.evaporateurPlafonnier || x.kind == SymbolKind.evaporateurDoubleFlux);
        // Nœud de l'aspiration juste après un évaporateur : relié directement à sa sortie (aucun organe, aucun échangeur entre les deux)
        bool justeApresEvap(SchemaItem n) => n.kind == SymbolKind.noeud && liaisons(n.id).Any(p => estEvap(autre(p, n.id)) && topo.phases.TryGetValue(p.id, out var ph) && !TopologieFroid.hp(ph));
        foreach (var dt in s.items.Where(i => i.kind == SymbolKind.detendeurThermo))
        {
            var bulbe = s.pipes.Where(p => p.role == PipeRole.signal && ((p.from == dt.id && p.fromPort == 2) || (p.to == dt.id && p.toPort == 2))).Select(p => autre(p, dt.id)).FirstOrDefault();
            if (bulbe == null || !justeApresEvap(bulbe))
                C("FR-DX-BULBE", Niveau.ErreurCertaine, dt, $"{dt.label} : bulbe {(bulbe == null ? "non raccordé" : "pas sur l'aspiration juste après l'évaporateur")}.", Phase.Production);
            var eg = s.pipes.Where(p => p.role != PipeRole.signal && ((p.from == dt.id && p.fromPort == 3) || (p.to == dt.id && p.toPort == 3))).Select(p => autre(p, dt.id)).FirstOrDefault();
            if (eg != null && bulbe != null && !(eg.id != bulbe.id && liaisons(eg.id).Any(p => autre(p, eg.id)?.id == bulbe.id)))
                C("FR-DX-EGALISATION", Niveau.ErreurCertaine, dt, $"{dt.label} : égalisation externe pas raccordée juste après le bulbe.", Phase.Production);
        }
        foreach (var de in s.items.Where(i => i.kind == SymbolKind.detendeurElec))
        {
            var amont = liaisons(de.id).Where(p => (p.to == de.id && p.toPort == 0) || (p.from == de.id && p.fromPort == 0)).Select(p => autre(p, de.id)).FirstOrDefault();
            if (amont?.kind != SymbolKind.filtre && amont?.kind != SymbolKind.deshydrateur)
                C("FR-EEV-FILTRE-CAPTEURS", Niveau.Avertissement, de, $"{de.label} : pas de filtre mécanique juste en amont.", Phase.Production);
            // capteurs : sur la sortie de l'évaporateur qu'il alimente, avant la première vanne
            var evap = s.items.FirstOrDefault(i => estEvap(i) && liaisons(i.id).Any(p => p.role == PipeRole.liquide && autre(p, i.id)?.id == de.id));
            if (evap != null)
            {
                var vus = new HashSet<string> { evap.id }; var file = new Queue<SchemaItem>(liaisons(evap.id).Where(p => p.role == PipeRole.aspiration).Select(p => autre(p, evap.id)!).Where(x => x != null));
                bool temp = false, pres = false;
                while (file.Count > 0)
                {
                    var x = file.Dequeue(); if (!vus.Add(x.id)) continue;
                    if (x.kind == SymbolKind.sonde) temp = true;
                    if (x.kind == SymbolKind.sondePression) pres = true;
                    if (x.kind != SymbolKind.noeud) continue;   // on s'arrête à la première vanne ou au premier organe
                    foreach (var p in liaisons(x.id)) if (autre(p, x.id) is { } y && !vus.Contains(y.id)) file.Enqueue(y);
                }
                if (!temp || !pres) C("FR-EEV-FILTRE-CAPTEURS", Niveau.Avertissement, de, $"{de.label} : capteur{(!temp && !pres ? "s de température et de pression" : !temp ? " de température" : " de pression")} absent{(!temp && !pres ? "s" : "")} juste après l'évaporateur.", Phase.Production);
            }
        }

        // Chambres froides : sondes, chambre négative, alarme personne enfermée
        bool dans(SchemaItem it, SchemaItem cadre) { var e = SchemaGeo.extent(cadre); return Math.Abs(it.x - cadre.x) < e.width && Math.Abs(it.y - cadre.y) < e.height; }
        foreach (var enc in s.items.Where(i => i.kind == SymbolKind.enceinte))
        {
            var evs = s.items.Where(i => estEvap(i) && dans(i, enc)).ToList();
            var sondes = s.items.Where(i => i.kind == SymbolKind.sonde && dans(i, enc)).ToList();
            bool contre(SchemaItem so, SchemaItem ev) => Math.Abs(so.x - ev.x) < SchemaGeo.extent(ev).width + 24 && Math.Abs(so.y - ev.y) < SchemaGeo.extent(ev).height + 4;
            foreach (var ev in evs)
                if (!sondes.Any(so => contre(so, ev)))
                    C("FR-CH-SONDES", Niveau.Avertissement, ev, $"{enc.label} : {ev.label} sans sonde de dégivrage dans l'évaporateur.", Phase.DegivrageChauffe);
            if (evs.Count > 0 && !sondes.Any(so => !evs.Any(ev => contre(so, ev))))
                C("FR-CH-SONDES", Niveau.Avertissement, enc, $"{enc.label} : pas de sonde d'ambiance dans le volume de la chambre (sonde de dégivrage et sonde d'ambiance inversées ou absente).", Phase.Production);
            if (Assistant.norm(enc.label).Contains("negative"))
            {
                var se = s.items.FirstOrDefault(i => i.kind == SymbolKind.soupapeEquilibrage && Math.Abs(i.x - enc.x) <= SchemaGeo.extent(enc).width + 12 && Math.Abs(i.y - enc.y) <= SchemaGeo.extent(enc).height + 12);
                var chauffee = se != null && s.items.Any(r => r.kind == SymbolKind.resistance && Math.Abs(r.x - se.x) < 40 && Math.Abs(r.y - se.y) < 40);
                var sol = s.items.Any(r => r.kind == SymbolKind.rechauffageSol && Math.Abs(r.y - (enc.y - SchemaGeo.extent(enc).height)) < 30 && Math.Abs(r.x - enc.x) < SchemaGeo.extent(enc).width + 60);
                if (se == null || !chauffee) C("FR-NEG-EQUILIBRAGE-SOL", Niveau.Avertissement, enc, $"{enc.label} : {(se == null ? "pas de soupape d'équilibrage de pression" : "soupape d'équilibrage non chauffée")}.");
                if (!sol) C("FR-NEG-EQUILIBRAGE-SOL", Niveau.Avertissement, enc, $"{enc.label} : pas de réchauffage du sol.");
            }
            if (!Assistant.norm(enc.label).StartsWith("meuble") && !s.items.Any(i => i.kind == SymbolKind.alarmePersonne && dans(i, enc)))
                C("FR-ALARME-PERSONNE", Niveau.Avertissement, enc, $"{enc.label} : pas d'alarme « personne enfermée » (seuil de taille et de température à vérifier).");
        }
        // Huile : tout séparateur renvoie son huile ; séparateur obligatoire en noyé à flotteur, en biétagé et en cascade
        foreach (var sep in s.items.Where(i => i.kind == SymbolKind.separateurHuile))
            if (!s.pipes.Any(p => p.role == PipeRole.huile && ((p.from == sep.id && p.fromPort == 2) || (p.to == sep.id && p.toPort == 2))))
                C("FR-HUILE-RETOUR", Niveau.ErreurCertaine, sep, $"{sep.label} : l'huile séparée ne retourne pas aux compresseurs (pas de ligne d'huile).");
        if (f?.architecture is Architecture.noyeThermosiphon or Architecture.cascade && !s.items.Any(i => i.kind == SymbolKind.separateurHuile))
            C("FR-HUILE-SEPARATEUR-OBLIGATOIRE", Niveau.ErreurCertaine, null, $"Installation {(f.architecture == Architecture.cascade ? "en cascade" : "noyée")} sans séparateur d'huile.");
        return o.OrderBy(c => c.Niveau).ToList();
    }
}
