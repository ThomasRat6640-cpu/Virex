// Petites fonctions au comportement identique à Swift (arrondis, tableaux, chaînes),
// pour que les calculs portés depuis l'app Mac donnent exactement les mêmes chiffres.
global using static CalculLibre.Core.Sw;
global using static CalculLibre.Core.Checks;
global using static CalculLibre.Core.SwConv;
global using static CalculLibre.Core.SwConv2;
global using static CalculLibre.Core.SwConv3;
using System.Globalization;

namespace CalculLibre.Core;

public enum FloatingPointRoundingRule { toNearestOrAwayFromZero, toNearestOrEven, up, down, towardZero, awayFromZero }

public static class Sw
{
    public static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    public static double? parseDouble(string s)
    {
        s = s.Trim() == s ? s : "x";
        return double.TryParse(s, NumberStyles.Float, Inv, out var d) ? d : null;
    }
    public static int? parseInt(string s) => int.TryParse(s, NumberStyles.Integer, Inv, out var d) ? d : null;

    // Fonctions mathématiques libres (noms Swift)
    public static double min(double a, double b) => Math.Min(a, b);
    public static double min(double a, double b, double c) => Math.Min(a, Math.Min(b, c));
    public static double min(double a, double b, double c, double d) => Math.Min(Math.Min(a, b), Math.Min(c, d));
    public static double min(params double[] v) => v.Min();
    public static int min(int a, int b) => Math.Min(a, b);
    public static int min(int a, int b, int c) => Math.Min(a, Math.Min(b, c));
    public static double max(double a, double b) => Math.Max(a, b);
    public static double max(double a, double b, double c) => Math.Max(a, Math.Max(b, c));
    public static double max(double a, double b, double c, double d) => Math.Max(Math.Max(a, b), Math.Max(c, d));
    public static double max(params double[] v) => v.Max();
    public static int max(int a, int b) => Math.Max(a, b);
    public static int max(int a, int b, int c) => Math.Max(a, Math.Max(b, c));
    public static double abs(double a) => Math.Abs(a);
    public static int abs(int a) => Math.Abs(a);
    public static double pow(double a, double b) => Math.Pow(a, b);
    public static double sqrt(double a) => Math.Sqrt(a);
    public static double cbrt(double a) => Math.Cbrt(a);
    public static double log(double a) => Math.Log(a);
    public static double log10(double a) => Math.Log10(a);
    public static double log2(double a) => Math.Log2(a);
    public static double exp(double a) => Math.Exp(a);
    public static double sin(double a) => Math.Sin(a);
    public static double cos(double a) => Math.Cos(a);
    public static double tan(double a) => Math.Tan(a);
    public static double asin(double a) => Math.Asin(a);
    public static double acos(double a) => Math.Acos(a);
    public static double atan(double a) => Math.Atan(a);
    public static double atan2(double a, double b) => Math.Atan2(a, b);
    public static double sinh(double a) => Math.Sinh(a);
    public static double cosh(double a) => Math.Cosh(a);
    public static double tanh(double a) => Math.Tanh(a);
    public static double floor(double a) => Math.Floor(a);
    public static double ceil(double a) => Math.Ceiling(a);
    public static double round(double a) => Math.Round(a, MidpointRounding.AwayFromZero);
    public static double trunc(double a) => Math.Truncate(a);
    public static double fmod(double a, double b) => Math.IEEERemainder(a, b) is var _ ? a % b : 0;

    /// Int(x) de Swift : troncature vers zéro.
    public static int Int(double x) => (int)x;
    public static int Int(int x) => x;
    public static double Double(double x) => x;
    public static double Double(int x) => x;

    public static IEnumerable<int> range(int a, int b) { for (int k = a; k < b; k++) yield return k; }          // a..<b
    public static IEnumerable<int> rangeC(int a, int b) { for (int k = a; k <= b; k++) yield return k; }        // a...b
    public static IEnumerable<double> stride(double from, double to, double by)
    { if (by > 0) for (double x = from; x < to; x += by) yield return x; else for (double x = from; x > to; x += by) yield return x; }
    public static IEnumerable<double> strideThrough(double from, double through, double by)
    { if (by > 0) for (double x = from; x <= through; x += by) yield return x; else for (double x = from; x >= through; x += by) yield return x; }
    public static IEnumerable<int> stride(int from, int to, int by)
    { if (by > 0) for (int x = from; x < to; x += by) yield return x; else for (int x = from; x > to; x += by) yield return x; }
    public static IEnumerable<int> strideThrough(int from, int through, int by)
    { if (by > 0) for (int x = from; x <= through; x += by) yield return x; else for (int x = from; x >= through; x += by) yield return x; }
    public static List<(A, B)> zip<A, B>(IEnumerable<A> a, IEnumerable<B> b) => a.Zip(b, (x, y) => (x, y)).ToList();

