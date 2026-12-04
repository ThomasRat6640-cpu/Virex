// Échange d'une affaire entre Virex Mac et Virex Windows (L03) : un seul format, versionné, défini ici dans le cœur.
// Les deux apps convertissent leur magasin vers ce format (export) et depuis ce format (import) ; la lecture, la validation
// et l'écriture du fichier se font ici, pour que les deux apps lisent et écrivent exactement la même chose.
// Règles (décision de Codex) : champ inconnu ignoré ; version future refusée avec un message ; les notes émises voyagent
// avec leur PDF, dont l'empreinte SHA-256 est vérifiée à la lecture. Aucune réflexion (le cœur est compilé en natif sur Mac).
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Virex.Core;

public static class Echange
{
    public const string Format = "virex-affaire";
    public const int Version = 1;
    /// Extension proposée pour le fichier d'échange.
    public const string Extension = ".virex-affaire.json";

    public sealed class Valeur
    {
        public double? N { get; set; }
        public string? S { get; set; }
        public bool? B { get; set; }
    }

    public sealed class Resultat
    {
        public string Libelle { get; set; } = "";
        public string Valeur { get; set; } = "";
        public string Unite { get; set; } = "";
        public bool? Principal { get; set; }
    }

    /// Une note émise : ce qui a été remis, avec le PDF lui-même (ses octets voyagent, son empreinte est vérifiée).
    public sealed class Emission
    {
        public DateTimeOffset Date { get; set; }
        public string Indice { get; set; } = "";
        public string Objet { get; set; } = "";
        public List<Resultat> Resultats { get; set; } = [];
        public string Statut { get; set; } = "";
        public string Version { get; set; } = "";
        public string Empreinte { get; set; } = "";
        public byte[] Pdf { get; set; } = [];
        public Dictionary<string, Valeur>? Saisies { get; set; }
        public string? Commentaire { get; set; }
    }

    public sealed class Calcul
    {
        public string Id { get; set; } = "";
        public string Calculateur { get; set; } = "";
        public string Titre { get; set; } = "";
        public Dictionary<string, Valeur> Valeurs { get; set; } = new();
        public string Indice { get; set; } = "A";
        public DateTimeOffset Date { get; set; }
        public string Observations { get; set; } = "";
        public List<Emission> Emissions { get; set; } = [];
    }

    /// Un plan de l'affaire : son schéma au format du cœur (texte JSON, gardé tel quel).
    public sealed class Plan
    {
        public string Id { get; set; } = "";
        public string Titre { get; set; } = "";
        public string Texte { get; set; } = "";
        public string Pid { get; set; } = "";
        public string Cartouche { get; set; } = "";
        public DateTimeOffset Date { get; set; }
    }

    public sealed class Lieu
    {
        public string Libelle { get; set; } = "";
        public double Lon { get; set; }
        public double Lat { get; set; }
        public string Pays { get; set; } = "";
        public string Departement { get; set; } = "";
    }

    public sealed class Projet
    {
        public string Id { get; set; } = "";
        public string Nom { get; set; } = "";
        public string Nature { get; set; } = "industriel";
        public string Site { get; set; } = "";
        public string Client { get; set; } = "";
        public string Societe { get; set; } = "";
        public string ContactNom { get; set; } = "";
        public string ContactFonction { get; set; } = "";
        public string ContactTelephone { get; set; } = "";
        public string ContactEmail { get; set; } = "";
        public string Bien { get; set; } = "";
        public DateTimeOffset Cree { get; set; }
        public Lieu? Lieu { get; set; }
        /// Logo propre à l'affaire (PNG ou JPEG), facultatif.
        public byte[]? Logo { get; set; }
    }

    public sealed class Affaire
    {
        public Projet Projet { get; set; } = new();
        public List<Calcul> Calculs { get; set; } = [];
        public List<Plan> Plans { get; set; } = [];
        /// « Virex Mac » ou « Virex Windows », et sa version : pour information seulement.
        public string Application { get; set; } = "";
        public DateTimeOffset ExporteLe { get; set; }
    }

