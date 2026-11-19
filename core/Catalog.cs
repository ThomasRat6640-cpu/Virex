namespace CalculLibre.Core;

/// Tous les calculateurs, dans l'ordre de l'app, rangés par module. Uniquement le métier de l'énergie :
/// génie climatique, renouvelables (solaire thermique et photovoltaïque), électricité, enveloppe thermique.
public static partial class Catalog
{
    public static readonly List<(string module, List<Calculator> calcs)> modules =
    [
        ("chauffage", ChauffageModules.all),
        ("solaire", SolaireModules.all),
        ("ventilation", VentilationModules.all),
        ("froid", FroidModules.all),
        ("gaz", GazModules.all),
        ("plomberie", PlomberieModules.all),
        ("electricite", ElectriciteModules.all),
        ("eclairage", [.. EclairageModules.all, .. AcierBoisModules.all]),
        ("isolation", [.. IsolationModules.all, .. AcoustiqueModules.all]),
        ("donnees", DonneesModules.all),
    ];
    public static readonly List<Calculator> all = modules.SelectMany(m => m.calcs).ToList();
    public static string moduleOf(Calculator c) => modules.First(m => m.calcs.Contains(c)).module;
}
