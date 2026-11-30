// Schéma développé : folios « puissance » et « commande », avec renvois croisés (folio.colonne) entre un contacteur et sa bobine.
// Logement (vérifié par les règles) : chauffe-eau sur contacteur heures creuses, moteurs (pompe, surpresseur) sur contacteur et relais thermique.
// Chaufferie et froid (dessinés, « non couverts » par les règles) : chaque sortie du régulateur commande un contacteur, une vanne 3 voies
// ou un générateur ; l'aquastat est en série dans la commande de son circulateur. Les calibres sans puissance connue restent « à calculer ».
// Repères usuels (Q disjoncteur, KM contacteur, F relais thermique, M moteur, S bouton, X bornier) : convention à valider, pas une règle de norme lue.
namespace Virex.Core.Electrique;

/// Un départ commandé : ce que la commande pilote et comment.
public sealed record DepartCommande(string repere, string nom, string genre, bool tri, string calibre, string cable, string commande, string serie = "", string pieces = "")
{
    /// genre : moteur, resistance, generateur, vanne3V. commande : regulateur:<sortie>, hc, marcheArret, contact:<sortie>.
    public bool aContacteur => genre is "moteur" or "resistance";
}

public static partial class Plan
{
    const double colP = 26, yRailL = 268, yRailN = 262, yQ = 240, yKM = 214, yF = 190, yCharge = 164;
    const double yCmdL = 270, yCmdN = 96;
    const int colonnesParFolio = 12;

    /// Départs commandés d'un tableau de logement : le chauffe-eau (heures creuses) et les moteurs.
    public static List<DepartCommande> departsCommandes(ElecResultats r)
    {
        var l = new List<DepartCommande>();
        foreach (var g in r.groupes)
            foreach (var x in g.lignes)
            {
                string cal = x.aCalculer == null ? Fmt.n(x.calibre, 0) + " A" : "à calculer", cab = x.aCalculer == null ? x.cable : "à calculer";
                if (x.type.id == "chauffeeau") l.Add(new(x.repere, Elec.nom(x), "resistance", x.circuit.tri, cal, cab, "hc", pieces: x.circuit.pieces));
                else if (x.type.id == "moteur") l.Add(new(x.repere, Elec.nom(x), "moteur", x.circuit.tri, cal, cab, "marcheArret", pieces: x.circuit.pieces));
            }
        return l;
    }

    /// Départs commandés d'une chaufferie, depuis les liaisons du régulateur.
    public static List<DepartCommande> departsCommandes(CablageResultats r)
    {
        var l = new List<DepartCommande>();
        int q = 1;
        foreach (var g in r.regulateurs)
            foreach (var x in g.liaisons)
            {
                string sortie = x.bornes.Split(' ')[0];
                switch (x.nom)
                {
                    case "Circulateur" or "Compresseur":
                        l.Add(new("Q" + q++, x.appareil, "moteur", false, "à calculer", "à calculer", "regulateur:" + sortie,
                                  serie: g.liaisons.FirstOrDefault(a => a.serieDe == x.appareil)?.appareil ?? "")); break;
                    case "Appoint électrique" or "Électrovanne" or "Vanne 2 voies":
                        l.Add(new("Q" + q++, x.appareil, "resistance", false, "à calculer", "à calculer", "regulateur:" + sortie)); break;
                    case "Vanne 3 voies":
                        if (x.bornes.StartsWith("Q")) l.Add(new("", x.appareil, "vanne3V", false, "", x.cable, "regulateur:" + x.bornes)); break;
                    case "Chaudière" or "Pompe à chaleur" or "Groupe froid":
                        l.Add(new("Q" + q++, x.appareil, "generateur", false, "à calculer", "à calculer", "contact:" + (x.bornes.Contains("bus") ? "bus" : sortie))); break;
                }
            }
        return l;
    }

