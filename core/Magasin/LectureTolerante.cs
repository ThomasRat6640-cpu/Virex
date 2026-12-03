// Lecture tolérante d'un fichier de données (anomalie V-01) : un élément illisible ne fait jamais perdre les autres.
// Utilisée par le magasin Windows ; le magasin Mac a la même règle en Swift (Store.swift).
// Le contrat JSON est celui de System.Text.Json (noms, convertisseurs, options) : on lit propriété par propriété,
// chaque liste de la racine élément par élément ; les champs inconnus (version plus récente) sont gardés et réécrits.
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

namespace Virex.Core.Magasin;

/// <summary>Un élément illisible : sa collection (propriété de la racine), sa position (-1 : la propriété entière), son JSON d'origine.</summary>
public sealed record Rejet(string Collection, int Position, string Json, string Erreur);

/// <summary>Résultat d'une lecture : la valeur lue (sans les éléments rejetés) et les rejets.</summary>
public sealed class Lecture<T> where T : class
{
    public required T Valeur { get; init; }
    public List<Rejet> Rejets { get; } = [];
    /// <summary>JSON d'origine de chaque objet lu, pour réécrire ses champs inconnus.</summary>
    internal ConditionalWeakTable<object, JsonObject> Originaux { get; } = new();
    public bool Complete => Rejets.Count == 0;
}

