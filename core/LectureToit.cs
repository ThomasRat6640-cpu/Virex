// Lecture d'un toit sur une photo aérienne par l'IA embarquée (calculateur photovoltaïque et solaire thermique).
// L'app envoie la photo de l'IGN (nord en haut), centrée sur le bâtiment de l'adresse, son contour tracé en jaune.
// L'IA dit ce qu'elle voit : forme du toit, sens du faîtage, obstacles (cheminée, fenêtre de toit...), ombres portées.
// Elle ne donne aucun chiffre de dimensionnement : le cœur convertit sa lecture en mètres, fixe la place à laisser autour
// de chaque obstacle et calcule l'orientation du pan exposé. La lecture est une aide, à vérifier sur place.
using System.Text.Json.Nodes;

namespace Virex.Core;

public static class LectureToit
{
    /// Obstacle sur le toit, en mètres autour du centre de la photo (x est, y nord) ; `rayon` : place laissée libre autour (m).
    public sealed record Obstacle(string type, double x, double y, double rayon);
    /// Lecture : forme du toit, faîtage (° depuis l'est, null si aucun ou illisible), azimut du pan exposé et orientation
    /// la plus proche du calculateur, obstacles, ombres (côté et cause), confiance de l'IA et remarque.
    public sealed record Lecture(string forme, double? faitage, double? azimut, string? orientation, List<Obstacle> obstacles,
                                 List<string> ombres, string confiance, string remarque);

    /// Place laissée libre autour d'un obstacle (m) : valeur usuelle de pose, à vérifier avec le fabricant des fixations.
    public static double rayonLibre(string type) => type switch
    {
        "cheminée" => 0.9, "lucarne" => 1.0, "fenêtre de toit" => 0.7, "climatiseur" => 0.8, "antenne" => 0.6, "ventilation" => 0.5, _ => 0.6,
    };

    static readonly string[] formes = ["deux pans", "quatre pans", "terrasse", "un pan", "autre"];
    static readonly string[] faitages = ["nord-sud", "est-ouest", "nord-est sud-ouest", "nord-ouest sud-est", "aucun"];
    static readonly string[] types = ["cheminée", "fenêtre de toit", "lucarne", "antenne", "climatiseur", "ventilation", "autre"];
    static readonly string[] cotes = ["nord", "sud", "est", "ouest"];
    static readonly string[] causes = ["arbre", "bâtiment", "autre"];

    public const string consigne =
        "Tu lis une photo aérienne vue du dessus, le nord en haut. Le bâtiment étudié est entouré d'un trait jaune au centre de l'image. " +
        "Regarde seulement son toit. Dis : la forme du toit ; le sens de la ligne de faîtage (le sommet du toit) s'il y en a une ; " +
        "chaque obstacle visible sur ce toit (cheminée, fenêtre de toit, lucarne, antenne, climatiseur, sortie de ventilation) avec sa position " +
        "en pourcentage de l'image (x de 0 à gauche à 100 à droite, y de 0 en haut à 100 en bas) ; les ombres qui tombent sur ce toit " +
        "(de quel côté du toit, et la cause : arbre, autre bâtiment). N'invente rien : si tu n'es pas sûr, mets une confiance faible. " +
        "Ne donne aucun chiffre de puissance ni de production. Réponds en français.";

    static JsonArray enumeration(string[] v) => new(v.Select(x => (JsonNode)JsonValue.Create(x)!).ToArray());

    public static JsonObject schema => new()
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["forme"] = new JsonObject { ["type"] = "string", ["enum"] = enumeration(formes) },
            ["faitage"] = new JsonObject { ["type"] = "string", ["enum"] = enumeration(faitages) },
            ["obstacles"] = new JsonObject
            {
                ["type"] = "array", ["maxItems"] = 12,
                ["items"] = new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = new JsonObject
                    {
                        ["type"] = new JsonObject { ["type"] = "string", ["enum"] = enumeration(types) },
                        ["x"] = new JsonObject { ["type"] = "number", ["minimum"] = 0, ["maximum"] = 100 },
                        ["y"] = new JsonObject { ["type"] = "number", ["minimum"] = 0, ["maximum"] = 100 },
                    },
                    ["required"] = new JsonArray("type", "x", "y"),
                },
            },
            ["ombres"] = new JsonObject
            {
                ["type"] = "array", ["maxItems"] = 4,
                ["items"] = new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = new JsonObject
                    {
                        ["cote"] = new JsonObject { ["type"] = "string", ["enum"] = enumeration(cotes) },
                        ["cause"] = new JsonObject { ["type"] = "string", ["enum"] = enumeration(causes) },
                    },
                    ["required"] = new JsonArray("cote", "cause"),
                },
            },
            ["confiance"] = new JsonObject { ["type"] = "string", ["enum"] = enumeration(["faible", "moyenne", "bonne"]) },
            ["remarque"] = new JsonObject { ["type"] = "string", ["maxLength"] = 200 },
        },
        ["required"] = new JsonArray("forme", "faitage", "obstacles", "ombres", "confiance"),
    };

    /// Lit la réponse de l'IA. `demi` : demi-côté de la photo (m), pour passer des pourcentages aux mètres.
    public static Lecture lire(string reponse, double demi)
    {
        var o = JsonNode.Parse(reponse) as JsonObject ?? throw new System.Text.Json.JsonException();
        string S(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : "";
        double D(JsonNode? n) => n is JsonValue v && v.TryGetValue<double>(out var d) ? d : 50;
        string forme = formes.Contains(S(o["forme"])) ? S(o["forme"]) : "autre";
        double? faitage = S(o["faitage"]) switch { "est-ouest" => 0, "nord-est sud-ouest" => 45, "nord-sud" => 90, "nord-ouest sud-est" => 135, _ => null };
        if (forme is "terrasse") faitage = null;
        double? azimut = faitage is double f ? AdresseSolaire.azimutPanExpose(f) : null;
        var obstacles = (o["obstacles"] as JsonArray ?? []).OfType<JsonObject>().Select(x =>
        {
            string t = types.Contains(S(x["type"])) ? S(x["type"]) : "autre";
            double px = Math.Clamp(D(x["x"]), 0, 100), py = Math.Clamp(D(x["y"]), 0, 100);
            return new Obstacle(t, Math.Round((px / 100 - 0.5) * 2 * demi, 2), Math.Round((0.5 - py / 100) * 2 * demi, 2), rayonLibre(t));
        }).ToList();
        var ombres = (o["ombres"] as JsonArray ?? []).OfType<JsonObject>().Select(x => $"ombre d'un{(S(x["cause"]) == "autre" ? " obstacle" : S(x["cause"]) == "arbre" ? " arbre" : " bâtiment")} côté {S(x["cote"])}").Distinct().ToList();
        string confiance = S(o["confiance"]) is "faible" or "moyenne" or "bonne" ? S(o["confiance"]) : "faible";
        return new Lecture(forme, faitage, azimut, azimut is double a ? AdresseSolaire.orientationProche(a) : null, obstacles, ombres, confiance, S(o["remarque"]).Trim());
    }

    /// Demande la lecture à l'IA embarquée (5 secondes à 2 minutes).
    public static Lecture demander(byte[] photo, double demi, string? dossier = null) =>
        lire(MoteurIA.demander(consigne, "Voici la photo aérienne. Lis le toit entouré de jaune.", [photo], jetons: 700, propose: dossier, schema: schema), demi);
}
