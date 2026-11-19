// Modèle topologique d'un schéma : qui est relié à quoi, par quel raccord, et à quoi sert chaque organe.
// Permet de raisonner comme un hydraulicien : suivre une circulation, dire si un organe est en série ou en dérivation,
// trouver le circuit d'un organe, reconnaître une branche morte (instrument, vidange, remplissage).
using static Virex.Core.PidCalc;

namespace Virex.Core.Hydro;

/// Fonction d'un organe dans son circuit.
public enum Fonction { Raccord, Isolement, Vidange, Remplissage, Regulation, Securite, Mesure, Pompage, AntiRetour, Traitement, Purge, Production, Emission, Stockage, Decouplage, Echange, Sanitaire, Autre }

public sealed class Topologie
{
    public readonly Schema s;
    readonly Dictionary<string, SchemaItem> items;
    readonly Dictionary<string, List<(SchemaPipe pipe, SchemaItem vers, int port)>> adj = new();
    readonly Dictionary<string, List<SchemaPipe>> signaux = new();

    public Topologie(Schema s)
    {
        this.s = s;
        items = s.items.GroupBy(i => i.id).ToDictionary(g => g.Key, g => g.First());
        foreach (var p in s.pipes)
        {
            if (!items.TryGetValue(p.from, out var a) || !items.TryGetValue(p.to, out var b)) continue;
            if (p.role == PipeRole.signal)
            {
                (signaux.TryGetValue(a.id, out var la) ? la : signaux[a.id] = []).Add(p);
                (signaux.TryGetValue(b.id, out var lb) ? lb : signaux[b.id] = []).Add(p);
                continue;
            }
            Ajout(K(a.id, p.fromPort), (p, b, p.toPort));
            Ajout(K(b.id, p.toPort), (p, a, p.fromPort));
        }
    }
    void Ajout(string k, (SchemaPipe, SchemaItem, int) v) { if (!adj.TryGetValue(k, out var l)) adj[k] = l = []; l.Add(v); }
    static string K(string id, int port) => id + ":" + port;

    public SchemaItem? item(string id) => items.GetValueOrDefault(id);

    // MARK: - Raccords

    /// Liaisons hydrauliques au raccord `port` d'un organe.
    public IReadOnlyList<(SchemaPipe pipe, SchemaItem vers, int port)> liaisons(SchemaItem it, int port) => adj.TryGetValue(K(it.id, port), out var l) ? l : [];
    /// Toutes les liaisons hydrauliques d'un organe, avec le raccord de départ.
    public IEnumerable<(int depuis, SchemaPipe pipe, SchemaItem vers, int port)> liaisons(SchemaItem it)
    {
        for (int k = 0; k < it.kind.ports.Count; k++) foreach (var (p, v, q) in liaisons(it, k)) yield return (k, p, v, q);
    }
    public int degre(SchemaItem it) => liaisons(it).Count();
    /// Organes reliés à celui-ci par une liaison électrique (sonde, régulateur, thermostat).
    public IEnumerable<SchemaItem> relies(SchemaItem it) => (signaux.GetValueOrDefault(it.id) ?? []).Select(p => item(p.from == it.id ? p.to : p.from)).OfType<SchemaItem>();
    /// Rôle de la première conduite au raccord (null si rien n'y est relié).
    public PipeRole? role(SchemaItem it, int port) => liaisons(it, port).Select(l => l.pipe.role).FirstOrDefault();

