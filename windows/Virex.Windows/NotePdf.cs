// Note de calcul PDF (A4) : en-tête de l'entreprise, cartouche, hypothèses, résultats et vérifications,
// justification, références. Même plan que la note du Mac (Sources/Virex/Core/NotePDF.swift).
// Les données viennent du cœur (CalcResult) ; ici, uniquement la mise en page.
using Virex.Core;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace Virex.Windows;

/// Renseignements propres à une note : affaire, indice, client, observations.
/// `Cartouche` : modèle de cartouche choisi (nul = cartouche standard de la note).
sealed record NoteContext(string Affaire = "", string Indice = "A", string Client = "", string Comment = "", Cartouche? Cartouche = null);

/// Une donnée d'entrée imprimée dans les hypothèses.
sealed record Hypothese(string Groupe, string Libelle, string Valeur);

static class NotePdf
{
    /// Hypothèses d'un calculateur : les champs visibles pour la saisie en cours, groupés comme dans le formulaire.
    public static List<Hypothese> Hypotheses(Calculator calc, Dictionary<string, Value> values)
    {
        var saisie = new Inputs(values, calc.fields);
        var liste = new List<Hypothese>();
        foreach (var f in calc.fields)
        {
            if (!calc.isVisible(f, saisie)) continue;
            string v = f.kind switch
            {
                FieldKind.number => Fmt.u(saisie.num(f.id), f.unit),
                FieldKind.choice => saisie.choiceLabel(f.id),
                FieldKind.toggle => saisie.@bool(f.id) ? "oui" : "non",
                _ => saisie.str(f.id),
            };
            liste.Add(new Hypothese(f.group, f.label, v));
        }
        return liste;
    }

    public static void Write(string chemin, string titre, string categorie, string resume, List<Hypothese> hypotheses, CalcResult r,
                             List<string> references, List<string> limites, NoteContext ctx, Company entreprise, Sk? schema = null)
    {
        var n = new Rendu(titre, ctx, entreprise);
        Corps(n, categorie, resume, hypotheses, r, references, limites, ctx, schema);
        n.Fin();
        n.Enregistrer(chemin);
    }

    /// Une entrée de la note de projet : un calcul (ou un schéma) déjà prêt à imprimer.
    /// V-09 : `Numero`, `Reference`, `Principal` (résultat principal ou motif), `Emission` (ligne d'émission) et `Alerte` font la
    /// ligne du bordereau ; `PdfEmis` : note déjà émise, jointe telle quelle à la place du calcul d'aujourd'hui.
    public sealed record Entree(string Titre, string Categorie, string Resume, List<Hypothese> Hypotheses, CalcResult R,
                                List<string> References, List<string> Limites, NoteContext Ctx, Sk? Schema = null,
                                int Numero = 0, string Reference = "", string Principal = "", string? Emission = null, bool Alerte = false,
                                byte[]? PdfEmis = null);

    /// Calculs d'une affaire pour la note de projet (V-09) : toutes les pièces, numérotées à partir de `premier` ; une pièce
    /// déjà émise joint sa dernière note émise ; une pièce impossible a sa page, avec son motif et ses valeurs enregistrées.
    public static List<Entree> EntreesCalculs(Project p, NoteContext ctx, string? archives, int premier, List<(string titre, string msg)> erreurs)
    {
        var entrees = new List<Entree>();
        foreach (var pc in Dossier.Pieces(p, archives, premier))
        {
            var c = pc.Calcul;
            var ligne = pc.EtatEmission;
            var cadre = ctx with { Indice = pc.IndiceJoint, Comment = c.Comment };
            if (pc.Archive != null)
                entrees.Add(new(pc.Titre, pc.Calculateur?.category.name ?? "", "", [], pc.Resultat ?? CalcResult.failure(""), [], [], cadre,
                                Numero: pc.Numero, Reference: pc.Reference, Principal: pc.PrincipalTexte, Emission: ligne?.Texte, Alerte: ligne?.Alerte ?? false,
                                PdfEmis: pc.Archive));
            else if (pc.Calculateur is { } calc && pc.Valeurs != null && pc.Resultat != null && pc.Motif == null)
                entrees.Add(new(pc.Titre, calc.category.name, calc.summary, Hypotheses(calc, pc.Valeurs), pc.Resultat,
                                calc.references, calc.limits, cadre,
                                Numero: pc.Numero, Reference: pc.Reference, Principal: pc.PrincipalTexte, Emission: ligne?.Texte, Alerte: ligne?.Alerte ?? false));
            else
            {
                // Pièce impossible : une page à son numéro, avec le motif et les valeurs enregistrées (rien n'est perdu ni deviné)
                erreurs.Add(($"Calcul « {pc.Titre} » impossible", pc.Motif ?? ""));
                var saisies = c.Values.OrderBy(kv => kv.Key).Select(kv => new Hypothese("Valeurs enregistrées", kv.Key, kv.Value.ToValue().asText)).ToList();
                entrees.Add(new(pc.Titre, $"Impossible à émettre avec cette version (calcul {c.CalculatorId}, réf. {pc.Reference})", "", saisies,
                                CalcResult.failure(pc.Motif ?? "calcul impossible"), [], [], cadre,
                                Numero: pc.Numero, Reference: pc.Reference, Principal: "impossible : " + (pc.Motif ?? ""), Emission: ligne?.Texte, Alerte: ligne?.Alerte ?? false));
            }
        }
        return entrees;
    }

