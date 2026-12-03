using System.Text.RegularExpressions;
using Xunit;

namespace Virex.Session.Tests;

/// <summary>CLAUDE.md et AGENTS.md disent la même chose (seul le nom de l'agent change) et renvoient au protocole.</summary>
public class ReglesCommunesTests
{
    public static string Racine()
    {
        var d = AppContext.BaseDirectory;
        while (d != null && !File.Exists(Path.Combine(d, "collab", "PROTOCOLE.md"))) d = Path.GetDirectoryName(d);
        Assert.NotNull(d);
        return d!;
    }

    static string Normaliser(string s) => Regex.Replace(s.Replace("\r\n", "\n"), "Claude Code|Claude|Codex", "AGENT");

    [Fact]
    public void Agents_et_claude_disent_la_meme_chose()
    {
        var r = Racine();
        var claude = Normaliser(File.ReadAllText(Path.Combine(r, "CLAUDE.md")));
        var agents = Normaliser(File.ReadAllText(Path.Combine(r, "AGENTS.md")));
        Assert.True(claude == agents, "AGENTS.md doit rester la copie de CLAUDE.md (seuls « Claude » et « Codex » changent) : reporter la modification dans les deux.");
    }

    [Fact]
    public void Les_deux_renvoient_au_protocole_et_ses_fichiers_existent()
    {
        var r = Racine();
        foreach (var f in new[] { "CLAUDE.md", "AGENTS.md" })
            Assert.Contains("collab/PROTOCOLE.md", File.ReadAllText(Path.Combine(r, f)));
        var protocole = File.ReadAllText(Path.Combine(r, "collab", "PROTOCOLE.md"));
        foreach (Match m in Regex.Matches(protocole, @"`((?:collab|tools|\.claude|\.github)/[^`\s<>]+?\.(?:md|json|sh|ps1))`"))
        {
            if (m.Groups[1].Value == ".claude/settings.json") continue;   // volontairement absent tant que le hook n'est pas activé (PROTOCOLE § 8)
            Assert.True(File.Exists(Path.Combine(r, m.Groups[1].Value)), $"PROTOCOLE.md cite {m.Groups[1].Value}, absent du dépôt");
        }
    }

    [Fact]
    public void Registre_des_fonctions_coherent()
    {
        var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(Racine(), "collab", "fonctions.json"))).RootElement;
        var etats = doc.GetProperty("etats").EnumerateArray().Select(e => e.GetString()!).ToHashSet();
        var ids = new HashSet<string>();
        foreach (var f in doc.GetProperty("fonctions").EnumerateArray())
        {
            var id = f.GetProperty("id").GetString()!;
            Assert.True(ids.Add(id), $"identifiant en double : {id}");
            Assert.Contains(f.GetProperty("main").GetString(), new[] { "présent", "absent", "partiel" });
            foreach (var os in new[] { "mac", "windows" })
            {
                var e = f.GetProperty(os);
                var etat = e.GetProperty("etat").GetString()!;
                Assert.True(etats.Contains(etat), $"{id}/{os} : état inconnu « {etat} »");
                Assert.False(string.IsNullOrWhiteSpace(e.GetProperty("preuve").GetString()), $"{id}/{os} : preuve manquante");
                if (etat is "écrit" or "construit" or "installé" or "reçu")
                    Assert.False(string.IsNullOrWhiteSpace(e.GetProperty("sha").GetString()), $"{id}/{os} : « {etat} » sans SHA");
                if (etat == "intégré") Assert.Equal("présent", f.GetProperty("main").GetString());
            }
        }
        Assert.NotEmpty(ids);
    }

    [Fact]
    public void Exemple_de_hook_lance_seulement_la_lecture_courte()
    {
        var r = Racine();
        var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(r, ".claude", "settings.exemple.json"))).RootElement;
        var commandes = doc.GetProperty("hooks").GetProperty("SessionStart").EnumerateArray()
            .SelectMany(m => m.GetProperty("hooks").EnumerateArray()).Select(h => h.GetProperty("command").GetString()!).ToList();
        Assert.Single(commandes);
        Assert.Contains("tools/session.sh\" start --court", commandes[0]);   // jamais start complet, finish ni --publier dans un hook
        Assert.DoesNotContain("--publier", commandes[0]);
        Assert.DoesNotContain("--actualiser", commandes[0]);
    }
}
