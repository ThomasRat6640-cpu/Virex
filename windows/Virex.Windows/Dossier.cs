// Pièces du dossier d'affaire (V-09) : une seule liste numérotée pour le bordereau, les notes et le classeur Excel.
// Une pièce qu'on ne peut plus calculer reste dans le dossier, avec son motif (avant : elle était sautée).
// Une pièce déjà émise reprend le PDF archivé de sa dernière émission (empreinte vérifiée), jamais recalculé.
// Mêmes règles que ProjetOutils.swift côté Mac. Code sans interface (compilable hors Windows, essai --essai-donnees).
using Virex.Core;

namespace Virex.Windows;

static class Dossier
{
    public sealed record Piece(int Numero, SavedCalc Calcul, Calculator? Calculateur, Dictionary<string, Value>? Valeurs, CalcResult? Resultat,
                               Emission? Emission = null, byte[]? Archive = null)
    {
        public string Reference => Calcul.Id.Length >= 8 ? Calcul.Id[..8] : Calcul.Id;
        public string Titre => Calcul.Title.Length > 0 ? Calcul.Title : Calculateur?.title ?? Calcul.CalculatorId;
        public string? Motif => Calculateur == null ? $"calculateur « {Calcul.CalculatorId} » inconnu de cette version de Virex"
                              : Resultat?.error is { } e ? $"calcul impossible : {e}" : null;
        public KeyResult? Principal => Resultat == null ? null : Resultat.keyResults.FirstOrDefault(k => k.highlight) ?? Resultat.keyResults.FirstOrDefault();

        /// Ligne d'émission du bordereau : date et indice de la dernière émission, et l'écart avec le calcul d'aujourd'hui.
        public (string Texte, bool Alerte)? EtatEmission
        {
            get
            {
                if (Emission is not { } e) return null;
                var date = e.Date.ToString("dd/MM/yyyy");
                if (Archive == null) return ($"émise le {date} (ind. {e.Indice}) : archive introuvable ou altérée, note recalculée", true);
                var ecarts = new List<string>();
                if (Resultat != null && Motif == null)
                {
                    var actuels = Figer(Resultat);
                    if (!actuels.Select(k => (k.Label, k.Value, k.Unit)).SequenceEqual(e.Resultats.Select(k => (k.Label, k.Value, k.Unit))))
                        ecarts.Add(Principal is { } p ? $"résultats (aujourd'hui : {p.value} {p.unit})".Replace(" )", ")") : "résultats");
                    if (Statut(Resultat) != e.Statut) ecarts.Add("statut");
                }
                else if (e.Statut != "impossible") ecarts.Add(Motif is { } m ? "aujourd'hui, " + m : "calcul impossible aujourd'hui");
                // Saisies comparées une fois complétées par les valeurs par défaut (l'écran les complète aussi)
                if (e.Saisies is { } s && Calculateur is { } calc && Complet(calc, s) != Complet(calc, Calcul.Values)) ecarts.Add("saisies");
                if (e.Objet != Titre) ecarts.Add("objet");
                if (e.Commentaire is { } c && c != Calcul.Comment) ecarts.Add("observations");
                if (Calcul.Indice != e.Indice) ecarts.Add($"indice {Calcul.Indice} non émis");
                return ecarts.Count == 0 ? ($"émise le {date} (ind. {e.Indice}), note émise jointe", false)
                                         : ($"diffère de l'émission du {date} (ind. {e.Indice}) : {string.Join(", ", ecarts)} ; note émise jointe", true);
            }
        }

        /// Résultat principal tel qu'il figure dans la note jointe (l'émis si l'archive est jointe).
        public ResultatFige? PrincipalJoint => Archive != null && Emission is { } e ? e.Resultats.FirstOrDefault(k => k.Principal == true) ?? e.Resultats.FirstOrDefault()
                                             : Principal is { } p ? new ResultatFige { Label = p.label, Value = p.value, Unit = p.unit, Principal = true } : null;
        public string PrincipalTexte => PrincipalJoint is { } k ? $"{k.Label} : {k.Value} {k.Unit}".TrimEnd() : "";
        public string StatutJoint => Archive != null && Emission is { } e ? e.Statut
                                   : Motif is { } m ? "impossible : " + m : Resultat == null ? "" : Statut(Resultat);
        public string IndiceJoint => Archive != null && Emission is { } e ? e.Indice : Calcul.Indice;
    }

    public static string Statut(CalcResult r) => r.error != null ? "impossible" : r.globalStatus.label();

    public static List<ResultatFige> Figer(CalcResult r) =>
        r.keyResults.Select(k => new ResultatFige { Label = k.label, Value = k.value, Unit = k.unit, Principal = k.highlight }).ToList();

    /// Saisies complétées par les valeurs par défaut, sous une forme comparable.
    static string Complet(Calculator calc, Dictionary<string, StoredValue> v) =>
        string.Join("\n", calc.fields.Select(f =>
                                    {
                                        var val = v.TryGetValue(f.id, out var x) ? x.ToValue() : f.defaultValue;
                                        return $"{f.id}={val.kind}:{val.d}:{val.s}:{val.b}";
                                    })
                                    .Concat(v.Keys.Where(k => calc.fields.All(f => f.id != k)).Order().Select(k => $"{k}={v[k].N}:{v[k].S}:{v[k].B}")));

    /// Octets de l'archive d'une émission, seulement si leur empreinte est celle enregistrée (sinon null : on ne joint rien d'altéré).
    public static byte[]? ArchiveIntacte(Emission e, string dossier)
    {
        if (e.Archive.Contains("..") || Path.IsPathRooted(e.Archive)) return null;
        try { var d = File.ReadAllBytes(Path.Combine(dossier, e.Archive)); return Store.Empreinte(d) == e.Empreinte ? d : null; }
        catch { return null; }
    }

    /// Saisies enregistrées complétées par les valeurs par défaut, puis calcul (null si le calculateur est inconnu).
    public static (Calculator calc, Dictionary<string, Value> valeurs, CalcResult r)? Calculer(SavedCalc c)
    {
        var calc = Catalog.calculator(c.CalculatorId);
        if (calc == null) return null;
        var valeurs = calc.fields.ToDictionary(f => f.id, f => c.Values.TryGetValue(f.id, out var v) ? v.ToValue() : f.defaultValue);
        CalcResult r;
        try { r = calc.calculer(new Inputs(valeurs, calc.fields)); }
        catch (Exception e) { r = CalcResult.failure("Erreur de calcul : " + e.Message); }
        return (calc, valeurs, r);
    }

    /// Calculs de l'affaire, du plus ancien au plus récent, numérotés à partir de `premier` (les schémas viennent avant),
    /// sans en sauter aucun. `archives` : dossier des données ; une pièce déjà émise reprend alors sa dernière note émise.
    public static List<Piece> Pieces(Project p, string? archives, int premier = 1) =>
        p.Calcs.OrderBy(c => c.Date).Select((c, k) =>
        {
            var x = Calculer(c);
            var e = archives == null ? null : c.Emissions?.LastOrDefault();
            return new Piece(premier + k, c, x?.calc, x?.valeurs, x?.r, e, e == null ? null : ArchiveIntacte(e, archives!));
        }).ToList();
}