    /// Note de projet : page de garde avec le sommaire, puis chaque calcul et schéma du projet sur ses propres pages.
    public static void WriteProjet(string chemin, string projet, string detail, NoteContext ctx, Company entreprise, List<Entree> entrees)
    {
        var n = new Rendu(projet, ctx, entreprise, "Note de projet");
        n.Garde(projet, detail, entrees);
        foreach (var e in entrees)
        {
            if (e.PdfEmis != null) { n.ImporterPdf(e.PdfEmis); continue; }   // la note remise, telle quelle
            n.SautDePage(e.Titre, e.Ctx);
            Corps(n, e.Categorie, e.Resume, e.Hypotheses, e.R, e.References, e.Limites, e.Ctx, e.Schema);
        }
        n.Fin();
        n.Enregistrer(chemin);
    }

    /// Contenu d'un calcul : titre et cartouche, hypothèses, résultats, figures, justification, références.
    static void Corps(Rendu n, string categorie, string resume, List<Hypothese> hypotheses, CalcResult r,
                      List<string> references, List<string> limites, NoteContext ctx, Sk? schema)
    {
        n.Titre(categorie, resume);

        if (hypotheses.Count > 0)
        {
            n.Section("1", "Hypothèses et données d'entrée");
            foreach (var groupe in hypotheses.Select(h => h.Groupe).Distinct())
            {
                n.SousTitre(groupe);
                foreach (var h in hypotheses.Where(h => h.Groupe == groupe)) n.Donnee(h.Libelle, h.Valeur);
            }
        }

        n.Section(hypotheses.Count > 0 ? "2" : "1", "Résultats et vérifications");
        if (r.error != null) n.Encadre("Calcul impossible", r.error, Rendu.Rouge);
        else
        {
            foreach (var k in r.keyResults.Where(k => k.highlight)) n.ResultatPrincipal(k.label, k.unit.Length > 0 ? $"{k.value} {k.unit}" : k.value);
            foreach (var k in r.keyResults.Where(k => !k.highlight)) n.Donnee(k.label, k.unit.Length > 0 ? $"{k.value} {k.unit}" : k.value);
            if (r.checks.Count > 0)
            {
                n.Espace(6);
                n.Tableau(["Vérification", "Calculé", "Limite", "Utilisation", "Statut"],
                          r.checks.Select(c => new List<string> { c.label, c.computed, c.limit, Taux.De(c) is double t ? $"{Fmt.n(t * 100, 0)} %" : "-", c.status.label() }).ToList(),
                          poids: [3.0, 1.3, 1.5, 0.9, 1.1], statuts: r.checks.Select(c => c.status).ToList());
            }
            var (texte, couleur) = r.globalStatus switch
            {
                Status.ok => ("CONCLUSION : dimensionnement conforme aux vérifications ci-dessus", Rendu.Vert),
                Status.warning => ("CONCLUSION : conforme, mais taux d'utilisation élevé - à vérifier", Rendu.Orange),
                Status.fail => ("CONCLUSION : NON CONFORME - redimensionnement nécessaire", Rendu.Rouge),
                _ => ("CONCLUSION : résultats indicatifs, sans vérification normative", Rendu.Gris),
            };
            n.Espace(4);
            n.Encadre("", texte, couleur);

            if (schema != null) n.Figure("Schéma", schema, []);
            foreach (var c in r.charts)
            {
                var sk = new Sk(PsychroDraw.Width, PsychroDraw.Height);
                try { PsychroDraw.Draw(sk, c); } catch (Exception) { }
                n.Figure(c.title, sk, PsychroDraw.Legend(c));
            }
            foreach (var f in r.figures)
            {
                if (schema != null && f.kind == "pid") continue;   // déjà dessiné, avec ses calculs
                if (!FigureDraw.Sait(f.kind)) continue;
                n.Figure(f.title, FigureDraw.Sketch(f), f.legend);
            }
            foreach (var t in r.tables) { n.SousTitre(t.title); n.Tableau(t.headers, t.rows, surligne: t.highlightRow); }

            if (r.steps.Count > 0)
            {
                n.Section(hypotheses.Count > 0 ? "3" : "2", "Justification du calcul");
                foreach (var s in r.steps) n.Etape(s);
            }
        }

        int num = (hypotheses.Count > 0 ? 3 : 2) + (r.error == null && r.steps.Count > 0 ? 1 : 0);
        n.Section(num.ToString(), "Références normatives et limites de validité");
        if (references.Count > 0) { n.SousTitre("Références"); foreach (var x in references) n.Puce(x); }
        if (limites.Count > 0) { n.SousTitre("Limites de validité"); foreach (var x in limites) n.Puce(x); }
        if (r.notes.Count > 0) { n.SousTitre("Remarques"); foreach (var x in r.notes) n.Puce(x); }
        if (ctx.Comment.Trim().Length > 0) { n.SousTitre("Observations du rédacteur"); n.Paragraphe(ctx.Comment.Trim()); }
    }

