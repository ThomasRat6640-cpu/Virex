// Schémas P&ID : modèle, géométrie, export DXF. Format JSON identique à celui de l'app Mac (Codable).
using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace CalculLibre.Core;

// MARK: - Géométrie de base (mêmes noms que CoreGraphics)

public readonly record struct CGPoint(double x, double y);
public readonly record struct CGSize(double width, double height);
public readonly record struct CGRect(double x, double y, double width, double height)
{
    public static readonly CGRect @null = new(double.PositiveInfinity, double.PositiveInfinity, 0, 0);
    public bool isNull => double.IsInfinity(x);
    public double minX => x; public double minY => y; public double maxX => x + width; public double maxY => y + height;
    public double midX => x + width / 2; public double midY => y + height / 2;
    public CGRect union(CGRect o)
    {
        if (isNull) return o; if (o.isNull) return this;
        double x0 = Math.Min(minX, o.minX), y0 = Math.Min(minY, o.minY), x1 = Math.Max(maxX, o.maxX), y1 = Math.Max(maxY, o.maxY);
        return new(x0, y0, x1 - x0, y1 - y0);
    }
    public CGRect insetBy(double dx, double dy) => new(x + dx, y + dy, width - 2 * dx, height - 2 * dy);
}

// MARK: - Symboles

/// Primitive vectorielle d'un symbole (repère local, y vers le haut).
public sealed class Prim
{
    public string t = "";            // line, dashed, poly, circle, arc, text
    public CGPoint a, b, c, at;
    public List<CGPoint> pts = [];
    public bool closed, filled;
    public double r, a0, a1, size;
    public string s = "";
    public static Prim line(CGPoint a, CGPoint b) => new() { t = "line", a = a, b = b };
    public static Prim dashed(CGPoint a, CGPoint b) => new() { t = "dashed", a = a, b = b };
    public static Prim poly(List<CGPoint> pts, bool closed, bool filled) => new() { t = "poly", pts = pts, closed = closed, filled = filled };
    public static Prim circle(CGPoint c, double r, bool filled) => new() { t = "circle", c = c, r = r, filled = filled };
    public static Prim arc(CGPoint c, double r, double a0, double a1) => new() { t = "arc", c = c, r = r, a0 = a0, a1 = a1 };
    public static Prim text(string s, CGPoint at, double size) => new() { t = "text", s = s, at = at, size = size };
}

public sealed partial class SymbolKind
{
    public readonly string rawValue, nom, prefixe, famille;
    public readonly CGSize half;
    public readonly List<CGPoint> ports;
    public readonly double dpDefaut;
    public readonly double? kvsDefaut;
    public readonly List<Prim> primitives;
    SymbolKind(string raw, string nom, string prefixe, string famille, CGSize half, List<CGPoint> ports, double dp, double? kvs, List<Prim> prims)
    { rawValue = raw; this.nom = nom; this.prefixe = prefixe; this.famille = famille; this.half = half; this.ports = ports; dpDefaut = dp; kvsDefaut = kvs; primitives = prims; }
    public string id => rawValue;
    public override string ToString() => rawValue;
    public static SymbolKind? from(string raw) => allCases.FirstOrDefault(k => k.rawValue == raw);
}

public sealed partial class PipeRole
{
    public readonly string name, rawValue; public readonly int dxfColor; public readonly List<double> rgb;
    PipeRole(string name, string raw, int dxf, List<double> rgb) { this.name = name; rawValue = raw; dxfColor = dxf; this.rgb = rgb; }
    public override string ToString() => name;
    public static PipeRole? from(string raw) => allCases.FirstOrDefault(r => r.rawValue == raw);
    public static List<PipeRole> pour(SchemaKind k) => k == SchemaKind.hydraulique ? [aller, retour, egAller, egRetour, ecs, ef, signal] : [aspiration, refoulement, liquide, signal];
}

public enum SchemaKind { hydraulique, frigorifique }

public static class SchemaKindExt
{
    public static string rawValue(this SchemaKind k) => k == SchemaKind.hydraulique ? "Hydraulique" : "Frigorifique";
}

