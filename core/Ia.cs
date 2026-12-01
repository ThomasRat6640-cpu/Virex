// IA embarquée, commune à toutes les apps (Mac, Windows, et toute future app .NET) : sans clé d'accès et sans internet.
// Le moteur (llama.cpp, programme llama-server) et le modèle (Qwen3.5 4B, fichiers GGUF) sont livrés avec l'app, dans un dossier « ia » :
//   ia/modele.gguf, ia/vision.gguf, et le moteur de la plateforme : ia/moteur-arm64 (Mac Apple Silicon), ia/moteur-x64 (Mac Intel),
//   ia/moteur-win-x64 (Windows). Ce dossier se remplit avec tools/telecharger_ia.sh (Mac) ou tools/telecharger_ia.ps1 (Windows).
// L'IA ne calcule rien et ne donne aucun chiffre : elle comprend une demande et rend un texte ou une fiche ; le cœur fait le reste.
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Nodes;
using static Virex.Core.PidGen;

namespace Virex.Core;

public static class MoteurIA
{
    public sealed class Erreur(string message) : Exception(message);

    const int port = 47811;
    static readonly string adresse = $"http://127.0.0.1:{port}";
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromMinutes(5) };
    static readonly object verrou = new();
    static Process? processus;
    static string? dossierChoisi;

    static MoteurIA() { AppDomain.CurrentDomain.ProcessExit += (_, _) => arreter(); }

    /// Programme du moteur pour la plateforme qui tourne.
    static string binaire(string d)
    {
        if (OperatingSystem.IsWindows()) return Path.Combine(d, "moteur-win-x64", "llama-server.exe");
        var arch = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "arm64" : "x64";
        return Path.Combine(d, OperatingSystem.IsMacOS() ? $"moteur-{arch}" : $"moteur-linux-{arch}", "llama-server");
    }
    static bool complet(string? d) => d != null && File.Exists(Path.Combine(d, "modele.gguf")) && File.Exists(binaire(d));

    /// Dossier « ia » : celui donné par l'app, sinon à côté du programme, sinon dans le dossier courant (développement).
    public static string? dossier(string? propose = null)
    {
        if (complet(propose)) return dossierChoisi = propose;
        if (complet(dossierChoisi)) return dossierChoisi;
        foreach (var d in new[] { Path.Combine(AppContext.BaseDirectory, "ia"), Path.Combine(Directory.GetCurrentDirectory(), "ia") })
            if (complet(d)) return dossierChoisi = d;
        return null;
    }

    /// L'IA est-elle livrée avec cette app ? (réponse immédiate, sans lancer le moteur)
    public static bool disponible(string? propose = null) => dossier(propose) != null;

    static bool repond()
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            return http.GetAsync(adresse + "/health", cts.Token).GetAwaiter().GetResult().IsSuccessStatusCode;
        }
        catch { return false; }
    }

    /// Lance le moteur s'il ne tourne pas, puis attend que le modèle soit chargé (quelques secondes, 2 minutes au plus).
    public static bool demarrer(string? propose = null)
    {
        var d = dossier(propose);
        if (d == null) return false;
        if (repond()) return true;
        lock (verrou)
        {
            if (processus is not { HasExited: false })
            {
                var args = new List<string> { "-m", Path.Combine(d, "modele.gguf"), "--host", "127.0.0.1", "--port", port.ToString(CultureInfo.InvariantCulture),
                                              "-c", "8192", "--parallel", "1", "--jinja", "--reasoning", "off", "--no-webui" };
                var vision = Path.Combine(d, "vision.gguf");
                if (File.Exists(vision)) { args.Add("--mmproj"); args.Add(vision); }
                var psi = new ProcessStartInfo(binaire(d)) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = Path.GetDirectoryName(binaire(d))! };
                foreach (var a in args) psi.ArgumentList.Add(a);
                try { processus = Process.Start(psi); } catch { return false; }
                if (processus == null) return false;
                // Les sorties du moteur sont lues et jetées (sinon il se bloque quand le tampon est plein).
                processus.OutputDataReceived += (_, _) => { }; processus.ErrorDataReceived += (_, _) => { };
                processus.BeginOutputReadLine(); processus.BeginErrorReadLine();
            }
        }
        for (int k = 0; k < 240; k++)
        {
            Thread.Sleep(500);
            if (repond()) return true;
            lock (verrou) if (processus is not { HasExited: false }) return false;
        }
        return false;
    }

    /// Arrête le moteur (à appeler quand l'app se ferme ; fait aussi à la sortie du programme).
    public static void arreter()
    {
        lock (verrou)
        {
            try { if (processus is { HasExited: false }) processus.Kill(entireProcessTree: true); } catch { }
            processus = null;
        }
    }

    /// Pose une question au modèle. `images` : JPEG ou PNG. `json` : la réponse est un objet JSON ; `schema` : sa forme exacte (schéma JSON).
    public static string demander(string consigne, string texte, IEnumerable<byte[]>? images = null, bool json = false, int jetons = 500, string? propose = null, JsonObject? schema = null,
                                  IEnumerable<(string role, string texte)>? historique = null, double temperature = 0)
    {
        if (!disponible(propose)) throw new Erreur("L'IA n'est pas livrée avec cette version de l'app (dossier ia absent).");
        if (!demarrer(propose)) throw new Erreur("Le moteur de l'IA n'a pas pu démarrer sur cet ordinateur.");
        var parts = (images ?? []).Select(img => (JsonNode)new JsonObject { ["type"] = "image_url", ["image_url"] = new JsonObject { ["url"] = "data:image/jpeg;base64," + Convert.ToBase64String(img) } }).ToList();
        parts.Add(new JsonObject { ["type"] = "text", ["text"] = texte });
        var contenu = new JsonArray(parts.ToArray());
        var corps = new JsonObject
        {
            ["temperature"] = temperature, ["max_tokens"] = jetons, ["cache_prompt"] = true,
            ["chat_template_kwargs"] = new JsonObject { ["enable_thinking"] = false },
        };
        var messages = new List<JsonNode> { new JsonObject { ["role"] = "system", ["content"] = consigne } };
        foreach (var (role, t) in historique ?? []) messages.Add(new JsonObject { ["role"] = role == "assistant" ? "assistant" : "user", ["content"] = t });
        messages.Add(new JsonObject { ["role"] = "user", ["content"] = contenu });
        corps["messages"] = new JsonArray(messages.ToArray());
        if (schema != null) corps["response_format"] = new JsonObject { ["type"] = "json_schema", ["json_schema"] = new JsonObject { ["name"] = "reponse", ["schema"] = schema.DeepClone() } };
        else if (json) corps["response_format"] = new JsonObject { ["type"] = "json_object" };
        HttpResponseMessage rep;
        try { rep = http.PostAsync(adresse + "/v1/chat/completions", new StringContent(corps.ToJsonString(), Encoding.UTF8, "application/json")).GetAwaiter().GetResult(); }
        catch (Exception e) { throw new Erreur("L'IA n'a pas répondu. " + e.Message); }
        var obj = JsonNode.Parse(rep.Content.ReadAsStringAsync().GetAwaiter().GetResult()) as JsonObject;
        var message = obj?["choices"]?[0]?["message"]?["content"]?.GetValue<string>();
        if (!rep.IsSuccessStatusCode || message == null) throw new Erreur("L'IA a rendu une erreur. " + (obj?["error"]?["message"]?.GetValue<string>() ?? ""));
        return message.Trim();
    }
}

