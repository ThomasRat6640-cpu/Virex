// Catégories, air humide, description des schémas des notes de calcul.
using System.Text.Json.Nodes;

namespace Virex.Core;

public static class Cat
{
    // Génie climatique
    public static readonly Category chauffage = new("chauffage", "Chauffage", "flame", "Génie climatique");
    public static readonly Category ventilation = new("ventilation", "Traitement d'air", "wind", "Génie climatique");
    public static readonly Category froid = new("froid", "Froid & Chambres froides", "snowflake", "Génie climatique");
    public static readonly Category solaire = new("solaire", "Solaire thermique", "sun.max", "Génie climatique");
    public static readonly Category gaz = new("gaz", "Gaz", "flame.circle", "Génie climatique");
    // Plomberie
    public static readonly Category plomberie = new("plomberie", "Plomberie & Sanitaire", "drop", "Plomberie");
    // Électricité
    public static readonly Category electricite = new("electricite", "Électricité", "bolt", "Électricité & Énergie");
    public static readonly Category eclairage = new("eclairage", "Solaire photovoltaïque", "sun.max.fill", "Électricité & Énergie");
    // Enveloppe
    public static readonly Category isolation = new("isolation", "Isolation & Thermique", "thermometer.medium", "Enveloppe thermique");
    // Utilitaires
    public static readonly Category donnees = new("donnees", "Données & Conversions", "tablecells", "Données & Utilitaires");

    public static readonly List<Category> all = [chauffage, solaire, ventilation, froid, gaz, plomberie, electricite, eclairage, isolation, donnees];
}

// MARK: - Diagramme de l'air humide

/// Point d'état : température sèche (°C) et humidité absolue (g/kg as).
public sealed class PsychroPoint
{
    public string label; public double t, w;
    public PsychroPoint(string label, double t, double w) { this.label = label; this.t = t; this.w = w; }
    /// Point défini par température et humidité relative.
    public static PsychroPoint hr(string label, double t, double hr, double p = 101_325) => new(label, t, Psy.w(t: t, hr: hr, p: p) * 1000);
}

public sealed record PsychroSegment(int from, int to, string label = "", bool dashed = false);

public sealed class PsychroChart
{
    public string title = "Diagramme de l'air humide";
    public List<PsychroPoint> points = [];
    public List<PsychroSegment> segments = [];
    public double pressure = 101_325;
    public bool comfort = false;
    public PsychroChart(string title = "Diagramme de l'air humide", List<PsychroPoint>? points = null, List<PsychroSegment>? segments = null, double pressure = 101_325, bool comfort = false)
    { this.title = title; this.points = points ?? []; this.segments = segments ?? []; this.pressure = pressure; this.comfort = comfort; }
}

/// Nature d'une courbe qui passe par un point du diagramme.
public enum PsychroNature { temperature, humiditeAbsolue, humiditeRelative, enthalpie, temperatureHumide, volume }

/// Courbe passant par un point : nature, valeur lue au point, libellé, tracé (t en °C, w en g/kg as).
public sealed record PsychroCourbe(PsychroNature nature, double valeur, string libelle, List<(double t, double w)> trace);

/// Courbes qui passent par un point : elles donnent la lecture des six grandeurs du point
/// (température sèche, humidité absolue, humidité relative, enthalpie, température humide, volume spécifique).
public static class PsychroCourbes
{
    public const double tMin = -30, tMax = 80;