    /// Plan seul sur une feuille A3 en paysage : le dessin (cadre, cartouche, schéma) occupe la page.
    /// `a4` : feuille A4 paysage (dessins des calculs), sinon A3 (plans P&ID).
    public static void WritePlan(string chemin, string titre, Sk sk, bool a4 = false) => WritePlan(chemin, titre, [sk], a4);

    /// Un plan sur plusieurs folios : une page A3 en paysage par dessin.
    public static void WritePlan(string chemin, string titre, IReadOnlyList<Sk> pages, bool a4 = false)
    {
        var doc = new PdfDocument();
        doc.Info.Title = titre;
        doc.Info.Creator = "Virex";
        foreach (var sk in pages) Page(doc, sk, a4);
        doc.Save(chemin);
    }

    static void Page(PdfDocument doc, Sk sk, bool a4)
    {
        var p = doc.AddPage();
        p.Size = a4 ? PdfSharp.PageSize.A4 : PdfSharp.PageSize.A3;
        p.Orientation = PdfSharp.PageOrientation.Landscape;
        using var g = XGraphics.FromPdfPage(p);
        double L = p.Width.Point, H = p.Height.Point, marge = 20;
        double k = Math.Min((L - 2 * marge) / sk.bounds.width, (H - 2 * marge) / sk.bounds.height);
        g.TranslateTransform((L - sk.bounds.width * k) / 2, (H - sk.bounds.height * k) / 2);
        g.ScaleTransform(k);
        foreach (var op in sk.pdf) { try { op(g); } catch (Exception) { } }
    }

    /// Mise en page : curseur vertical, saut de page automatique, en-tête courant et numéro de page.
    sealed class Rendu
    {
        const double L = 595.28, Ht = 841.89, M = 42, Bas = Ht - M - 16;
        const double Larg = L - 2 * M;
        public static readonly XColor Encre = XColor.FromArgb(255, 33, 33, 33), Doux = XColor.FromArgb(255, 105, 105, 105), Trait = XColor.FromArgb(255, 205, 205, 205);
        public static readonly XColor Vert = XColor.FromArgb(255, 46, 158, 91), Orange = XColor.FromArgb(255, 214, 128, 0), Rouge = XColor.FromArgb(255, 200, 45, 50), Gris = XColor.FromArgb(255, 90, 110, 140);
        static readonly XColor Bleu = XColor.FromArgb(255, 26, 102, 199);

        readonly PdfDocument doc = new();
        // Titre et contexte du calcul en cours : ils changent d'un calcul à l'autre dans une note de projet.
        string titre; NoteContext ctx; readonly Company co;
        readonly string genre;
        XGraphics g = null!;
        bool ouverte;   // une page de la note est en cours de dessin (faux juste après une note émise jointe)
        double y;
        int page;

        public Rendu(string titre, NoteContext ctx, Company co, string genre = "Note de calcul")
        {
            this.titre = titre; this.ctx = ctx; this.co = co; this.genre = genre;
            doc.Info.Title = genre + " - " + titre;
            doc.Info.Author = co.Author;
            doc.Info.Creator = "Virex";
            NouvellePage();
        }

        static XFont F(double size, bool bold = false) => PdfFonts.Get(size, bold);
        static XSolidBrush B(XColor c) => new(c);

