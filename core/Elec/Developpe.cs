// Schéma développé : folios « puissance » et « commande », avec renvois croisés (folio.colonne) entre un contacteur et sa bobine.
// Logement (vérifié par les règles) : chauffe-eau sur contacteur heures creuses, moteurs (pompe, surpresseur) sur contacteur et relais thermique.
// Chaufferie et froid (dessinés, « non couverts » par les règles) : chaque sortie du régulateur commande un contacteur, une vanne 3 voies
// ou un générateur ; l'aquastat est en série dans la commande de son circulateur. Les calibres sans puissance connue restent « à calculer ».
// Repères préfixés « - » (‑Q, ‑KM, ‑F, ‑M, ‑S, ‑X, ‑A régulateur, ‑P compteur), grille de colonnes 0 à 9, renvois « /folio.colonne »,
// image des contacts sous chaque bobine : convention usuelle des logiciels de schéma électrique, à valider (pas une règle de norme lue).
namespace Virex.Core.Electrique;

/// Un départ commandé : ce que la commande pilote et comment.
public sealed record DepartCommande(string repere, string nom, string genre, bool tri, string calibre, string cable, string commande, string serie = "", string pieces = "")
{
    /// genre : moteur, resistance, generateur, vanne3V. commande : regulateur:<sortie>, hc, marcheArret, contact:<sortie>.
    public bool aContacteur => genre is "moteur" or "resistance";
}

public static partial class Plan
{
    // Grille du folio : 10 colonnes de 40 mm (0 à 9), comme sur les folios des logiciels de schéma électrique
    const double largeurColonne = 40, yGrille = 283;
    // Folio puissance : rails, puis Q, KM, F, bornier X, charge
    const double yL1 = 274, yL2 = 270, yL3 = 266, yNeutre = 262, yPE = 258, yQ = 236, yKM = 212, yF = 189, yX = 168, yCharge = 148;
    // Folio commande : rail L (230 V) et rail N
    const double yCmdL = 270, yCmdN = 100;
    const int colonnesParFolio = 9;   // colonnes 1 à 9 ; la colonne 0 porte l'arrivée et les libellés

    /// Colonne (0 à 9) d'une abscisse du folio.
    public static int colonne(double x) => Math.Clamp((int)Math.Floor((x - marge) / largeurColonne), 0, 9);
    static double Xcol(int col) => marge + (col + 0.5) * largeurColonne;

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