    /// Raccords reliés à l'intérieur d'un organe. Diffère du calcul sur trois points : la vanne 3 voies relie ses trois voies (mélange),
    /// la soupape différentielle relie l'aller au retour (elle s'ouvre quand les vannes ferment), la vanne normalement fermée relie ses deux
    /// côtés (on la traite à part dans les parcours).
    public static List<List<int>> groupes(SymbolKind k) => k == SymbolKind.vanne3V ? [[0, 1, 2]] : k == SymbolKind.vanneNF || k == SymbolKind.soupapeDiff ? [[0, 1]] : PidCalc.groupes(k);
    static IEnumerable<int> sorties(SymbolKind k, int port)
    {
        if (k == SymbolKind.noeud) return [0];
        var g = groupes(k).FirstOrDefault(x => x.Contains(port));
        return g == null ? [] : g.Where(x => x != port);
    }
    /// Raccords hydrauliques d'un organe (ceux qui appartiennent à un groupe, plus le raccord unique d'un instrument).
    public static List<int> portsHydro(SymbolKind k) => groupes(k).SelectMany(g => g).Distinct().DefaultIfEmpty(0).ToList();

    // MARK: - Fonctions des organes

    public static Fonction fonction(SchemaItem it)
    {
        var k = it.kind;
        if (k == SymbolKind.vanneNF) { var l = Assistant.norm(it.label); return l.Contains("rempl") ? Fonction.Remplissage : l.Contains("purge") ? Fonction.Purge : Fonction.Vidange; }
        if (k == SymbolKind.noeud || k == SymbolKind.nourrice || k == SymbolKind.manchette) return Fonction.Raccord;
        if (k == SymbolKind.vanne || k == SymbolKind.vannePapillon) return Fonction.Isolement;
        if (new[] { SymbolKind.vanne3V, SymbolKind.vanne2VMot, SymbolKind.vanneTA, SymbolKind.robinetThermo, SymbolKind.teReglage, SymbolKind.detendeurPression, SymbolKind.detendeurVapeur, SymbolKind.mitigeur, SymbolKind.soupapeDiff, SymbolKind.electrovanne, SymbolKind.detendeurFrigo }.Contains(k)) return Fonction.Regulation;
        if (new[] { SymbolKind.soupape, SymbolKind.vase, SymbolKind.groupeSecu, SymbolKind.disconnecteur, SymbolKind.aquastat, SymbolKind.soupapeThermique, SymbolKind.flowSwitch, SymbolKind.pressostat }.Contains(k)) return Fonction.Securite;
        if (new[] { SymbolKind.manometre, SymbolKind.thermometre, SymbolKind.sonde, SymbolKind.sondePression, SymbolKind.debitmetre, SymbolKind.compteurCalo, SymbolKind.compteurEau, SymbolKind.voyant }.Contains(k)) return Fonction.Mesure;
        if (new[] { SymbolKind.pompe, SymbolKind.pompeDouble, SymbolKind.pompeRelevage, SymbolKind.compresseur }.Contains(k)) return Fonction.Pompage;
        if (k == SymbolKind.clapet) return Fonction.AntiRetour;
        if (new[] { SymbolKind.filtre, SymbolKind.desembouer, SymbolKind.deshydrateur, SymbolKind.separateurHuile }.Contains(k)) return Fonction.Traitement;
        if (new[] { SymbolKind.purgeur, SymbolKind.purgeurVapeur, SymbolKind.potPurge }.Contains(k)) return Fonction.Purge;
        if (new[] { SymbolKind.chaudiere, SymbolKind.chaudiereBois, SymbolKind.chaudiereVapeur, SymbolKind.pac, SymbolKind.groupeFroid, SymbolKind.capteurSolaire }.Contains(k)) return Fonction.Production;
        if (new[] { SymbolKind.radiateur, SymbolKind.plancher, SymbolKind.batterieChaude, SymbolKind.batterieFroide, SymbolKind.evaporateur, SymbolKind.condenseur }.Contains(k)) return Fonction.Emission;
        if (new[] { SymbolKind.ballon, SymbolKind.bache, SymbolKind.reservoirLiquide }.Contains(k)) return Fonction.Stockage;
        if (k == SymbolKind.bouteilleMelange || k == SymbolKind.ballonTampon) return Fonction.Decouplage;
        if (k == SymbolKind.echangeur) return Fonction.Echange;
        if (new[] { SymbolKind.puisage, SymbolKind.eauFroide, SymbolKind.egout }.Contains(k)) return Fonction.Sanitaire;
        return Fonction.Autre;
    }

