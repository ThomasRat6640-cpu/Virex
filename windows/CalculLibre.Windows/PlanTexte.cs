// Lecture du texte d'un plan PDF, sans IA : un PDF de plan (sorti d'un logiciel de dessin ou de CalculLibre) contient
// le texte de ses repères (P1, V3V 1, S ext…). On les regroupe en étiquettes ; le cœur dit ensuite quel appareil chacune
// désigne (Cablage.depuisReperes). Exact et immédiat ; ne marche pas sur un scan ou une photo, qui n'ont pas de texte.
using UglyToad.PdfPig;

namespace CalculLibre.Windows;

static class PlanTexte
{
    /// Étiquettes écrites sur les premières pages du PDF : les mots voisins d'une même ligne sont réunis (« P rad 1 »).
    /// Liste vide si le fichier n'est pas un PDF, s'il n'a pas de texte, ou s'il est illisible.
    public static List<string> Etiquettes(string fichier, int pagesMax = 4)
    {
        var etiquettes = new List<string>();
        if (!Path.GetExtension(fichier).Equals(".pdf", StringComparison.OrdinalIgnoreCase)) return etiquettes;
        try
        {
            using var doc = PdfDocument.Open(fichier);
            foreach (var page in doc.GetPages().Take(pagesMax))
            {
                // Mots rangés par ligne (même hauteur de base, à 2 points près), puis de gauche à droite
                var lignes = page.GetWords().Where(w => w.Text.Trim().Length > 0)
                    .GroupBy(w => (Math.Round(w.BoundingBox.Bottom / 2), w.TextOrientation))
                    .Select(g => g.OrderBy(w => w.BoundingBox.Left).ToList());
                foreach (var ligne in lignes)
                {
                    var courant = new List<string>();
                    double fin = 0, hauteur = 0;
                    foreach (var mot in ligne)
                    {
                        double h = Math.Max(mot.BoundingBox.Height, 1);
                        // Un écart de plus d'une hauteur de lettre sépare deux étiquettes posées sur la même ligne
                        if (courant.Count > 0 && mot.BoundingBox.Left - fin > Math.Max(h, hauteur) * 0.9) { etiquettes.Add(string.Join(" ", courant)); courant.Clear(); }
                        courant.Add(mot.Text.Trim());
                        fin = mot.BoundingBox.Right; hauteur = h;
                    }
                    if (courant.Count > 0) etiquettes.Add(string.Join(" ", courant));
                }
            }
        }
        catch (Exception) { return []; }
        return etiquettes;
    }
}