    public static string Empreinte(byte[] d) => Convert.ToHexString(SHA256.HashData(d)).ToLowerInvariant();

    // MARK: Écriture

    static string Date(DateTimeOffset d) => d.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    static JsonObject Valeurs(Dictionary<string, Valeur> v)
    {
        var o = new JsonObject();
        foreach (var (k, x) in v.OrderBy(p => p.Key, StringComparer.Ordinal))
            o[k] = x.N is { } n ? new JsonObject { ["n"] = n } : x.S is { } s ? new JsonObject { ["s"] = s } : new JsonObject { ["b"] = x.B ?? false };
        return o;
    }

    public static JsonObject EnJson(Affaire a)
    {
        var p = a.Projet;
        var projet = new JsonObject
        {
            ["id"] = p.Id, ["nom"] = p.Nom, ["nature"] = p.Nature, ["site"] = p.Site, ["client"] = p.Client, ["societe"] = p.Societe,
            ["contactNom"] = p.ContactNom, ["contactFonction"] = p.ContactFonction, ["contactTelephone"] = p.ContactTelephone,
            ["contactEmail"] = p.ContactEmail, ["bien"] = p.Bien, ["cree"] = Date(p.Cree),
        };
        if (p.Lieu is { } l) projet["lieu"] = new JsonObject { ["libelle"] = l.Libelle, ["lon"] = l.Lon, ["lat"] = l.Lat, ["pays"] = l.Pays, ["departement"] = l.Departement };
        if (p.Logo is { Length: > 0 } logo) projet["logo"] = Convert.ToBase64String(logo);
        var calculs = new JsonArray();
        foreach (var c in a.Calculs)
        {
            var em = new JsonArray();
            foreach (var e in c.Emissions)
            {
                var oe = new JsonObject
                {
                    ["date"] = Date(e.Date), ["indice"] = e.Indice, ["objet"] = e.Objet, ["statut"] = e.Statut, ["version"] = e.Version,
                    ["empreinte"] = e.Empreinte,
                    ["resultats"] = new JsonArray(e.Resultats.Select(r =>
                    {
                        var or = new JsonObject { ["libelle"] = r.Libelle, ["valeur"] = r.Valeur, ["unite"] = r.Unite };
                        if (r.Principal is { } b) or["principal"] = b;
                        return (JsonNode)or;
                    }).ToArray()),
                    ["pdf"] = Convert.ToBase64String(e.Pdf),
                };
                if (e.Saisies != null) oe["saisies"] = Valeurs(e.Saisies);
                if (e.Commentaire != null) oe["commentaire"] = e.Commentaire;
                em.Add(oe);
            }
            calculs.Add(new JsonObject
            {
                ["id"] = c.Id, ["calculateur"] = c.Calculateur, ["titre"] = c.Titre, ["valeurs"] = Valeurs(c.Valeurs), ["indice"] = c.Indice,
                ["date"] = Date(c.Date), ["observations"] = c.Observations, ["emissions"] = em,
            });
        }
        var plans = new JsonArray(a.Plans.Select(x => (JsonNode)new JsonObject
        {
            ["id"] = x.Id, ["titre"] = x.Titre, ["texte"] = x.Texte, ["pid"] = x.Pid, ["cartouche"] = x.Cartouche, ["date"] = Date(x.Date),
        }).ToArray());
        return new JsonObject
        {
            ["format"] = Format, ["version"] = Version, ["application"] = a.Application, ["exporteLe"] = Date(a.ExporteLe),
            ["projet"] = projet, ["calculs"] = calculs, ["plans"] = plans,
        };
    }

    /// Texte du fichier d'échange (JSON indenté, clés stables).
    public static string Ecrire(Affaire a) => EnJson(a).ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

    // MARK: Lecture

    sealed class Refus(string m) : Exception(m);