        void NouvellePage()
        {
            if (ouverte) g.Dispose();
            var p = doc.AddPage();
            p.Size = PdfSharp.PageSize.A4;
            g = XGraphics.FromPdfPage(p);
            ouverte = true;
            page++;
            // Pied de page
            g.DrawLine(new XPen(Trait, 0.5), M, Ht - M - 4, L - M, Ht - M - 4);
            g.DrawString("Virex - logiciel gratuit créé par Thomas RAT, Enzo DEMAILLY et Ethan DILLY", F(7.5), B(Doux), M, Ht - M + 7);
            string num = $"Page {page}";
            g.DrawString(num, F(7.5), B(Doux), L - M - g.MeasureString(num, F(7.5)).Width, Ht - M + 7);
            if (page == 1) EnTete(); else EnTeteCourant();
        }

        void EnTete()
        {
            double x = M; y = M;
            if (co.Logo is { Length: > 0 } logo)
            {
                try
                {
                    using var img = XImage.FromStream(new MemoryStream(logo, 0, logo.Length, false, true));
                    double h = 46, w = Math.Min(120, h * img.PixelWidth / Math.Max(1, img.PixelHeight));
                    h = w * img.PixelHeight / Math.Max(1, img.PixelWidth);
                    g.DrawImage(img, x, y, w, h);
                    x += w + 12;
                }
                catch (Exception) { }
            }
            double droite = L - M - 150;
            g.DrawString(Couper(co.Name, F(14, true), droite - x - 8), F(14, true), B(Encre), x, y + 14);
            double yy = y + 27;
            foreach (var ligne in new[] { co.Trade, co.Address, string.Join("  ·  ", new[] { co.Phone, co.Email }.Where(s => s.Length > 0)), co.Siret.Length > 0 ? "SIRET " + co.Siret : "" })
            {
                if (ligne.Length == 0) continue;
                g.DrawString(Couper(ligne, F(8.5), droite - x - 8), F(8.5), B(Doux), x, yy);
                yy += 11;
            }
            g.DrawString("Établi avec Virex", F(8.5, true), B(Encre), droite, y + 13);
            g.DrawString("logiciel libre et gratuit", F(8), B(Doux), droite, y + 25);
            y = Math.Max(yy, y + 52) + 2;
            g.DrawLine(new XPen(Encre, 1), M, y, L - M, y);
            y += 16;
        }

        void EnTeteCourant()
        {
            y = M;
            g.DrawString(Couper(genre + " - " + titre, F(8.5, true), Larg - 160), F(8.5, true), B(Encre), M, y + 9);
            string d = string.Join("  ·  ", new[] { ctx.Affaire, "indice " + ctx.Indice }.Where(s => s.Trim().Length > 0));
            g.DrawString(d, F(8), B(Doux), L - M - g.MeasureString(d, F(8)).Width, y + 9);
            y += 14;
            g.DrawLine(new XPen(Trait, 0.6), M, y, L - M, y);
            y += 12;
        }

        string Couper(string s, XFont f, double max)
        {
            if (g.MeasureString(s, f).Width <= max) return s;
            while (s.Length > 3 && g.MeasureString(s + "…", f).Width > max) s = s[..^1];
            return s.TrimEnd() + "…";
        }

        /// Coupe un texte en lignes qui tiennent dans `max` points.
        List<string> Lignes(string s, XFont f, double max)
        {
            var res = new List<string>();
            foreach (var para in s.Replace("\r", "").Split('\n'))
            {
                string cur = "";
                foreach (var mot0 in para.Split(' '))
                {
                    string mot = mot0;
                    while (g.MeasureString(mot, f).Width > max && mot.Length > 1)
                    {
                        int k = mot.Length - 1;
                        while (k > 1 && g.MeasureString(mot[..k], f).Width > max) k--;
                        if (cur.Length > 0) { res.Add(cur); cur = ""; }
                        res.Add(mot[..k]); mot = mot[k..];
                    }
                    string essai = cur.Length == 0 ? mot : cur + " " + mot;
                    if (g.MeasureString(essai, f).Width <= max) cur = essai;
                    else { res.Add(cur); cur = mot; }
                }
                res.Add(cur);
            }
            return res;
        }

        void Place(double h) { if (y + h > Bas) NouvellePage(); }
        public void Espace(double h) => y += h;

        void Texte(string s, double x, double larg, XFont f, XColor c, double interligne)
        {
            foreach (var l in Lignes(s, f, larg))
            {
                Place(interligne);
                g.DrawString(l, f, B(c), x, y + interligne * 0.76);
                y += interligne;
            }
        }

        /// Note déjà émise (V-09) : ses pages sont jointes telles quelles, sans rien redessiner.
        public void ImporterPdf(byte[] octets)
        {
            using var source = PdfReader.Open(new MemoryStream(octets), PdfDocumentOpenMode.Import);
            if (ouverte) { g.Dispose(); ouverte = false; }
            foreach (var pg in source.Pages) doc.AddPage(pg);
            page += source.PageCount;
        }