    public static List<PsychroCourbe> passantPar(PsychroPoint pt, double p = 101_325)
    {
        double t = pt.t, w = pt.w / 1000;
        double hr = Math.Min(Psy.hr(t, w, p), 100), h = Psy.h(t, w), v = Psy.v(t, w, p);
        double tr = Psy.tRosee(w, p), tw = Psy.tHumide(t, w, p);
        var res = new List<PsychroCourbe>();
        // Température sèche : verticale de w = 0 à la saturation
        res.Add(new(PsychroNature.temperature, t, $"T = {Fmt.n(t, 1)} °C", [(t, 0), (t, Psy.wSat(t, p) * 1000)]));
        // Humidité absolue : horizontale de la rosée au bord droit
        res.Add(new(PsychroNature.humiditeAbsolue, pt.w, $"W = {HumiditeAbsolue.AvecUnite(w)}", [(Math.Max(tr, tMin), pt.w), (tMax, pt.w)]));
        // Humidité relative
        var lhr = new List<(double t, double w)>();
        for (double tt = tMin; tt <= tMax + 1e-9; tt += 0.5) lhr.Add((tt, Psy.w(tt, hr, p) * 1000));
        res.Add(new(PsychroNature.humiditeRelative, hr, $"HR = {Fmt.n(hr, 0)} %", lhr));
        // Enthalpie : droite de la saturation à w = 0
        double ts = Psy.tSatH(h, p);
        res.Add(new(PsychroNature.enthalpie, h, $"h = {Fmt.n(h, 1)} kJ/kg", [(ts, Psy.wSat(ts, p) * 1000), (Psy.tFromH(h, 0), 0)]));
        // Température humide (ASHRAE éq. 35) : de la saturation à w = 0
        var ltw = new List<(double t, double w)>();
        for (double tt = tw; ; tt += 0.5)
        {
            double ww = Psy.wHumide(tt, tw, p);
            if (ww <= 0 || tt > tMax) { ltw.Add((Psy.tHumideW0(tw, p), 0)); break; }
            ltw.Add((tt, ww * 1000));
        }
        res.Add(new(PsychroNature.temperatureHumide, tw, $"Th = {Fmt.n(tw, 1)} °C", ltw));
        // Volume spécifique : de w = 0 à la saturation
        var lv = new List<(double t, double w)>();
        for (double tt = v * p / 1000 / 0.287042 - 273.15; tt >= tMin; tt -= 0.25)
        {
            double ww = (v * p / 1000 / (0.287042 * (tt + 273.15)) - 1) / 1.607858, wsat = Psy.wSat(tt, p);
            if (ww >= wsat) { lv.Add((tt, wsat * 1000)); break; }
            lv.Add((tt, ww * 1000));
        }
        res.Add(new(PsychroNature.volume, v, $"v = {Fmt.n(v, 3)} m³/kg", lv));
        return res;
    }
}

