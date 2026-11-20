// Batterie de CTA, aérotherme ou ventilo-convecteur raccordée par le dessous (Caleffi idronics 20 §4 ; Belimo UTA p. 10 et 38 ; doctrine Thomas).
// Aller et retour montent en deux chandelles verticales droites à l'aplomb des piquages, avec tous leurs organes dessus (pompe, clapet,
// vannes, équilibrage, vanne 2 voies, sonde) : aucun crochet. Organes alignés par niveau : vanne d'équilibrage (aller) en face de la vanne
// 2 voies (retour), vanne d'isolement en face de la vanne d'isolement ; servomoteur et sonde tournés vers l'extérieur de la paire.
// Contre-courant : l'aller entre du côté de la sortie d'air (flèche du symbole, retournée avec la batterie).
using static Virex.Core.PidGen;
using static Virex.Core.PidGen.SchemaGenerator;

namespace Virex.Core.Hydro;

public static partial class Briques
{
    /// Entraxe des deux chandelles d'une batterie (= écart de ses piquages).
    public const double entraxeBatterie = 44;

    /// Pose une batterie centrée en xb. L'aller part du rail yA (ou du raccord `depuisAller`, posé en (xa, yA)) et monte avec `avant`
    /// puis vanne et vanne d'équilibrage ; le retour descend (sonde, vanne 2 voies, vanne, `apresRetour`) jusqu'au rail yR.
    /// `allerADroite` : l'aller monte à droite (quand le rail retour arrive par la gauche), la batterie est retournée.
    /// Rend le nœud de départ de l'aller (ou le raccord donné) et le nœud posé sur le rail retour.
    public static (UUID nA, UUID nR) batterie(B b, bool froide, double xb, double yA, double yR, PipeRole A, PipeRole R, string label, double kW, double dT, string info,
        List<Org>? avant = null, List<Org>? apresRetour = null, bool allerADroite = false, Ref? depuisAller = null)
    {
        double xa = xb + (allerADroite ? 1 : -1) * entraxeBatterie / 2, xr = xb - (allerADroite ? 1 : -1) * entraxeBatterie / 2;
        Ref depart; UUID nA;
        if (depuisAller is { } d) { depart = d; nA = d.id; }
        else { nA = b.noeud(xa, yA); depart = new Ref(nA, 0); }
        var (h, _, yFin) = b.chaine(depart, xa, yA, Dir.haut, [.. avant ?? [], new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.vanneTA)], A, pas: 44);
        var yPort = yFin + 44;
        var bt = b.put(froide ? SymbolKind.batterieFroide : SymbolKind.batterieChaude, xb, yPort + 30, label: label, kW: kW, dT: dT, info: info);
        b.s.item(bt)!.mirror = allerADroite;
        b.link(h, new Ref(bt, 0), A);
        // Retour : sonde juste sous la batterie, vanne 2 voies en face de la vanne d'équilibrage, vanne d'isolement en face de celle de l'aller
        var avantNb = b.s.items.Count;
        var (r, _, yR2) = b.chaine(new Ref(bt, 1), xr, yPort, Dir.bas, [new Org.pique(SymbolKind.sonde), new Org.o(SymbolKind.vanne2VMot), new Org.espace(22), new Org.o(SymbolKind.vanne)], R, pas: 22);
        if (allerADroite)
            // Chandelle retour à gauche : servomoteur et sonde tournés vers la gauche (l'extérieur de la paire)
            foreach (var it in b.s.items.Skip(avantNb))
            {
                if (it.kind == SymbolKind.vanne2VMot) { it.rotation = 90; it.mirror = true; }
                if (it.kind == SymbolKind.sonde) { it.x = xr - (it.x - xr); it.rotation = 90; }
            }
        if (apresRetour is { Count: > 0 }) (r, _, _) = b.chaine(r, xr, yR2, Dir.bas, apresRetour, R, pas: 34);
        var nR = b.noeud(xr, yR); b.link(r, new Ref(nR, 0), R);
        return (nA, nR);
    }
}