/// Ce que l'IA sait faire pour l'app : mêmes consignes et même lecture des réponses sur toutes les plateformes.
public static class Ia
{
    // MARK: Assistant de l'accueil

    public sealed record Reponse(string texte, List<string> calculateurs, string schema);

    /// Consigne de l'assistant : il répond en 1 à 3 phrases et renvoie vers les calculateurs du catalogue.
    public static string consigneAssistant => $$"""
        Tu es l'assistant de Virex, une application de calculs pour les professionnels de l'énergie : génie climatique, froid, solaire thermique et photovoltaïque, électricité, enveloppe thermique. Tu réponds en français simple.
        L'utilisateur écrit une demande. Tu rends UNIQUEMENT un objet JSON avec trois clés :
        - "reponse" : 1 à 3 phrases courtes qui expliquent la notion ou disent quel calcul faire. Ne donne AUCUN résultat chiffré de dimensionnement : un résultat se calcule avec un calculateur.
        - "calculateurs" : de 0 à 4 identifiants pris dans la liste ci-dessous, les plus utiles d'abord. Recopie l'identifiant exact. Liste vide si aucun ne convient.
        - "schema" : si l'utilisateur veut dessiner un schéma hydraulique ou frigorifique, la description de l'installation en une ligne, avec des mots simples séparés par des virgules (exemple : « pompe à chaleur, 2 circuits plancher chauffant, ballon ECS ») ; sinon une chaîne vide.
        Liste des calculateurs (identifiant | titre) :
        {{string.Join("\n", Catalog.all.Select(c => $"{c.id} | {c.title}"))}}
        """;