    /// Les folios : puissance (multifilaire) puis commande, avec renvois croisés « /folio.colonne ».
    public static PlanElec developpe(string titre, string objet, List<DepartCommande> departs, bool chaufferie, string? date = null)
    {
        var p = new PlanElec { titre = "SCHÉMA DÉVELOPPÉ : PUISSANCE ET COMMANDE", vue = "Puissance et commande", objet = objet };
        string jour = date ?? Date(), installation = chaufferie ? "Chaufferie" : "Logement, basse tension";
        if (departs.Count == 0) { p.alertes.Add("Aucun départ commandé (contacteur, vanne motorisée, générateur) dans ce schéma."); return p; }
        if (chaufferie) p.alertes.Add("Chaufferie : folios dessinés, non couverts par les règles du logement ; calibres à calculer d'après les plaques signalétiques.");

        // Places : une colonne de grille par départ, sur le folio puissance (s'il est alimenté) et sur le folio commande
        var puissance = departs.Where(d => d.genre != "vanne3V").ToList();
        var placeP = new Dictionary<DepartCommande, (int folio, int col)>();
        for (int k = 0; k < puissance.Count; k++) placeP[puissance[k]] = (1 + k / colonnesParFolio, 1 + k % colonnesParFolio);
        int nP = Math.Max(1, (puissance.Count + colonnesParFolio - 1) / colonnesParFolio);
        var placeC = new Dictionary<DepartCommande, (int folio, int col)>();
        for (int k = 0; k < departs.Count; k++) placeC[departs[k]] = (nP + 1 + k / colonnesParFolio, 1 + k % colonnesParFolio);
        int total = placeC.Values.Max(v => v.folio);
        static string Renvoi((int folio, int col) v) => $"/{v.folio}.{v.col}";
        string Num(DepartCommande d) => d.repere.Length > 0 ? d.repere.TrimStart('Q') : (departs.IndexOf(d) + 1).ToString();
        string Q(DepartCommande d) => "-Q" + Num(d);
        string KM(DepartCommande d) => "-KM" + Num(d);
        string F(DepartCommande d) => "-F" + Num(d);
        string X(DepartCommande d) => "-X" + Num(d);
        string M(DepartCommande d) => (d.genre == "moteur" ? "-M" : d.genre == "generateur" ? "-G" : "-E") + Num(d);

        for (int n = 1; n <= total; n++)
        {
            var f = new Folio { numero = n, total = total };
            bool estPuissance = n <= nP;
            Objet Poser(Symbole s, double x, double y, string calque, params (string k, string v)[] att) { var o = O(s, calque, att); o.x = x; o.y = y; f.objets.Add(o); return o; }
            void Fil(double x1, double y1, double x2, double y2, string calque = Lfil) => f.traits.Add(new(x1, y1, x2, y2, calque));
            void Point(double x, double y, string calque = Lfil) { f.traits.Add(new(x - 0.6, y, x + 0.6, y, calque, epaisseur: 1.2)); }
            void Libelle(Objet o, double dx = 7) { o.etiquettes.Add(new("REPERE", dx, 1.2, 2, 0, 0, true)); o.etiquettes.Add(new("TEXTE", dx, -2, 1.6)); }
            // Grille : numéros de colonnes en haut et en bas de la zone de dessin, séparations fines
            for (int col = 0; col <= 9; col++)
            {
                f.textes.Add(new(col.ToString(), Xcol(col), yGrille, 2, Lrep, 1));
                f.textes.Add(new(col.ToString(), Xcol(col), marge + 46, 2, Lrep, 1));
                if (col > 0) { Fil(marge + col * largeurColonne, yGrille - 1, marge + col * largeurColonne, yGrille + 3, Lrep); }
            }
            f.textes.Add(new(estPuissance ? "PUISSANCE" : "COMMANDE", marge + 3, marge + 52, 2.6, Lrep, 0, 0, true));

            if (estPuissance)
            {
                var ici = puissance.Where(d => placeP[d].folio == n).ToList();
                double xFin = Xcol(ici.Count > 0 ? placeP[ici[^1]].col : 1) + 14;
                bool tri = ici.Any(d => d.tri);
                var rails = tri ? new[] { ("L1", yL1), ("L2", yL2), ("L3", yL3), ("N", yNeutre) } : new[] { ("L1", yL1), ("N", yNeutre) };
                foreach (var (nom, y) in rails) { f.traits.Add(new(marge + 18, y, xFin, y, Lfil, epaisseur: 0.5)); f.textes.Add(new(nom, marge + 4, y - 0.7, 1.8, Lrep)); }
                f.traits.Add(new(marge + 18, yPE, xFin, yPE, Lterre, epaisseur: 0.5)); f.textes.Add(new("PE", marge + 4, yPE - 0.7, 1.8, Lterre));
                f.textes.Add(new(n == 1 ? "depuis le tableau" : $"suite de /{n - 1}.9", marge + 18, yL1 + 2, 1.6, Lrep));
                foreach (var d in ici)
                {
                    double x = Xcol(placeP[d].col);
                    bool t3 = d.tri;
                    double[] poles = t3 ? [-4, 0, 4] : [-2, 2];
                    double[] railsY = t3 ? [yL1, yL2, yL3] : [yL1, yNeutre];
                    for (int k = 0; k < poles.Length; k++) { Fil(x + poles[k], railsY[k], x + poles[k], yQ + 5); Point(x + poles[k], railsY[k]); }
                    var q = Poser(t3 ? Symbole.Disj3 : Symbole.Disj2, x, yQ, Lapp, ("REPERE", Q(d)), ("TEXTE", d.calibre), ("CALIBRE", d.calibre));
                    Libelle(q);
                    double y = yQ - 5;
                    void Descendre(double y2) { foreach (var px in poles) Fil(x + px, y, x + px, y2 + 5); }
                    if (d.aContacteur)
                    {
                        Descendre(yKM);
                        var km = Poser(t3 ? Symbole.KM3 : Symbole.KM2, x, yKM, Lapp, ("REPERE", KM(d)), ("TEXTE", "bobine " + Renvoi(placeC[d])), ("RENVOI", Renvoi(placeC[d])));
                        Libelle(km); y = yKM - 5;
                    }
                    if (d.genre == "moteur")
                    {
                        Descendre(yF);
                        var th = Poser(t3 ? Symbole.Th3 : Symbole.Th2, x, yF, Lapp, ("REPERE", F(d)), ("TEXTE", "95-96 " + Renvoi(placeC[d])), ("RENVOI", Renvoi(placeC[d])));
                        Libelle(th); y = yF - 5;
                    }
                    Descendre(yX);
                    var xb = Poser(t3 ? Symbole.Bornes4 : Symbole.Bornes3, x, yX, Lapp, ("REPERE", X(d)), ("TEXTE", t3 ? "1 2 3 PE" : "1 2 PE"), ("BORNES", t3 ? "1 2 3 PE" : "1 2 PE"));
                    Libelle(xb, 13);
                    // Conducteur de protection : du rail PE au bornier, puis à la charge
                    Fil(x + 10, yPE, x + 10, yX + 5, Lterre); Point(x + 10, yPE, Lterre);
                    y = yX - 5; Descendre(yCharge); Fil(x + 10, yX - 5, x + 10, yCharge + 5, Lterre);
                    var sym = d.genre == "moteur" ? (t3 ? Symbole.Moteur3 : Symbole.Moteur1) : Symbole.Charge2;
                    var ch = Poser(sym, x, yCharge, Lapp, ("REPERE", M(d)), ("TEXTE", d.nom), ("CABLE", d.cable), ("PIECES", d.pieces));
                    ch.etiquettes.Add(new("REPERE", 13, 1.2, 2, 0, 0, true)); ch.etiquettes.Add(new("TEXTE", 13, -2, 1.6));
                    ch.attributs["LIBELLE"] = $"câble {d.cable}{(d.pieces.Length > 0 ? " — " + d.pieces : "")}";
                    ch.etiquettes.Add(new("LIBELLE", -7, 1, 1.6, 2, 90));
                }
            }
            else
            {
                var ici = departs.Where(d => placeC[d].folio == n).ToList();
                double xFin = Xcol(ici.Count > 0 ? placeC[ici[^1]].col : 1) + 14;
                // Alimentation de la commande : depuis L1 et N, par le fusible -F0
                f.textes.Add(new("L1 /1.0", marge + 3, yCmdL - 9, 1.6, Lrep));
                var f0 = Poser(Symbole.Fusible, marge + 12, yCmdL - 18, Lapp, ("REPERE", "-F0"), ("TEXTE", "commande 230 V"));
                f0.etiquettes.Add(new("REPERE", 3, 1, 1.8, 0, 0, true));
                Fil(marge + 12, yCmdL - 13, marge + 12, yCmdL);
                f.traits.Add(new(marge + 12, yCmdL, xFin, yCmdL, Lfil, epaisseur: 0.5)); f.textes.Add(new("L (230 V)", marge + 18, yCmdL + 1.2, 1.6, Lrep));
                f.traits.Add(new(marge + 12, yCmdN, xFin, yCmdN, Lfil, epaisseur: 0.5)); f.textes.Add(new("N", marge + 4, yCmdN - 0.7, 1.8, Lrep));
                foreach (var d in ici)
                {
                    double x = Xcol(placeC[d].col);
                    string sortie = d.commande.Contains(':') ? d.commande[(d.commande.IndexOf(':') + 1)..] : "";
                    double y = yCmdL;
                    Objet Contact(Symbole s, double xc, double yc, string rep, string texte, string b1, string b2)
                    {
                        Fil(xc, y, xc, yc + 5);
                        var o = Poser(s, xc, yc, Lapp, ("REPERE", rep), ("TEXTE", texte), ("B1", b1), ("B2", b2));
                        Libelle(o, 4.5);
                        o.etiquettes.Add(new("B1", -1.4, 3.6, 1.3, 2)); o.etiquettes.Add(new("B2", -1.4, -4.6, 1.3, 2));
                        y = yc - 5; return o;
                    }
                    if (d.genre == "vanne3V")
                    {
                        var s = sortie.Split(" · ");
                        foreach (var (k, sens, dx) in new[] { (0, "ouverture", -7.0), (1, "fermeture", 7.0) })
                        {
                            y = yCmdL; Point(x + dx, yCmdL);
                            var ct = Contact(Symbole.ContactNO, x + dx, 236, "-A1", (s.Length > k ? s[k] : "") + " " + sens, s.Length > k ? s[k] : "", "");
                            // Deux branches serrées : textes côté extérieur, pour ne pas se chevaucher
                            ct.etiquettes.RemoveAll(e => e.attribut is "REPERE" or "TEXTE");
                            ct.etiquettes.Add(new("TEXTE", k == 0 ? -3.5 : 3.5, 0, 1.5, k == 0 ? 2 : 0));
                            Fil(x + dx, y, x + dx, 145);
                            var b = Poser(Symbole.Bobine, x + dx, 140, Lapp, ("REPERE", "-M" + d.nom.Replace(" ", "")), ("TEXTE", sens));
                            b.etiquettes.Add(new("TEXTE", k == 0 ? -3.8 : 3.8, -1, 1.5, k == 0 ? 2 : 0));
                            Fil(x + dx, 135, x + dx, yCmdN); Point(x + dx, yCmdN);
                        }
                        f.textes.Add(new("-A1 → " + d.nom + " (servomoteur 3 points)", x, 126, 1.6, Lrep, 1));
                        continue;
                    }
                    if (d.genre == "generateur")
                    {
                        // Contact sec (libre de potentiel) du régulateur vers le bornier du générateur, hors des rails
                        Poser(Symbole.Bornier, x, 246, Lfil, ("REPERE", X(d) + ":1"));
                        y = 245;
                        Contact(Symbole.ContactNO, x, 236, "-A1", sortie == "bus" ? "bus de communication" : sortie + " (contact sec)", "", "");
                        Fil(x, y, x, 201); Poser(Symbole.Bornier, x, 200, Lfil, ("REPERE", X(d) + ":2"));
                        var g = Poser(Symbole.Boite, x, 186, Lapp, ("REPERE", M(d)), ("PREFIXE", "G"), ("TEXTE", d.nom + " : demande de marche"));
                        g.etiquettes.Add(new("PREFIXE", 0, -0.8, 1.8, 1)); Libelle(g, 4.5);
                        Fil(x, 199, x, 191);
                        continue;
                    }
                    Point(x, yCmdL);
                    if (d.commande == "hc") Contact(Symbole.ContactNO, x, 246, "-P1", "contact heures creuses du compteur", "C1", "C2");
                    else if (d.commande == "marcheArret")
                    {
                        Contact(Symbole.ContactNF, x, 248, "-S" + Num(d) + "0", "arrêt", "11", "12");
                        double yHaut = y;
                        Contact(Symbole.ContactNO, x, 226, "-S" + Num(d) + "1", "marche", "13", "14");
                        // Auto-maintien : contact 13-14 du contacteur en parallèle sur le bouton marche
                        double xa = x + 17;
                        Fil(x, yHaut, xa, yHaut); Point(x, yHaut); Fil(xa, yHaut, xa, 231);
                        var am = Poser(Symbole.ContactNO, xa, 226, Lapp, ("REPERE", KM(d)), ("TEXTE", "13-14"), ("B1", "13"), ("B2", "14"));
                        am.etiquettes.Add(new("REPERE", 4, -0.4, 1.6, 0, 0, true));
                        am.etiquettes.Add(new("B1", 1.4, 3.6, 1.3, 0)); am.etiquettes.Add(new("B2", 1.4, -4.6, 1.3, 0));
                        Fil(xa, 221, xa, y); Fil(xa, y, x, y); Point(x, y);
                    }
                    else Contact(Symbole.ContactNO, x, 246, "-A1", "régulateur, sortie " + sortie, sortie, "");
                    if (d.serie.Length > 0) Contact(Symbole.ContactNF, x, 204, "-" + d.serie.Replace(" ", ""), "aquastat de sécurité", "1", "2");
                    if (d.genre == "moteur") Contact(Symbole.ContactNF, x, 182, F(d), "relais thermique " + Renvoi(placeP[d]), "95", "96");
                    Fil(x, y, x, 145);
                    var bob = Poser(Symbole.Bobine, x, 140, Lapp, ("REPERE", KM(d)), ("TEXTE", d.nom), ("B1", "A1"), ("B2", "A2"),
                                    ("RENVOI", $"contacts 1-2 3-4{(d.tri ? " 5-6" : "")} {Renvoi(placeP[d])}" + (d.commande == "marcheArret" ? $" ; 13-14 {Renvoi(placeC[d])}" : "")));
                    Libelle(bob, 4.5);
                    bob.etiquettes.Add(new("B1", -1.4, 3.6, 1.3, 2)); bob.etiquettes.Add(new("B2", -1.4, -4.6, 1.3, 2));
                    Fil(x, 135, x, yCmdN); Point(x, yCmdN);
                    // Image des contacts sous la bobine (contacts principaux et auxiliaires, avec leur renvoi)
                    var lignes = new List<string> { $"1-2  {Renvoi(placeP[d])}", $"3-4  {Renvoi(placeP[d])}" };
                    if (d.tri) lignes.Add($"5-6  {Renvoi(placeP[d])}");
                    if (d.commande == "marcheArret") lignes.Add($"13-14  {Renvoi(placeC[d])}");
                    for (int k = 0; k < lignes.Count; k++) f.textes.Add(new(lignes[k], x + 2, yCmdN - 5 - k * 2.6, 1.4, Lrep));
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
