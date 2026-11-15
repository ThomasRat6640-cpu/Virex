// Bibliothèque des symboles P&ID (noms, raccords, pertes par défaut, dessin vectoriel).
// Dessin selon la charte HYDRO de Thomas (NF E 04-051) ; on modifie un symbole ici, pour les deux apps.
namespace CalculLibre.Core;

public sealed partial class SymbolKind
{
    public static readonly SymbolKind vanne = new("vanne", "Vanne d'isolement", "V", "Robinetterie",
        new CGSize(20.0, 16.0), [new CGPoint(-20.0, 0.0), new CGPoint(20.0, 0.0)], 0.3, null,
        [Prim.poly([new CGPoint(-10.0, 8.0), new CGPoint(-10.0, -8.0), new CGPoint(0.0, 0.0)], true, false), Prim.poly([new CGPoint(10.0, 8.0), new CGPoint(10.0, -8.0), new CGPoint(0.0, 0.0)], true, false), Prim.line(new CGPoint(-20.0, 0.0), new CGPoint(-10.0, 0.0)), Prim.line(new CGPoint(10.0, 0.0), new CGPoint(20.0, 0.0))]);
    public static readonly SymbolKind vanneTA = new("vanneTA", "Vanne d'équilibrage (TA)", "TA", "Robinetterie",
        new CGSize(20.0, 16.0), [new CGPoint(-20.0, 0.0), new CGPoint(20.0, 0.0)], 0.0, 5.7,
        [Prim.poly([new CGPoint(-10.0, 8.0), new CGPoint(-10.0, -8.0), new CGPoint(0.0, 0.0)], true, false), Prim.poly([new CGPoint(10.0, 8.0), new CGPoint(10.0, -8.0), new CGPoint(0.0, 0.0)], true, false), Prim.line(new CGPoint(-20.0, 0.0), new CGPoint(-10.0, 0.0)), Prim.line(new CGPoint(10.0, 0.0), new CGPoint(20.0, 0.0)), Prim.line(new CGPoint(-12.0, -12.0), new CGPoint(12.0, 12.0)), Prim.poly([new CGPoint(12.0, 12.0), new CGPoint(6.0, 11.0), new CGPoint(11.0, 6.0)], true, true)]);
    public static readonly SymbolKind vanne3V = new("vanne3V", "Vanne 3 voies", "V3V", "Robinetterie",
        new CGSize(20.0, 16.0), [new CGPoint(-20.0, 0.0), new CGPoint(20.0, 0.0), new CGPoint(0.0, -20.0), new CGPoint(0.0, 15.0)], 0.0, 4.0,
        [Prim.poly([new CGPoint(-10.0, 8.0), new CGPoint(-10.0, -8.0), new CGPoint(0.0, 0.0)], true, false), Prim.poly([new CGPoint(10.0, 8.0), new CGPoint(10.0, -8.0), new CGPoint(0.0, 0.0)], true, false), Prim.line(new CGPoint(-20.0, 0.0), new CGPoint(-10.0, 0.0)), Prim.line(new CGPoint(10.0, 0.0), new CGPoint(20.0, 0.0)), Prim.poly([new CGPoint(-8.0, -10.0), new CGPoint(8.0, -10.0), new CGPoint(0.0, 0.0)], true, true), Prim.line(new CGPoint(0.0, -10.0), new CGPoint(0.0, -20.0)), Prim.line(new CGPoint(0.0, 0.0), new CGPoint(0.0, 9.0)), Prim.poly([new CGPoint(-6.0, 9.0), new CGPoint(6.0, 9.0), new CGPoint(6.0, 15.0), new CGPoint(-6.0, 15.0)], true, false), Prim.text("M", new CGPoint(0.0, 12.0), 6.0)]);
    public static readonly SymbolKind vanne2VMot = new("vanne2VMot", "Vanne 2 voies motorisée", "V2V", "Robinetterie",
        new CGSize(20.0, 16.0), [new CGPoint(-20.0, 0.0), new CGPoint(20.0, 0.0), new CGPoint(0.0, 19.0)], 0.0, 2.5,
        [Prim.poly([new CGPoint(-10.0, 8.0), new CGPoint(-10.0, -8.0), new CGPoint(0.0, 0.0)], true, false), Prim.poly([new CGPoint(10.0, 8.0), new CGPoint(10.0, -8.0), new CGPoint(0.0, 0.0)], true, false), Prim.line(new CGPoint(-20.0, 0.0), new CGPoint(-10.0, 0.0)), Prim.line(new CGPoint(10.0, 0.0), new CGPoint(20.0, 0.0)), Prim.line(new CGPoint(0.0, 0.0), new CGPoint(0.0, 9.0)), Prim.circle(new CGPoint(0.0, 14.0), 5.0, false), Prim.text("M", new CGPoint(0.0, 14.0), 6.0)]);
    public static readonly SymbolKind clapet = new("clapet", "Clapet anti-retour", "CL", "Robinetterie",
        new CGSize(20.0, 16.0), [new CGPoint(-20.0, 0.0), new CGPoint(20.0, 0.0)], 2.0, null,
        [Prim.line(new CGPoint(-20.0, 0.0), new CGPoint(-8.0, 0.0)), Prim.line(new CGPoint(-8.0, 9.0), new CGPoint(-8.0, -9.0)), Prim.poly([new CGPoint(-8.0, 0.0), new CGPoint(8.0, 8.0), new CGPoint(8.0, -8.0)], true, false), Prim.line(new CGPoint(8.0, 0.0), new CGPoint(20.0, 0.0))]);
    public static readonly SymbolKind filtre = new("filtre", "Filtre à tamis", "F", "Robinetterie",
        new CGSize(20.0, 16.0), [new CGPoint(-20.0, 0.0), new CGPoint(20.0, 0.0)], 5.0, null,
        [Prim.line(new CGPoint(-20.0, 0.0), new CGPoint(-15.2, 0.0)), Prim.line(new CGPoint(15.2, 0.0), new CGPoint(20.0, 0.0)), Prim.line(new CGPoint(-15.2, -6.4), new CGPoint(-15.2, 6.4)), Prim.line(new CGPoint(15.2, -6.4), new CGPoint(15.2, 6.4)), Prim.line(new CGPoint(-15.2, 4.0), new CGPoint(15.2, 4.0)), Prim.line(new CGPoint(-15.2, -4.0), new CGPoint(-4.0, -4.0)), Prim.line(new CGPoint(4.0, -4.0), new CGPoint(15.2, -4.0)), Prim.line(new CGPoint(-4.0, -4.0), new CGPoint(2.4, -15.2)), Prim.line(new CGPoint(4.0, -4.0), new CGPoint(10.4, -15.2)), Prim.line(new CGPoint(2.4, -15.2), new CGPoint(10.4, -15.2)), Prim.dashed(new CGPoint(0.0, -4.8), new CGPoint(6.4, -14.4)), Prim.line(new CGPoint(6.4, -15.2), new CGPoint(6.4, -18.4)), Prim.poly([new CGPoint(2.0, -18.4), new CGPoint(10.8, -18.4), new CGPoint(6.4, -22.8)], true, true), Prim.poly([new CGPoint(2.0, -27.2), new CGPoint(10.8, -27.2), new CGPoint(6.4, -22.8)], true, true), Prim.line(new CGPoint(6.4, -27.2), new CGPoint(6.4, -30.4))]);
    public static readonly SymbolKind detendeurPression = new("detendeurPression", "Réducteur de pression", "RP", "Robinetterie",
        new CGSize(20.0, 16.0), [new CGPoint(-20.0, 0.0), new CGPoint(20.0, 0.0)], 0.0, null,
        [Prim.poly([new CGPoint(-10.0, 8.0), new CGPoint(-10.0, -8.0), new CGPoint(0.0, 0.0)], true, false), Prim.poly([new CGPoint(10.0, 8.0), new CGPoint(10.0, -8.0), new CGPoint(0.0, 0.0)], true, false), Prim.line(new CGPoint(-20.0, 0.0), new CGPoint(-10.0, 0.0)), Prim.line(new CGPoint(10.0, 0.0), new CGPoint(20.0, 0.0)), Prim.line(new CGPoint(0.0, 0.0), new CGPoint(0.0, 8.0)), Prim.poly([new CGPoint(-6.0, 8.0), new CGPoint(6.0, 8.0), new CGPoint(6.0, 12.0), new CGPoint(-6.0, 12.0)], true, false), Prim.line(new CGPoint(-4.0, 12.0), new CGPoint(-2.0, 16.0)), Prim.line(new CGPoint(-2.0, 16.0), new CGPoint(2.0, 12.0)), Prim.line(new CGPoint(2.0, 12.0), new CGPoint(4.0, 16.0))]);
    public static readonly SymbolKind soupape = new("soupape", "Soupape de sécurité", "SS", "Sécurité et mesure",
        new CGSize(20.0, 16.0), [new CGPoint(0.0, -20.0), new CGPoint(20.0, 0.0)], 0.0, null,
        [Prim.line(new CGPoint(0.0, -20.0), new CGPoint(0.0, -10.0)), Prim.poly([new CGPoint(-8.0, -10.0), new CGPoint(8.0, -10.0), new CGPoint(0.0, 0.0)], true, false), Prim.poly([new CGPoint(10.0, -8.0), new CGPoint(10.0, 8.0), new CGPoint(0.0, 0.0)], true, false), Prim.line(new CGPoint(10.0, 0.0), new CGPoint(20.0, 0.0)), Prim.line(new CGPoint(0.0, 0.0), new CGPoint(0.0, 4.0)), Prim.poly([new CGPoint(0.0, 4.0), new CGPoint(-4.0, 6.0), new CGPoint(4.0, 9.0), new CGPoint(-4.0, 12.0), new CGPoint(4.0, 15.0)], false, false)]);
    public static readonly SymbolKind vase = new("vase", "Vase d'expansion", "VE", "Sécurité et mesure",
        new CGSize(12.0, 22.0), [new CGPoint(0.0, -22.0)], 0.0, null,
        [Prim.line(new CGPoint(0.0, -22.0), new CGPoint(0.0, -8.0)), Prim.circle(new CGPoint(0.0, 4.0), 12.0, false), Prim.line(new CGPoint(-12.0, 4.0), new CGPoint(12.0, 4.0))]);
    public static readonly SymbolKind purgeur = new("purgeur", "Purgeur d'air", "PA", "Sécurité et mesure",
        new CGSize(20.0, 16.0), [new CGPoint(0.0, -16.0)], 0.0, null,
        [Prim.line(new CGPoint(0.0, -16.0), new CGPoint(0.0, -6.0)), Prim.circle(new CGPoint(0.0, 0.0), 6.0, false), Prim.line(new CGPoint(0.0, 6.0), new CGPoint(0.0, 14.0)), Prim.poly([new CGPoint(0.0, 16.0), new CGPoint(-4.0, 10.0), new CGPoint(4.0, 10.0)], true, true)]);
    public static readonly SymbolKind manometre = new("manometre", "Manomètre", "M", "Sécurité et mesure",
        new CGSize(20.0, 16.0), [new CGPoint(0.0, -16.0)], 0.0, null,
        [Prim.line(new CGPoint(0.0, -16.0), new CGPoint(0.0, -8.0)), Prim.poly([new CGPoint(-2.5, -14.5), new CGPoint(2.5, -14.5), new CGPoint(0.0, -12.0)], true, false), Prim.poly([new CGPoint(-2.5, -9.5), new CGPoint(2.5, -9.5), new CGPoint(0.0, -12.0)], true, false), Prim.circle(new CGPoint(0.0, 0.0), 8.0, false), Prim.text("P", new CGPoint(0.0, 0.0), 8.0)]);
    public static readonly SymbolKind thermometre = new("thermometre", "Thermomètre", "T", "Sécurité et mesure",
        new CGSize(20.0, 16.0), [new CGPoint(0.0, -16.0)], 0.0, null,
        [Prim.line(new CGPoint(0.0, -16.0), new CGPoint(0.0, -8.0)), Prim.circle(new CGPoint(0.0, 0.0), 8.0, false), Prim.text("T", new CGPoint(0.0, 0.0), 8.0)]);
    public static readonly SymbolKind sonde = new("sonde", "Sonde de température", "S", "Sécurité et mesure",
        new CGSize(20.0, 16.0), [new CGPoint(0.0, -16.0), new CGPoint(0.0, 16.0)], 0.0, null,
        [Prim.line(new CGPoint(0.0, -16.0), new CGPoint(0.0, -6.0)), Prim.poly([new CGPoint(-7.0, -6.0), new CGPoint(7.0, -6.0), new CGPoint(7.0, 8.0), new CGPoint(-7.0, 8.0)], true, false), Prim.text("ST", new CGPoint(0.0, 1.0), 6.0)]);
    public static readonly SymbolKind debitmetre = new("debitmetre", "Débitmètre", "D", "Sécurité et mesure",
        new CGSize(20.0, 16.0), [new CGPoint(-20.0, 0.0), new CGPoint(20.0, 0.0)], 2.0, null,
        [Prim.line(new CGPoint(-20.0, 0.0), new CGPoint(-9.0, 0.0)), Prim.poly([new CGPoint(-9.0, -7.0), new CGPoint(9.0, -7.0), new CGPoint(9.0, 7.0), new CGPoint(-9.0, 7.0)], true, false), Prim.circle(new CGPoint(0.0, 0.0), 3.0, true), Prim.line(new CGPoint(9.0, 0.0), new CGPoint(20.0, 0.0))]);
    public static readonly SymbolKind groupeSecu = new("groupeSecu", "Groupe de sécurité", "GS", "Sécurité et mesure",
        new CGSize(20.0, 16.0), [new CGPoint(-20.0, 0.0), new CGPoint(20.0, 0.0), new CGPoint(0.0, -20.0)], 0.0, null,
        [Prim.line(new CGPoint(-20.0, 0.0), new CGPoint(-16.0, 0.0)), Prim.poly([new CGPoint(-16.0, 5.0), new CGPoint(-16.0, -5.0), new CGPoint(-11.0, 0.0)], true, false), Prim.poly([new CGPoint(-6.0, 5.0), new CGPoint(-6.0, -5.0), new CGPoint(-11.0, 0.0)], true, false), Prim.line(new CGPoint(-6.0, 0.0), new CGPoint(4.0, 0.0)), Prim.line(new CGPoint(4.0, -5.5), new CGPoint(4.0, 5.5)), Prim.poly([new CGPoint(4.0, 0.0), new CGPoint(13.0, 5.0), new CGPoint(13.0, -5.0)], true, false), Prim.line(new CGPoint(13.0, 0.0), new CGPoint(20.0, 0.0)), Prim.line(new CGPoint(0.0, 0.0), new CGPoint(0.0, -4.0)), Prim.poly([new CGPoint(-4.0, -11.0), new CGPoint(4.0, -11.0), new CGPoint(0.0, -4.0)], true, false), Prim.line(new CGPoint(0.0, -11.0), new CGPoint(0.0, -20.0)), Prim.poly([new CGPoint(-4.5, -14.0), new CGPoint(0.0, -18.0), new CGPoint(4.5, -14.0)], false, false)]);
    public static readonly SymbolKind disconnecteur = new("disconnecteur", "Disconnecteur", "BA", "Sécurité et mesure",
        new CGSize(20.0, 16.0), [new CGPoint(-20.0, 0.0), new CGPoint(20.0, 0.0)], 0.0, null,
        [Prim.line(new CGPoint(-20.0, 0.0), new CGPoint(-12.0, 0.0)), Prim.poly([new CGPoint(-12.0, -7.0), new CGPoint(12.0, -7.0), new CGPoint(12.0, 7.0), new CGPoint(-12.0, 7.0)], true, false), Prim.poly([new CGPoint(-9.5, 4.0), new CGPoint(-9.5, -4.0), new CGPoint(-3.0, 0.0)], true, false), Prim.line(new CGPoint(-3.0, -4.5), new CGPoint(-3.0, 4.5)), Prim.poly([new CGPoint(2.0, 4.0), new CGPoint(2.0, -4.0), new CGPoint(8.5, 0.0)], true, false), Prim.line(new CGPoint(8.5, -4.5), new CGPoint(8.5, 4.5)), Prim.line(new CGPoint(12.0, 0.0), new CGPoint(20.0, 0.0)), Prim.line(new CGPoint(0.0, -7.0), new CGPoint(0.0, -12.0)), Prim.poly([new CGPoint(-3.0, -12.0), new CGPoint(3.0, -12.0), new CGPoint(0.0, -16.5)], true, true)]);
    public static readonly SymbolKind pompe = new("pompe", "Circulateur, pompe", "P", "Production et émission",
        new CGSize(20.0, 16.0), [new CGPoint(-20.0, 0.0), new CGPoint(20.0, 0.0), new CGPoint(0.0, 12.0)], 0.0, null,
        [Prim.line(new CGPoint(-20.0, 0.0), new CGPoint(-12.0, 0.0)), Prim.circle(new CGPoint(0.0, 0.0), 12.0, false), Prim.poly([new CGPoint(12.0, 0.0), new CGPoint(-6.0, 10.4), new CGPoint(-6.0, -10.4)], true, false), Prim.line(new CGPoint(12.0, 0.0), new CGPoint(20.0, 0.0))]);
    public static readonly SymbolKind chaudiere = new("chaudiere", "Chaudière", "CH", "Production et émission",
        new CGSize(26.0, 32.0), [new CGPoint(-12.0, -32.0), new CGPoint(12.0, -32.0), new CGPoint(0.0, 32.0)], 10.0, null,
        [Prim.poly([new CGPoint(-26.0, -32.0), new CGPoint(26.0, -32.0), new CGPoint(26.0, 32.0), new CGPoint(-26.0, 32.0)], true, false), Prim.poly([new CGPoint(-20.0, -26.0), new CGPoint(20.0, -26.0), new CGPoint(20.0, 26.0), new CGPoint(-20.0, 26.0)], true, false), Prim.text("CH", new CGPoint(0.0, 0.0), 12.0)]);
    public static readonly SymbolKind pac = new("pac", "Pompe à chaleur", "PAC", "Production et émission",
        new CGSize(26.0, 32.0), [new CGPoint(-12.0, -32.0), new CGPoint(12.0, -32.0), new CGPoint(0.0, 32.0)], 25.0, null,
        [Prim.poly([new CGPoint(-26.0, -32.0), new CGPoint(26.0, -32.0), new CGPoint(26.0, 32.0), new CGPoint(-26.0, 32.0)], true, false), Prim.text("PAC", new CGPoint(0.0, 0.0), 10.0)]);
    public static readonly SymbolKind ballon = new("ballon", "Ballon de stockage", "B", "Production et émission",
        new CGSize(24.0, 48.0), [new CGPoint(-24.0, 32.0), new CGPoint(-24.0, 4.0), new CGPoint(24.0, 36.0), new CGPoint(24.0, -36.0), new CGPoint(-24.0, -16.0), new CGPoint(-24.0, -40.0), new CGPoint(24.0, 6.0)], 3.0, null,
        [Prim.line(new CGPoint(-24.0, -38.0), new CGPoint(-24.0, 38.0)), Prim.line(new CGPoint(24.0, -38.0), new CGPoint(24.0, 38.0)), Prim.arc(new CGPoint(0.0, 14.2), 33.8, 44.8, 135.2), Prim.arc(new CGPoint(0.0, -14.2), 33.8, 224.8, 315.2), Prim.line(new CGPoint(-15.0, -44.49), new CGPoint(-15.0, -53.0)), Prim.line(new CGPoint(15.0, -44.49), new CGPoint(15.0, -53.0)), Prim.line(new CGPoint(-19.0, -53.0), new CGPoint(-11.0, -53.0)), Prim.line(new CGPoint(11.0, -53.0), new CGPoint(19.0, -53.0)), Prim.poly([new CGPoint(-24.0, 32.0), new CGPoint(10.0, 29.0), new CGPoint(-8.0, 24.0), new CGPoint(10.0, 19.0), new CGPoint(-8.0, 14.0), new CGPoint(10.0, 9.0), new CGPoint(-24.0, 4.0)], false, false), Prim.poly([new CGPoint(-24.0, -16.0), new CGPoint(10.0, -19.4), new CGPoint(-8.0, -23.6), new CGPoint(10.0, -27.8), new CGPoint(-8.0, -32.0), new CGPoint(10.0, -36.2), new CGPoint(-24.0, -40.0)], false, false)]);
    public static readonly SymbolKind echangeur = new("echangeur", "Échangeur à plaques", "E", "Production et émission",
        new CGSize(22.0, 28.0), [new CGPoint(-22.0, 18.0), new CGPoint(-22.0, -18.0), new CGPoint(22.0, 18.0), new CGPoint(22.0, -18.0)], 20.0, null,
        [Prim.poly([new CGPoint(-14.0, -28.0), new CGPoint(14.0, -28.0), new CGPoint(14.0, 28.0), new CGPoint(-14.0, 28.0)], true, false), Prim.line(new CGPoint(-8.4, -28.0), new CGPoint(-8.4, 28.0)), Prim.line(new CGPoint(-2.8, -28.0), new CGPoint(-2.8, 28.0)), Prim.line(new CGPoint(2.8, -28.0), new CGPoint(2.8, 28.0)), Prim.line(new CGPoint(8.4, -28.0), new CGPoint(8.4, 28.0)), Prim.line(new CGPoint(-22.0, 18.0), new CGPoint(-14.0, 18.0)), Prim.line(new CGPoint(-22.0, -18.0), new CGPoint(-14.0, -18.0)), Prim.line(new CGPoint(14.0, 18.0), new CGPoint(22.0, 18.0)), Prim.line(new CGPoint(14.0, -18.0), new CGPoint(22.0, -18.0))]);
    public static readonly SymbolKind radiateur = new("radiateur", "Radiateur", "R", "Production et émission",
        new CGSize(28.0, 18.0), [new CGPoint(-28.0, 10.0), new CGPoint(28.0, -10.0)], 2.0, null,
        [Prim.poly([new CGPoint(-28.0, -14.0), new CGPoint(28.0, -14.0), new CGPoint(28.0, 18.0), new CGPoint(-28.0, 18.0)], true, false), Prim.line(new CGPoint(-18.666666666666664, -14.0), new CGPoint(-18.666666666666664, 18.0)), Prim.line(new CGPoint(-9.333333333333332, -14.0), new CGPoint(-9.333333333333332, 18.0)), Prim.line(new CGPoint(0.0, -14.0), new CGPoint(0.0, 18.0)), Prim.line(new CGPoint(9.333333333333336, -14.0), new CGPoint(9.333333333333336, 18.0)), Prim.line(new CGPoint(18.666666666666664, -14.0), new CGPoint(18.666666666666664, 18.0))]);
    public static readonly SymbolKind plancher = new("plancher", "Plancher chauffant", "PC", "Production et émission",
        new CGSize(28.0, 18.0), [new CGPoint(-24.0, -18.0), new CGPoint(24.0, -18.0)], 20.0, null,
        [Prim.poly([new CGPoint(-28.0, -14.0), new CGPoint(28.0, -14.0), new CGPoint(28.0, 18.0), new CGPoint(-28.0, 18.0)], true, false), Prim.poly([new CGPoint(-24.0, -18.0), new CGPoint(-24.0, 13.0), new CGPoint(-14.4, 13.0), new CGPoint(-14.4, -8.0), new CGPoint(-4.8, -8.0), new CGPoint(-4.8, 13.0), new CGPoint(4.8, 13.0), new CGPoint(4.8, -8.0), new CGPoint(14.4, -8.0), new CGPoint(14.4, 13.0), new CGPoint(24.0, 13.0), new CGPoint(24.0, -18.0)], false, false)]);
    public static readonly SymbolKind capteurSolaire = new("capteurSolaire", "Capteur solaire", "CS", "Production et émission",
        new CGSize(30.0, 22.0), [new CGPoint(-30.0, -20.0), new CGPoint(30.0, 20.0)], 3.0, null,
        [Prim.poly([new CGPoint(-30.0, -22.0), new CGPoint(16.0, -22.0), new CGPoint(30.0, 22.0), new CGPoint(-16.0, 22.0)], true, false), Prim.line(new CGPoint(-18.5, -22.0), new CGPoint(-4.5, 22.0)), Prim.line(new CGPoint(-7.0, -22.0), new CGPoint(7.0, 22.0)), Prim.line(new CGPoint(4.5, -22.0), new CGPoint(18.5, 22.0))]);
    public static readonly SymbolKind bouteilleMelange = new("bouteilleMelange", "Bouteille de découplage", "BD", "Production et émission",
        new CGSize(12.0, 36.0), [new CGPoint(-12.0, 24.0), new CGPoint(-12.0, -24.0), new CGPoint(12.0, 24.0), new CGPoint(12.0, -24.0)], 0.5, null,
        [Prim.line(new CGPoint(-12.0, -31.0), new CGPoint(-12.0, 31.0)), Prim.line(new CGPoint(12.0, -31.0), new CGPoint(12.0, 31.0)), Prim.arc(new CGPoint(0.0, 19.1), 16.9, 44.8, 135.2), Prim.arc(new CGPoint(0.0, -19.1), 16.9, 224.8, 315.2), Prim.line(new CGPoint(0.0, 36.0), new CGPoint(0.0, 41.0)), Prim.line(new CGPoint(0.0, -36.0), new CGPoint(0.0, -41.0))]);
    public static readonly SymbolKind mitigeur = new("mitigeur", "Mitigeur thermostatique", "MT", "Production et émission",
        new CGSize(20.0, 16.0), [new CGPoint(-20.0, 0.0), new CGPoint(20.0, 0.0), new CGPoint(0.0, -20.0)], 0.0, 1.6,
        [Prim.poly([new CGPoint(-10.0, 8.0), new CGPoint(-10.0, -8.0), new CGPoint(0.0, 0.0)], true, false), Prim.poly([new CGPoint(10.0, 8.0), new CGPoint(10.0, -8.0), new CGPoint(0.0, 0.0)], true, false), Prim.line(new CGPoint(-20.0, 0.0), new CGPoint(-10.0, 0.0)), Prim.line(new CGPoint(10.0, 0.0), new CGPoint(20.0, 0.0)), Prim.poly([new CGPoint(-8.0, -10.0), new CGPoint(8.0, -10.0), new CGPoint(0.0, 0.0)], true, false), Prim.line(new CGPoint(0.0, -10.0), new CGPoint(0.0, -20.0)), Prim.line(new CGPoint(0.0, 0.0), new CGPoint(0.0, 8.0)), Prim.circle(new CGPoint(0.0, 12.0), 4.0, false)]);
    public static readonly SymbolKind puisage = new("puisage", "Point de puisage", "ECS", "Production et émission",
        new CGSize(20.0, 16.0), [new CGPoint(-20.0, 0.0)], 0.0, null,
        [Prim.line(new CGPoint(-20.0, 0.0), new CGPoint(0.0, 0.0)), Prim.line(new CGPoint(0.0, 0.0), new CGPoint(0.0, -6.0)), Prim.poly([new CGPoint(-4.0, -6.0), new CGPoint(4.0, -6.0), new CGPoint(0.0, -12.0)], true, true)]);
    public static readonly SymbolKind eauFroide = new("eauFroide", "Arrivée d'eau froide", "EF", "Production et émission",
        new CGSize(20.0, 16.0), [new CGPoint(20.0, 0.0)], 0.0, null,
        [Prim.line(new CGPoint(-6.0, 0.0), new CGPoint(20.0, 0.0)), Prim.poly([new CGPoint(-6.0, 6.0), new CGPoint(-6.0, -6.0), new CGPoint(-14.0, 0.0)], true, false)]);
    public static readonly SymbolKind compresseur = new("compresseur", "Compresseur", "CP", "Froid",
        new CGSize(20.0, 16.0), [new CGPoint(-20.0, 0.0), new CGPoint(20.0, 0.0)], 0.0, null,
        [Prim.line(new CGPoint(-20.0, 0.0), new CGPoint(-12.0, 0.0)), Prim.circle(new CGPoint(0.0, 0.0), 12.0, false), Prim.line(new CGPoint(-8.0, -9.0), new CGPoint(9.0, -4.0)), Prim.line(new CGPoint(-8.0, 9.0), new CGPoint(9.0, 4.0)), Prim.line(new CGPoint(12.0, 0.0), new CGPoint(20.0, 0.0))]);
    public static readonly SymbolKind condenseur = new("condenseur", "Condenseur", "CD", "Froid",
        new CGSize(22.0, 28.0), [new CGPoint(-22.0, 18.0), new CGPoint(-22.0, -18.0), new CGPoint(22.0, 18.0), new CGPoint(22.0, -18.0)], 15.0, null,
        [Prim.poly([new CGPoint(-22.0, -28.0), new CGPoint(22.0, -28.0), new CGPoint(22.0, 28.0), new CGPoint(-22.0, 28.0)], true, false), Prim.poly([new CGPoint(-22.0, 18.0), new CGPoint(10.0, 18.0), new CGPoint(10.0, 6.0), new CGPoint(-10.0, 6.0), new CGPoint(-10.0, -6.0), new CGPoint(10.0, -6.0), new CGPoint(10.0, -18.0), new CGPoint(-22.0, -18.0)], false, false), Prim.text("COND", new CGPoint(0.0, 23.5), 5.0)]);
    public static readonly SymbolKind evaporateur = new("evaporateur", "Évaporateur", "EV", "Froid",
        new CGSize(22.0, 28.0), [new CGPoint(-22.0, 18.0), new CGPoint(-22.0, -18.0), new CGPoint(22.0, 18.0), new CGPoint(22.0, -18.0)], 15.0, null,
        [Prim.poly([new CGPoint(-22.0, -28.0), new CGPoint(22.0, -28.0), new CGPoint(22.0, 28.0), new CGPoint(-22.0, 28.0)], true, false), Prim.poly([new CGPoint(-22.0, 18.0), new CGPoint(10.0, 18.0), new CGPoint(10.0, 6.0), new CGPoint(-10.0, 6.0), new CGPoint(-10.0, -6.0), new CGPoint(10.0, -6.0), new CGPoint(10.0, -18.0), new CGPoint(-22.0, -18.0)], false, false), Prim.text("EVAP", new CGPoint(0.0, 23.5), 5.0)]);
    public static readonly SymbolKind detendeurFrigo = new("detendeurFrigo", "Détendeur", "DT", "Froid",
        new CGSize(20.0, 16.0), [new CGPoint(-20.0, 0.0), new CGPoint(20.0, 0.0)], 0.0, null,
        [Prim.poly([new CGPoint(-10.0, 8.0), new CGPoint(-10.0, -8.0), new CGPoint(0.0, 0.0)], true, false), Prim.poly([new CGPoint(10.0, 8.0), new CGPoint(10.0, -8.0), new CGPoint(0.0, 0.0)], true, false), Prim.line(new CGPoint(-20.0, 0.0), new CGPoint(-10.0, 0.0)), Prim.line(new CGPoint(10.0, 0.0), new CGPoint(20.0, 0.0)), Prim.line(new CGPoint(-10.0, -10.0), new CGPoint(10.0, 10.0)), Prim.poly([new CGPoint(10.0, 10.0), new CGPoint(4.0, 9.0), new CGPoint(9.0, 4.0)], true, true)]);
    public static readonly SymbolKind deshydrateur = new("deshydrateur", "Filtre déshydrateur", "FD", "Froid",
        new CGSize(20.0, 16.0), [new CGPoint(-20.0, 0.0), new CGPoint(20.0, 0.0)], 0.0, null,
        [Prim.line(new CGPoint(-20.0, 0.0), new CGPoint(-12.0, 0.0)), Prim.poly([new CGPoint(-12.0, -6.0), new CGPoint(12.0, -6.0), new CGPoint(12.0, 6.0), new CGPoint(-12.0, 6.0)], true, false), Prim.dashed(new CGPoint(-10.0, 0.0), new CGPoint(10.0, 0.0)), Prim.line(new CGPoint(12.0, 0.0), new CGPoint(20.0, 0.0))]);
    public static readonly SymbolKind voyant = new("voyant", "Voyant liquide", "VL", "Froid",
        new CGSize(20.0, 16.0), [new CGPoint(-20.0, 0.0), new CGPoint(20.0, 0.0)], 0.0, null,
        [Prim.line(new CGPoint(-20.0, 0.0), new CGPoint(-7.0, 0.0)), Prim.circle(new CGPoint(0.0, 0.0), 7.0, false), Prim.circle(new CGPoint(0.0, 0.0), 3.0, true), Prim.line(new CGPoint(7.0, 0.0), new CGPoint(20.0, 0.0))]);
    public static readonly SymbolKind reservoirLiquide = new("reservoirLiquide", "Réservoir de liquide", "RL", "Froid",
        new CGSize(24.0, 12.0), [new CGPoint(-24.0, 0.0), new CGPoint(24.0, 0.0)], 0.0, null,
        [Prim.poly([new CGPoint(-14.0, -12.0), new CGPoint(14.0, -12.0)], false, false), Prim.poly([new CGPoint(-14.0, 12.0), new CGPoint(14.0, 12.0)], false, false), Prim.arc(new CGPoint(-14.0, 0.0), 12.0, 90.0, 270.0), Prim.arc(new CGPoint(14.0, 0.0), 12.0, 270.0, 450.0), Prim.text("RL", new CGPoint(0.0, 0.0), 7.0)]);
    public static readonly SymbolKind pressostat = new("pressostat", "Pressostat HP / BP", "HP", "Froid",
        new CGSize(20.0, 16.0), [new CGPoint(0.0, -16.0)], 0.0, null,
        [Prim.line(new CGPoint(0.0, -16.0), new CGPoint(0.0, -6.0)), Prim.poly([new CGPoint(-10.0, -6.0), new CGPoint(10.0, -6.0), new CGPoint(10.0, 8.0), new CGPoint(-10.0, 8.0)], true, false), Prim.text("PS", new CGPoint(0.0, 1.0), 7.0)]);
    public static readonly SymbolKind electrovanne = new("electrovanne", "Électrovanne", "EV", "Froid",
        new CGSize(20.0, 16.0), [new CGPoint(-20.0, 0.0), new CGPoint(20.0, 0.0)], 0.0, null,
        [Prim.poly([new CGPoint(-10.0, 8.0), new CGPoint(-10.0, -8.0), new CGPoint(0.0, 0.0)], true, false), Prim.poly([new CGPoint(10.0, 8.0), new CGPoint(10.0, -8.0), new CGPoint(0.0, 0.0)], true, false), Prim.line(new CGPoint(-20.0, 0.0), new CGPoint(-10.0, 0.0)), Prim.line(new CGPoint(10.0, 0.0), new CGPoint(20.0, 0.0)), Prim.line(new CGPoint(0.0, 0.0), new CGPoint(0.0, 8.0)), Prim.poly([new CGPoint(-5.0, 8.0), new CGPoint(5.0, 8.0), new CGPoint(5.0, 16.0), new CGPoint(-5.0, 16.0)], true, false), Prim.line(new CGPoint(-5.0, 8.0), new CGPoint(5.0, 16.0))]);
    public static readonly SymbolKind separateurHuile = new("separateurHuile", "Séparateur d'huile", "SH", "Froid",
        new CGSize(24.0, 12.0), [new CGPoint(-24.0, 0.0), new CGPoint(24.0, 0.0)], 0.0, null,
        [Prim.poly([new CGPoint(-14.0, -12.0), new CGPoint(14.0, -12.0)], false, false), Prim.poly([new CGPoint(-14.0, 12.0), new CGPoint(14.0, 12.0)], false, false), Prim.arc(new CGPoint(-14.0, 0.0), 12.0, 90.0, 270.0), Prim.arc(new CGPoint(14.0, 0.0), 12.0, 270.0, 450.0), Prim.text("SH", new CGPoint(0.0, 0.0), 7.0)]);
    public static readonly SymbolKind regulateur = new("regulateur", "Régulateur", "RG", "Régulation",
        new CGSize(26.0, 18.0), [new CGPoint(0.0, -18.0), new CGPoint(-26.0, 0.0), new CGPoint(26.0, 0.0), new CGPoint(0.0, 18.0)], 0.0, null,
        [Prim.poly([new CGPoint(-26.0, -18.0), new CGPoint(26.0, -18.0), new CGPoint(26.0, 18.0), new CGPoint(-26.0, 18.0)], true, false), Prim.text("RÉGUL.", new CGPoint(0.0, 3.0), 7.0), Prim.text("ΔT", new CGPoint(0.0, -8.0), 6.0)]);
    public static readonly SymbolKind aquastat = new("aquastat", "Thermostat de sécurité (aquastat)", "AQ", "Régulation",
        new CGSize(9.0, 18.0), [new CGPoint(0.0, -18.0)], 0.0, null,
        [Prim.line(new CGPoint(0.0, -18.0), new CGPoint(0.0, -6.0)), Prim.poly([new CGPoint(-8.0, -6.0), new CGPoint(8.0, -6.0), new CGPoint(8.0, 10.0), new CGPoint(-8.0, 10.0)], true, false), Prim.text("AQ", new CGPoint(0.0, 2.0), 6.0)]);
    public static readonly SymbolKind vanneNF = new("vanneNF", "Vanne normalement fermée (vidange, remplissage)", "VNF", "Robinetterie",
        new CGSize(20.0, 16.0), [new CGPoint(-20.0, 0.0), new CGPoint(20.0, 0.0)], 0.0, null,
        [Prim.poly([new CGPoint(-10.0, 8.0), new CGPoint(-10.0, -8.0), new CGPoint(0.0, 0.0)], true, true), Prim.poly([new CGPoint(10.0, 8.0), new CGPoint(10.0, -8.0), new CGPoint(0.0, 0.0)], true, true), Prim.line(new CGPoint(-20.0, 0.0), new CGPoint(-10.0, 0.0)), Prim.line(new CGPoint(10.0, 0.0), new CGPoint(20.0, 0.0))]);
    public static readonly SymbolKind robinetThermo = new("robinetThermo", "Robinet thermostatique", "RT", "Robinetterie",
        new CGSize(20.0, 16.0), [new CGPoint(-20.0, 0.0), new CGPoint(20.0, 0.0)], 0.0, 0.9,
        [Prim.poly([new CGPoint(-8.0, 7.0), new CGPoint(-8.0, -7.0), new CGPoint(0.0, 0.0)], true, false), Prim.poly([new CGPoint(8.0, 7.0), new CGPoint(8.0, -7.0), new CGPoint(0.0, 0.0)], true, false), Prim.line(new CGPoint(-20.0, 0.0), new CGPoint(-8.0, 0.0)), Prim.line(new CGPoint(8.0, 0.0), new CGPoint(20.0, 0.0)), Prim.line(new CGPoint(0.0, 0.0), new CGPoint(0.0, 8.0)), Prim.circle(new CGPoint(0.0, 13.0), 5.0, false), Prim.text("θ", new CGPoint(0.0, 13.0), 6.0)]);
    public static readonly SymbolKind teReglage = new("teReglage", "Té de réglage (radiateur)", "TR", "Robinetterie",
        new CGSize(20.0, 16.0), [new CGPoint(-20.0, 0.0), new CGPoint(20.0, 0.0)], 0.0, 1.6,
        [Prim.poly([new CGPoint(-8.0, 6.0), new CGPoint(-8.0, -6.0), new CGPoint(0.0, 0.0)], true, false), Prim.poly([new CGPoint(8.0, 6.0), new CGPoint(8.0, -6.0), new CGPoint(0.0, 0.0)], true, false), Prim.line(new CGPoint(-20.0, 0.0), new CGPoint(-8.0, 0.0)), Prim.line(new CGPoint(8.0, 0.0), new CGPoint(20.0, 0.0)), Prim.line(new CGPoint(0.0, 0.0), new CGPoint(0.0, 7.0)), Prim.line(new CGPoint(-4.0, 7.0), new CGPoint(4.0, 7.0))]);
    public static readonly SymbolKind soupapeDiff = new("soupapeDiff", "Soupape différentielle (bipasse)", "SD", "Sécurité et mesure",
        new CGSize(20.0, 16.0), [new CGPoint(-20.0, 0.0), new CGPoint(20.0, 0.0)], 0.0, null,
        [Prim.line(new CGPoint(-20.0, 0.0), new CGPoint(-10.0, 0.0)), Prim.poly([new CGPoint(-10.0, 8.0), new CGPoint(-10.0, -8.0), new CGPoint(0.0, 0.0)], true, false), Prim.poly([new CGPoint(10.0, 8.0), new CGPoint(10.0, -8.0), new CGPoint(0.0, 0.0)], true, false), Prim.line(new CGPoint(10.0, 0.0), new CGPoint(20.0, 0.0)), Prim.line(new CGPoint(0.0, 0.0), new CGPoint(0.0, 5.0)), Prim.poly([new CGPoint(0.0, 5.0), new CGPoint(-4.0, 7.0), new CGPoint(4.0, 10.0), new CGPoint(-4.0, 13.0), new CGPoint(4.0, 16.0)], false, false), Prim.text("ΔP", new CGPoint(12.0, 13.0), 5.0)]);
    public static readonly SymbolKind desembouer = new("desembouer", "Pot à boues, désemboueur magnétique", "DE", "Robinetterie",
        new CGSize(20.0, 20.0), [new CGPoint(-20.0, 0.0), new CGPoint(20.0, 0.0)], 3.0, null,
        [Prim.line(new CGPoint(-20.0, 0.0), new CGPoint(-8.0, 0.0)), Prim.poly([new CGPoint(-8.0, -14.0), new CGPoint(8.0, -14.0), new CGPoint(8.0, 14.0), new CGPoint(-8.0, 14.0)], true, false), Prim.arc(new CGPoint(0.0, 14.0), 8.0, 0.0, 180.0), Prim.line(new CGPoint(8.0, 0.0), new CGPoint(20.0, 0.0)), Prim.line(new CGPoint(0.0, -14.0), new CGPoint(0.0, -20.0)), Prim.poly([new CGPoint(-4.0, -20.0), new CGPoint(4.0, -20.0), new CGPoint(0.0, -16.0)], true, true), Prim.text("M", new CGPoint(0.0, 2.0), 6.0)]);
    public static readonly SymbolKind compteurCalo = new("compteurCalo", "Compteur d'énergie thermique", "CE", "Sécurité et mesure",
        new CGSize(20.0, 16.0), [new CGPoint(-20.0, 0.0), new CGPoint(20.0, 0.0)], 5.0, null,
        [Prim.line(new CGPoint(-20.0, 0.0), new CGPoint(-10.0, 0.0)), Prim.poly([new CGPoint(-10.0, -8.0), new CGPoint(10.0, -8.0), new CGPoint(10.0, 8.0), new CGPoint(-10.0, 8.0)], true, false), Prim.text("kWh", new CGPoint(0.0, 0.0), 5.0), Prim.line(new CGPoint(10.0, 0.0), new CGPoint(20.0, 0.0))]);
    public static readonly SymbolKind nourrice = new("nourrice", "Nourrice, collecteur 4 départs", "NR", "Raccords",
        new CGSize(50.0, 9.0), [new CGPoint(-50.0, 0.0), new CGPoint(-30.0, 9.0), new CGPoint(-10.0, 9.0), new CGPoint(10.0, 9.0), new CGPoint(30.0, 9.0), new CGPoint(50.0, 0.0)], 0.5, null,
        [Prim.line(new CGPoint(-50.0, 0.0), new CGPoint(-44.0, 0.0)), Prim.poly([new CGPoint(-44.0, -6.0), new CGPoint(44.0, -6.0)], false, false), Prim.poly([new CGPoint(-44.0, 6.0), new CGPoint(44.0, 6.0)], false, false), Prim.arc(new CGPoint(-44.0, 0.0), 6.0, 90.0, 270.0), Prim.arc(new CGPoint(44.0, 0.0), 6.0, 270.0, 450.0), Prim.line(new CGPoint(44.0, 0.0), new CGPoint(50.0, 0.0)), Prim.line(new CGPoint(-30.0, 6.0), new CGPoint(-30.0, 9.0)), Prim.line(new CGPoint(-10.0, 6.0), new CGPoint(-10.0, 9.0)), Prim.line(new CGPoint(10.0, 6.0), new CGPoint(10.0, 9.0)), Prim.line(new CGPoint(30.0, 6.0), new CGPoint(30.0, 9.0))]);
    public static readonly SymbolKind ballonTampon = new("ballonTampon", "Ballon tampon 4 piquages", "BT", "Production et émission",
        new CGSize(24.0, 50.0), [new CGPoint(-24.0, 34.0), new CGPoint(-24.0, -34.0), new CGPoint(24.0, 34.0), new CGPoint(24.0, -34.0), new CGPoint(0.0, 50.0), new CGPoint(0.0, -50.0)], 0.5, null,
        [Prim.line(new CGPoint(-24.0, -40.0), new CGPoint(-24.0, 40.0)), Prim.line(new CGPoint(24.0, -40.0), new CGPoint(24.0, 40.0)), Prim.arc(new CGPoint(0.0, 16.2), 33.8, 44.8, 135.2), Prim.arc(new CGPoint(0.0, -16.2), 33.8, 224.8, 315.2), Prim.line(new CGPoint(-15.0, -46.49), new CGPoint(-15.0, -57.0)), Prim.line(new CGPoint(15.0, -46.49), new CGPoint(15.0, -57.0)), Prim.line(new CGPoint(-19.0, -57.0), new CGPoint(-11.0, -57.0)), Prim.line(new CGPoint(11.0, -57.0), new CGPoint(19.0, -57.0)), Prim.text("TAMPON", new CGPoint(0.0, 0.0), 6.0)]);
    public static readonly SymbolKind batterieChaude = new("batterieChaude", "Batterie chaude", "BC", "Production et émission",
        new CGSize(18.0, 22.0), [new CGPoint(-9.0, -22.0), new CGPoint(9.0, -22.0)], 15.0, null,
        [Prim.poly([new CGPoint(-18.0, -16.0), new CGPoint(18.0, -16.0), new CGPoint(18.0, 22.0), new CGPoint(-18.0, 22.0)], true, false), Prim.line(new CGPoint(-18.0, -16.0), new CGPoint(18.0, 22.0)), Prim.line(new CGPoint(-9.0, -22.0), new CGPoint(-9.0, -16.0)), Prim.line(new CGPoint(9.0, -22.0), new CGPoint(9.0, -16.0)), Prim.text("+", new CGPoint(8.0, 12.0), 12.0)]);
    public static readonly SymbolKind batterieFroide = new("batterieFroide", "Batterie froide", "BF", "Production et émission",
        new CGSize(18.0, 22.0), [new CGPoint(-9.0, -22.0), new CGPoint(9.0, -22.0)], 15.0, null,
        [Prim.poly([new CGPoint(-18.0, -16.0), new CGPoint(18.0, -16.0), new CGPoint(18.0, 22.0), new CGPoint(-18.0, 22.0)], true, false), Prim.line(new CGPoint(-18.0, -16.0), new CGPoint(18.0, 22.0)), Prim.line(new CGPoint(-9.0, -22.0), new CGPoint(-9.0, -16.0)), Prim.line(new CGPoint(9.0, -22.0), new CGPoint(9.0, -16.0)), Prim.text("−", new CGPoint(8.0, 12.0), 12.0)]);
    public static readonly SymbolKind groupeFroid = new("groupeFroid", "Groupe froid, refroidisseur d'eau", "GF", "Froid",
        new CGSize(34.0, 26.0), [new CGPoint(-16.0, -26.0), new CGPoint(16.0, -26.0)], 35.0, null,
        [Prim.poly([new CGPoint(-34.0, -20.0), new CGPoint(34.0, -20.0), new CGPoint(34.0, 26.0), new CGPoint(-34.0, 26.0)], true, false), Prim.line(new CGPoint(-34.0, 3.0), new CGPoint(34.0, 3.0)), Prim.line(new CGPoint(-16.0, -26.0), new CGPoint(-16.0, -20.0)), Prim.line(new CGPoint(16.0, -26.0), new CGPoint(16.0, -20.0)), Prim.text("EVAP", new CGPoint(0.0, -8.5), 6.0), Prim.text("COND", new CGPoint(0.0, 14.5), 6.0)]);
    public static readonly SymbolKind vannePapillon = new("vannePapillon", "Vanne papillon", "VP", "Robinetterie",
        new CGSize(20.0, 16.0), [new CGPoint(-20.0, 0.0), new CGPoint(20.0, 0.0)], 0.2, null,
        [Prim.line(new CGPoint(-20.0, 0.0), new CGPoint(-8.0, 0.0)), Prim.circle(new CGPoint(0.0, 0.0), 8.0, false), Prim.line(new CGPoint(-5.6, -5.6), new CGPoint(5.6, 5.6)), Prim.line(new CGPoint(8.0, 0.0), new CGPoint(20.0, 0.0))]);
    public static readonly SymbolKind manchette = new("manchette", "Manchon antivibratile, flexible", "MA", "Robinetterie",
        new CGSize(20.0, 16.0), [new CGPoint(-20.0, 0.0), new CGPoint(20.0, 0.0)], 0.2, null,
        [Prim.line(new CGPoint(-20.0, 0.0), new CGPoint(-12.0, 0.0)), Prim.poly([new CGPoint(-12.0, 0.0), new CGPoint(-9.0, 5.0), new CGPoint(-3.0, -5.0), new CGPoint(3.0, 5.0), new CGPoint(9.0, -5.0), new CGPoint(12.0, 0.0)], false, false), Prim.line(new CGPoint(12.0, 0.0), new CGPoint(20.0, 0.0)), Prim.line(new CGPoint(-12.0, -6.0), new CGPoint(-12.0, 6.0)), Prim.line(new CGPoint(12.0, -6.0), new CGPoint(12.0, 6.0))]);
    public static readonly SymbolKind compteurEau = new("compteurEau", "Compteur d'eau", "CPT", "Sécurité et mesure",
        new CGSize(20.0, 16.0), [new CGPoint(-20.0, 0.0), new CGPoint(20.0, 0.0)], 3.0, null,
        [Prim.line(new CGPoint(-20.0, 0.0), new CGPoint(-10.0, 0.0)), Prim.poly([new CGPoint(-10.0, -8.0), new CGPoint(10.0, -8.0), new CGPoint(10.0, 8.0), new CGPoint(-10.0, 8.0)], true, false), Prim.circle(new CGPoint(0.0, 0.0), 5.0, false), Prim.line(new CGPoint(-3.0, -3.0), new CGPoint(3.0, 3.0)), Prim.line(new CGPoint(10.0, 0.0), new CGPoint(20.0, 0.0))]);
    public static readonly SymbolKind sondePression = new("sondePression", "Sonde de pression", "SP", "Sécurité et mesure",
        new CGSize(20.0, 16.0), [new CGPoint(0.0, -16.0), new CGPoint(0.0, 16.0)], 0.0, null,
        [Prim.line(new CGPoint(0.0, -16.0), new CGPoint(0.0, -6.0)), Prim.poly([new CGPoint(-7.0, -6.0), new CGPoint(7.0, -6.0), new CGPoint(7.0, 8.0), new CGPoint(-7.0, 8.0)], true, false), Prim.text("SP", new CGPoint(0.0, 1.0), 6.0)]);
    public static readonly SymbolKind flowSwitch = new("flowSwitch", "Contrôleur de débit (flow switch)", "FS", "Sécurité et mesure",
        new CGSize(20.0, 16.0), [new CGPoint(0.0, -16.0), new CGPoint(0.0, 16.0)], 0.0, null,
        [Prim.line(new CGPoint(0.0, -16.0), new CGPoint(0.0, -6.0)), Prim.poly([new CGPoint(-7.0, -6.0), new CGPoint(7.0, -6.0), new CGPoint(7.0, 8.0), new CGPoint(-7.0, 8.0)], true, false), Prim.text("FS", new CGPoint(0.0, 1.0), 6.0)]);
    public static readonly SymbolKind noeud = new("noeud", "Piquage, té", "N", "Raccords",
        new CGSize(5.0, 5.0), [new CGPoint(0.0, 0.0)], 0.0, null,
        [Prim.circle(new CGPoint(0.0, 0.0), 3.0, true)]);
    public static readonly List<SymbolKind> allCases = [vanne, vanneTA, vanne3V, vanne2VMot, clapet, filtre, detendeurPression, soupape, vase, purgeur, manometre, thermometre, sonde, debitmetre, groupeSecu, disconnecteur, pompe, chaudiere, pac, ballon, echangeur, radiateur, plancher, capteurSolaire, bouteilleMelange, mitigeur, puisage, eauFroide, compresseur, condenseur, evaporateur, detendeurFrigo, deshydrateur, voyant, reservoirLiquide, pressostat, electrovanne, separateurHuile, regulateur, aquastat, vanneNF, robinetThermo, teReglage, soupapeDiff, desembouer, compteurCalo, nourrice, ballonTampon, batterieChaude, batterieFroide, groupeFroid, vannePapillon, manchette, compteurEau, sondePression, flowSwitch, noeud];
}