    // Nombres
    public static double squareRoot(this double x) => Math.Sqrt(x);
    public static double rounded(this double x) => Math.Round(x, MidpointRounding.AwayFromZero);
    public static double rounded(this double x, FloatingPointRoundingRule r) => r switch
    {
        FloatingPointRoundingRule.up => Math.Ceiling(x),
        FloatingPointRoundingRule.down => Math.Floor(x),
        FloatingPointRoundingRule.towardZero => Math.Truncate(x),
        FloatingPointRoundingRule.toNearestOrEven => Math.Round(x, MidpointRounding.ToEven),
        FloatingPointRoundingRule.awayFromZero => x >= 0 ? Math.Ceiling(x) : Math.Floor(x),
        _ => Math.Round(x, MidpointRounding.AwayFromZero),
    };
    public static double truncatingRemainder(this double x, double dividingBy) => Math.IEEERemainder(0, 1) == 0 ? x % dividingBy : 0;
    public static double magnitude(this double x) => Math.Abs(x);
    public static bool isFinite(this double x) => double.IsFinite(x);
    public static bool isNaN(this double x) => double.IsNaN(x);
    public static int signum(this int x) => Math.Sign(x);

    // Collections
    public static int count<T>(this IEnumerable<T> s) => s is ICollection<T> c ? c.Count : s.Count();
    public static int count(this string s) => new StringInfo(s).LengthInTextElements;
    public static bool isEmpty<T>(this IEnumerable<T> s) => !s.Any();
    public static bool isEmpty(this string s) => s.Length == 0;
    public static void append<T>(this List<T> l, T x) => l.Add(x);
    public static void appendContents<T>(this List<T> l, IEnumerable<T> x) => l.AddRange(x);
    public static void insert<T>(this List<T> l, T x, int at) => l.Insert(at, x);
    public static T removeLast<T>(this List<T> l) { var x = l[^1]; l.RemoveAt(l.Count - 1); return x; }
    public static T removeFirst<T>(this List<T> l) { var x = l[0]; l.RemoveAt(0); return x; }
    public static void removeAll<T>(this List<T> l, Func<T, bool> where) => l.RemoveAll(x => where(x));
    public static List<R> map<T, R>(this IEnumerable<T> s, Func<T, R> f) => s.Select(f).ToList();
    public static List<R> compactMap<T, R>(this IEnumerable<T> s, Func<T, R?> f) where R : class => s.Select(f).Where(x => x != null).Select(x => x!).ToList();
    public static List<R> compactMapV<T, R>(this IEnumerable<T> s, Func<T, R?> f) where R : struct => s.Select(f).Where(x => x.HasValue).Select(x => x!.Value).ToList();
    public static List<R> flatMap<T, R>(this IEnumerable<T> s, Func<T, IEnumerable<R>> f) => s.SelectMany(f).ToList();
    public static List<T> filter<T>(this IEnumerable<T> s, Func<T, bool> f) => s.Where(f).ToList();
    public static R reduce<T, R>(this IEnumerable<T> s, R init, Func<R, T, R> f) => s.Aggregate(init, f);
    public static bool contains<T>(this IEnumerable<T> s, T x) => s.Contains(x);
    public static bool contains<T>(this IEnumerable<T> s, Func<T, bool> where) => s.Any(where);
    public static bool contains(this string s, string x) => s.Contains(x, StringComparison.Ordinal);
    public static bool allSatisfy<T>(this IEnumerable<T> s, Func<T, bool> f) => s.All(f);
    public static List<(int offset, T element)> enumerated<T>(this IEnumerable<T> s) => s.Select((x, k) => (k, x)).ToList();
    public static List<T> prefix<T>(this IEnumerable<T> s, int n) => s.Take(n).ToList();
    public static List<T> suffix<T>(this IEnumerable<T> s, int n) { var l = s.ToList(); return l.Skip(Math.Max(0, l.Count - n)).ToList(); }
    public static List<T> dropFirst<T>(this IEnumerable<T> s, int n = 1) => s.Skip(n).ToList();
    public static List<T> dropLast<T>(this IEnumerable<T> s, int n = 1) { var l = s.ToList(); return l.Take(Math.Max(0, l.Count - n)).ToList(); }
    public static List<T> reversed<T>(this IEnumerable<T> s) => s.Reverse().ToList();
    public static List<T> sorted<T>(this IEnumerable<T> s) => s.OrderBy(x => x).ToList();
    public static List<T> sorted<T>(this IEnumerable<T> s, Func<T, T, bool> by)
    { var l = s.ToList(); var idx = Enumerable.Range(0, l.Count).ToList(); idx.Sort((a, b) => by(l[a], l[b]) ? -1 : by(l[b], l[a]) ? 1 : a.CompareTo(b)); return idx.Select(k => l[k]).ToList(); }
    public static IEnumerable<int> indices<T>(this IList<T> l) => Enumerable.Range(0, l.Count);
    public static string joined(this IEnumerable<string> s, string separator = "") => string.Join(separator, s);
    public static double sum(this IEnumerable<double> s) => s.Sum();

