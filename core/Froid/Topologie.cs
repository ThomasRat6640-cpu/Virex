// Topologie frigorifique, au-dessus du graphe de raccords du schéma : côté HP ou BP et phase du fluide de chaque tronçon, volumes
// isolables entre organes fermables, tronçons de liquide emprisonnable.
namespace Virex.Core.Froid;

public enum PhaseFluide { GazHP, LiquideHP, MelangeBP, AspirationSeche, AspirationHumide, GazChauds, Huile, Frigoporteur, Inconnue }

public sealed class TopologieFroid
{
    readonly Schema s;
    public readonly Dictionary<string, PhaseFluide> phases = new();

    public TopologieFroid(Schema s)
    {
        this.s = s;
        foreach (var p in s.pipes.Where(p => p.role != PipeRole.signal)) phases[p.id] = phaseDe(p);
    }

    PhaseFluide phaseDe(SchemaPipe p)
    {
        var a = s.item(p.from); var z = s.item(p.to);
        // Après le détendeur et jusqu'à l'évaporateur : mélange liquide-vapeur basse pression
        if ((a?.kind == SymbolKind.detendeurFrigo || z?.kind == SymbolKind.evaporateur && a?.kind == SymbolKind.detendeurFrigo)) return PhaseFluide.MelangeBP;
        return p.role.name switch
        {
            "refoulement" => PhaseFluide.GazHP,
            "liquide" => z?.kind == SymbolKind.evaporateur && a?.kind != SymbolKind.detendeurFrigo ? PhaseFluide.LiquideHP : PhaseFluide.LiquideHP,
            "aspiration" => PhaseFluide.AspirationSeche,
            "egAller" or "egRetour" => PhaseFluide.Frigoporteur,
            _ => PhaseFluide.Inconnue,
        };
    }

    public static bool hp(PhaseFluide f) => f is PhaseFluide.GazHP or PhaseFluide.LiquideHP or PhaseFluide.GazChauds;

    /// Organes qui ferment le passage (vanne d'arrêt, électrovanne fermée…) ; le détendeur et le clapet ne sont pas des fermetures étanches.
    public static bool fermable(SchemaItem it) => it.kind == SymbolKind.vanne || it.kind == SymbolKind.vanneNF || it.kind == SymbolKind.electrovanne || it.kind == SymbolKind.vannePapillon;

    /// Volumes isolables : morceaux du circuit séparés par les organes fermés donnés (ensemble d'identifiants).
    public List<(HashSet<string> organes, HashSet<string> tuyaux, int bords)> volumes(ISet<string> fermes)
    {
        var res = new List<(HashSet<string>, HashSet<string>, int)>();
        var vus = new HashSet<string>();
        foreach (var depart in s.pipes.Where(p => p.role != PipeRole.signal))
        {
            if (vus.Contains(depart.id)) continue;
            var tuyaux = new HashSet<string>(); var organes = new HashSet<string>(); var bords = new HashSet<string>();
            var file = new Queue<SchemaPipe>(); file.Enqueue(depart); vus.Add(depart.id);
            while (file.Count > 0)
            {
                var p = file.Dequeue(); tuyaux.Add(p.id);
                foreach (var id in new[] { p.from, p.to })
                {
                    if (s.item(id) is not { } it) continue;
                    if (fermes.Contains(id)) { bords.Add(id); continue; }
                    organes.Add(id);
                    foreach (var q in s.pipes.Where(q => q.role != PipeRole.signal && (q.from == id || q.to == id) && !vus.Contains(q.id))) { vus.Add(q.id); file.Enqueue(q); }
                }
            }
            res.Add((organes, tuyaux, bords.Count));
        }
        return res;
    }

    /// Tronçons de liquide emprisonnable : volume de liquide HP fermé des deux côtés, sans soupape, sans récipient ni échangeur pour l'absorber.
    public List<HashSet<string>> liquideEmprisonne(ISet<string> fermes)
    {
        var res = new List<HashSet<string>>();
        // seuls les organes à fermeture étanche enferment le liquide (un détendeur fermé laisse passer pendant le pump-down)
        var etanches = fermes.Where(id => s.item(id) is { } it && fermable(it)).ToHashSet();
        foreach (var (organes, tuyaux, bords) in volumes(etanches))
        {
            if (bords < 2 || tuyaux.Count == 0) continue;
            if (!tuyaux.All(id => phases.TryGetValue(id, out var f) && f == PhaseFluide.LiquideHP)) continue;
            var items = organes.Select(s.item).OfType<SchemaItem>().ToList();
            if (items.Any(i => i.kind == SymbolKind.soupape || i.kind == SymbolKind.reservoirLiquide || i.kind == SymbolKind.condenseur || i.kind == SymbolKind.evaporateur || i.kind == SymbolKind.compresseur)) continue;
            res.Add(tuyaux);
        }
        return res;
    }
}
