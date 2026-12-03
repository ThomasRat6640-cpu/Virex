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
            Assert.True(File.Exists(Path.Combine(r, m.Groups[1].Value)), $"PROTOCOLE.md cite {m.Groups[1].Value}, absent du dépôt");
    }
}