    // Un champ connu absent (ou null) prend sa valeur par défaut ; présent avec un mauvais type, il fait refuser le fichier.
    static string Txt(JsonObject o, string k, string defaut = "", string ou = "fichier") =>
        o[k] is null ? defaut : o[k] is JsonValue v && v.TryGetValue<string>(out var s) ? s : throw new Refus($"{ou} : « {k} » doit être un texte");
    static string TxtObligatoire(JsonObject o, string k, string ou) =>
        Txt(o, k, "", ou) is { Length: > 0 } s ? s : throw new Refus($"{ou} : « {k} » manquant");
    static double Fini(JsonNode? n, string k, string ou) =>
        n is JsonValue v && v.GetValueKind() == JsonValueKind.Number && v.TryGetValue<double>(out var d) && double.IsFinite(d) ? d
        : throw new Refus($"{ou} : « {k} » doit être un nombre fini");
    /// Identifiant (UUID) obligatoire, sous sa seule forme canonique 8-4-4-4-12 (celle que lisent les deux apps), écrit tel qu'il
    /// est venu ; comparé ensuite par sa valeur (la casse ne compte pas).
    static string Uuid(JsonObject o, string ou) =>
        TxtObligatoire(o, "id", ou) is { Length: 36 } t && Guid.TryParseExact(t, "D", out _) ? t : throw new Refus($"{ou} : identifiant « {Txt(o, "id")} » invalide (UUID attendu)");

