// Modèle des calculateurs : champs, valeurs, résultats. Commun aux apps Mac et Windows.
using System.Globalization;

namespace Virex.Core;

public enum FieldKind { number, choice, toggle, text }

public sealed record Choice(string id, string label);

public sealed class Field
{
    public string id = "", label = "";
    public FieldKind kind;
    public string unit = "";
    public double? min, max, step;
    /// Minimum métier (V-17) : s'il a un motif, une valeur visible sous `min` est refusée par le moteur avec ce motif,
    /// pas seulement par les flèches. Sans motif, `min` ne règle que la saisie.
    public string? minMotif;
    public bool minStrict => minMotif != null && min != null;
    public List<Choice> choices = [];
    public Value defaultValue = Value.number(0);
    public string? help;
    public string group = "Données";

    public static Field number(string id, string label, string unit, double def, double? min = null, double? max = null, double? step = null, string? minMotif = null,
                               string group = "Données", string? help = null)
        => new() { id = id, label = label, kind = FieldKind.number, unit = unit, min = min, max = max, step = step, minMotif = minMotif, defaultValue = Value.number(def), group = group, help = help };
    public static Field choice(string id, string label, List<Choice> choices, string def, string group = "Données", string? help = null)
        => new() { id = id, label = label, kind = FieldKind.choice, choices = choices, defaultValue = Value.text(def), group = group, help = help };
    public static Field toggle(string id, string label, bool def, string group = "Données", string? help = null)
        => new() { id = id, label = label, kind = FieldKind.toggle, defaultValue = Value.@bool(def), group = group, help = help };
    public static Field text(string id, string label, string def, string group = "Données", string? help = null)
        => new() { id = id, label = label, kind = FieldKind.text, defaultValue = Value.text(def), group = group, help = help };
}

public enum ValueKind { number, text, @bool }

public sealed class Value
{
    public ValueKind kind; public double d; public string s = ""; public bool b;
    public static Value number(double v) => new() { kind = ValueKind.number, d = v };
    public static Value text(string v) => new() { kind = ValueKind.text, s = v };
    public static Value @bool(bool v) => new() { kind = ValueKind.@bool, b = v };

    public double asNumber => kind switch
    {
        ValueKind.number => d,
        ValueKind.text => Sw.parseDouble(s.Replace(",", ".")) ?? 0,
        _ => b ? 1 : 0,
    };
    public string asText => kind switch { ValueKind.number => Fmt.n(d), ValueKind.text => s, _ => b ? "oui" : "non" };
    public bool asBool => kind switch { ValueKind.@bool => b, ValueKind.number => d != 0, _ => s == "true" || s == "oui" };
}

/// Valeurs saisies, accessibles par identifiant de champ.
public sealed class Inputs
{
    public Dictionary<string, Value> values;
    public List<Field> fields;
    public Inputs(Dictionary<string, Value> values, List<Field> fields) { this.values = values; this.fields = fields; }
    Value get(string id, Value fallback) => values.TryGetValue(id, out var v) ? v : (field(id)?.defaultValue ?? fallback);
    public double num(string id) => get(id, Value.number(0)).asNumber;
    public string str(string id) => get(id, Value.text("")).asText;
    public bool @bool(string id) => get(id, Value.@bool(false)).asBool;
    public Field? field(string id) => fields.FirstOrDefault(f => f.id == id);
    public string choiceLabel(string id)
    {
        var f = field(id);
        if (f == null || f.kind != FieldKind.choice) return str(id);
        return f.choices.FirstOrDefault(c => c.id == str(id))?.label ?? str(id);
    }
}

public enum Status { ok, warning, fail, info }

public static class StatusExt
{
    public static string label(this Status s) => s switch { Status.ok => "Conforme", Status.warning => "À vérifier", Status.fail => "Non conforme", _ => "Info" };
}

public sealed class KeyResult
{
    public string label, value, unit; public bool highlight;
    public KeyResult(string label, string value, string unit = "", bool highlight = false) { this.label = label; this.value = value; this.unit = unit; this.highlight = highlight; }
}
public sealed class Check
{
    public string label, computed, limit; public Status status;
    public Check(string label, string computed, string limit, Status status) { this.label = label; this.computed = computed; this.limit = limit; this.status = status; }
}
public sealed class Step
{
    public string label, formula, substituted, result;
    public Step(string label, string formula, string substituted = "", string result = "") { this.label = label; this.formula = formula; this.substituted = substituted; this.result = result; }
}
public sealed class ResultTable
{
    public string title; public List<string> headers; public List<List<string>> rows; public int? highlightRow;
    public ResultTable(string title, List<string> headers, List<List<string>> rows, int? highlightRow = null) { this.title = title; this.headers = headers; this.rows = rows; this.highlightRow = highlightRow; }
}