    /// Lit la réponse JSON de l'assistant ; ne garde que des calculateurs qui existent.
    public static Reponse lireReponse(string brut)
    {
        if (JsonNode.Parse(brut) is not JsonObject d) throw new MoteurIA.Erreur("L'IA n'a pas rendu une réponse lisible. Reformulez la demande.");
        var ids = (d["calculateurs"] as JsonArray ?? []).Select(x => x is JsonValue v && v.TryGetValue<string>(out var s) ? s.Trim() : "")
            .Where(id => Catalog.calculator(id) != null).Distinct().Take(4).ToList();
        string txt(string k) => d[k] is JsonValue v && v.TryGetValue<string>(out var s) ? s.Trim() : "";
        return new Reponse(txt("reponse"), ids, txt("schema"));
    }

    /// Consigne de la conversation : on discute comme avec une IA classique, en restant dans le métier de l'énergie.
    public static string consigneConversation => $$"""
        Tu es l'IA de Virex, une application pour les professionnels de l'énergie : génie climatique, froid, solaire thermique et photovoltaïque, électricité, enveloppe thermique. Tu fonctionnes sur l'ordinateur de l'utilisateur, sans internet.
        Tu discutes avec un technicien, en français simple, comme un collègue expérimenté : tu expliques, tu donnes des méthodes, des ordres de grandeur courants, des points de vigilance, et tu réponds aux questions de suite en tenant compte de ce qui a été dit avant.
        Règles :
        - Réponses claires et assez courtes (2 à 8 phrases), avec une liste à tirets si c'est plus lisible.
        - Pour un dimensionnement précis (puissance, section, débit, volume…), donne la méthode et renvoie vers le bon calculateur de Virex : c'est lui qui fait le calcul et la note.
        - Si tu ne sais pas, dis-le. N'invente ni norme, ni référence de matériel, ni chiffre précis.
        Rappels du métier (à respecter) :
        - Chaudière à condensation : elle condense quand l'eau de retour est froide (sous 55 °C environ) ; c'est voulu, c'est là qu'elle a son meilleur rendement. Un retour trop chaud l'empêche de condenser.
        - Cycles courts : chaudière surdimensionnée, débit trop faible, régulation ou hystérésis mal réglée, petit volume d'eau ; jamais « à cause de la condensation ».
        - Pompe à chaleur : meilleur COP avec un départ d'eau bas (plancher chauffant, 35 °C) ; un ballon tampon garantit son débit minimal.
        - Un circuit hydraulique fermé a un vase d'expansion, une soupape de sécurité et un clapet au refoulement de chaque pompe.
        - Un tarage ou un réglage usuel (soupape, vase, température) s'écrit « valeur par défaut, à vérifier » ; une puissance ou une HMT ne s'invente jamais.
        Tu rends UNIQUEMENT un objet JSON avec trois clés :
        - "reponse" : ta réponse (texte, retours à la ligne permis).
        - "calculateurs" : de 0 à 3 identifiants utiles pris dans la liste ci-dessous (identifiant exact), sinon liste vide.
        - "schema" : si l'utilisateur veut dessiner un schéma hydraulique, la description de l'installation en une ligne ; sinon une chaîne vide.
        Liste des calculateurs (identifiant | titre) :
        {{string.Join("\n", Catalog.all.Select(c => $"{c.id} | {c.title}"))}}
        """;