        /// Calcul suivant d'une note de projet : nouvelle page, avec son titre et son contexte (indice, observations).
        public void SautDePage(string titreCalcul, NoteContext ctxCalcul)
        {
            titre = titreCalcul; ctx = ctxCalcul;
            NouvellePage();
        }

        /// Page de garde de la note de projet : nom, description, cartouche, puis le sommaire numéroté.
        public void Garde(string projet, string detail, List<Entree> sommaire)
        {
            y += 60;
            g.DrawString("NOTE DE CALCUL DU PROJET", F(10, true), B(Bleu), M, y);
            y += 12;
            Texte(projet, M, Larg, F(24, true), Encre, 28);
            if (detail.Length > 0) Texte(detail, M, Larg, F(10), Doux, 13);
            y += 10;
            Titre("", "", cartoucheSeul: true);
            y += 10;
            // Bordereau des pièces (V-09) : chaque pièce de la note, avec son indice, sa référence et son résultat principal (ou son motif)
            Section("", $"Bordereau des pièces ({sommaire.Count})");
            void EnTetes()
            {
                Place(14);
                foreach (var (t, x) in new[] { ("N°", 0.0), ("Pièce", 26.0), ("Ind.", Larg * 0.47), ("Réf.", Larg * 0.53), ("Résultat principal ou motif", Larg * 0.64) })
                    g.DrawString(t, F(7.5, true), B(Doux), M + x, y + 9);
                y += 14;
            }
            EnTetes();
            for (int k = 0; k < sommaire.Count; k++)
            {
                var e = sommaire[k];
                // Ligne d'émission entière, sur autant de lignes qu'il faut (aucun écart ne doit disparaître)
                var emission = e.Emission == null ? [] : Lignes(e.Emission, F(7), Larg - 26);
                double h = 16 + 10 * emission.Count;
                if (y + h > Bas) { NouvellePage(); EnTetes(); }
                g.DrawString($"{(e.Numero > 0 ? e.Numero : k + 1)}.", F(9, true), B(Encre), M, y + 10);
                g.DrawString(Couper(e.Titre, F(9), Larg * 0.47 - 30), F(9), B(Encre), M + 26, y + 10);
                g.DrawString(e.Ctx.Indice, F(9), B(Encre), M + Larg * 0.47, y + 10);
                g.DrawString(e.Reference, F(7.5), B(Doux), M + Larg * 0.53, y + 10);
                bool impossible = e.R.error != null && e.PdfEmis == null;
                g.DrawString(Couper(e.Principal, F(7.5), Larg * 0.36), F(7.5), B(impossible ? Rouge : Doux), M + Larg * 0.64, y + 10);
                for (int i = 0; i < emission.Count; i++) g.DrawString(emission[i], F(7), B(e.Alerte ? Rouge : Doux), M + 26, y + 20 + 10 * i);
                y += h;
            }
            if (sommaire.Count == 0) Paragraphe("Ce projet ne contient encore aucun calcul ni schéma.");
        }