public sealed class CalcResult
{
    public List<KeyResult> keyResults = [];
    public List<Check> checks = [];
    public List<Step> steps = [];
    public List<ResultTable> tables = [];
    public List<string> notes = [];
    /// Diagrammes de l'air humide.
    public List<PsychroChart> charts = [];
    /// Schémas (description : type + paramètres), dessinés par l'interface.
    public List<FigureSpec> figures = [];
    public string? error;

    public Status globalStatus
    {
        get
        {
            if (error != null) return Status.fail;
            if (checks.Any(c => c.status == Status.fail)) return Status.fail;
            if (checks.Any(c => c.status == Status.warning)) return Status.warning;
            if (checks.Count == 0) return Status.info;
            return Status.ok;
        }
    }
    public static CalcResult failure(string msg) => new() { error = msg };
}

public sealed record Category(string id, string name, string symbol, string pole);

public abstract class Calculator
{
    public abstract string id { get; }
    public abstract string title { get; }
    public abstract Category category { get; }
    public abstract string summary { get; }
    public abstract List<string> references { get; }
    public virtual List<string> limits => [];
    public abstract List<Field> fields { get; }
    public abstract CalcResult compute(Inputs i);
    /// Point d'entrée commun (Mac par l'API, Windows, notes) : refuse une valeur sous un minimum métier, puis calcule.
    public CalcResult calculer(Inputs i)
    {
        foreach (var f in fields)
            if (f.kind == FieldKind.number && f.minStrict && f.min is double m && isVisible(f, i) && !(i.num(f.id) >= m))
                return CalcResult.failure(f.minMotif!);
        return compute(i);
    }
    /// Champ utile pour la saisie en cours ? Un champ masqué n'est ni affiché ni imprimé.
    public virtual bool isVisible(Field field, Inputs i) => true;
    public virtual List<string> collapsedGroups => [];
    public Dictionary<string, Value> defaults => fields.ToDictionary(f => f.id, f => f.defaultValue);
}

/// Formatage français, identique à NumberFormatter (fr_FR) de macOS : arrondi au pair, espace fine U+202F au-delà de 10 000.
public static class Fmt
{
    public static string n(double v, int? decimals = null)
    {
        if (!double.IsFinite(v)) return "-";
        double a = Math.Abs(v);
        int d = decimals ?? (a == 0 ? 0 : a >= 100 ? 1 : a >= 10 ? 2 : a >= 1 ? 2 : 3);
        if (d < 0) d = 0;
        string digits;
        bool neg;
        if (a < 7.9e27)
        {
            decimal m = decimal.Parse(v.ToString("R", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);
            if (d <= 28) m = Math.Round(m, d, MidpointRounding.ToEven);
            neg = double.IsNegative(v);   // comme NumberFormatter (y compris -0,0) : « -0 » pour un négatif arrondi à zéro
            digits = Math.Abs(m).ToString("0.############################", CultureInfo.InvariantCulture);
        }
        else
        {
            neg = v < 0;
            digits = a.ToString("0", CultureInfo.InvariantCulture);
        }
        var parts = digits.Split('.');
        string ip = parts[0];
        if (a >= 10000)
        {
            var sb = new System.Text.StringBuilder();
            for (int k = 0; k < ip.Length; k++)
            {
                if (k > 0 && (ip.Length - k) % 3 == 0) sb.Append(' ');
                sb.Append(ip[k]);
            }
            ip = sb.ToString();
        }
        string res = parts.Length > 1 ? ip + "," + parts[1] : ip;
        return neg ? "-" + res : res;
    }
    public static string u(double v, string unit, int? decimals = null) => unit.Length == 0 ? n(v, decimals) : $"{n(v, decimals)} {unit}";
    public static string pct(double v, int decimals = 1) => $"{n(v, decimals)} %";
}

public static class Checks
{
    /// Vérification « calculé ≤ limite ».
    public static Check checkLE(string label, double v, double limit, string unit = "", int? decimals = null, double? warnAbove = null)
    {
        var st = v <= limit ? ((warnAbove != null && v > limit * warnAbove.Value) ? Status.warning : Status.ok) : Status.fail;
        return new Check(label, Fmt.u(v, unit, decimals), "≤ " + Fmt.u(limit, unit, decimals), st);
    }
    /// Vérification « calculé ≥ limite ».
    public static Check checkGE(string label, double v, double limit, string unit = "", int? decimals = null)
        => new(label, Fmt.u(v, unit, decimals), "≥ " + Fmt.u(limit, unit, decimals), v >= limit ? Status.ok : Status.fail);
}

/// Auteurs de l'application.
public static class Credits
{
    public const string authors = "Thomas RAT, Enzo DEMAILLY et Ethan DILLY";
    public const string school = "Étudiants en Licence Pro TEFER";
    public static string line => $"Application créée par {authors}, étudiants en Licence Pro TEFER";
}