public static class LectureTolerante
{
    static readonly ConditionalWeakTable<JsonSerializerOptions, JsonSerializerOptions> Preparees = new();
    /// <summary>JSON brut des rejets, lisible (accents non échappés).</summary>
    static readonly JsonSerializerOptions Brut = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Même contrat que les options de l'appelant, avec le résolveur standard (les options d'origine ne sont pas modifiées).</summary>
    [RequiresUnreferencedCode("Réflexion")]
    [RequiresDynamicCode("Réflexion")]
    static JsonSerializerOptions Preparer(JsonSerializerOptions o) =>
        o.TypeInfoResolver != null ? o : Preparees.GetValue(o, x => new JsonSerializerOptions(x) { TypeInfoResolver = new DefaultJsonTypeInfoResolver() });

    /// <summary>
    /// null si ce n'est pas un objet JSON, ou si la liste obligatoire (par exemple « Projects ») est absente, nulle ou n'est pas un
    /// tableau : ce n'est alors pas un fichier de données, il ne doit ni ouvrir un magasin vide ni remplacer une copie validée.
    /// </summary>
    [RequiresUnreferencedCode("Réflexion de System.Text.Json sur la classe des données")]
    [RequiresDynamicCode("Réflexion de System.Text.Json sur la classe des données")]
    public static Lecture<T>? Lire<T>(string json, JsonSerializerOptions options, string listeObligatoire) where T : class, new()
    {
        options = Preparer(options);
        JsonObject? racine;
        try { racine = JsonNode.Parse(json) as JsonObject; }
        catch (JsonException) { return null; }
        if (racine == null || Trouver(racine, listeObligatoire, options) is not JsonArray) return null;

        var info = options.GetTypeInfo(typeof(T));
        var valeur = (T)(info.CreateObject?.Invoke() ?? new T());
        var lecture = new Lecture<T> { Valeur = valeur };
        foreach (var p in info.Properties)
        {
            if (p.Set == null) continue;
            var noeud = Trouver(racine, p.Name, options);
            if (noeud == null && !racine.ContainsKey(p.Name)) continue;   // absente (ancien format) : valeur par défaut
            var element = TypeElement(p.PropertyType);
            if (element != null && noeud is JsonArray tableau)
            {
                var liste = (System.Collections.IList)Activator.CreateInstance(p.PropertyType)!;
                for (int k = 0; k < tableau.Count; k++)
                {
                    try
                    {
                        var e = tableau[k] is null ? null : tableau[k]!.Deserialize(element, options);
                        if (e == null && !ElementNullAutorise(p)) throw new JsonException("élément nul dans une liste qui n'en accepte pas");
                        if (Invalide(e, options, 0) is { } chemin) throw new JsonException($"valeur nulle interdite : {chemin}");
                        liste.Add(e);
                        Retenir(lecture, e, tableau[k], options);
                    }
                    catch (Exception ex) when (ex is JsonException or InvalidOperationException or NotSupportedException or FormatException or ArgumentException)
                    {
                        lecture.Rejets.Add(new Rejet(p.Name, k, tableau[k]?.ToJsonString(Brut) ?? "null", ex.Message));
                    }
                }
                p.Set(valeur, liste);
            }
            else
            {
                try
                {
                    var v = noeud is null ? null : noeud.Deserialize(p.PropertyType, options);
                    if (v == null && !NullAutorise(p)) throw new JsonException("valeur nulle pour une propriété obligatoire");
                    if (Invalide(v, options, 0) is { } chemin) throw new JsonException($"valeur nulle interdite : {chemin}");
                    if (v != null || !p.PropertyType.IsValueType) p.Set(valeur, v);
                    Retenir(lecture, v, noeud, options);
                }
                catch (Exception ex) when (ex is JsonException or InvalidOperationException or NotSupportedException or FormatException or ArgumentException)
                {
                    lecture.Rejets.Add(new Rejet(p.Name, -1, noeud?.ToJsonString(Brut) ?? "null", ex.Message));
                }
            }
        }
        lecture.Originaux.AddOrUpdate(valeur, (JsonObject)racine.DeepClone());   // champs inconnus de la racine
        return lecture;
    }

    /// <summary>
    /// Sérialisation standard, puis les champs inconnus lus à l'origine sont remis dans chaque objet encore présent.
    /// Les éléments rejetés ne sont PAS réécrits ici (le magasin les archive à part).
    /// </summary>
    [RequiresUnreferencedCode("Réflexion de System.Text.Json sur la classe des données")]
    [RequiresDynamicCode("Réflexion de System.Text.Json sur la classe des données")]
    public static string Ecrire<T>(T valeur, Lecture<T>? lecture, JsonSerializerOptions options) where T : class
    {
        options = Preparer(options);
        var noeud = JsonSerializer.SerializeToNode(valeur, options)!;
        if (lecture != null) Fusionner(noeud, valeur, lecture, options);
        return noeud.ToJsonString(options);
    }

    static JsonNode? Trouver(JsonObject o, string nom, JsonSerializerOptions options)
    {
        if (o.TryGetPropertyValue(nom, out var n)) return n;
        if (!options.PropertyNameCaseInsensitive) return null;
        foreach (var kv in o) if (string.Equals(kv.Key, nom, StringComparison.OrdinalIgnoreCase)) return kv.Value;
        return null;
    }

    /// <summary>Une propriété accepte-t-elle null ? Lu dans les annotations de nullabilité du code (Nullable activé).</summary>
    [RequiresUnreferencedCode("Réflexion")]
    static bool NullAutorise(JsonPropertyInfo p)
    {
        if (p.PropertyType.IsValueType) return Nullable.GetUnderlyingType(p.PropertyType) != null;
        var info = Nullabilite(p);
        return info == null || info.WriteState != NullabilityState.NotNull;   // code sans annotation : on n'invente pas d'interdiction
    }

    /// <summary>Les éléments d'une liste, ou les valeurs d'un dictionnaire (dernier argument générique), acceptent-ils null ?</summary>
    [RequiresUnreferencedCode("Réflexion")]
    static bool ElementNullAutorise(JsonPropertyInfo p)
    {
        var info = Nullabilite(p);
        return info == null || info.GenericTypeArguments.Length == 0 || info.GenericTypeArguments[^1].ReadState != NullabilityState.NotNull;
    }

    [RequiresUnreferencedCode("Réflexion")]
    static NullabilityInfo? Nullabilite(JsonPropertyInfo p) => p.AttributeProvider switch
    {
        PropertyInfo pi => new NullabilityInfoContext().Create(pi),
        FieldInfo fi => new NullabilityInfoContext().Create(fi),
        _ => null,
    };

    /// <summary>Chemin de la première valeur nulle interdite dans un objet lu (objets, listes et dictionnaires imbriqués), sinon null.</summary>
    [RequiresUnreferencedCode("Réflexion")]
    [RequiresDynamicCode("Réflexion")]
    static string? Invalide(object? v, JsonSerializerOptions options, int profondeur)
    {
        if (v == null || profondeur > 32) return null;
        var info = options.GetTypeInfo(v.GetType());
        if (info.Kind != JsonTypeInfoKind.Object) return null;
        foreach (var p in info.Properties)
        {
            if (p.Get == null) continue;
            var x = p.Get(v);
            if (x == null) { if (!NullAutorise(p)) return p.Name; continue; }
            if (x is System.Collections.IDictionary dico)
            {
                foreach (System.Collections.DictionaryEntry kv in dico)
                {
                    if (kv.Value == null && !ElementNullAutorise(p)) return $"{p.Name}[{kv.Key}]";
                    if (Invalide(kv.Value, options, profondeur + 1) is { } c) return $"{p.Name}[{kv.Key}].{c}";
                }
            }
            else if (x is System.Collections.IList liste)
            {
                for (int k = 0; k < liste.Count; k++)
                {
                    if (liste[k] == null && !ElementNullAutorise(p)) return $"{p.Name}[{k}]";
                    if (Invalide(liste[k], options, profondeur + 1) is { } c) return $"{p.Name}[{k}].{c}";
                }
            }
            else if (Invalide(x, options, profondeur + 1) is { } c) return $"{p.Name}.{c}";
        }
        return null;
    }

    static Type? TypeElement(Type t) =>
        t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>) ? t.GetGenericArguments()[0] : null;

    /// <summary>Retient le JSON d'origine d'un objet lu et de ses objets imbriqués (mêmes positions dans les listes).</summary>
    [RequiresUnreferencedCode("Réflexion")]
    [RequiresDynamicCode("Réflexion")]
    static void Retenir<T>(Lecture<T> l, object? v, JsonNode? n, JsonSerializerOptions options) where T : class
    {
        if (v == null || n is not JsonObject o) return;
        var info = options.GetTypeInfo(v.GetType());
        if (info.Kind != JsonTypeInfoKind.Object) return;
        l.Originaux.AddOrUpdate(v, (JsonObject)o.DeepClone());
        foreach (var p in info.Properties)
        {
            if (p.Get == null || Trouver(o, p.Name, options) is not { } enfant) continue;
            var valeurEnfant = p.Get(v);
            if (valeurEnfant is System.Collections.IDictionary dico && enfant is JsonObject jo)
            {
                foreach (System.Collections.DictionaryEntry kv in dico)
                    if (jo.TryGetPropertyValue(kv.Key.ToString()!, out var n2)) Retenir(l, kv.Value, n2, options);
            }
            else if (valeurEnfant is System.Collections.IList liste && enfant is JsonArray t)
                for (int k = 0; k < Math.Min(liste.Count, t.Count); k++) Retenir(l, liste[k], t[k], options);
            else Retenir(l, valeurEnfant, enfant, options);
        }
    }

    /// <summary>Ajoute à chaque objet sérialisé les clés de son JSON d'origine qu'il n'a pas (champs inconnus de cette version).</summary>
    [RequiresUnreferencedCode("Réflexion")]
    [RequiresDynamicCode("Réflexion")]
    static void Fusionner<T>(JsonNode? n, object? v, Lecture<T> l, JsonSerializerOptions options) where T : class
    {
        if (v == null || n is not JsonObject o) return;
        var info = options.GetTypeInfo(v.GetType());
        if (info.Kind != JsonTypeInfoKind.Object) return;
        if (l.Originaux.TryGetValue(v, out var origine))
        {
            var connus = info.Properties.Select(p => p.Name).ToHashSet(options.PropertyNameCaseInsensitive ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
            foreach (var kv in origine)
                if (!connus.Contains(kv.Key) && !o.ContainsKey(kv.Key)) o[kv.Key] = kv.Value?.DeepClone();
        }
        foreach (var p in info.Properties)
        {
            if (p.Get == null || !o.TryGetPropertyValue(p.Name, out var enfant)) continue;
            var valeurEnfant = p.Get(v);
            if (valeurEnfant is System.Collections.IDictionary dico && enfant is JsonObject jo)
            {
                foreach (System.Collections.DictionaryEntry kv in dico)
                    if (jo.TryGetPropertyValue(kv.Key.ToString()!, out var n2)) Fusionner(n2, kv.Value, l, options);
            }
            else if (valeurEnfant is System.Collections.IList liste && enfant is JsonArray t)
                for (int k = 0; k < Math.Min(liste.Count, t.Count); k++) Fusionner(t[k], liste[k], l, options);
            else Fusionner(enfant, valeurEnfant, l, options);
        }
    }
}
