// Briques d'eau glacée : groupes froids en parallèle à pompes individuelles (R1 p. 46 et p. 95), collecteurs verticaux, un ballon froid par
// départ (doctrine Thomas : le secondaire boucle sur son ballon), batteries avec vanne d'équilibrage et vanne 2 voies, pompes de départ à
// vitesse variable. Sécurité : soupape avant toute vanne, vase relié par une vanne condamnée avec purge.
using static Virex.Core.PidGen;
using static Virex.Core.PidGen.SchemaGenerator;

namespace Virex.Core.Hydro;

public static partial class Briques
{
    public static (Schema, Comprehension) eauGlacee(Fiche f, List<Generateur> groupes, List<Circuit> circuits, string nom, Comprehension c)
    {
        if (groupes.Count > 4) { c.questions.Add($"{groupes.Count} groupes froids demandés : 4 sont dessinés."); groupes = groupes.Take(4).ToList(); }
        if (circuits.Count == 0) { circuits.Add(new Circuit { nom = "Batteries", emetteur = "batterie froide", nombre = 2 }); c.hypotheses.Add("Aucun départ décrit : un départ de 2 batteries froides."); }
        if (circuits.Count > 8) { c.questions.Add($"{circuits.Count} départs demandés : 8 sont dessinés."); circuits = circuits.Take(8).ToList(); }
        var provisoire = false;
        foreach (var ci in circuits)
        {
            if (ci.nombre > 6) c.questions.Add($"Départ « {(ci.nom == "" ? "sans nom" : ci.nom)} » : {ci.nombre} émetteurs demandés, 6 sont dessinés (les autres sont identiques).");
            ci.nombre = Math.Max(1, Math.Min(ci.nombre, 6));
            if (ci.kW <= 0) { ci.kW = 0; provisoire = true; }
        }
        if (provisoire) c.hypotheses.Add("Puissance des batteries non donnée : « puissance à calculer » (bilan frigorifique) ; ni débit ni HMT pour ces départs.");
        var pDonnee = groupes.Sum(g => g.kW);
        var pTot = pDonnee > 0 ? pDonnee : circuits.Sum(x => x.kW);
        c.production = Production.groupeFroid; c.puissance = pTot; c.puissanceDonnee = pDonnee > 0;
        var regimeDit = f.depart > 0 && f.depart < f.retour;
        c.regimeDepart = regimeDit ? f.depart : 7; c.regimeRetour = regimeDit ? f.retour : 12;
        if (!regimeDit) c.hypotheses.Add($"Régime non dit : 7/12 °C ({defaut}).");
        if (pDonnee <= 0) c.hypotheses.Add(pTot > 0 ? $"Puissance frigorifique non donnée : somme des batteries, {Fmt.n(pTot, 0)} kW (à vérifier)." : "Puissance frigorifique à calculer (bilan frigorifique).");

        // Option : une bouteille commune au lieu d'un ballon par départ (divergence DIV-EG-BOUTEILLE), avec les briques du chauffage en couleurs d'eau glacée
        if (f.decouplage == Decouplage.bouteille)
        {
            c.hypotheses.Add("Bouteille commune demandée à la place d'un ballon par départ (option ; la doctrine met un ballon par départ).");
            var k = new Chaud(new B(new Schema(nom)), c, f) { A = PipeRole.egAller, R = PipeRole.egRetour, froid = true, gens = groupes, circuits = circuits, dec = SymbolKind.bouteilleMelange, decouple = true, pTot = pTot };
            k.dT = Math.Max(3, c.regimeRetour - c.regimeDepart);
            foreach (var ci in circuits) { ci.pompe = true; ci.emetteur = "batterie froide"; }
            var (fd, xd) = k.production();
            var (ca, cr, rd, xr, xcol) = k.decouplage(fd, xd);
            var xc = k.collecteurs(ca, xcol, sd: false, prioriteEcs: false);
            k.departs(xc);
            k.retour(cr, rd, xr, xcol);
            k.finir(xcol + 60);
            c.lignes.Add($"Production : {(groupes.Count > 1 ? $"{groupes.Count} groupes froids en parallèle" : "groupe froid")}{(c.puissanceDonnee ? $", {Fmt.n(pTot, 0)} kW" : " (puissance à calculer)")}, eau glacée {Fmt.n(c.regimeDepart, 0)}/{Fmt.n(c.regimeRetour, 0)} °C");
            c.lignes.Add("Découplage : bouteille commune, une pompe par départ");
            fluide(k.b.s, f, c);
            return (k.b.s, c);
        }

        c.hypotheses.Add("Chaque départ a son ballon froid : découplage entre les pompes des groupes et la pompe du départ.");
        var b = new B(new Schema(nom));
        fluide(b.s, f, c);
        var A = PipeRole.egAller; var R = PipeRole.egRetour;
        const double pasLigne = 560.0, pasGroupe = 200.0;
        int n = groupes.Count, m = circuits.Count;
        var yMilieu = -(m - 1) * pasLigne / 2;
        List<(double y, UUID id)> colA = [], colR = [];
        List<UUID> tesExp = [];
        double xCR = 0, xCA = 0;

        // 1. Production : un groupe froid par ligne. Départ (bas) : soupape avant toute vanne, vanne, thermomètre. Retour (haut) : pompe avec filtre et clapet.
        for (int i = 0; i < n; i++)
        {
            // Entre deux lignes de départ (jamais sur la ligne d'un départ : les lignes aller et retour se chevaucheraient)
            var ty = yMilieu + (n - 1) * pasGroupe / 2 - i * pasGroupe - (m % 2 == 1 ? pasLigne / 2 : 0);
            var gf = b.put(SymbolKind.groupeFroid, 40, ty, rot: 90, label: "Groupe froid" + (n > 1 ? $" {i + 1}" : "") + (groupes[i].kW > 0 ? $" {Fmt.n(groupes[i].kW, 0)} kW" : ""), kW: groupes[i].kW);
            b.s.items[^1].mirror = false;   // départ (raccord 1) en haut, côté ligne aller
            var pg = b.port(new Ref(gf, 1));
            if (i == 0) { xCR = pg.x + 10 + 46 * 7 + 89; xCA = xCR + 40; }   // la conduite d'expansion passe entre la soupape et la vanne
            var (d1, _, _) = b.chaine(new Ref(gf, 1), pg.x + 10, ty + 34, Dir.droite, [soupape("4 bar"), new Org.o(SymbolKind.vanne), new Org.pique(SymbolKind.thermometre)], A, pas: 46);
            var na = b.noeud(xCA, ty + 34); b.link(d1, new Ref(na, 0), A); colA.Add((ty + 34, na));
            var nr = b.noeud(xCR, ty - 34); colR.Add((ty - 34, nr));
            List<Org> ret = [new Org.o(SymbolKind.vanne), new Org.pique(SymbolKind.manometre), new Org.o(SymbolKind.filtre),
                .. (groupes[i].pompeDouble && groupes[i].clapetIntegre ? [new Org.o(SymbolKind.pompeDouble, n > 1 ? $"P gf{i + 1}" : "P prim")] : new List<Org> { new Org.o(groupes[i].pompeDouble ? SymbolKind.pompeDouble : SymbolKind.pompe, n > 1 ? $"P gf{i + 1}" : "P prim"), new Org.o(SymbolKind.clapet) }),
                new Org.o(SymbolKind.vanne), new Org.te($"exp{i}")];
            var (r1, _, _) = b.chaine(new Ref(nr, 0), xCR - 20, ty - 34, Dir.gauche, ret, R, pas: 46);
            b.link(r1, new Ref(gf, 0), R);
            tesExp.Add(b.tes[$"exp{i}"]);
        }
        // Chaque groupe reste relié au vase commun par une conduite d'expansion qu'aucune vanne ne coupe (décision Thomas)
        if (f.vaseParGenerateur) foreach (var te in tesExp) b.vase(te, b.s.item(te)!.x, b.s.item(te)!.y, horiz: true, volumeVase(0, 0), R);
        else vaseCommun(b, tesExp, volumeVase(f.volumeEauL, 40, 4), R, dessus: true);   // côté installation, chaque ballon a déjà son vase

        // 2. Distribution : un départ par ligne, du haut vers le bas, chacun derrière son ballon
        var bx = xCA + 200;
        int k2 = 0;
        foreach (var ci in circuits)
        {
            var ty = -k2 * pasLigne; k2++;
            var nomC = ci.nom.Trim() == "" ? $"Départ {k2}" : (ci.nom.Trim().Length > 22 ? ci.nom.Trim()[..22] : ci.nom.Trim());
            var tp = b.put(SymbolKind.ballonTampon, bx, ty, label: nomC.Length > 14 ? $"Ballon {k2}" : $"Ballon {nomC}");
            // Piquages du ballon à la hauteur des lignes (±70) : eau froide qui entre et sort en bas (stratification), retour en haut
            var na = b.noeud(xCA, ty - 70); colA.Add((ty - 70, na));
            var (a1, _, _) = b.chaine(new Ref(na, 0), xCA, ty - 70, Dir.droite, [new Org.o(SymbolKind.vanne)], A, pas: 46);
            b.link(a1, new Ref(tp, 1), A);
            var (r1, _, _) = b.chaine(new Ref(tp, 0), bx - 24, ty + 70, Dir.gauche, [new Org.pique(SymbolKind.thermometre), new Org.o(SymbolKind.vanneTA), new Org.espace(8), new Org.o(SymbolKind.vanne)], R, pas: 38);
            var nr = b.noeud(xCR, ty + 70); b.link(r1, new Ref(nr, 0), R); colR.Add((ty + 70, nr));
            // Ballon : en haut, un purgeur derrière sa vanne et le vase derrière sa vanne condamnée ; en bas, la vidange
            var nT = b.noeud(bx, ty + 112); b.link(new Ref(tp, 4), new Ref(nT, 0), R);
            var pv = b.put(SymbolKind.vanne, bx, ty + 142, rot: 90); b.link(new Ref(nT, 0), new Ref(pv, 0), R);
            var pu = b.put(SymbolKind.purgeur, bx, ty + 178); b.link(new Ref(pv, 1), new Ref(pu, 0), R);
            b.vase(nT, bx, ty + 112, horiz: false, volumeVase(f.volumeEauL, 40, 4), R);
            var vd = b.put(SymbolKind.vanneNF, bx, ty - 120, rot: 270, label: "Vidange"); b.link(new Ref(tp, 5), new Ref(vd, 0), A);
            // Secondaire : filtre, pompe à vitesse variable, clapet, soupape, puis les batteries
            List<Org> plusA = [], plusR = [];
            foreach (var p in ci.plus)
            {
                if (p.Contains("thermo")) plusA.Add(new Org.pique(SymbolKind.thermometre));
                else if (p.Contains("mano")) plusA.Add(new Org.pique(SymbolKind.manometre));
                else if (p.Contains("compteur")) plusR.Add(new Org.o(SymbolKind.compteurCalo));
                else if (p.Contains("desemb") || p.Contains("boue")) plusR.Add(new Org.o(SymbolKind.desembouer));
            }
            List<Org> secOrg = [new Org.pique(SymbolKind.manometre), new Org.o(SymbolKind.filtre),
                new Org.o(ci.pompeDouble ? SymbolKind.pompeDouble : SymbolKind.pompe, $"P{k2}"), new Org.o(SymbolKind.clapet), soupape("4 bar"), .. plusA.Take(2), .. plusR.Take(2), new Org.o(SymbolKind.vanne)];
            var kWun = ci.kW / ci.nombre;
            // Le retour revient au ballon par la ligne du haut, depuis la gauche : l'aller monte à droite du retour, rien ne se croise
            var vr = b.put(SymbolKind.vanne, bx + 50, ty + 70, rot: 180); b.link(new Ref(vr, 1), new Ref(tp, 2), R);
            if (ci.nombre == 1)
            {
                // Une batterie : la chandelle aller porte tous les organes du secondaire, droite jusqu'à la batterie
                var (va, xva, _) = b.chaine(new Ref(tp, 3), bx + 24, ty - 70, Dir.droite, [new Org.o(SymbolKind.vanne)], A, pas: 46);
                var xa = bx + 200;
                var nP = b.noeud(xa, ty - 70); b.link(va, new Ref(nP, 0), A);
                var (_, nR1) = batterie(b, true, xa - entraxeBatterie / 2, ty - 70, ty + 70, A, R, nomC, kWun, 5, kWun > 0 ? $"{Fmt.n(kWun, 0)} kW" : "puissance à calculer",
                    avant: secOrg, allerADroite: true, depuisAller: new Ref(nP, 0));
                b.link(new Ref(nR1, 0), new Ref(vr, 0), R);
                continue;
            }
            // Plusieurs batteries : secondaire en ligne sous le départ, tronc qui remonte après la dernière batterie, rail aller au-dessus du
            // retour ; les batteries sont entre le ballon et le tronc (le tronc ne croise pas la ligne retour)
            // Les organes du secondaire montent sur le tronc (en ligne droite), la ligne du bas reste nue
            var (s1, _, _) = b.chaine(new Ref(tp, 3), bx + 24, ty - 70, Dir.droite, [new Org.o(SymbolKind.vanne)], A, pas: 46);
            var xT = bx + 200 + ci.nombre * 180;
            var nM = b.noeud(xT, ty - 70); b.link(s1, new Ref(nM, 0), A);
            var (tr, _, yTr) = b.chaine(new Ref(nM, 0), xT, ty - 70, Dir.haut, secOrg, A, pas: 44);
            var yRA = Math.Max(ty + 110, yTr + 40);
            var nH = b.noeud(xT, yRA); b.link(tr, new Ref(nH, 0), A);
            var prevA = new Ref(nH, 0); var rN = new UUID[ci.nombre];
            for (int jj = ci.nombre - 1; jj >= 0; jj--)
            {
                var (nA, nR) = batterie(b, true, bx + 200 + jj * 180, yRA, ty + 70, A, R, $"{nomC} {jj + 1}", kWun, 5, kWun > 0 ? $"{Fmt.n(kWun, 0)} kW" : "puissance à calculer", allerADroite: true);
                b.link(prevA, new Ref(nA, 0), A); prevA = new Ref(nA, 0); rN[jj] = nR;
            }
            for (int i = rN.Length - 1; i > 0; i--) b.link(new Ref(rN[i], 0), new Ref(rN[i - 1], 0), R);
            b.link(new Ref(rN[0], 0), new Ref(vr, 0), R);
        }

        // 3. Collecteurs verticaux : les piquages se suivent du haut vers le bas
        void collecteur(List<(double y, UUID id)> col, PipeRole role)
        {
            var tri = col.OrderByDescending(p => p.y).ToList();
            for (int i = 1; i < tri.Count; i++) b.link(new Ref(tri[i - 1].id, 0), new Ref(tri[i].id, 0), role);
        }
        collecteur(colA, A); collecteur(colR, R);
        var yBas = Math.Min(-(m - 1) * pasLigne, yMilieu - (n - 1) * pasGroupe / 2) - 220;
        if (b.piquageVase is { } pv0) remplissage(b, pv0, b.s.item(pv0)!.y);
        SchemaGenerator.cablerRegulation(b, x: xCA + 120, y: yBas);
        finirPompes(b);

        c.lignes.Add($"Production : {(n > 1 ? $"{n} groupes froids en parallèle" : "groupe froid")}{(c.puissanceDonnee ? $", {Fmt.n(pTot, 0)} kW" : " (puissance à calculer)")}, eau glacée {Fmt.n(c.regimeDepart, 0)}/{Fmt.n(c.regimeRetour, 0)} °C, une pompe avec filtre et clapet par groupe");
        c.lignes.Add("Collecteurs aller et retour verticaux, un départ par ligne");
        foreach (var ci in circuits)
            c.lignes.Add($"Départ « {(ci.nom.Trim() == "" ? "sans nom" : ci.nom.Trim())} » : ballon froid, pompe à vitesse variable, vase et soupape, {ci.nombre} batterie{(ci.nombre > 1 ? "s" : "")} froide{(ci.nombre > 1 ? "s" : "")} avec vanne d'équilibrage et vanne 2 voies{(ci.plus.Count > 0 ? ", " + string.Join(", ", ci.plus) : "")}");
        return (b.s, c);
    }

    /// Fluide de l'eau glacée : de l'eau, sauf antigel demandé (règle EG-FLUIDE-NON-DIT).
    static void fluide(Schema s, Fiche f, Comprehension c)
    {
        var t = f.fluide;
        s.temperature = (c.regimeDepart + c.regimeRetour) / 2;
        s.fluide = t.Contains("ethyl") ? "meg30" : t.Contains("glycol") || t.Contains("propyl") || t.Contains("mpg") ? (t.Contains("40") ? "mpg40" : "mpg30") : "eau";
        if (s.fluide == "eau") c.questions.Add("Antigel non dit : le circuit est dessiné en eau ; à préciser s'il peut geler (eau glycolée).");
    }
}