/// Relations psychrométriques (ASHRAE Handbook — Fundamentals, chap. 1).
public static class Psy
{
    /// Pression de vapeur saturante (Pa), Hyland et Wexler (1983).
    public static double psat(double t)
    {
        double T = t + 273.15;
        if (t < 0)
            return Math.Exp(-5.6745359e3 / T + 6.3925247 - 9.677843e-3 * T + 6.2215701e-7 * T * T
                            + 2.0747825e-9 * Math.Pow(T, 3) - 9.484024e-13 * Math.Pow(T, 4) + 4.1635019 * Math.Log(T));
        return Math.Exp(-5.8002206e3 / T + 1.3914993 - 4.8640239e-2 * T + 4.1764768e-5 * T * T
                        - 1.4452093e-8 * Math.Pow(T, 3) + 6.5459673 * Math.Log(T));
    }
    /// Humidité absolue (kg/kg as).
    public static double w(double t, double hr, double p = 101_325)
    {
        double pv = Math.Min(Math.Max(hr, 0), 100) / 100 * psat(t);
        return 0.621945 * pv / Math.Max(1, p - pv);
    }
    public static double wSat(double t, double p = 101_325) => w(t: t, hr: 100, p: p);
    /// Humidité relative (%), w en kg/kg.
    public static double hr(double t, double w, double p = 101_325) { double pv = p * w / (0.621945 + w); return pv / psat(t) * 100; }
    /// Enthalpie (kJ/kg as), w en kg/kg.
    public static double h(double t, double w) => 1.006 * t + w * (2501 + 1.86 * t);
    /// Température sèche pour une enthalpie et une humidité données.
    public static double tFromH(double h, double w) => (h - 2501 * w) / (1.006 + 1.86 * w);
    /// Volume spécifique (m³/kg as).
    public static double v(double t, double w, double p = 101_325) => 0.287042 * (t + 273.15) * (1 + 1.607858 * w) / (p / 1000);
    /// Point de rosée (°C), par dichotomie.
    public static double tRosee(double w, double p = 101_325)
    {
        double pv = p * w / (0.621945 + w);
        if (!(pv > 1)) return -60;
        double lo = -60.0, hi = 100.0;
        for (int k = 0; k < 60; k++) { double m = (lo + hi) / 2; if (psat(m) < pv) lo = m; else hi = m; }
        return (lo + hi) / 2;
    }
    /// Humidité absolue (kg/kg) d'un air à t dont la température humide vaut tw (ASHRAE Fundamentals, chap. 1, éq. 35).
    public static double wHumide(double t, double tw, double p = 101_325)
        => ((2501 - 2.326 * tw) * wSat(tw, p) - 1.006 * (t - tw)) / (2501 + 1.86 * t - 4.186 * tw);
    /// Température sèche où la droite de température humide tw atteint w = 0.
    public static double tHumideW0(double tw, double p = 101_325) => tw + (2501 - 2.326 * tw) * wSat(tw, p) / 1.006;
    /// Température humide (°C) d'un air (t, w), par dichotomie sur l'éq. 35.
    public static double tHumide(double t, double w, double p = 101_325)
    {
        double lo = -60, hi = t;
        for (int k = 0; k < 60; k++) { double m = (lo + hi) / 2; if (wHumide(t, m, p) < w) lo = m; else hi = m; }
        return (lo + hi) / 2;
    }
    /// Température de saturation à enthalpie donnée.
    public static double tSatH(double h, double p = 101_325)
    {
        double lo = -60.0, hi = 100.0;
        for (int k = 0; k < 60; k++) { double m = (lo + hi) / 2; if (Psy.h(t: m, w: wSat(m, p: p)) < h) lo = m; else hi = m; }
        return (lo + hi) / 2;
    }
}

// MARK: - Schémas des notes de calcul

/// Description d'un schéma : l'interface (Mac ou Windows) le dessine à partir de `kind` et `args`.
public sealed class FigureSpec
{
    public string title = ""; public double aspect = 1.7; public List<string> legend = [];
    public string kind = ""; public JsonObject args = new();
}

/// Mêmes fonctions et mêmes paramètres que Fig côté Swift ; titre, proportions et légende calculés ici.
public static class Fig
{
    public sealed record Side(string name, double t, double? q = null)
    { public JsonNode spec => new JsonObject { ["name"] = name, ["t"] = t, ["q"] = q }; }
    public sealed record Wall(string name, List<(string name, double e)> layers, double u, string note = "");
    public sealed record Layer(string name, double e, double r);
    public abstract record Section
    {
        public abstract JsonObject spec { get; }
        public sealed record i(string name, double h, double b, double tw, double tf) : Section
        { public override JsonObject spec => new() { ["type"] = "i", ["name"] = name, ["h"] = h, ["b"] = b, ["tw"] = tw, ["tf"] = tf }; }
        public sealed record rect(double b, double h, string caption) : Section
        { public override JsonObject spec => new() { ["type"] = "rect", ["b"] = b, ["h"] = h, ["caption"] = caption }; }
        public sealed record rc(double b, double h, double cover, int bars, double phi, string caption) : Section
        { public override JsonObject spec => new() { ["type"] = "rc", ["b"] = b, ["h"] = h, ["cover"] = cover, ["bars"] = bars, ["phi"] = phi, ["caption"] = caption }; }
    }
    const double designWidth = 500;
    static JsonArray arr(IEnumerable<double> v) => new(v.Select(x => (JsonNode)JsonValue.Create(x)!).ToArray());
    static JsonArray arrS(IEnumerable<string> v) => new(v.Select(x => (JsonNode)JsonValue.Create(x)!).ToArray());
    static FigureSpec F(string title, double aspect, List<string> legend, string kind, JsonObject args) => new() { title = title, aspect = aspect, legend = legend, kind = kind, args = args };

