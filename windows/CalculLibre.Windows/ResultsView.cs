// Affichage d’un CalcResult du cœur : résultats clés, vérifications, dessins, tableaux, justification, remarques.
using CalculLibre.Core;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace CalculLibre.Windows;

static class ResultsView
{
    /// Remplit `resultats` avec un CalcResult. `figures` : faux pour ne pas redessiner un schéma déjà affiché.
    /// `methodeEnHaut` : les limites de validité (hypothèses) et les références sont montrées en tête, dans un bloc repliable,
    /// au lieu d'être listées en bas.
    public static void Fill(StackPanel resultats, CalcResult r, List<string> references, List<string> limits, bool figures = true, bool methodeEnHaut = false)
    {
        resultats.Children.Clear();
        if (methodeEnHaut && (limits.Count > 0 || references.Count > 0))
        {
            var contenu = new StackPanel { Spacing = 4 };
            if (limits.Count > 0)
            {
                contenu.Children.Add(Ui.Text("Hypothèses et limites de validité", 13, bold: true));
                foreach (var l in limits) contenu.Children.Add(Ui.Text("• " + l, 13, color: Ui.Secondaire));
            }
            if (references.Count > 0)
            {
                var t = Ui.Text("Méthode et références", 13, bold: true);
                if (limits.Count > 0) t.Margin = new Thickness(0, 8, 0, 0);
                contenu.Children.Add(t);
                foreach (var l in references) contenu.Children.Add(Ui.Text("• " + l, 13, color: Ui.Secondaire));
            }
            string resume = limits.Count > 0 ? (limits.Count == 1 ? "1 hypothèse" : $"{limits.Count} hypothèses") + (references.Count > 0 ? $" · {references.Count} référence(s)" : "")
                                             : $"{references.Count} référence(s)";
            var bloc = new Expander
            {
                Header = "Méthode et hypothèses — " + resume, Content = contenu, IsExpanded = Store.D.MethodeOuverte,
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            // L'appli retient si l'utilisateur préfère le bloc ouvert ou replié.
            bloc.Expanding += (_, _) => { if (!Store.D.MethodeOuverte) { Store.D.MethodeOuverte = true; Store.Save(); } };
            bloc.Collapsed += (_, _) => { if (Store.D.MethodeOuverte) { Store.D.MethodeOuverte = false; Store.Save(); } };
            resultats.Children.Add(bloc);
        }
        if (r.error != null)
        {
            resultats.Children.Add(new InfoBar { IsOpen = true, IsClosable = false, Severity = InfoBarSeverity.Error, Title = "Calcul impossible", Message = r.error });
            return;
        }

        // Résultats clés : les principaux en grand, les autres en liste
        foreach (var k in r.keyResults.Where(k => k.highlight))
        {
            var bloc = new StackPanel { Spacing = 2 };
            bloc.Children.Add(Ui.Text(k.label, 13, color: Ui.Secondaire));
            var valeur = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            valeur.Children.Add(Ui.Text(k.value, k.value.Length > 14 ? 26 : 38, bold: true));
            if (k.unit.Length > 0)
            {
                var unite = Ui.Text(k.unit, 17, color: Ui.Secondaire);
                unite.VerticalAlignment = VerticalAlignment.Bottom;
                unite.Margin = new Thickness(0, 0, 0, 6);
                valeur.Children.Add(unite);
            }
            bloc.Children.Add(valeur);
            if (r.checks.Count > 0)
            {
                var badge = Ui.Badge(r.globalStatus);
                badge.Margin = new Thickness(0, 6, 0, 0);
                bloc.Children.Add(badge);
            }
            resultats.Children.Add(Ui.Card(bloc, 18));
        }
        var autres = r.keyResults.Where(k => !k.highlight).ToList();
        if (autres.Count > 0)
        {
            var g = Grille(2);
            foreach (var k in autres)
                Ligne(g, [Ui.Text(k.label, 13, color: Ui.Secondaire), Ui.Text(k.unit.Length > 0 ? $"{k.value} {k.unit}" : k.value, 14, bold: true)]);
            resultats.Children.Add(Ui.Card(g));
        }

        if (r.checks.Count > 0)
        {
            resultats.Children.Add(Titre("Vérifications"));
            var g = Grille(4, [3, 2, 2, 0]);
            Ligne(g, [Ui.Text("Vérification", 12, color: Ui.Secondaire), Ui.Text("Calculé", 12, color: Ui.Secondaire), Ui.Text("Limite", 12, color: Ui.Secondaire), Ui.Text("Statut", 12, color: Ui.Secondaire)]);
            foreach (var c in r.checks)
            {
                // Jauge sous le libellé quand la limite est une borne simple : on voit d'un coup d'œil la marge restante.
                FrameworkElement libelle = Ui.Text(c.label, 13);
                if (Taux.De(c) is double t)
                {
                    var bloc = new StackPanel { Spacing = 3 };
                    bloc.Children.Add(libelle);
                    var jauge = new Grid { ColumnSpacing = 8 };
                    jauge.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    jauge.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    var barre = new ProgressBar { Minimum = 0, Maximum = 1, Value = Math.Min(1, t), Foreground = Ui.StatusBrush(c.status), VerticalAlignment = VerticalAlignment.Center, MinHeight = 6 };
                    var pct = Ui.Text(Taux.Texte(t), 11, color: Ui.Secondaire);
                    Grid.SetColumn(pct, 1);
                    jauge.Children.Add(barre); jauge.Children.Add(pct);
                    bloc.Children.Add(jauge);
                    libelle = bloc;
                }
                Ligne(g, [libelle, Ui.Text(c.computed, 13, bold: true), Ui.Text(c.limit, 13), Ui.Badge(c.status)]);
            }
            resultats.Children.Add(Ui.Card(g));
        }

        foreach (var c in r.charts)
        {
            resultats.Children.Add(Titre(c.title));
            var bloc = new StackPanel { Spacing = 6 };
            bloc.Children.Add(FigureDraw.View(c));
            foreach (var l in PsychroDraw.Legend(c)) bloc.Children.Add(Ui.Text(l, 12, color: Ui.Secondaire));
            var chart = c;
            bloc.Children.Add(Exports(c.title, () => { var sk = new Sk(PsychroDraw.Width, PsychroDraw.Height); try { PsychroDraw.Draw(sk, chart); } catch (Exception) { } return sk; }));
            resultats.Children.Add(Ui.Card(bloc, 12));
        }
        foreach (var f in figures ? r.figures : new List<FigureSpec>())
        {
            resultats.Children.Add(Titre(f.title));
            var bloc = new StackPanel { Spacing = 6 };
            if (FigureDraw.Sait(f.kind)) bloc.Children.Add(FigureDraw.View(f));
            foreach (var l in f.legend) bloc.Children.Add(Ui.Text(l, 12, color: Ui.Secondaire));
            // Les schémas de principe (moteur P&ID) seront dessinés avec la section Schémas P&ID.
            if (!FigureDraw.Sait(f.kind)) bloc.Children.Add(Ui.Text("Le dessin de ce schéma n'est pas encore disponible sur Windows.", 12, color: Ui.Secondaire));
            else { var fig = f; bloc.Children.Add(Exports(f.title, () => FigureDraw.Sketch(fig))); }
            resultats.Children.Add(Ui.Card(bloc, 12));
        }

        foreach (var t in r.tables)
        {
            resultats.Children.Add(Titre(t.title));
            int n = Math.Max(t.headers.Count, t.rows.Count > 0 ? t.rows.Max(x => x.Count) : 0);
            if (n == 0) continue;
            var g = Grille(n);
            Ligne(g, t.headers.Select(h => (FrameworkElement)Ui.Text(h, 12, bold: true, color: Ui.Secondaire)).ToList());
            for (int k = 0; k < t.rows.Count; k++)
                Ligne(g, t.rows[k].Select(x => (FrameworkElement)Ui.Text(x, 13, bold: k == t.highlightRow)).ToList(), surligne: k == t.highlightRow);
            resultats.Children.Add(Ui.Card(g, 10));
        }

        if (r.steps.Count > 0)
        {
            resultats.Children.Add(Titre("Justification"));
            var bloc = new StackPanel { Spacing = 14 };
            foreach (var s in r.steps)
            {
                var etape = new StackPanel { Spacing = 2 };
                etape.Children.Add(Ui.Text(s.label, 13, bold: true));
                if (s.formula.Length > 0) etape.Children.Add(Ui.Text(s.formula, 13, mono: true));
                if (s.substituted.Length > 0) etape.Children.Add(Ui.Text(s.substituted, 13, color: Ui.Secondaire, mono: true));
                if (s.result.Length > 0) etape.Children.Add(Ui.Text("→ " + s.result, 13, bold: true, mono: true));
                bloc.Children.Add(etape);
            }
            resultats.Children.Add(Ui.Card(bloc));
        }

        if (r.notes.Count > 0) resultats.Children.Add(Liste("Remarques", r.notes));
        if (!methodeEnHaut)
        {
            if (references.Count > 0) resultats.Children.Add(Liste("Références", references));
            if (limits.Count > 0) resultats.Children.Add(Liste("Limites de validité", limits));
        }
        resultats.Children.Add(Ui.Text("Aide au dimensionnement, sous la responsabilité de l'utilisateur. " + Credits.line + ".", 11, color: Ui.Secondaire));
    }

    /// Boutons d'export d'un dessin : PDF (A4 paysage, tracés vectoriels) et DXF pour AutoCAD. Le dessin est refait au clic.
    static FrameworkElement Exports(string titre, Func<Sk> dessin)
    {
        var ligne = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        var info = Ui.Text("", 12, color: Ui.Secondaire);
        info.VerticalAlignment = VerticalAlignment.Center;
        async Task Exporter(string type, string ext, Action<string, Sk> ecrire)
        {
            if (MainWindow.Courante is not MainWindow f) return;
            var chemin = await Fichiers.Enregistrer(f, titre, type, ext);
            if (chemin == null) return;
            try { ecrire(chemin, dessin()); info.Text = "Enregistré : " + chemin; }
            catch (Exception e) { info.Text = "Export impossible : " + e.Message; }
        }
        var pdf = new HyperlinkButton { Content = "PDF" };
        pdf.Click += async (_, _) => await Exporter("Document PDF", ".pdf", (c, sk) => NotePdf.WritePlan(c, titre, sk, a4: true));
        var dxf = new HyperlinkButton { Content = "AutoCAD (DXF)" };
        dxf.Click += async (_, _) => await Exporter("Dessin DXF", ".dxf", (c, sk) => File.WriteAllText(c, sk.Dxf()));
        ligne.Children.Add(Ui.Text("Exporter :", 12, color: Ui.Secondaire));
        ligne.Children.Add(pdf); ligne.Children.Add(dxf); ligne.Children.Add(info);
        ((TextBlock)ligne.Children[0]).VerticalAlignment = VerticalAlignment.Center;
        return ligne;
    }

    public static TextBlock Titre(string s)
    {
        var t = Ui.Text(s, 17, bold: true);
        t.Margin = new Thickness(2, 8, 0, -4);
        return t;
    }

    public static FrameworkElement Liste(string titre, List<string> lignes)
    {
        var bloc = new StackPanel { Spacing = 6 };
        bloc.Children.Add(Ui.Text(titre, 14, bold: true));
        foreach (var l in lignes) bloc.Children.Add(Ui.Text("• " + l, 13, color: Ui.Secondaire));
        return Ui.Card(bloc);
    }

    /// Grille de n colonnes ; `poids` : largeur relative de chaque colonne (0 = largeur du contenu).
    static Grid Grille(int n, double[]? poids = null)
    {
        var g = new Grid { ColumnSpacing = 12 };
        for (int k = 0; k < n; k++)
        {
            double p = poids != null && k < poids.Length ? poids[k] : 1;
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = p == 0 ? GridLength.Auto : new GridLength(p, GridUnitType.Star) });
        }
        return g;
    }

    static void Ligne(Grid g, List<FrameworkElement> cellules, bool surligne = false)
    {
        int row = g.RowDefinitions.Count;
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        if (surligne)
        {
            var fond = new Border { Background = new SolidColorBrush(ColorHelper.FromArgb(46, 0, 120, 212)), CornerRadius = new CornerRadius(4), Margin = new Thickness(-6, 0, -6, 0) };
            Grid.SetRow(fond, row);
            Grid.SetColumnSpan(fond, Math.Max(1, g.ColumnDefinitions.Count));
            g.Children.Add(fond);
        }
        for (int k = 0; k < cellules.Count && k < g.ColumnDefinitions.Count; k++)
        {
            var c = cellules[k];
            c.Margin = new Thickness(0, 5, 0, 5);
            c.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetRow(c, row);
            Grid.SetColumn(c, k);
            g.Children.Add(c);
        }
    }
}
