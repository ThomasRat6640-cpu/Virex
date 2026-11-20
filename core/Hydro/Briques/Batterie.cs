// Batterie de CTA, aérotherme ou ventilo-convecteur raccordée par le dessous (Caleffi idronics 20 §4 ; Belimo UTA p. 10 et 38 ; doctrine Thomas).
// Deux rails sous la batterie : aller au-dessus, retour juste en dessous. Aller et retour montent en deux chandelles verticales à l'aplomb
// des piquages, sans coude. Organes alignés par niveau : vanne d'équilibrage (aller) en face de la vanne 2 voies (retour), vanne d'isolement
// en face de la vanne d'isolement. Contre-courant : l'aller entre du côté de la sortie d'air (flèche du symbole).
using static Virex.Core.PidGen;
using static Virex.Core.PidGen.SchemaGenerator;

namespace Virex.Core.Hydro;

public static partial class Briques
{
    /// Entraxe des deux chandelles d'une batterie (= écart de ses piquages).
    public const double entraxeBatterie = 44;
    /// Hauteur de la batterie au-dessus du rail aller (centre du symbole).
    public const double hauteurBatterie = 156;

    /// Pose une batterie centrée en xb au-dessus des rails yA (aller) et yR (retour, yR &lt; yA). Rend les nœuds posés sur les rails
    /// (aller en xb − 22, retour en xb + 22) : l'appelant les relie au rail.
    public static (UUID nA, UUID nR) batterie(B b, bool froide, double xb, double yA, double yR, PipeRole A, PipeRole R, string label, double kW, double dT, string info)
    {
        double xa = xb - entraxeBatterie / 2, xr = xb + entraxeBatterie / 2;
        var nA = b.noeud(xa, yA);
        var (h, _, _) = b.chaine(new Ref(nA, 0), xa, yA, Dir.haut, [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.vanneTA)], A, pas: 44);
        var bt = b.put(froide ? SymbolKind.batterieFroide : SymbolKind.batterieChaude, xb, yA + hauteurBatterie, label: label, kW: kW, dT: dT, info: info);
        b.link(h, new Ref(bt, 0), A);
        // Retour : sonde juste sous la batterie, vanne 2 voies en face de la vanne d'équilibrage, vanne d'isolement en face de celle de l'aller
        var (r, _, _) = b.chaine(new Ref(bt, 1), xr, yA + 132, Dir.bas, [new Org.pique(SymbolKind.thermometre), new Org.o(SymbolKind.vanne2VMot), new Org.espace(22), new Org.o(SymbolKind.vanne)], R, pas: 22);
        var nR = b.noeud(xr, yR); b.link(r, new Ref(nR, 0), R);
        return (nA, nR);
    }
}