// MARK: - Schéma

public sealed class SchemaItem
{
    public string id = Pid.newUUID();
    public SymbolKind kind;
    public double x, y;
    public int rotation = 0;
    public string label = "";
    public double dp;
    public double? kvs;
    public bool mirror = false;
    public double puissance = 0, deltaT = 0;
    public string info = "";
    public SchemaItem(SymbolKind kind, double x, double y, int rotation = 0, string label = "", double dp = 0, double? kvs = null, bool mirror = false, double puissance = 0, double deltaT = 0, string info = "")
    { this.kind = kind; this.x = x; this.y = y; this.rotation = rotation; this.label = label; this.dp = dp; this.kvs = kvs; this.mirror = mirror; this.puissance = puissance; this.deltaT = deltaT; this.info = info; }
    /// Terminal : reçoit un débit fixé par sa puissance.
    public bool estTerminal => new[] { SymbolKind.radiateur, SymbolKind.plancher, SymbolKind.batterieChaude, SymbolKind.batterieFroide, SymbolKind.ballon, SymbolKind.echangeur, SymbolKind.evaporateur, SymbolKind.condenseur }.Contains(kind) && puissance > 0;
    public SchemaItem copy() => (SchemaItem)MemberwiseClone();
}

public sealed class SchemaPipe
{
    public string id = Pid.newUUID();
    public string from = "", to = "";
    public int fromPort, toPort;
    public string label = "";
    public PipeRole role = PipeRole.aller;
    public string materiau = "cuivre";
    public string dn = "22 × 1";
    public double longueur = 5;
    public double puissance = 10;
    public double deltaT = 10;
    public double debitManuel = 0;
    public int coudes = 2, tesPassage = 0, tesDerivation = 0, vannes = 0;
    public double zetaAutre = 0;
    public bool indice = true;
    public double? bendX = null;
    public SchemaPipe(string from, int fromPort, string to, int toPort, string label, PipeRole role)
    { this.from = from; this.fromPort = fromPort; this.to = to; this.toPort = toPort; this.label = label; this.role = role; }
    public SchemaPipe copy() => (SchemaPipe)MemberwiseClone();
}

