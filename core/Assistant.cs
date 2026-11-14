// Outils de lecture du texte saisi (mini IA) : normalisation sans accents ni majuscules.
namespace CalculLibre.Core;

public static class Assistant
{
    const string Avec = "àâäáãåÀÂÄÁÃÅçÇéèêëÉÈÊËîïíìÎÏÍÌôöóòõÔÖÓÒÕùûüúÙÛÜÚÿŸñÑ";
    const string Sans = "aaaaaaaaaaaacceeeeeeeeiiiiiiiioooooooooouuuuuuuuyynn";
    /// Comme Assistant.norm côté Mac : sans accents, en minuscules, apostrophes et tirets remplacés par des espaces.
    public static string norm(string s)
    {
        var b = new System.Text.StringBuilder(s.Length);
        foreach (var ch in s)
        {
            int k = Avec.IndexOf(ch);
            b.Append(k >= 0 ? Sans[k] : char.ToLowerInvariant(ch));
        }
        return b.ToString().Replace("'", " ").Replace("’", " ").Replace("-", " ");
    }
}