        public void Titre(string categorie, string resume, bool cartoucheSeul = false)
        {
            if (!cartoucheSeul)
            {
            g.DrawString("NOTE DE CALCUL", F(8.5, true), B(Bleu), M, y + 8);
            y += 13;
            Texte(titre, M, Larg, F(18, true), Encre, 22);
            if (categorie.Length > 0) Texte(categorie, M, Larg, F(9, true), Doux, 12);
            if (resume.Length > 0) Texte(resume, M, Larg, F(9), Doux, 12);
            y += 8;
            }
            // Cartouche : affaire, indice, rédacteur, date (+ client). Avec un modèle personnalisé : affaire et indice,
            // puis les 8 cases du modèle (2 rangées de 4), comme sur les plans.
            var modele = ctx.Cartouche;
            var cases = modele == null
                ? new List<(string, string, double)>
                {
                    ("Affaire", ctx.Affaire.Trim().Length == 0 ? "-" : ctx.Affaire, 0.40), ("Indice", ctx.Indice, 0.12),
                    ("Rédacteur", co.Author.Trim().Length == 0 ? "-" : co.Author, 0.28), ("Date", DateTime.Now.ToString("dd/MM/yyyy"), 0.20),
                }
                : new List<(string, string, double)> { ("Affaire", ctx.Affaire.Trim().Length == 0 ? "-" : ctx.Affaire, 0.80), ("Indice", ctx.Indice, 0.20) };
            if (modele != null && modele.Titre.Trim().Length > 0)
            {
                g.DrawRectangle(new XPen(Encre, 0.7), B(XColor.FromArgb(255, 236, 240, 246)), M, y, Larg, 18);
                string tt = Couper(modele.Titre.Trim(), F(9.5, true), Larg - 12);
                g.DrawString(tt, F(9.5, true), B(Encre), M + (Larg - g.MeasureString(tt, F(9.5, true)).Width) / 2, y + 12.5);
                y += 18;
            }
            double h = 30, x = M;
            g.DrawRectangle(new XPen(Encre, 0.7), M, y, Larg, h);
            foreach (var (nom, val, part) in cases)
            {
                double w = Larg * part;
                if (x > M) g.DrawLine(new XPen(Trait, 0.6), x, y, x, y + h);
                g.DrawString(nom.ToUpperInvariant(), F(6.5, true), B(Doux), x + 6, y + 10);
                g.DrawString(Couper(val, F(9.5, true), w - 12), F(9.5, true), B(Encre), x + 6, y + 23);
                x += w;
            }
            y += h;
            if (modele != null)
            {
                // Les mots entre accolades valent pour une note : pas de fluide ni de température de schéma.
                string Valeur(string v) => v.Replace("{date}", DateTime.Now.ToString("dd/MM/yyyy")).Replace("{objet}", titre).Replace("{format}", "A4")
                                            .Replace("{fluide}", "-").Replace("{temperature}", "-");
                var perso = modele.Cases.Where(c => c.Titre.Trim().Length > 0).Take(8).ToList();
                for (int debut = 0; debut < perso.Count; debut += 4)
                {
                    var rang = perso.Skip(debut).Take(4).ToList();
                    double w = Larg / 4;
                    g.DrawRectangle(new XPen(Encre, 0.7), M, y, Larg, h);
                    for (int k = 0; k < rang.Count; k++)
                    {
                        double xc = M + k * w;
                        if (k > 0) g.DrawLine(new XPen(Trait, 0.6), xc, y, xc, y + h);
                        g.DrawString(Couper(rang[k].Titre.ToUpperInvariant(), F(6.5, true), w - 12), F(6.5, true), B(Doux), xc + 6, y + 10);
                        g.DrawString(Couper(Valeur(rang[k].Valeur), F(9.5, true), w - 12), F(9.5, true), B(Encre), xc + 6, y + 23);
                    }
                    y += h;
                }
            }
            if (ctx.Client.Trim().Length > 0)
            {
                g.DrawRectangle(new XPen(Encre, 0.7), M, y, Larg, 18);
                g.DrawString("CLIENT", F(6.5, true), B(Doux), M + 6, y + 12);
                g.DrawString(Couper(ctx.Client, F(9), Larg - 60), F(9), B(Encre), M + 48, y + 12.5);
                y += 18;
            }
            y += 14;
        }

        public void Section(string num, string texte)
        {
            y += 8;
            Place(60);
            g.DrawRectangle(B(XColor.FromArgb(255, 236, 240, 246)), M, y, Larg, 19);
            g.DrawRectangle(B(Bleu), M, y, 4, 19);
            g.DrawString((num.Length > 0 ? $"{num}.  " : "") + texte.ToUpperInvariant(), F(9.5, true), B(Encre), M + 12, y + 13);
            y += 27;
        }

        public void SousTitre(string s)
        {
            y += 5;
            // Assez de place pour le titre et le début de ce qui suit (en-tête et premières lignes d'un tableau) :
            // sinon le titre resterait seul en bas de page.
            Place(80);
            Texte(s, M, Larg, F(9.5, true), Bleu, 13);
            y += 2;
        }

        /// Ligne « libellé ……… valeur ».
        public void Donnee(string libelle, string valeur)
        {
            double wv = Larg * 0.42, wl = Larg - wv - 10;
            var ll = Lignes(libelle, F(9), wl); var lv = Lignes(valeur, F(9, true), wv);
            double h = Math.Max(ll.Count, lv.Count) * 12 + 2;
            Place(h);
            for (int k = 0; k < ll.Count; k++) g.DrawString(ll[k], F(9), B(Doux), M + 4, y + 9.5 + k * 12);
            for (int k = 0; k < lv.Count; k++) g.DrawString(lv[k], F(9, true), B(Encre), M + wl + 10, y + 9.5 + k * 12);
            y += h;
            g.DrawLine(new XPen(XColor.FromArgb(255, 232, 232, 232), 0.4), M, y - 0.5, L - M, y - 0.5);
        }

