// Schéma électrique unifilaire : le plan mis en page par le cœur (core/Elec/Plan.cs), dessiné par PlanDraw. Aucun calcul ici.
using Virex.Core;
using Virex.Core.Electrique;

namespace Virex.Windows;

static class ElecDraw
{
    public static Sk Sketch(ElecTableau t, ElecResultats r) => PlanDraw.Sketch(Plan.unifilaire(t, r));
}
