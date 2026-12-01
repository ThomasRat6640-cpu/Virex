// Rangement des plans en trois rubriques : Hydraulique (filtre eau chaude / eau glacée), Frigo, Électricité.
// Un plan hydraulique est rangé d'après ses conduites : aller/retour chauds, ECS, vapeur → eau chaude ; eau glacée → eau glacée ; les deux → mixte
// (visible sous les deux filtres).
namespace Virex.Core;

public static class Rubriques
{
    public const string eauChaude = "eauChaude", eauGlacee = "eauGlacee", mixte = "mixte", frigo = "frigo", elec = "elec";

    public static string de(Schema s)
    {
        if (s.kind == SchemaKind.frigorifique) return frigo;
        var roles = s.pipes.Select(p => p.role.name).ToHashSet();
        bool glacee = roles.Contains("egAller") || roles.Contains("egRetour") || s.items.Any(i => i.kind == SymbolKind.groupeFroid);
        bool chaude = roles.Overlaps(["aller", "retour", "ecs", "vapeur", "condensats"]) || s.items.Any(i => i.kind == SymbolKind.chaudiere);
        return glacee && chaude ? mixte : glacee ? eauGlacee : eauChaude;
    }

    /// Le plan va-t-il sous ce filtre de la rubrique Hydraulique (« tous », « eauChaude », « eauGlacee ») ?
    public static bool filtre(Schema s, string filtre) => de(s) is var r && r != frigo && (filtre == "tous" || r == filtre || r == mixte);
}