        public void ResultatPrincipal(string libelle, string valeur)
        {
            var lv = Lignes(valeur, F(17, true), Larg - 24);
            double h = 22 + lv.Count * 21;
            Place(h + 6);
            g.DrawRoundedRectangle(new XPen(Bleu, 1), B(XColor.FromArgb(255, 240, 246, 254)), M, y, Larg, h, 8, 8);
            g.DrawString(Couper(libelle, F(8.5), Larg - 24), F(8.5), B(Doux), M + 12, y + 14);
            for (int k = 0; k < lv.Count; k++) g.DrawString(lv[k], F(17, true), B(Encre), M + 12, y + 34 + k * 21);
            y += h + 8;
        }

        public void Encadre(string titreBloc, string corps, XColor couleur)
        {
            var lignes = Lignes(corps, F(9, titreBloc.Length == 0), Larg - 24);
            double h = lignes.Count * 12 + (titreBloc.Length > 0 ? 24 : 12);
            Place(h + 4);
            g.DrawRectangle(B(XColor.FromArgb(28, couleur.R, couleur.G, couleur.B)), M, y, Larg, h);
            g.DrawRectangle(B(couleur), M, y, 4, h);
            double yy = y + 6;
            if (titreBloc.Length > 0) { g.DrawString(titreBloc, F(9.5, true), B(couleur), M + 12, yy + 9); yy += 13; }
            foreach (var l in lignes) { g.DrawString(l, F(9, titreBloc.Length == 0), B(Encre), M + 12, yy + 9); yy += 12; }
            y += h + 6;
        }

        public void Puce(string s)
        {
            var lignes = Lignes(s, F(8.8), Larg - 16);
            for (int k = 0; k < lignes.Count; k++)
            {
                Place(11.5);
                if (k == 0) g.DrawString("•", F(8.8), B(Doux), M + 4, y + 8.8);
                g.DrawString(lignes[k], F(8.8), B(Encre), M + 14, y + 8.8);
                y += 11.5;
            }
            y += 1.5;
        }

        public void Paragraphe(string s) { Texte(s, M + 4, Larg - 8, F(9), Encre, 12); y += 3; }

        public void Etape(Step s)
        {
            Place(40);
            Texte(s.label, M + 4, Larg - 8, F(9, true), Encre, 12);
            if (s.formula.Length > 0) Texte(s.formula, M + 14, Larg - 18, F(9), Encre, 12);
            if (s.substituted.Length > 0) Texte(s.substituted, M + 14, Larg - 18, F(8.5), Doux, 11.5);
            if (s.result.Length > 0) Texte("→ " + s.result, M + 14, Larg - 18, F(9, true), Bleu, 12);
            y += 5;
        }

        public void Tableau(List<string> entetes, List<List<string>> lignes, double[]? poids = null, int? surligne = null, List<Status>? statuts = null)
        {
            int n = Math.Max(entetes.Count, lignes.Count > 0 ? lignes.Max(r => r.Count) : 0);
            if (n == 0) return;
            // Largeurs : selon les poids donnés ; sinon chaque colonne reçoit au moins la largeur de son mot le plus long
            // (un nombre n'est jamais coupé), et le reste est partagé selon la longueur du contenu. La police rétrécit si besoin.
            var w = new double[n];
            double taille = 8.4;
            if (poids != null)
            {
                for (int k = 0; k < n; k++) w[k] = k < poids.Length ? poids[k] : 1;
                double somme = w.Sum();
                for (int k = 0; k < n; k++) w[k] = w[k] / somme * Larg;
            }
            else
            {
                var mini = new double[n]; var naturel = new double[n];
                foreach (var essai in new[] { 8.4, 7.6, 7.0, 6.4, 5.8, 5.2 })
                {
                    taille = essai;
                    var f = F(taille, true);
                    for (int k = 0; k < n; k++)
                    {
                        mini[k] = 0; naturel[k] = 0;
                        var cellules = lignes.Where(r => k < r.Count).Select(r => r[k]).ToList();
                        if (k < entetes.Count) cellules.Add(entetes[k]);
                        foreach (var c in cellules)
                        {
                            naturel[k] = Math.Max(naturel[k], g.MeasureString(c, f).Width + 9);
                            foreach (var mot in c.Split(' ')) mini[k] = Math.Max(mini[k], g.MeasureString(mot, f).Width + 9);
                        }
                        naturel[k] = Math.Min(naturel[k], Larg * 0.42);
                        mini[k] = Math.Min(mini[k], naturel[k]);
                    }
                    if (mini.Sum() <= Larg) break;
                }
                double reste = Math.Max(0, Larg - mini.Sum()), marge = Enumerable.Range(0, n).Sum(k => naturel[k] - mini[k]);
                for (int k = 0; k < n; k++) w[k] = mini[k] + (marge > 0 ? Math.Min(reste, marge) * (naturel[k] - mini[k]) / marge : 0);
                // S'il reste de la place, on l'ajoute partout pour occuper toute la largeur
                double libre = Larg - w.Sum();
                if (libre > 0) for (int k = 0; k < n; k++) w[k] += libre / n;
                else { double s = w.Sum(); for (int k = 0; k < n; k++) w[k] = w[k] / s * Larg; }
            }
            double inter = taille + 2.6;

            void Ligne(List<string> cellules, bool entete, bool marque, Status? statut)
            {
                var f = F(taille, entete || marque);
                var cs = Enumerable.Range(0, n).Select(k => Lignes(k < cellules.Count ? cellules[k] : "", f, w[k] - 8)).ToList();
                double h = cs.Max(c => c.Count) * inter + 5;
                if (y + h > Bas) { NouvellePage(); if (!entete) Ligne(entetes, true, false, null); }
                if (entete) g.DrawRectangle(B(XColor.FromArgb(255, 236, 240, 246)), M, y, Larg, h);
                else if (marque) g.DrawRectangle(B(XColor.FromArgb(255, 222, 235, 252)), M, y, Larg, h);
                double x = M;
                for (int k = 0; k < n; k++)
                {
                    var couleur = entete ? Doux : Encre;
                    var police = f;
                    if (!entete && statut != null && k == n - 1)
                    {
                        couleur = statut.Value switch { Status.ok => Vert, Status.warning => Orange, Status.fail => Rouge, _ => Gris };
                        police = F(taille, true);
                    }
                    for (int j = 0; j < cs[k].Count; j++) g.DrawString(cs[k][j], police, B(couleur), x + 4, y + 2.5 + taille * 0.82 + j * inter);
                    x += w[k];
                }
                y += h;
                g.DrawLine(new XPen(Trait, 0.4), M, y, L - M, y);
            }

            Place(40);
            g.DrawLine(new XPen(Trait, 0.4), M, y, L - M, y);
            if (entetes.Count > 0) Ligne(entetes, true, false, null);
            for (int k = 0; k < lignes.Count; k++) Ligne(lignes[k], false, k == surligne, statuts != null && k < statuts.Count ? statuts[k] : null);
            y += 8;
        }