    // Optionnels « .first », « .last », « .max() » : null si vide
    public static T? first<T>(this IEnumerable<T> s) where T : class => s.FirstOrDefault();
    public static T? first<T>(this IEnumerable<T> s, Func<T, bool> where) where T : class => s.FirstOrDefault(where);
    public static T? firstV<T>(this IEnumerable<T> s) where T : struct { foreach (var x in s) return x; return null; }
    public static T? firstV<T>(this IEnumerable<T> s, Func<T, bool> where) where T : struct { foreach (var x in s) if (where(x)) return x; return null; }
    public static T? last<T>(this IEnumerable<T> s) where T : class => s.LastOrDefault();
    public static T? last<T>(this IEnumerable<T> s, Func<T, bool> where) where T : class => s.LastOrDefault(where);
    public static T? lastV<T>(this IEnumerable<T> s) where T : struct { T? r = null; foreach (var x in s) r = x; return r; }
    public static T? lastV<T>(this IEnumerable<T> s, Func<T, bool> where) where T : struct { T? r = null; foreach (var x in s) if (where(x)) r = x; return r; }
    public static int? firstIndex<T>(this IList<T> l, Func<T, bool> where) { for (int k = 0; k < l.Count; k++) if (where(l[k])) return k; return null; }
    public static int? lastIndex<T>(this IList<T> l, Func<T, bool> where) { for (int k = l.Count - 1; k >= 0; k--) if (where(l[k])) return k; return null; }
    public static double? maxV(this IEnumerable<double> s) { double? m = null; foreach (var x in s) if (m == null || x > m) m = x; return m; }
    public static double? minV(this IEnumerable<double> s) { double? m = null; foreach (var x in s) if (m == null || x < m) m = x; return m; }
    public static int? maxV(this IEnumerable<int> s) { int? m = null; foreach (var x in s) if (m == null || x > m) m = x; return m; }
    public static int? minV(this IEnumerable<int> s) { int? m = null; foreach (var x in s) if (m == null || x < m) m = x; return m; }
    /// max(by:) de Swift : en cas d'égalité, garde le dernier.
    public static T? maxBy<T>(this IEnumerable<T> s, Func<T, T, bool> less) where T : class { T? m = null; foreach (var x in s) if (m == null || !less(x, m)) m = x; return m; }
    public static T? maxByV<T>(this IEnumerable<T> s, Func<T, T, bool> less) where T : struct { T? m = null; foreach (var x in s) if (m == null || !less(x, m.Value)) m = x; return m; }
    /// min(by:) de Swift : en cas d'égalité, garde le premier.
    public static T? minBy<T>(this IEnumerable<T> s, Func<T, T, bool> less) where T : class { T? m = null; foreach (var x in s) if (m == null || less(x, m)) m = x; return m; }
    public static T? minByV<T>(this IEnumerable<T> s, Func<T, T, bool> less) where T : struct { T? m = null; foreach (var x in s) if (m == null || less(x, m.Value)) m = x; return m; }

    public static V? get<K, V>(this Dictionary<K, V> d, K k) where K : notnull where V : class => d.TryGetValue(k, out var v) ? v : null;
    public static V? getV<K, V>(this Dictionary<K, V> d, K k) where K : notnull where V : struct => d.TryGetValue(k, out var v) ? v : null;

    // Chaînes
    public static bool hasPrefix(this string s, string p) => s.StartsWith(p, StringComparison.Ordinal);
    public static bool hasSuffix(this string s, string p) => s.EndsWith(p, StringComparison.Ordinal);
    public static string lowercased(this string s) => s.ToLowerInvariant();
    public static string uppercased(this string s) => s.ToUpperInvariant();
    public static string replacingOccurrences(this string s, string of, string with) => of.Length == 0 ? s : s.Replace(of, with, StringComparison.Ordinal);
    public static string trimmed(this string s) => s.Trim();
    public static string capitalized(this string s) => string.Join(" ", s.Split(' ').Select(w => w.Length == 0 ? w : char.ToUpperInvariant(w[0]) + w[1..].ToLowerInvariant()));
    public static List<string> split(this string s, string separator) => s.Split(separator, StringSplitOptions.RemoveEmptyEntries).ToList();
    public static string repeating(string s, int count) => string.Concat(Enumerable.Repeat(s, Math.Max(0, count)));
    public static string str(this double d) => d.ToString("R", Inv);
}

public static class SwConv
{
    /// String(x) de Swift.
    public static string Str(double d) => double.IsFinite(d) && Math.Abs(d) < 1e16 && d == Math.Floor(d) ? d.ToString("0", Sw.Inv) + ".0" : d.ToString("R", Sw.Inv);
    public static string Str(int d) => d.ToString(Sw.Inv);
    public static string Str(string s) => s;
    public static string Str(bool b) => b ? "true" : "false";
    /// Double("texte") de Swift : nil si invalide.
    public static double? Double(string s) => Sw.parseDouble(s);
    public static int? Int(string s) => Sw.parseInt(s);
}

public static class SwConv2
{
    public static List<T> toList<T>(IEnumerable<T> s) => s.ToList();
}

public static class SwConv3
{
    /// Fermeture appelée sur place : « let x: T = { … }() » en Swift.
    public static T iife<T>(Func<T> f) => f();
}