public sealed class Schema
{
    public string id = Pid.newUUID();
    public string name = "Schéma";
    public SchemaKind kind = SchemaKind.hydraulique;
    public List<SchemaItem> items = [];
    public List<SchemaPipe> pipes = [];
    public string fluide = "eau";
    public double temperature = 60;
    public double created = (DateTime.UtcNow - new DateTime(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;   // date Swift (référence 2001)
    public Schema(string name) { this.name = name; }
    public SchemaItem? item(string id) => items.FirstOrDefault(i => i.id == id);
    public string nextLabel(SymbolKind k) => $"{k.prefixe}{items.Count(i => i.kind == k) + 1}";
    public string nextPipeLabel() => $"T{pipes.Count + 1}";
}

public static class Pid
{
    public static string newUUID() => Guid.NewGuid().ToString().ToUpperInvariant();

    // MARK: JSON (même format que Codable côté Swift)

    public static JsonObject toJson(Schema s) => new()
    {
        ["id"] = s.id, ["name"] = s.name, ["kind"] = s.kind.rawValue(), ["fluide"] = s.fluide, ["temperature"] = s.temperature, ["created"] = s.created,
        ["items"] = new JsonArray(s.items.Select(i => (JsonNode)new JsonObject {
            ["id"] = i.id, ["kind"] = i.kind.rawValue, ["x"] = i.x, ["y"] = i.y, ["rotation"] = i.rotation, ["label"] = i.label, ["dp"] = i.dp,
            ["kvs"] = i.kvs, ["mirror"] = i.mirror, ["puissance"] = i.puissance, ["deltaT"] = i.deltaT, ["info"] = i.info }).ToArray()),
        ["pipes"] = new JsonArray(s.pipes.Select(p => (JsonNode)new JsonObject {
            ["id"] = p.id, ["from"] = p.from, ["fromPort"] = p.fromPort, ["to"] = p.to, ["toPort"] = p.toPort, ["label"] = p.label, ["role"] = p.role.rawValue,
            ["materiau"] = p.materiau, ["dn"] = p.dn, ["longueur"] = p.longueur, ["puissance"] = p.puissance, ["deltaT"] = p.deltaT, ["debitManuel"] = p.debitManuel,
            ["coudes"] = p.coudes, ["tesPassage"] = p.tesPassage, ["tesDerivation"] = p.tesDerivation, ["vannes"] = p.vannes, ["zetaAutre"] = p.zetaAutre,
            ["indice"] = p.indice, ["bendX"] = p.bendX }).ToArray()),
    };

    static double D(JsonNode? n, double def) => n is JsonValue v && v.TryGetValue<double>(out var d) ? d : def;
    static int I(JsonNode? n, int def) => n is JsonValue v && v.TryGetValue<double>(out var d) ? (int)d : def;
    static string S(JsonNode? n, string def) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : def;
    static bool B(JsonNode? n, bool def) => n is JsonValue v && v.TryGetValue<bool>(out var b) ? b : def;
    static double? DN(JsonNode? n) => n is JsonValue v && v.TryGetValue<double>(out var d) ? d : null;

    /// Lecture tolérante (anciens schémas : champs absents → valeurs par défaut, comme côté Swift).
    public static Schema fromJson(JsonObject o)
    {
        var s = new Schema(S(o["name"], "Schéma"))
        {
            id = S(o["id"], newUUID()),
            kind = S(o["kind"], "Hydraulique") == "Frigorifique" ? SchemaKind.frigorifique : SchemaKind.hydraulique,
            fluide = S(o["fluide"], "eau"), temperature = D(o["temperature"], 60), created = D(o["created"], 0),
        };
        if (o["items"] is JsonArray its)
            foreach (var n in its.OfType<JsonObject>())
            {
                var k = SymbolKind.from(S(n["kind"], "")); if (k == null) continue;
                s.items.Add(new SchemaItem(k, D(n["x"], 0), D(n["y"], 0), I(n["rotation"], 0), S(n["label"], ""), D(n["dp"], 0), DN(n["kvs"]),
                                           B(n["mirror"], false), D(n["puissance"], 0), D(n["deltaT"], 0), S(n["info"], "")) { id = S(n["id"], newUUID()) });
            }
        if (o["pipes"] is JsonArray ps)
            foreach (var n in ps.OfType<JsonObject>())
                s.pipes.Add(new SchemaPipe(S(n["from"], ""), I(n["fromPort"], 0), S(n["to"], ""), I(n["toPort"], 0), S(n["label"], ""), PipeRole.from(S(n["role"], "")) ?? PipeRole.aller)
                {
                    id = S(n["id"], newUUID()), materiau = S(n["materiau"], "cuivre"), dn = S(n["dn"], "22 × 1"), longueur = D(n["longueur"], 5),
                    puissance = D(n["puissance"], 0), deltaT = D(n["deltaT"], 10), debitManuel = D(n["debitManuel"], 0), coudes = I(n["coudes"], 0),
                    tesPassage = I(n["tesPassage"], 0), tesDerivation = I(n["tesDerivation"], 0), vannes = I(n["vannes"], 0), zetaAutre = D(n["zetaAutre"], 0),
                    indice = B(n["indice"], false), bendX = DN(n["bendX"]),
                });
        return s;
    }

    public static JsonArray symbolsJson() => new(SymbolKind.allCases.Select(k => (JsonNode)new JsonObject
    {
        ["kind"] = k.rawValue, ["nom"] = k.nom, ["prefixe"] = k.prefixe, ["famille"] = k.famille, ["half"] = new JsonArray(k.half.width, k.half.height),
        ["ports"] = new JsonArray(k.ports.Select(p => (JsonNode)new JsonArray(p.x, p.y)).ToArray()), ["dpDefaut"] = k.dpDefaut, ["kvsDefaut"] = k.kvsDefaut,
        ["primitives"] = new JsonArray(k.primitives.Select(primJson).ToArray()),
    }).ToArray());
    static JsonArray pt(CGPoint p) => new(p.x, p.y);
    static JsonNode primJson(Prim p) => p.t switch
    {
        "line" or "dashed" => new JsonObject { ["t"] = p.t, ["a"] = pt(p.a), ["b"] = pt(p.b) },
        "poly" => new JsonObject { ["t"] = p.t, ["pts"] = new JsonArray(p.pts.Select(q => (JsonNode)pt(q)).ToArray()), ["closed"] = p.closed, ["filled"] = p.filled },
        "circle" => new JsonObject { ["t"] = p.t, ["c"] = pt(p.c), ["r"] = p.r, ["filled"] = p.filled },
        "arc" => new JsonObject { ["t"] = p.t, ["c"] = pt(p.c), ["r"] = p.r, ["a0"] = p.a0, ["a1"] = p.a1 },
        _ => new JsonObject { ["t"] = p.t, ["s"] = p.s, ["at"] = pt(p.at), ["size"] = p.size },
    };
    public static JsonArray rolesJson() => new(PipeRole.allCases.Select(r => (JsonNode)new JsonObject
    { ["id"] = r.name, ["nom"] = r.rawValue, ["dxfColor"] = r.dxfColor, ["rgb"] = new JsonArray(r.rgb.Select(x => (JsonNode)JsonValue.Create(x)!).ToArray()) }).ToArray());
}

// MARK: - Géométrie du schéma

public static class SchemaGeo
{
    public static CGPoint rotate(CGPoint q, int deg, bool mirror = false)
    {
        var m = mirror ? new CGPoint(-q.x, q.y) : q;
        return (((deg % 360) + 360) % 360) switch
        {
            90 => new CGPoint(-m.y, m.x),
            180 => new CGPoint(-m.x, -m.y),
            270 => new CGPoint(m.y, -m.x),
            _ => m,
        };
    }
    public static CGPoint port(SchemaItem it, int k)
    {
        var ps = it.kind.ports;
        var q = ps[Math.Min(Math.Max(0, k), ps.Count - 1)];
        var r = rotate(q, it.rotation, mirror: it.mirror);
        return new CGPoint(it.x + r.x, it.y + r.y);
    }
    /// Port le plus proche d'un point.
    public static int nearestPort(SchemaItem it, CGPoint pt)
    {
        int best = 0; double d = double.PositiveInfinity;
        for (int k = 0; k < it.kind.ports.Count; k++)
        {
            var q = port(it, k); double dd = Math.Sqrt((q.x - pt.x) * (q.x - pt.x) + (q.y - pt.y) * (q.y - pt.y));
            if (dd < d) { d = dd; best = k; }
        }
        return best;
    }
    /// Tracé orthogonal d'un tuyau.
    public static List<CGPoint> route(Schema s, SchemaPipe pp)
    {
        var a = s.item(pp.from); var b = s.item(pp.to);
        if (a == null || b == null) return [];
        var pa = port(a, pp.fromPort); var pb = port(b, pp.toPort);
        if (Math.Abs(pa.x - pb.x) < 1 || Math.Abs(pa.y - pb.y) < 1) return [pa, pb];
        double mx = pp.bendX ?? (pa.x + pb.x) / 2;
        return [pa, new CGPoint(mx, pa.y), new CGPoint(mx, pb.y), pb];
    }
    /// Demi-encombrement du symbole une fois tourné.
    public static CGSize extent(SchemaItem it) { var h = it.kind.half; return it.rotation % 180 == 0 ? h : new CGSize(h.height, h.width); }
    /// Repère à droite : organes posés sur un tuyau vertical et instruments.
    public static bool labelADroite(SchemaItem it)
    {
        if (new[] { SymbolKind.sonde, SymbolKind.aquastat, SymbolKind.manometre, SymbolKind.thermometre, SymbolKind.purgeur, SymbolKind.soupape, SymbolKind.vase, SymbolKind.pressostat }.Contains(it.kind)) return it.rotation % 180 != 0;
        if (new[] { SymbolKind.chaudiere, SymbolKind.pac, SymbolKind.ballon, SymbolKind.ballonTampon, SymbolKind.radiateur, SymbolKind.plancher, SymbolKind.regulateur, SymbolKind.bouteilleMelange, SymbolKind.echangeur, SymbolKind.capteurSolaire, SymbolKind.groupeFroid, SymbolKind.nourrice }.Contains(it.kind)) return false;
        return it.rotation % 180 != 0;
    }
    public static CGRect bounds(Schema s)
    {
        var r = CGRect.@null;
        foreach (var it in s.items)
        {
            var h = it.kind.half;
            r = r.union(new CGRect(it.x - h.width - 30, it.y - h.height - 20, 2 * h.width + 60, 2 * h.height + 40));
            double lw = Math.Max(it.label.count(), (int)(it.info.count() * 0.85)) * 5.2; var e = extent(it);
            if (labelADroite(it)) r = r.union(new CGRect(it.x, it.y - 10, e.width + 8 + lw, 20));
            else r = r.union(new CGRect(it.x - lw / 2, it.y, lw, e.height + 24));
        }
        foreach (var pp in s.pipes) foreach (var q in route(s, pp)) r = r.union(new CGRect(q.x - 10, q.y - 10, 20, 20));
        return r.isNull ? new CGRect(0, 0, 400, 300) : r;
    }

    /// Titre, proportions et légende du schéma imprimé (le dessin est fait par l'interface).
    public static FigureSpec figure(Schema s, string title = "Schéma de principe")
    {
        var b = bounds(s).insetBy(-10, -10);
        double aspect = Math.Max(1.1, Math.Min(2.4, b.width / Math.Max(b.height, 1)));
        var legend = new List<string>();
        var roles = s.pipes.Select(p => p.role).ToHashSet();
        var couleurs = PipeRole.allCases.Where(roles.Contains).Select(r =>
        {
            string n = r.name switch { "aller" or "refoulement" => "rouge", "retour" => "orange", "aspiration" => "bleu", "ecs" => "rouge foncé", "ef" => "vert",
                                       "egAller" => "violet", "egRetour" => "bleu foncé", "liquide" => "orange", _ => "pointillé gris" };
            return $"{n} : {r.rawValue.ToLowerInvariant()}";
        }).ToList();
        if (couleurs.Count > 0) legend.Add("Traits — " + string.Join(" ; ", couleurs) + ".");
        return new FigureSpec { title = title, aspect = aspect, legend = legend, kind = "pid", args = new JsonObject { ["schema"] = Pid.toJson(s) } };
    }
}

// MARK: - Export DXF (AutoCAD R12, ASCII), calques de la charte HYDRO

public static class DXFExport
{
    public static string data(Schema s)
    {
        var o = new StringBuilder();
        o.Append("0\nSECTION\n2\nHEADER\n9\n$ACADVER\n1\nAC1009\n9\n$INSUNITS\n70\n4\n0\nENDSEC\n");
        o.Append("0\nSECTION\n2\nTABLES\n0\nTABLE\n2\nLAYER\n70\n6\n");
        (string, int)[] layers = [("0-ROBINETTERIE", 7), ("0-REPERES", 7), ("0-TUYAUX-CHAUD-PRIMAIRE", 1), ("0-TUYAUX-RETOUR-CHAUD", 30), ("0-TUYAUX-ECS-PRIMAIRE", 1), ("0-TUYAUX-EAU-FROIDE", 3), ("0-TUYAUX-EG-GLACEE", 202), ("0-TUYAUX-EG-RETOUR", 174), ("0-TUYAUX-FRIGORIGENE", 30), ("0-IMPULSION", 8)];
        foreach (var (n, c) in layers) o.Append($"0\nLAYER\n2\n{n}\n70\n0\n62\n{c}\n6\nCONTINUOUS\n");
        o.Append("0\nENDTAB\n0\nENDSEC\n0\nSECTION\n2\nENTITIES\n");
        const double k = 5;    // 1 unité de conception = 5 mm
        string f(double v) => (v * k).ToString("F3", CultureInfo.InvariantCulture);
        void line(CGPoint a, CGPoint b, string layer) =>
            o.Append($"0\nLINE\n8\n{layer}\n10\n{f(a.x)}\n20\n{f(a.y)}\n30\n0.0\n11\n{f(b.x)}\n21\n{f(b.y)}\n31\n0.0\n");
        string layerOf(PipeRole r) => r.name switch
        {
            "aller" or "refoulement" => "0-TUYAUX-CHAUD-PRIMAIRE", "retour" => "0-TUYAUX-RETOUR-CHAUD", "aspiration" => "0-TUYAUX-FRIGORIGENE",
            "ecs" => "0-TUYAUX-ECS-PRIMAIRE", "ef" => "0-TUYAUX-EAU-FROIDE", "egAller" => "0-TUYAUX-EG-GLACEE", "egRetour" => "0-TUYAUX-EG-RETOUR",
            "liquide" => "0-TUYAUX-FRIGORIGENE", _ => "0-IMPULSION",
        };
        void text(string str, CGPoint at, double h, string layerName)
        {
            var clean = str.Replace("×", "x").Replace("·", "-");
            o.Append($"0\nTEXT\n8\n{layerName}\n10\n{f(at.x)}\n20\n{f(at.y)}\n30\n0.0\n40\n{(h * k).ToString("F2", CultureInfo.InvariantCulture)}\n1\n{clean}\n72\n1\n11\n{f(at.x)}\n21\n{f(at.y)}\n31\n0.0\n");
        }
        foreach (var pp in s.pipes)
        {
            var pts = SchemaGeo.route(s, pp);
            for (int i = 0; i < Math.Max(0, pts.Count - 1); i++) line(pts[i], pts[i + 1], layerOf(pp.role));
            if (pts.Count >= 2) text($"{pp.label} {pp.dn}", new CGPoint((pts[0].x + pts[1].x) / 2, (pts[0].y + pts[1].y) / 2 + 4), 4, "0-REPERES");
        }
        foreach (var it in s.items)
        {
            CGPoint T(CGPoint q) { var r = SchemaGeo.rotate(q, it.rotation, mirror: it.mirror); return new CGPoint(it.x + r.x, it.y + r.y); }
            foreach (var pr in it.kind.primitives)
            {
                switch (pr.t)
                {
                    case "line": case "dashed": line(T(pr.a), T(pr.b), "0-ROBINETTERIE"); break;
                    case "poly":
                        var q = pr.pts.Select(T).ToList();
                        for (int i = 0; i < Math.Max(0, q.Count - 1); i++) line(q[i], q[i + 1], "0-ROBINETTERIE");
                        if (pr.closed && q.Count > 0) line(q[^1], q[0], "0-ROBINETTERIE");
                        break;
                    case "circle":
                        var cc = T(pr.c); o.Append($"0\nCIRCLE\n8\nSYMBOLES\n10\n{f(cc.x)}\n20\n{f(cc.y)}\n30\n0.0\n40\n{f(pr.r)}\n");
                        break;
                    case "arc":
                        var ca = T(pr.c);
                        double s0 = pr.a0, s1 = pr.a1;
                        if (it.mirror) { s0 = 180 - pr.a1; s1 = 180 - pr.a0; }
                        o.Append($"0\nARC\n8\nSYMBOLES\n10\n{f(ca.x)}\n20\n{f(ca.y)}\n30\n0.0\n40\n{f(pr.r)}\n50\n{Str(s0 + it.rotation)}\n51\n{Str(s1 + it.rotation)}\n");
                        break;
                    case "text": text(pr.s, T(pr.at), pr.size, "0-ROBINETTERIE"); break;
                }
            }
            if (it.kind != SymbolKind.noeud) text(it.label, new CGPoint(it.x + it.kind.half.width + 8, it.y + it.kind.half.height + 4), 4, "0-REPERES");
        }
        o.Append("0\nENDSEC\n0\nEOF\n");
        return o.ToString();
    }
}