    /// Vrai découplage : bouteille, ou ballon raccordé par au moins trois piquages (4 piquages). Un ballon à deux piquages est en série ou en dérivation.
    public bool estDecouplage(SchemaItem it) => it.kind == SymbolKind.bouteilleMelange || (it.kind == SymbolKind.ballonTampon && Enumerable.Range(0, 4).Count(p => liaisons(it, p).Count > 0) >= 3);

    /// Générateur (de chaud, de froid ou de vapeur). L'échangeur d'une sous-station est le générateur de son secondaire.
    public static bool estGenerateur(SchemaItem it) => fonction(it) == Fonction.Production || estSousStation(it);
    /// Échangeur d'une sous-station (« sous-station » écrit dans son info).
    public static bool estSousStation(SchemaItem it) => it.kind == SymbolKind.echangeur && Assistant.norm(it.info).Contains("sous station");
    /// Raccords du côté « production » d'un générateur (secondaire pour une sous-station, eau du chauffage pour une chaudière bois).
    public static List<int> portsGenerateur(SchemaItem it) => it.kind == SymbolKind.echangeur ? [2, 3] : [0, 1];
    /// Vanne condamnée : cadenassée ou sans poignée (seule vanne admise vers un vase).
    public static bool condamnee(SchemaItem it) { var t = Assistant.norm(it.info + " " + it.label); return t.Contains("condamn") || t.Contains("cadenas") || t.Contains("sans poignee"); }
    public static bool vitesseVariable(SchemaItem it) => Assistant.norm(it.info).Contains("vitesse variable");
    public static bool estPompe(SchemaItem it) => it.kind == SymbolKind.pompe || it.kind == SymbolKind.pompeDouble;
    public static bool estFamilleAller(PipeRole? r) => r == PipeRole.aller || r == PipeRole.egAller || r == PipeRole.recup || r == PipeRole.ecs || r == PipeRole.vapeur;
    public static bool estFamilleRetour(PipeRole? r) => r == PipeRole.retour || r == PipeRole.egRetour || r == PipeRole.condensats;

    // MARK: - Parcours

    /// Suit les circulations depuis les raccords `ports` d'un organe. On entre dans chaque organe rencontré ; on le traverse
    /// (vers les autres raccords de son groupe) seulement si `traversable` l'accepte. Rend les arrivées (organe, raccord d'entrée).
    public HashSet<(string id, int port)> parcourir(SchemaItem depart, IEnumerable<int> ports, Func<SchemaItem, bool> traversable)
    {
        var vus = new HashSet<(string, int)>();
        var file = new Queue<(SchemaItem it, int port)>();
        foreach (var p in ports) foreach (var (_, v, q) in liaisons(depart, p)) file.Enqueue((v, q));
        while (file.Count > 0)
        {
            var (x, q) = file.Dequeue();
            if (!vus.Add((x.id, q))) continue;
            if (x.id == depart.id || !traversable(x)) continue;
            foreach (var o in sorties(x.kind, q))
                foreach (var (_, v, r) in liaisons(x, o)) file.Enqueue((v, r));
        }
        return vus;
    }
    /// Organes atteints (une fois chacun) depuis des raccords donnés.
    public List<SchemaItem> atteints(SchemaItem depart, IEnumerable<int> ports, Func<SchemaItem, bool> traversable) =>
        parcourir(depart, ports, traversable).Select(a => a.id).Distinct().Select(item).OfType<SchemaItem>().ToList();

    /// Conduite d'expansion : relie un générateur au vase, sans débit (ne compte pas comme une branche du circuit).
    public static bool estExpansion(SchemaPipe p) => p.label == "Expansion";