    /// Conversation : `historique` = échanges précédents (rôle « user » ou « assistant », texte), du plus ancien au plus récent.
    /// On garde les 12 derniers messages : le modèle est petit, sa mémoire de travail aussi.
    public static Reponse discuter(IEnumerable<(string role, string texte)> historique, string question, string? dossier = null)
    {
        var h = historique.TakeLast(12).ToList();
        var texte = questionAvecSavoir(question, h);
        // Question sur un organe connu : on veut la réponse juste, pas de la variété (le modèle brode moins à basse température).
        var brut = MoteurIA.demander(consignePourQuestion(question), texte, json: true, jetons: 900, propose: dossier, historique: h, temperature: texte == question ? 0.3 : 0.1);
        try { return lireReponse(brut); }
        catch (Exception) when (brut.Length > 0 && !brut.TrimStart().StartsWith("{")) { return new Reponse(brut, [], ""); }   // réponse en texte simple : gardée telle quelle
    }

    /// Consigne de la conversation, avec le savoir de lecture du froid quand la question parle de froid (sous-domaines de la question seulement).
    public static string consignePourQuestion(string question) =>
        Froid.SavoirFroid.domaines(question) is { Count: > 0 } d ? consigneConversation + "\n" + Froid.SavoirFroid.pour(d) : consigneConversation;

    /// Une demande de froid écrite se dessine sans l'IA : les briques de froid la lisent directement (core/Froid). L'IA n'y ajouterait
    /// que du risque (fiche hydraulique, fluide inventé). Renvoie null si la demande n'est pas du froid.
    public static (Schema, SchemaGenerator.Comprehension)? froidSansIa(string description, string? nom = null)
    {
        var lf = Froid.Demande.lire(Assistant.norm(description));
        if (!lf.Froid) return null;
        return SchemaGenerator.generer(description, nom);
    }

    public static Reponse assistant(string question, string? dossier = null) =>
        lireReponse(MoteurIA.demander(Froid.SavoirFroid.domaines(question) is { Count: > 0 } d ? consigneAssistant + "\n" + Froid.SavoirFroid.pour(d) : consigneAssistant, questionAvecSavoir(question), json: true, jetons: 400, propose: dossier));

    /// Message envoyé au modèle : la question, puis le savoir du métier qui la concerne (rôle des organes nommés, core/IaSavoir.cs).
    /// Le savoir va avec la question et pas dans la consigne : le petit modèle le suit mieux (il brode moins), et la consigne,
    /// identique d'une question à l'autre, reste en cache dans le moteur. Les apps gardent la question seule dans l'historique.
    /// Question de suite qui ne nomme rien (« et pourquoi là ? ») : le savoir du dernier message de l'utilisateur.
    public static string questionAvecSavoir(string question, IEnumerable<(string role, string texte)>? historique = null)
    {
        var savoir = SavoirHydro.pourQuestion(question);
        if (savoir == "") savoir = SavoirHydro.pourQuestion((historique ?? []).Where(m => m.role != "assistant").Select(m => m.texte).LastOrDefault() ?? "");
        return savoir == "" ? question : question + "\n\n" + savoir;
    }

    // MARK: Lecture d'un plan en mots (pour le générateur par mots)

    public sealed record Lecture(string description, List<string> aVerifier);

    /// Rappel de forme pour le petit modèle, ajouté à la demande.
    const string forme = " Forme attendue, à titre d'exemple seulement : « pompe à chaleur 12 kW, 6 radiateurs, ballon ECS 300 L ». Écris le nombre en chiffre (« 6 radiateurs »), jamais la lettre N. Pas de titre devant les mots, pas de guillemets. Chaque « À vérifier : » sur sa propre ligne.";

