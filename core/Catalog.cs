namespace CalculLibre.Core;

/// Tous les calculateurs, dans l'ordre de l'app, rangés par module.
public static partial class Catalog
{
    public static readonly List<(string module, List<Calculator> calcs)> modules =
    [
        ("electricite", ElectriciteModules.all),
    ];
    public static readonly List<Calculator> all = modules.SelectMany(m => m.calcs).ToList();
    public static string moduleOf(Calculator c) => modules.First(m => m.calcs.Contains(c)).module;
}
