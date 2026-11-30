// Câblage électrique d'une chaufferie : le plan mis en page par le cœur (core/Elec/Plan.cs), dessiné par PlanDraw. Aucun calcul ici.
using Virex.Core;
using Virex.Core.Electrique;

namespace Virex.Windows;

static class CablageDraw
{
    public static Sk Sketch(string titre, CablageResultats r) => PlanDraw.Sketch(Plan.cablage(titre, r));
}