    /// Les deux folios (ou plus) : puissance puis commande, avec les renvois croisés.
    public static PlanElec developpe(string titre, string objet, List<DepartCommande> departs, bool chaufferie, string? date = null)
    {
        var p = new PlanElec { titre = "SCHÉMA DÉVELOPPÉ : PUISSANCE ET COMMANDE", vue = "Puissance et commande", objet = objet };
        string jour = date ?? Date(), installation = chaufferie ? "Chaufferie" : "Logement, basse tension";
        if (departs.Count == 0) { p.alertes.Add("Aucun départ commandé (contacteur, vanne motorisée, générateur) dans ce schéma."); return p; }
        if (chaufferie) p.alertes.Add("Chaufferie : folios dessinés, non couverts par les règles du logement ; calibres à calculer d'après les plaques signalétiques.");

        // Places : une colonne de puissance par départ alimenté, une ou deux colonnes de commande par départ
        var puissance = departs.Where(d => d.genre != "vanne3V").ToList();
        var placeP = new Dictionary<DepartCommande, (int folio, int col)>();
        for (int k = 0; k < puissance.Count; k++) placeP[puissance[k]] = (1 + k / colonnesParFolio, 1 + k % colonnesParFolio);
        int nP = Math.Max(1, (puissance.Count + colonnesParFolio - 1) / colonnesParFolio);
        var placeC = new Dictionary<DepartCommande, (int folio, int col)>();
        int c = 0;
        foreach (var d in departs)
        {
            int largeur = d.genre == "vanne3V" ? 2 : 1;
            if (c % colonnesParFolio + largeur > colonnesParFolio) c += colonnesParFolio - c % colonnesParFolio;
            placeC[d] = (nP + 1 + c / colonnesParFolio, 1 + c % colonnesParFolio);
            c += largeur;
        }
        int total = placeC.Values.Max(v => v.folio);
        string Renvoi((int folio, int col) v) => $"/{v.folio}.{v.col}";
        string KM(DepartCommande d) => "KM" + d.repere.TrimStart('Q');
        string F(DepartCommande d) => "F" + d.repere.TrimStart('Q');

        for (int n = 1; n <= total; n++)
        {
            var f = new Folio { numero = n, total = total };
            bool estPuissance = n <= nP;
            double X(int col) => xDebut + (col - 0.5) * colP;
            Objet Poser(Symbole s, double x, double y, string calque, params (string k, string v)[] att) { var o = O(s, calque, att); o.x = x; o.y = y; f.objets.Add(o); return o; }
            void Fil(double x1, double y1, double x2, double y2, string calque = Lfil) => f.traits.Add(new(x1, y1, x2, y2, calque));
            // Numéros de colonnes en tête du folio (repérage des renvois)
            for (int col = 1; col <= colonnesParFolio; col++) f.textes.Add(new(col.ToString(), X(col), 282, 2, Lrep, 1));
            f.textes.Add(new(estPuissance ? "PUISSANCE" : "COMMANDE", xDebut - 30, 282, 2.4, Lrep, 0, 0, true));

            if (estPuissance)
            {
                var ici = puissance.Where(d => placeP[d].folio == n).ToList();
                double xFin = ici.Count > 0 ? X(placeP[ici[^1]].col) : X(1);
                f.traits.Add(new(xDebut - 20, yRailL, xFin + 6, yRailL, Lfil, epaisseur: 0.7)); f.textes.Add(new("L (L1 L2 L3)", xDebut - 30, yRailL + 1, 1.8, Lrep));
                f.traits.Add(new(xDebut - 20, yRailN, xFin + 6, yRailN, Lfil, epaisseur: 0.7)); f.textes.Add(new("N", xDebut - 30, yRailN + 1, 1.8, Lrep));
                foreach (var d in ici)
                {
                    double x = X(placeP[d].col);
                    Fil(x, yRailL, x, yQ + 5);
                    f.objets.Add(new Objet { symbole = Symbole.Bornier, x = x, y = yRailL, calque = Lfil });
                    var q = Poser(Symbole.Disjoncteur, x, yQ, Lapp, ("REPERE", d.repere), ("CALIBRE", d.calibre));
                    q.etiquettes.Add(new("REPERE", 3.5, 1.5, 2, 0, 0, true)); q.etiquettes.Add(new("CALIBRE", 3.5, -2, 1.7));
                    double y = yQ - 5;
                    if (d.aContacteur)
                    {
                        Fil(x, y, x, yKM + 5);
                        var km = Poser(Symbole.ContactKM, x, yKM, Lapp, ("REPERE", KM(d)), ("RENVOI", "bobine " + Renvoi(placeC[d])));
                        km.etiquettes.Add(new("REPERE", 3.5, 1.5, 2, 0, 0, true)); km.etiquettes.Add(new("RENVOI", 3.5, -2, 1.6));
                        y = yKM - 5;
                    }
                    if (d.genre == "moteur")
                    {
                        Fil(x, y, x, yF + 5);
                        var th = Poser(Symbole.RelaisThermique, x, yF, Lapp, ("REPERE", F(d)), ("RENVOI", "contact 95-96 " + Renvoi(placeC[d])));
                        th.etiquettes.Add(new("REPERE", 3.5, 1.5, 2, 0, 0, true)); th.etiquettes.Add(new("RENVOI", 3.5, -2, 1.6));
                        y = yF - 5;
                    }
                    Fil(x, y, x, yCharge + 5);
                    var ch = Poser(d.genre == "moteur" ? Symbole.Moteur : Symbole.Boite, x, yCharge, Lapp, ("REPERE", d.nom), ("SIGLE", d.genre == "moteur" ? "M" : d.genre == "generateur" ? "G" : "R"),
                                   ("CABLE", d.cable), ("PIECES", d.pieces), ("PREFIXE", d.genre == "moteur" ? "" : d.genre == "generateur" ? "G" : "R"));
                    ch.etiquettes.Add(new("SIGLE", 0, -0.9, 2.4, 1, 0, true));
                    ch.attributs["LIBELLE"] = $"{d.nom}{(d.pieces.Length > 0 ? " — " + d.pieces : "")} · câble {d.cable}{(d.tri ? " · 3~" : "")}";
                    ch.etiquettes.Add(new("LIBELLE", -0.8, -7, 1.8, 2, 90));
                }
            }
            else
            {
                var ici = departs.Where(d => placeC[d].folio == n).ToList();
                double xFin = ici.Count > 0 ? X(placeC[ici[^1]].col + (ici[^1].genre == "vanne3V" ? 1 : 0)) : X(1);
                f.traits.Add(new(xDebut - 20, yCmdL, xFin + 6, yCmdL, Lfil, epaisseur: 0.7));
                f.traits.Add(new(xDebut - 20, yCmdN, xFin + 6, yCmdN, Lfil, epaisseur: 0.7));
                var f0 = Poser(Symbole.Fusible, xDebut - 14, yCmdL - 9, Lapp, ("REPERE", "F0"), ("TEXTE", "protection de la commande"));
                f0.etiquettes.Add(new("REPERE", 2.5, 1, 1.8, 0, 0, true));
                Fil(xDebut - 14, yCmdL - 4, xDebut - 14, yCmdL); f.textes.Add(new("L commande", xDebut - 30, yCmdL + 1, 1.8, Lrep)); f.textes.Add(new("N", xDebut - 30, yCmdN + 1, 1.8, Lrep));
                foreach (var d in ici)
                {
                    double x = X(placeC[d].col);
                    string sortie = d.commande.Contains(':') ? d.commande[(d.commande.IndexOf(':') + 1)..] : "";
                    if (d.genre == "vanne3V")
                    {
                        // Deux sorties : ouverture et fermeture du servomoteur (3 points)
                        var s = sortie.Split(" · ");
                        foreach (var (k, sens) in new[] { (0, "ouverture"), (1, "fermeture") })
                        {
                            double xv = X(placeC[d].col + k);
                            Fil(xv, yCmdL, xv, 235);
                            var ct = Poser(Symbole.ContactNO, xv, 230, Lapp, ("REPERE", "RÉG"), ("TEXTE", (s.Length > k ? s[k] : "") + " " + sens));
                            ct.etiquettes.Add(new("TEXTE", 3.5, 0, 1.6));
                            Fil(xv, 225, xv, 145);
                            var y_ = Poser(Symbole.Bobine, xv, 140, Lapp, ("REPERE", d.nom), ("TEXTE", "servomoteur, " + sens));
                            y_.etiquettes.Add(new("REPERE", 3.5, 0.5, 1.8, 0, 0, true)); y_.etiquettes.Add(new("TEXTE", 3.5, -2.5, 1.5));
                            Fil(xv, 135, xv, yCmdN);
                        }
                        continue;
                    }
                    if (d.genre == "generateur")
                    {
                        // Contact sec du régulateur vers le bornier du générateur (hors des rails : contact libre de potentiel)
                        var ct = Poser(Symbole.ContactNO, x, 230, Lapp, ("REPERE", "RÉG"), ("TEXTE", sortie == "bus" ? "bus de communication" : sortie + " (contact sec)"));
                        ct.etiquettes.Add(new("TEXTE", 3.5, 0, 1.6));
                        Poser(Symbole.Bornier, x, 238, Lfil, ("REPERE", "X1"));
                        Poser(Symbole.Bornier, x, 160, Lfil, ("REPERE", "X2"));
                        Fil(x, 237, x, 235); Fil(x, 225, x, 161);
                        var g = Poser(Symbole.Boite, x, 150, Lapp, ("REPERE", d.nom), ("PREFIXE", "G"), ("TEXTE", "demande de marche"));
                        g.etiquettes.Add(new("PREFIXE", 0, -0.8, 1.8, 1)); g.etiquettes.Add(new("REPERE", 3.5, 0.5, 1.8, 0, 0, true)); g.etiquettes.Add(new("TEXTE", 3.5, -2.5, 1.5));
                        Fil(x, 159, x, 155);
                        continue;
                    }
                    double y = yCmdL;
                    void Contact(Symbole s, double yc, params (string k, string v)[] att)
                    {
                        Fil(x, y, x, yc + 5);
                        var o = Poser(s, x, yc, Lapp, att);
                        o.etiquettes.Add(new("REPERE", 3.5, 1.2, 1.8, 0, 0, true)); o.etiquettes.Add(new("TEXTE", 3.5, -2, 1.5));
                        y = yc - 5;
                    }
                    if (d.commande == "hc") Contact(Symbole.ContactNO, 245, ("REPERE", "HC"), ("TEXTE", "contact heures creuses du compteur"));
                    else if (d.commande == "marcheArret")
                    {
                        Contact(Symbole.ContactNF, 248, ("REPERE", "S0"), ("TEXTE", "arrêt"));
                        double yHaut = y;
                        Contact(Symbole.ContactNO, 228, ("REPERE", "S1"), ("TEXTE", "marche"));
                        // Auto-maintien : contact 13-14 du contacteur en parallèle sur S1
                        double xa = x + 9;
                        Fil(x, yHaut, xa, yHaut); Fil(xa, yHaut, xa, 233);
                        var am = Poser(Symbole.ContactNO, xa, 228, Lapp, ("REPERE", KM(d)), ("TEXTE", "13-14 " + Renvoi(placeP[d])));
                        am.etiquettes.Add(new("TEXTE", 3, -2, 1.4));
                        Fil(xa, 223, xa, y); Fil(xa, y, x, y);
                    }
                    else Contact(Symbole.ContactNO, 245, ("REPERE", "RÉG"), ("TEXTE", "sortie " + sortie));
                    if (d.serie.Length > 0) Contact(Symbole.ContactNF, 205, ("REPERE", d.serie), ("TEXTE", "aquastat, en série"));
                    if (d.genre == "moteur") Contact(Symbole.ContactNF, 182, ("REPERE", F(d)), ("TEXTE", "95-96 " + Renvoi(placeP[d])));
                    Fil(x, y, x, 145);
                    var b = Poser(Symbole.Bobine, x, 140, Lapp, ("REPERE", KM(d)), ("TEXTE", d.nom),
                                  ("RENVOI", $"contacts 1-2 3-4 5-6 {Renvoi(placeP[d])}" + (d.commande == "marcheArret" ? $" ; 13-14 {Renvoi(placeC[d])}" : "")));
                    b.etiquettes.Add(new("REPERE", 3.8, 0.8, 2, 0, 0, true)); b.etiquettes.Add(new("TEXTE", 3.8, -2.2, 1.5)); b.etiquettes.Add(new("RENVOI", -0.8, -8, 1.5, 2, 90));
                    Fil(x, 135, x, yCmdN);
                }
            }
            Cadre(f, p.titre, objet, casesCartouche(estPuissance ? "Puissance" : "Commande", jour, n, total, "ELEC-04", installation));
            p.folios.Add(f);
        }
        return p;
    }

    public static PlanElec developpe(ElecTableau t, ElecResultats r, string? date = null) => developpe(t.name, t.name, departsCommandes(r), false, date);
    public static PlanElec developpe(string nom, CablageResultats r, string? date = null) => developpe(nom, nom, departsCommandes(r), true, date);
}
