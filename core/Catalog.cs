namespace CalculLibre.Core;

/// Tous les calculateurs, dans l'ordre de l'app (même ordre que l'ancien catalogue Swift).
public static partial class Catalog
{
    public static readonly List<Calculator> all = [.. ElectriciteModules.all];
}