    /// Branche morte : ce qui part d'un piquage sans revenir dans le circuit (instrument, vase et sa purge, vidange, remplissage, purge).
    public bool brancheMorte(SchemaItem noeud, SchemaPipe pipe)
    {
        if (estExpansion(pipe)) return true;
        var vus = new HashSet<string> { noeud.id };
        var pile = new Stack<(SchemaItem it, string venu)>();
        if (item(pipe.from == noeud.id ? pipe.to : pipe.from) is { } d) pile.Push((d, pipe.id));
        while (pile.Count > 0)
        {
            var (x, venu) = pile.Pop();
            if (!vus.Add(x.id)) return false;                 // la branche se referme : elle revient dans le circuit
            if (vus.Count > 16) return false;
            var f = fonction(x);
            if (estGenerateur(x) || f is Fonction.Emission or Fonction.Decouplage or Fonction.Stockage or Fonction.Pompage or Fonction.Echange) return false;
            foreach (var l in liaisons(x).Where(l => l.pipe.id != venu && !estExpansion(l.pipe)))
            {
                if (l.vers.id == noeud.id) return false;
                pile.Push((l.vers, l.pipe.id));
            }
        }
        return true;
    }
    /// Vrai té de circuit (au moins deux branches actives en plus de celle par laquelle on arrive).
    public bool vraiTe(SchemaItem noeud, SchemaPipe arrivee) => liaisons(noeud).Count(l => l.pipe.id != arrivee.id && !brancheMorte(noeud, l.pipe)) >= 2;

    /// Organe en série (ses deux côtés ne se rejoignent que par lui) ou en dérivation (un autre chemin relie ses deux côtés).
    /// Exemple : un ballon à deux piquages en série sur le retour ajoute du volume ; en dérivation avec des tés proches, il découple.
    public bool enSerie(SchemaItem it)
    {
        var g = groupes(it.kind).FirstOrDefault(x => x.Count >= 2 && x.Count(p => liaisons(it, p).Count > 0) >= 2);
        if (g == null) return false;
        var relies = g.Where(p => liaisons(it, p).Any(l => !brancheMorte(it, l.pipe))).ToList();
        if (relies.Count != 2) return false;
        var (a, b) = (relies[0], relies[1]);
        // En dérivation : ses deux côtés se rejoignent à la fois par la production (sans émetteur) et par la distribution (sans générateur)
        var parProduction = parcourir(it, [a], x => x.id != it.id && x.kind != SymbolKind.vanneNF && fonction(x) != Fonction.Emission).Contains((it.id, b));
        var parDistribution = parcourir(it, [a], x => x.id != it.id && x.kind != SymbolKind.vanneNF && !estGenerateur(x)).Contains((it.id, b));
        return !(parProduction && parDistribution);
    }

    /// Circuits : organes reliés par des conduites, en respectant les groupes de raccords (un ballon sépare le sanitaire du chauffage).
    public List<HashSet<string>> circuits()
    {
        var parent = new Dictionary<string, string>();
        string Racine(string x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
        void Unir(string a, string b) { var ra = Racine(a); var rb = Racine(b); if (ra != rb) parent[ra] = rb; }
        string Sommet(SchemaItem it, int port)
        {
            var gs = groupes(it.kind);
            var g = gs.FindIndex(x => x.Contains(port));
            var k = it.id + "#" + (g < 0 ? "p" + port : g.ToString());
            parent.TryAdd(k, k);
            return k;
        }
        foreach (var it in s.items) foreach (var p in portsHydro(it.kind)) Sommet(it, p);
        foreach (var p in s.pipes.Where(p => p.role != PipeRole.signal))
            if (item(p.from) is { } a && item(p.to) is { } b) Unir(Sommet(a, p.fromPort), Sommet(b, p.toPort));
        return parent.Keys.GroupBy(Racine).Select(g => g.Select(k => k[..k.IndexOf('#')]).ToHashSet()).Where(h => h.Count > 1).ToList();
    }
}