    /// Sépare la réponse : la ligne de description (nettoyée), puis les lignes « À vérifier ».
    public static Lecture decouper(string texte)
    {
        var morceaux = System.Text.RegularExpressions.Regex.Split(texte, "à vérifier", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        var rognure = " :;,.-–\n\t".ToCharArray();
        var premiere = morceaux[0].Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l != "") ?? "";
        // Un petit modèle recopie les titres de la consigne et met des guillemets : on les retire.
        foreach (var titre in new[] { "production", "découplage", "émetteurs", "eau chaude", "régime de température", "froid à détente directe" })
            premiere = System.Text.RegularExpressions.Regex.Replace(premiere, System.Text.RegularExpressions.Regex.Escape(titre) + " :", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        premiere = premiere.Replace("«", "").Replace("»", "").Replace(";", ",");
        premiere = string.Join(", ", premiere.Split(',').Select(x => x.Trim()).Where(x => x != "")).Trim(rognure);
        if (premiere == "") throw new MoteurIA.Erreur("L'IA n'a rien reconnu sur ce plan.");
        return new Lecture(premiere, morceaux.Skip(1).Select(m => m.Trim(rognure)).Where(m => m != "").ToList());
    }

    public static Lecture lirePlan(byte[] image, string? dossier = null) =>
        decouper(MoteurIA.demander(SchemaGenerator.consigneLecturePlan, "Voici le plan. Décris l'installation comme demandé." + forme, [image], jetons: 700, propose: dossier));

    public static Lecture reformuler(string description, string? dossier = null) =>
        decouper(MoteurIA.demander(SchemaGenerator.consigneLecturePlan, $"Il n'y a pas de plan. Voici la description écrite par l'utilisateur :\n« {description} »\nRéécris-la comme demandé. Garde toutes les valeurs écrites, n'en ajoute aucune." + forme, jetons: 500, propose: dossier));

    // MARK: Schéma composé par l'IA

    const string demandePlan = "Voici le plan. Remplis la fiche d'après ce que tu vois : compte d'abord les générateurs (zone production), puis chaque départ avec son nom et son nombre d'émetteurs.";

    /// L'IA range la description (ou le plan) dans une fiche ; le cœur compose et trace le schéma.
    public static (Schema, SchemaGenerator.Comprehension) composer(string? description, byte[]? image = null, string? nom = null, string? dossier = null)
    {
        var (s, c, _) = composerFiche(description, image, nom, dossier);
        return (s, c);
    }

    /// Même chose, avec la fiche rangée par l'IA (gardée dans le fil du plan pour les modifications ; null pour le froid lu sans l'IA).
    public static (Schema, SchemaGenerator.Comprehension, JsonObject?) composerFiche(string? description, byte[]? image = null, string? nom = null, string? dossier = null)
    {
        if (image == null && description is { } dfr && froidSansIa(dfr, nom) is { } rf)
        {
            if (rf.Item1.items.Count == 0) throw new MoteurIA.Erreur(rf.Item2.questions.FirstOrDefault(q => q.StartsWith("Montage de froid")) ?? "Montage de froid non reconnu.");
            return (rf.Item1, rf.Item2, null);
        }
        var consigne = PidCompose.consignePour(description, plan: image != null);
        var question = image != null ? demandePlan : description ?? "";
        var aide = image != null ? "Essayez avec une photo plus nette, ou décrivez l'installation par écrit." : "Reformulez la description.";
        // Un petit modèle s'égare parfois dans une longue analyse : une deuxième demande, plus courte, le ramène à la fiche.
        JsonObject? fiche = null;
        foreach (var (q, jetons) in new[] { (question, 1500), (question + "\nRéponds UNIQUEMENT par la fiche JSON, sans analyse ; remarques : 3 au plus.", 2500) })
        {
            try { fiche = JsonNode.Parse(MoteurIA.demander(consigne, q, image != null ? [image] : null, json: true, jetons: jetons, propose: dossier)) as JsonObject; }
            catch (System.Text.Json.JsonException) { fiche = null; }
            if (fiche != null) break;
        }
        if (fiche == null) throw new MoteurIA.Erreur("L'IA n'a pas rendu une fiche lisible. " + aide);
        var (s, c) = PidCompose.composer(PidCompose.lire(fiche), nom ?? (description is { } t ? t[..Math.Min(60, t.Length)] : "Schéma composé"));
        if (s.items.Count == 0) throw new MoteurIA.Erreur("L'IA n'a rien reconnu à dessiner. " + aide);
        return (s, c, fiche);
    }
}