    public static FigureSpec coldRoomPlan(double L, double l, double H, double ti, double hri, List<Side> sides, Side? plafond = null, Side? sol = null, double doorW = 0, double doorH = 0)
        => F("Vue en plan de la chambre froide", 1.75,
             sides.Any(s => s.q != null) ? ["Flèches rouges : chaleur qui entre par chaque paroi (W). La porte est sur le mur D."] : [],
             "coldRoomPlan", new() { ["L"] = L, ["l"] = l, ["H"] = H, ["ti"] = ti, ["hri"] = hri, ["sides"] = new JsonArray(sides.Select(s => s.spec).ToArray()),
                                     ["plafond"] = plafond?.spec, ["sol"] = sol?.spec, ["doorW"] = doorW, ["doorH"] = doorH });

    public static FigureSpec wallCompositions(List<Wall> walls, string title = "Composition des parois")
    {
        int cols = walls.Count <= 1 ? 1 : 2;
        int rows = Math.Max(1, (int)Math.Ceiling((double)walls.Count / cols));
        double h = rows * 84 + 12;
        return F(title, designWidth / h, ["Coupes de l'intérieur (à gauche) vers l'extérieur (à droite). Les couches très minces sont grossies pour rester visibles."],
                 "wallCompositions", new() { ["title"] = title, ["walls"] = new JsonArray(walls.Select(w => (JsonNode)new JsonObject {
                     ["name"] = w.name, ["layers"] = new JsonArray(w.layers.Select(l => (JsonNode)new JsonObject { ["name"] = l.name, ["e"] = l.e }).ToArray()),
                     ["u"] = w.u, ["note"] = w.note }).ToArray()) });
    }

    public static List<double> wallTemperatures(List<Layer> layers, double rsi, double rse, double ti, double te)
    {
        double rt = rsi + layers.Sum(l => l.r) + rse;
        if (!(rt > 0)) return [ti, te];
        var t = new List<double> { ti }; double acc = rsi;
        t.Add(ti - (ti - te) * acc / rt);
        foreach (var l in layers) { acc += l.r; t.Add(ti - (ti - te) * acc / rt); }
        t.Add(te);
        return t;
    }

    public static FigureSpec wallProfile(List<Layer> layers, double rsi, double rse, double ti, double te, double? dewPoint = null,
                                         string title = "Coupe de la paroi et profil de température")
    {
        var legend = layers.Select((l, k) => $"{k + 1}. {l.name} - {Fmt.n(l.e * 1000, 1)} mm - R = {Fmt.n(l.r, 3)} m²·K/W").ToList();
        if (dewPoint != null) legend.Add("Trait bleu pointillé : point de rosée de l'air intérieur. Sous ce trait, la vapeur peut condenser.");
        return F(title, 1.9, legend, "wallProfile", new() { ["title"] = title,
            ["layers"] = new JsonArray(layers.Select(l => (JsonNode)new JsonObject { ["name"] = l.name, ["e"] = l.e, ["r"] = l.r }).ToArray()),
            ["rsi"] = rsi, ["rse"] = rse, ["ti"] = ti, ["te"] = te, ["dewPoint"] = dewPoint });
    }