public sealed partial class PipeRole
{
    public static readonly PipeRole aller = new("aller", "Départ chauffage", 1, [0.8967146873474121, 0.20957201719284058, 0.12591126561164856]);
    public static readonly PipeRole retour = new("retour", "Retour chauffage", 30, [0.9666414856910706, 0.6190455555915833, 0.0900283083319664]);
    public static readonly PipeRole ecs = new("ecs", "Eau chaude sanitaire", 1, [0.7781218886375427, 0.19651228189468384, 0.475195050239563]);
    public static readonly PipeRole ef = new("ef", "Eau froide", 3, [0.07356651872396469, 0.6331445574760437, 0.317428320646286]);
    public static readonly PipeRole egAller = new("egAller", "Eau glacée aller", 202, [0.5972346663475037, 0.3116433620452881, 0.8214463591575623]);
    public static readonly PipeRole egRetour = new("egRetour", "Eau glacée retour", 174, [0.1298919916152954, 0.2841220796108246, 0.6651036143302917]);
    public static readonly PipeRole aspiration = new("aspiration", "Aspiration (BP vapeur)", 5, [0.1426602005958557, 0.5102627873420715, 0.8800010085105896]);
    public static readonly PipeRole refoulement = new("refoulement", "Refoulement (HP vapeur)", 1, [0.8967146873474121, 0.20957201719284058, 0.12591126561164856]);
    public static readonly PipeRole liquide = new("liquide", "Ligne liquide", 30, [0.9509816765785217, 0.574677050113678, 0.1228465810418129]);
    public static readonly PipeRole signal = new("signal", "Liaison électrique, sonde", 8, [0.524644672870636, 0.524644672870636, 0.524644672870636]);
    public static readonly List<PipeRole> allCases = [aller, retour, ecs, ef, egAller, egRetour, aspiration, refoulement, liquide, signal];
}