        /// Schéma ou diagramme : rejoué en traits vectoriels à partir du dessin (Sk).
        public void Figure(string nom, Sk sk, List<string> legende)
        {
            double larg = Math.Min(Larg, sk.bounds.width > 600 ? Larg : 440);
            double k = larg / sk.bounds.width, h = sk.bounds.height * k;
            if (h > Bas - M - 60) { k *= (Bas - M - 60) / h; h = sk.bounds.height * k; larg = sk.bounds.width * k; }
            y += 4;
            Place(h + 22 + legende.Count * 10);
            g.DrawString(nom, F(9.5, true), B(Bleu), M, y + 9);
            y += 15;
            double x = M + (Larg - larg) / 2;
            var etat = g.Save();
            g.TranslateTransform(x, y);
            g.ScaleTransform(k);
            g.IntersectClip(new XRect(0, 0, sk.bounds.width, sk.bounds.height));
            foreach (var op in sk.pdf) { try { op(g); } catch (Exception) { } }
            g.Restore(etat);
            g.DrawRectangle(new XPen(Trait, 0.5), x, y, larg, h);
            y += h + 5;
            foreach (var l in legende) Texte(l, M + 4, Larg - 8, F(7.8), Doux, 10);
            y += 6;
        }

        public void Fin()
        {
            if (!ouverte) NouvellePage();   // la dernière pièce était une note émise jointe
            y += 10;
            const string avis = "Cette note de calcul est établie sous la responsabilité de son rédacteur, à partir des hypothèses déclarées ci-dessus. "
                + "Les résultats ne valent que pour ces hypothèses. Pour tout calcul réglementaire opposable (structure, sécurité incendie, accessibilité), "
                + "la validation par un bureau d'études ou un ingénieur habilité reste nécessaire.";
            var lignes = Lignes(avis, F(7.8), Larg - 190);
            double h = Math.Max(lignes.Count * 10 + 6, 62);
            Place(h + 4);
            for (int k = 0; k < lignes.Count; k++) g.DrawString(lignes[k], F(7.8), B(Doux), M, y + 8 + k * 10);
            double x = L - M - 170;
            g.DrawRectangle(new XPen(Encre, 0.6), x, y, 170, 60);
            g.DrawString("Signature du rédacteur", F(7.6), B(Doux), x + 6, y + 11);
            y += h;
        }

        public void Enregistrer(string chemin)
        {
            if (ouverte) g.Dispose();
            doc.Save(chemin);
        }
    }
}
