// Humidité absolue (décision de Thomas, 04/12) : le moteur calcule en kg d'eau/kg d'air sec ; l'interface, les diagrammes et les
// notes l'affichent en g d'eau/kg d'air sec. La conversion se fait ici, une seule fois, au moment de l'affichage.
namespace Virex.Core;

public static class HumiditeAbsolue
{
    /// Unité affichée ; distincte de l'humidité relative (%).
    public const string Unite = "g d'eau/kg d'air sec";
    /// Unité du moteur, montrée seulement dans les formules de justification qui la demandent.
    public const string UniteMoteur = "kg d'eau/kg d'air sec";

    /// Seule conversion : kg d'eau/kg d'air sec → g d'eau/kg d'air sec.
    public static double EnGrammes(double kgParKg) => kgParKg * 1000;

    /// Valeur affichée (sans l'unité), à partir de la valeur du moteur en kg/kg.
    public static string Texte(double kgParKg, int decimales = 2) => Fmt.n(EnGrammes(kgParKg), decimales);

    /// Valeur et unité, par exemple « 8,00 g d'eau/kg d'air sec ».
    public static string AvecUnite(double kgParKg, int decimales = 2) => $"{Texte(kgParKg, decimales)} {Unite}";
}
