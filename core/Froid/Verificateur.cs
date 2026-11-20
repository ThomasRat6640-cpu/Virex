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
        {
            var cu = s.pipes.Where(p => p.role != PipeRole.signal && Assistant.norm(p.materiau).Contains("cuivre")).Select(p => p.label).ToList();
            if (cu.Count > 0) C("FR-NH3-CUIVRE", Niveau.ErreurCertaine, null, $"{cu.Count} tronçon{(cu.Count > 1 ? "s" : "")} en cuivre dans un circuit à l'ammoniac ({string.Join(", ", cu.Take(6))}{(cu.Count > 6 ? "…" : "")}) : acier.");
        }

        // Fluide inflammable : limite de charge selon le local
        if (fluide is { Inflammable: true } && fluide.Famille != Famille.NH3)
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

        // Ammoniac : purge, détection, ventilation, arrêt d'urgence, régime ICPE (arrêtés du 16/07/1997 et du 19/11/2009, rubrique 4735)
        if (fluide?.Famille == Famille.NH3)
        {
            foreach (var pot in s.items.Where(i => i.kind == SymbolKind.potPurge))
            {
                var vus = new HashSet<string> { pot.id }; var file = new Queue<string>([pot.id]); int vannes = 0; bool contrepoids = false, captage = false;
                while (file.Count > 0)
                {
                    var id = file.Dequeue();
                    foreach (var p in s.pipes.Where(p => p.from == id || p.to == id))
                    {
                        var voisin = p.from == id ? p.to : p.from;
                        if (!vus.Add(voisin)) continue;
                        var it = s.items.FirstOrDefault(i => i.id == voisin); if (it == null) continue;
                        if (it.kind == SymbolKind.vanne || it.kind == SymbolKind.vanneNF) { vannes++; if (it.kind == SymbolKind.vanneNF || Assistant.norm(it.info ?? "").Contains("contrepoids")) contrepoids = true; file.Enqueue(voisin); }
                        else if (it.kind == SymbolKind.egout) captage = true;
                        else if (it.kind == SymbolKind.noeud) file.Enqueue(voisin);
                    }
                }
                if (vannes < 2 || !contrepoids || !captage)
                    C("FR-NH3-PURGE", Niveau.ErreurCertaine, pot, $"{pot.label} : purge {(vannes < 2 ? $"à {vannes} vanne{(vannes > 1 ? "s" : "")} (deux exigées)" : !contrepoids ? "sans vanne à contrepoids" : "sans point de captage vers la neutralisation")}.");
            }
            if (!s.items.Any(i => i.kind == SymbolKind.detecteurGaz))
                C("FR-NH3-DETECTION", Niveau.ErreurCertaine, null, "Pas de détecteur d'ammoniac dans la salle des machines (alarme, ventilation additionnelle, mise en sécurité).");
            if (!s.items.Any(i => i.kind == SymbolKind.extracteur))
                C("FR-NH3-VENTILATION", Niveau.ErreurCertaine, null, "Pas de ventilation mécanique de la salle des machines.");
            var au = s.items.Where(i => i.kind == SymbolKind.arretUrgence).ToList();
            if (au.Count < 2)
                C("FR-NH3-ARRET-URGENCE", Niveau.ErreurCertaine, au.FirstOrDefault(), au.Count == 0 ? "Pas d'arrêt d'urgence." : "Un seul arrêt d'urgence : la mise en sécurité se commande en au moins deux points opposés.");
            var q = f?.chargeKg;
            if (q == null)
                C("FR-NH3-ICPE-4735", Niveau.ControleImpossible, null, "Régime ICPE (rubrique 4735) non déterminable : quantité d'ammoniac non dite.", manque: "quantité d'ammoniac, capacité unitaire des récipients");
            else if (q < 150)
                C("FR-NH3-ICPE-4735", Niveau.Conseil, null, $"{Fmt.n(q.Value, 0)} kg d'ammoniac : sous le seuil de déclaration de la rubrique 4735 (150 kg), à confirmer.");
            else if (q < 1500)
                C("FR-NH3-ICPE-4735", Niveau.Avertissement, null, $"{Fmt.n(q.Value, 0)} kg d'ammoniac : déclaration avec contrôle (rubrique 4735), à confirmer.");
            else if (q >= 5000)
                C("FR-NH3-ICPE-4735", Niveau.Avertissement, null, $"{Fmt.n(q.Value / 1000, 1)} t d'ammoniac : autorisation (rubrique 4735), à confirmer.");
            else
                C("FR-NH3-ICPE-4735", Niveau.ControleImpossible, null, $"{Fmt.n(q.Value / 1000, 1)} t d'ammoniac : autorisation si un récipient dépasse 50 kg, sinon déclaration avec contrôle ; capacité des récipients non dite.", manque: "capacité unitaire des récipients");
        }

        // Dégivrage par gaz chauds (évaporateur noyé) : trois électrovannes et un régulateur de pression sur l'évacuation
        if (f?.degivrage == Degivrage.gazChauds && fluide?.Famille == Famille.NH3)
            foreach (var ev in s.items.Where(i => i.kind == SymbolKind.evaporateur || i.kind == SymbolKind.evaporateurPlafonnier))
            {
                var pres = s.items.Where(i => Math.Abs(i.x - ev.x) < 120 && i.y < ev.y).ToList();
                int nEv = pres.Count(i => i.kind == SymbolKind.electrovanne); bool rp = pres.Any(i => i.kind == SymbolKind.regulateurPression);
                if (nEv < 3 || !rp)
                    C("FR-GC-STRUCTURE", Niveau.ErreurCertaine, ev, $"{ev.label} : dégivrage par gaz chauds {(nEv < 3 ? $"avec {nEv} électrovanne{(nEv > 1 ? "s" : "")} (liquide, aspiration, gaz chauds : trois)" : "sans régulateur de pression sur l'évacuation du condensat")}.", Phase.DegivrageChauffe);
            }

        // CO2 (transcritique, ou côté utilisation d'une cascade) : pression à l'arrêt, soupapes, détection ; structure du transcritique
        var co2 = fluide?.Famille == Famille.CO2 || s.items.Any(i => i.kind == SymbolKind.echangeur && i.label.StartsWith("Échangeur cascade"));
        if (co2)
        {
            if (!s.items.Any(i => Assistant.norm(i.label).Contains("groupe de maintien")))
                C("FR-CO2-ARRET-PRESSION", Niveau.Avertissement, null, "CO2 : pas de groupe de maintien de la pression à l'arrêt (sinon, installation calculée pour la pression d'équilibre à l'ambiance).", Phase.Arret);
            foreach (var so in s.items.Where(i => (i.kind == SymbolKind.soupape || i.kind == SymbolKind.doubleSoupape) && (fluide?.Famille == Famille.CO2 || i.label.Contains("CO2"))))
            {
                var ph = s.pipes.Where(p => p.from == so.id || p.to == so.id).Select(p => topo.phases.TryGetValue(p.id, out var x) ? x : (PhaseFluide?)null).FirstOrDefault();
                var info = Assistant.norm(so.info ?? "");
                if (ph == PhaseFluide.LiquideHP && !info.Contains("interne"))
                    C("FR-CO2-SOUPAPE", Niveau.Avertissement, so, $"{so.label} : soupape sur le liquide rejetant dehors (neige carbonique) : décharge dans le circuit, au-dessus de 5,2 bar.");
                else if (ph != PhaseFluide.LiquideHP && !info.Contains("atmosphere") && !info.Contains("interne"))
                    C("FR-CO2-SOUPAPE", Niveau.Avertissement, so, $"{so.label} : rejet côté vapeur non dit : sans conduite, directement à l'atmosphère (neige carbonique dans une conduite longue).");
            }
            if (!s.items.Any(i => i.kind == SymbolKind.detecteurGaz && Assistant.norm(i.info ?? "").Contains("co2")))
                C("FR-CO2-DETECTION", Niveau.Avertissement, null, "CO2 : pas de détecteur de fuite permanent avec alarme.");
        }
        if (f?.architecture == Architecture.booster)
        {
            var manque = new List<string>();
            if (!s.items.Any(i => Assistant.norm(i.label).StartsWith("gas cooler"))) manque.Add("gas cooler");
            if (!s.items.Any(i => i.label == "VHP")) manque.Add("vanne haute pression");
            if (!s.items.Any(i => Assistant.norm(i.label).StartsWith("reservoir flash"))) manque.Add("réservoir flash");
            if (!s.items.Any(i => i.label == "VFG" || i.label == "CPP")) manque.Add("vanne de gaz flash ou compresseur parallèle");
            if (manque.Count > 0) C("FR-TC-STRUCTURE", Niveau.ErreurCertaine, null, $"CO2 transcritique : manque {string.Join(", ", manque)}.");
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
        foreach (var de in s.items.Where(i => i.kind == SymbolKind.detendeurElec && i.label is not ("VHP" or "VFG")))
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
            if (Assistant.norm(enc.label).StartsWith("atmosphere controlee"))
            {
                var manque = new List<string>();
                if (!s.items.Any(i => i.kind == SymbolKind.soupapeEquilibrage && Math.Abs(i.x - enc.x) <= SchemaGeo.extent(enc).width + 12 && Math.Abs(i.y - enc.y) <= SchemaGeo.extent(enc).height + 12)) manque.Add("soupape de surpression");
                if (!s.items.Any(i => i.kind == SymbolKind.analyseurGaz && dans(i, enc))) manque.Add("analyseur O2 et CO2");
                if (manque.Count > 0) C("FR-AC-CELLULE", Niveau.Avertissement, enc, $"{enc.label} : cellule étanche sans {string.Join(" ni ", manque)}.");
            }
            if (!Assistant.norm(enc.label).StartsWith("meuble") && !Assistant.norm(enc.label).StartsWith("tunnel de refroidissement") && !s.items.Any(i => i.kind == SymbolKind.alarmePersonne && dans(i, enc)))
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