    /// Une clé répétée dans un même objet rend le fichier ambigu : refusé (sinon la lecture garderait l'une ou l'autre).
    static void SansCleRepetee(JsonElement e, string ou = "fichier")
    {
        if (e.ValueKind == JsonValueKind.Object)
        {
            var vues = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in e.EnumerateObject())
            {
                if (!vues.Add(p.Name)) throw new Refus($"{ou} : clé « {p.Name} » répétée (fichier ambigu)");
                SansCleRepetee(p.Value, p.Name);
            }
        }
        else if (e.ValueKind == JsonValueKind.Array) foreach (var x in e.EnumerateArray()) SansCleRepetee(x, ou);
    }
    /// Schéma P&ID : doit se lire comme un schéma du cœur (objet, listes items et pipes, symboles connus). Le texte d'origine est gardé.
    static string LirePid(JsonObject o, string ou)
    {
        var t = TxtObligatoire(o, "pid", ou);
        JsonObject s;
        try
        {
            using (var doc = JsonDocument.Parse(t)) SansCleRepetee(doc.RootElement, $"{ou}, schéma");
            s = JsonNode.Parse(t) as JsonObject ?? throw new Refus($"{ou} : schéma illisible (objet attendu)");
        }
        catch (JsonException) { throw new Refus($"{ou} : schéma illisible (JSON invalide)"); }
        if (s["items"] is not JsonArray items || s["pipes"] is not JsonArray pipes) throw new Refus($"{ou} : schéma illisible (items et pipes attendus)");
        foreach (var n in items)
            if (n is not JsonObject it || SymbolKind.from(it["kind"] is JsonValue kv && kv.TryGetValue<string>(out var k) ? k : "") == null)
                throw new Refus($"{ou} : schéma illisible (organe de type inconnu)");
        if (pipes.Any(n => n is not JsonObject)) throw new Refus($"{ou} : schéma illisible (tuyau mal formé)");
        try { Pid.fromJson(s); } catch (Exception e) { throw new Refus($"{ou} : schéma illisible ({e.Message})"); }
        return t;
    }
    static DateTimeOffset Dt(JsonObject o, string k, string ou) =>
        DateTimeOffset.TryParse(Txt(o, k), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var d) ? d : throw new Refus($"{ou} : date « {k} » illisible");
    static JsonObject Obj(JsonNode? n, string ou) => n as JsonObject ?? throw new Refus($"{ou} : objet attendu");
    static IEnumerable<JsonObject> Liste(JsonObject o, string k, string ou) =>
        o[k] is null ? [] : o[k] is JsonArray a ? a.Select((x, i) => Obj(x, $"{ou} {k}[{i}]")) : throw new Refus($"{ou} : « {k} » doit être une liste");
    static byte[] B64(string s, string ou)
    {
        try { return Convert.FromBase64String(s); } catch { throw new Refus($"{ou} : contenu base 64 illisible"); }
    }

    static Dictionary<string, Valeur> LireValeurs(JsonNode? n, string ou)
    {
        var r = new Dictionary<string, Valeur>();
        if (n is null) return r;
        foreach (var (k, x) in Obj(n, ou))
        {
            var o = Obj(x, $"{ou} « {k} »");
            var ouv = $"{ou} « {k} »";
            if (o.Count != 1 || !(o.ContainsKey("n") || o.ContainsKey("s") || o.ContainsKey("b")))
                throw new Refus($"{ouv} : une valeur doit avoir exactement un champ n, s ou b");
            if (o.ContainsKey("n")) r[k] = new Valeur { N = Fini(o["n"], "n", ouv) };
            else if (o["s"] is JsonValue vs && vs.TryGetValue<string>(out var s)) r[k] = new Valeur { S = s };
            else if (o["b"] is JsonValue vb && vb.GetValueKind() is JsonValueKind.True or JsonValueKind.False) r[k] = new Valeur { B = vb.GetValue<bool>() };
            else throw new Refus($"{ouv} : valeur de type invalide");
        }
        return r;
    }

    /// Lit un fichier d'échange. Rend l'affaire, ou le motif du refus (version future, format inconnu, PDF altéré,
    /// identifiant manquant ou en double…). Un champ inconnu est ignoré.
    public static (Affaire? Affaire, string? Erreur) Lire(string texte)
    {
        try
        {
            JsonObject r;
            try
            {
                using (var doc = JsonDocument.Parse(texte)) SansCleRepetee(doc.RootElement);
                r = JsonNode.Parse(texte) as JsonObject ?? throw new Refus("ce fichier n'est pas un objet JSON");
            }
            catch (JsonException) { throw new Refus("ce fichier n'est pas un JSON lisible"); }
            if (Txt(r, "format") != Format) throw new Refus("ce fichier n'est pas une affaire Virex (format « " + Format + " » attendu)");
            int version = r["version"] is JsonValue vv && vv.GetValueKind() == JsonValueKind.Number && vv.TryGetValue<int>(out var n) ? n : 0;
            if (version > Version) throw new Refus($"ce fichier vient d'une version plus récente de Virex (format {version}, cette version lit le format {Version}) : mettez Virex à jour");
            if (version < 1) throw new Refus("version du format illisible");
            var po = Obj(r["projet"], "projet");
            var a = new Affaire
            {
                Application = Txt(r, "application"),
                ExporteLe = r["exporteLe"] is null ? default : Dt(r, "exporteLe", "fichier"),
                Projet = new Projet
                {
                    Id = Uuid(po, "projet"), Nom = Txt(po, "nom"), Nature = Txt(po, "nature", "industriel"), Site = Txt(po, "site"),
                    Client = Txt(po, "client"), Societe = Txt(po, "societe"), ContactNom = Txt(po, "contactNom"), ContactFonction = Txt(po, "contactFonction"),
                    ContactTelephone = Txt(po, "contactTelephone"), ContactEmail = Txt(po, "contactEmail"), Bien = Txt(po, "bien"),
                    Cree = Dt(po, "cree", "projet"),
                    Logo = po["logo"] is null ? null : B64(Txt(po, "logo", "", "projet"), "logo de l'affaire"),
                },
            };
            if (po["lieu"] is not null)
            {
                var lo = Obj(po["lieu"], "lieu de l'affaire");
                a.Projet.Lieu = new Lieu { Libelle = Txt(lo, "libelle", "", "lieu"), Lon = Fini(lo["lon"], "lon", "lieu"), Lat = Fini(lo["lat"], "lat", "lieu"),
                                           Pays = Txt(lo, "pays", "", "lieu"), Departement = Txt(lo, "departement", "", "lieu") };
            }
            foreach (var co in Liste(r, "calculs", "fichier"))
            {
                var ou = $"calcul « {Txt(co, "titre", "", "calcul")} »";
                var id = Uuid(co, ou);
                var c = new Calcul
                {
                    Id = id, Calculateur = TxtObligatoire(co, "calculateur", ou), Titre = Txt(co, "titre"), Valeurs = LireValeurs(co["valeurs"], ou),
                    Indice = Txt(co, "indice", "A"), Date = Dt(co, "date", ou), Observations = Txt(co, "observations"),
                };
                foreach (var eo in Liste(co, "emissions", ou))
                {
                    var oue = $"{ou}, émission {Txt(eo, "indice")}";
                    var e = new Emission
                    {
                        Date = Dt(eo, "date", oue), Indice = Txt(eo, "indice"), Objet = Txt(eo, "objet"), Statut = Txt(eo, "statut"), Version = Txt(eo, "version"),
                        Empreinte = TxtObligatoire(eo, "empreinte", oue), Pdf = B64(TxtObligatoire(eo, "pdf", oue), oue),
                        Saisies = eo["saisies"] is null ? null : LireValeurs(eo["saisies"], oue),
                        Commentaire = eo["commentaire"] is null ? null : Txt(eo, "commentaire"),
                        Resultats = Liste(eo, "resultats", oue).Select(x => new Resultat
                        {
                            Libelle = Txt(x, "libelle"), Valeur = Txt(x, "valeur"), Unite = Txt(x, "unite"),
                            Principal = x["principal"] is null ? null
                                      : x["principal"] is JsonValue pv && pv.GetValueKind() is JsonValueKind.True or JsonValueKind.False ? pv.GetValue<bool>()
                                      : throw new Refus($"{oue} : « principal » doit être vrai ou faux"),
                        }).ToList(),
                    };
                    if (Empreinte(e.Pdf) != e.Empreinte) throw new Refus($"{oue} : le PDF ne correspond pas à son empreinte (fichier altéré)");
                    c.Emissions.Add(e);
                }
                a.Calculs.Add(c);
            }
            foreach (var xo in Liste(r, "plans", "fichier"))
            {
                var oup = $"plan « {Txt(xo, "titre", "", "plan")} »";
                a.Plans.Add(new Plan
                {
                    Id = Uuid(xo, oup), Titre = Txt(xo, "titre"), Texte = Txt(xo, "texte", "", oup), Pid = LirePid(xo, oup),
                    Cartouche = Txt(xo, "cartouche", "", oup), Date = Dt(xo, "date", oup),
                });
            }
            var ids = new[] { a.Projet.Id }.Concat(a.Calculs.Select(c => c.Id)).Concat(a.Plans.Select(p => p.Id)).Select(Guid.Parse).ToList();
            if (ids.Distinct().Count() != ids.Count) throw new Refus("identifiant en double dans le fichier");
            return (a, null);
        }
        catch (Refus e) { return (null, e.Message); }
        catch (Exception e) { return (null, $"fichier illisible ({e.Message})"); }   // jamais d'exception jusqu'à l'interface
    }

    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void Register()
    {
        // { op: "echange.lire", texte } → { affaire } ou { erreur } (l'affaire relue, normalisée par le cœur)
        Api.Extensions["echange.lire"] = q =>
        {
            var (a, err) = Lire(q["texte"]?.GetValue<string>() ?? "");
            return a == null ? new JsonObject { ["erreur"] = err } : new JsonObject { ["affaire"] = EnJson(a) };
        };
        // { op: "echange.ecrire", affaire } → { texte } ou { erreur } (relu avant d'être rendu : jamais un fichier que Virex refuserait)
        Api.Extensions["echange.ecrire"] = q =>
        {
            var (a, err) = Lire(q["affaire"]?.ToJsonString() ?? "");
            return a == null ? new JsonObject { ["erreur"] = err } : new JsonObject { ["texte"] = Ecrire(a) };
        };
    }
}
