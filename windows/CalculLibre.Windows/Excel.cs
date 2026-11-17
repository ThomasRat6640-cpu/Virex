// Classeur Excel (.xlsx) écrit à la main : quelques fichiers XML dans une archive zip, sans bibliothèque externe.
// Assez pour un tableau : feuilles, lignes, textes, nombres, lignes en gras, largeur des colonnes.
using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;

namespace CalculLibre.Windows;

sealed class Classeur
{
    public sealed class Feuille(string nom)
    {
        public readonly string Nom = nom;
        public readonly List<(List<string> cellules, bool gras)> Lignes = [];
        public void Ligne(bool gras, params string[] cellules) => Lignes.Add((cellules.ToList(), gras));
        public void Vide() => Lignes.Add(([], false));
    }

    readonly List<Feuille> feuilles = [];

    /// Nouvelle feuille. Le nom est nettoyé (31 caractères, sans : \ / ? * [ ]) et rendu unique.
    public Feuille Ajouter(string nom)
    {
        string propre = Regex.Replace(nom, @"[:\\/?*\[\]]", "-").Trim();
        if (propre.Length == 0) propre = "Feuille";
        if (propre.Length > 28) propre = propre[..28].Trim();
        string final = propre;
        for (int k = 2; feuilles.Any(f => string.Equals(f.Nom, final, StringComparison.OrdinalIgnoreCase)); k++) final = $"{propre} {k}";
        var f = new Feuille(final);
        feuilles.Add(f);
        return f;
    }

    static readonly Regex NombreFr = new(@"^-?[\d   ]+(,\d+)?$");

    /// Texte affiché en français (« 9,94 », « 1 250 ») : devient un vrai nombre dans Excel.
    static bool EnNombre(string s, out double v)
    {
        v = 0;
        s = s.Trim();
        if (s.Length == 0 || !NombreFr.IsMatch(s)) return false;
        return double.TryParse(s.Replace(" ", "").Replace(" ", "").Replace(" ", "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
    }

    static string Colonne(int k) { string s = ""; for (k++; k > 0; k = (k - 1) / 26) s = (char)('A' + (k - 1) % 26) + s; return s; }

    static string XmlFeuille(Feuille f)
    {
        var o = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");
        int nbCol = f.Lignes.Count == 0 ? 1 : Math.Max(1, f.Lignes.Max(l => l.cellules.Count));
        o.Append("<cols>");
        for (int c = 0; c < nbCol; c++)
        {
            int larg = Math.Clamp(f.Lignes.Select(l => c < l.cellules.Count ? l.cellules[c].Length : 0).DefaultIfEmpty(0).Max() + 2, 8, 60);
            o.Append($"<col min=\"{c + 1}\" max=\"{c + 1}\" width=\"{larg}\" customWidth=\"1\"/>");
        }
        o.Append("</cols><sheetData>");
        for (int r = 0; r < f.Lignes.Count; r++)
        {
            var (cellules, gras) = f.Lignes[r];
            o.Append($"<row r=\"{r + 1}\">");
            for (int c = 0; c < cellules.Count; c++)
            {
                string reff = Colonne(c) + (r + 1), style = gras ? " s=\"1\"" : "";
                if (EnNombre(cellules[c], out var v)) o.Append($"<c r=\"{reff}\"{style}><v>{v.ToString("R", CultureInfo.InvariantCulture)}</v></c>");
                else if (cellules[c].Length > 0) o.Append($"<c r=\"{reff}\"{style} t=\"inlineStr\"><is><t xml:space=\"preserve\">{SecurityElement.Escape(cellules[c])}</t></is></c>");
            }
            o.Append("</row>");
        }
        o.Append("</sheetData></worksheet>");
        return o.ToString();
    }

    public void Enregistrer(string chemin)
    {
        if (feuilles.Count == 0) Ajouter("Feuille");
        if (File.Exists(chemin)) File.Delete(chemin);
        using var zip = ZipFile.Open(chemin, ZipArchiveMode.Create);
        void Ecrire(string nom, string contenu)
        {
            using var w = new StreamWriter(zip.CreateEntry(nom, CompressionLevel.Optimal).Open(), new UTF8Encoding(false));
            w.Write(contenu);
        }
        const string ns = "http://schemas.openxmlformats.org";
        Ecrire("[Content_Types].xml", $"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n<Types xmlns=\"{ns}/package/2006/content-types\">"
            + "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/>"
            + "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>"
            + "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>"
            + string.Concat(feuilles.Select((_, k) => $"<Override PartName=\"/xl/worksheets/sheet{k + 1}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>"))
            + "</Types>");
        Ecrire("_rels/.rels", $"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n<Relationships xmlns=\"{ns}/package/2006/relationships\">"
            + $"<Relationship Id=\"rId1\" Type=\"{ns}/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
        Ecrire("xl/workbook.xml", $"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n<workbook xmlns=\"{ns}/spreadsheetml/2006/main\" xmlns:r=\"{ns}/officeDocument/2006/relationships\"><sheets>"
            + string.Concat(feuilles.Select((f, k) => $"<sheet name=\"{SecurityElement.Escape(f.Nom)}\" sheetId=\"{k + 1}\" r:id=\"rId{k + 1}\"/>")) + "</sheets></workbook>");
        Ecrire("xl/_rels/workbook.xml.rels", $"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n<Relationships xmlns=\"{ns}/package/2006/relationships\">"
            + string.Concat(feuilles.Select((_, k) => $"<Relationship Id=\"rId{k + 1}\" Type=\"{ns}/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet{k + 1}.xml\"/>"))
            + $"<Relationship Id=\"rId{feuilles.Count + 1}\" Type=\"{ns}/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/></Relationships>");
        // Style 0 : normal ; style 1 : gras
        Ecrire("xl/styles.xml", $"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n<styleSheet xmlns=\"{ns}/spreadsheetml/2006/main\">"
            + "<fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts>"
            + "<fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills>"
            + "<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders>"
            + "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>"
            + "<cellXfs count=\"2\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/><xf numFmtId=\"0\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/></cellXfs>"
            + "</styleSheet>");
        for (int k = 0; k < feuilles.Count; k++) Ecrire($"xl/worksheets/sheet{k + 1}.xml", XmlFeuille(feuilles[k]));
    }
}