    public static FigureSpec beam(string span, string load, string moment, string shear, string deflection = "", Section? section = null, string title = "Schéma statique")
        => F(title, 2.1, [], "beam", new() { ["title"] = title, ["span"] = span, ["load"] = load, ["moment"] = moment, ["shear"] = shear,
                                               ["deflection"] = deflection, ["section"] = section?.spec });
    public static FigureSpec sectionFigure(Section s, string title = "Section") => F(title, 2.4, [], "section", new() { ["title"] = title, ["section"] = s.spec });
    public static FigureSpec stairProfile(int n, double h, double g, List<string> infos, double thickness = 0.15)
        => F("Profil de l'escalier", 1.6, [], "stairProfile", new() { ["n"] = n, ["h"] = h, ["g"] = g, ["thickness"] = thickness, ["infos"] = arrS(infos) });
    public static FigureSpec gridPlan(string title, double a, double b, int nx, int ny, string itemLabel)
        => F(title, 1.9, [], "gridPlan", new() { ["title"] = title, ["a"] = a, ["b"] = b, ["nx"] = nx, ["ny"] = ny, ["itemLabel"] = itemLabel });
    public static FigureSpec deckPlan(double lg, double la, int nLamb, int plotsPerLamb)
        => F("Plan de la terrasse", 1.8, ["À gauche : les lames posées. À droite : la structure visible (lambourdes en brun, plots en gris)."],
             "deckPlan", new() { ["lg"] = lg, ["la"] = la, ["nLamb"] = nLamb, ["plotsPerLamb"] = plotsPerLamb });
    public static FigureSpec glaser(List<double> sd, List<double> pv, List<double> psat, List<string> names)
        => F("Diagramme de Glaser", 1.9, ["Rouge : pression de vapeur saturante. Bleu : pression de vapeur réelle. Si le bleu touche le rouge, il y a condensation dans la paroi."],
             "glaser", new() { ["sd"] = arr(sd), ["pv"] = arr(pv), ["psat"] = arr(psat), ["names"] = arrS(names) });
    public static FigureSpec bars(string title, List<(string label, double value)> items, string unit, int decimals = 0)
        => F(title, designWidth / (items.Count * 24 + 18), [], "bars", new() { ["title"] = title,
             ["items"] = new JsonArray(items.Select(it => (JsonNode)new JsonObject { ["label"] = it.label, ["value"] = it.value }).ToArray()), ["unit"] = unit, ["decimals"] = decimals });
    public static FigureSpec monthly(string title, List<string> months, List<double> needs, List<double> solar)
        => F(title, 2.2, ["Gris : besoins d'eau chaude. Orange : part couverte par le soleil."], "monthly",
             new() { ["title"] = title, ["months"] = arrS(months), ["needs"] = arr(needs), ["solar"] = arr(solar) });
    public static FigureSpec typicalDays(List<(double g, double haut, double bas)> winter, List<(double g, double haut, double bas)> summer, double consigne)
        => F("Journées types : 17 janvier et 16 juillet", 2.0,
             ["Orange : rayonnement sur les capteurs (échelle de droite). Rouge : haut du ballon. Bleu : bas du ballon. Pointillé : consigne d'appoint."], "typicalDays",
             new() { ["winter"] = new JsonArray(winter.Select(x => (JsonNode)new JsonObject { ["g"] = x.g, ["haut"] = x.haut, ["bas"] = x.bas }).ToArray()),
                     ["summer"] = new JsonArray(summer.Select(x => (JsonNode)new JsonObject { ["g"] = x.g, ["haut"] = x.haut, ["bas"] = x.bas }).ToArray()), ["consigne"] = consigne });
    /// Schéma de principe solaire : titre et proportions calculés par le moteur P&ID (rempli par l'interface).
    public static FigureSpec solarSchema(int collectors, double tank, bool collective)
    {
        var (sch, _) = PidGen.SchemaGenerator.generer("ballon eau chaude sanitaire solaire " + Fmt.n(collectors * 2.3, 1).Replace(",", ".") + " m2" + (collective ? " collectif" : ""));
        var f = SchemaGeo.figure(sch, title: $"Schéma de principe (ballon {Fmt.n(tank, 0)} L, appoint électrique)");
        f.kind = "solarSchema";
        f.args = new() { ["collectors"] = collectors, ["tank"] = tank, ["collective"] = collective };
        return f;
    }
}
