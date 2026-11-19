// Savoir de lecture des schémas hydrauliques, appris avec Thomas sur ses plans d'exécution (bibliothèque HYDRO,
// doctrine hydraulique, charte NF E 04-051). Il est donné à l'IA embarquée chaque fois qu'elle regarde un plan.
// Ce fichier grandit : une règle de lecture apprise sur un plan va ici, en une ligne, sans nom de chantier.
namespace CalculLibre.Core;

public static class SavoirHydro
{
    /// Comment un hydraulicien lit un schéma (P&ID, schéma de principe, croquis). Texte court : le modèle est petit.
    public const string lecture = """
        Comment lire un schéma hydraulique (méthode d'un hydraulicien, pas d'un électricien) :
        1. Décompose avant de compter. À gauche, la PRODUCTION : chaudière (rectangle « CH »), pompe à chaleur (« PAC »), groupe froid (grand rectangle avec des ventilateurs ronds barrés d'une croix, souvent nommé « GF »), sous-station (échangeur). Au milieu, les COLLECTEURS : deux longs traits parallèles, l'aller et le retour. À droite, les DÉPARTS, un par ligne, chacun avec ses émetteurs.
        2. Un trait est un tuyau dans lequel l'eau circule ; toute boucle est fermée. Couleurs : eau glacée aller violet, eau glacée retour bleu foncé, chauffage aller rouge, retour orange, récupération de chaleur vert, eau froide sanitaire vert, eau chaude sanitaire rose.
        3. Symboles :
           - pompe = cercle avec un triangle inscrit, la pointe montre le refoulement ; pompe double = deux cercles côte à côte ;
           - vanne = deux triangles pointe contre pointe (nœud papillon) : vide = ouverte, noircie = fermée (vidange, remplissage) ;
           - vanne d'équilibrage = nœud papillon traversé d'une flèche en diagonale ; vanne motorisée = nœud papillon avec un « M » ; vanne 3 voies = trois triangles ;
           - clapet anti-retour = trait et triangle ; filtre à tamis = corps en Y avec un pot ;
           - manomètre = cercle « P », thermomètre = cercle « T », sonde = carré « ST » ; vase d'expansion = rond avec une membrane ; soupape = équerre avec un ressort ;
           - ballon (tampon, ballon froid, ballon ECS) = cuve haute aux bords arrondis, son nom écrit dedans ; bouteille de découplage = cuve étroite ;
           - batterie = carré barré d'une diagonale : signe « − » = batterie froide, signe « + » = batterie chaude. Un tunnel, une CTA ou un caisson regroupe ses batteries dans un cadre.
        4. Ce qu'on compte : les générateurs (un par machine dessinée), le découplage, et chaque départ avec son nom (écrit à côté : « Tunnel 1200 », « CTA 1 », « Radiateurs RDC ») et le nombre d'émetteurs qu'il alimente. Les vannes, clapets, filtres, manomètres, thermomètres, sondes, soupapes et vases ne se comptent pas.
        5. Un départ derrière son propre ballon reste UN départ, avec toutes ses batteries. Deux équipements derrière un même ballon forment un seul départ de 2.
        6. Lis le cartouche et la légende : ils donnent souvent le fluide, le régime de température et la puissance des groupes.
        7. Un volume écrit à côté d'un vase d'expansion (« 8 L », « 50 L ») n'est pas un ballon : il n'y a un ballon d'eau chaude sanitaire que si l'eau froide (vert) et l'eau chaude sanitaire (rose) y sont raccordées.
        8. Une puissance, un régime ou un volume ne se recopie que s'il est écrit sur le plan ; sinon laisse 0 ou vide. Compte les émetteurs un par un, sans arrondir.
        9. Recopie les textes lus tels quels (« 797 kW », « 5/-3 °C », « 500 L », « Tunnel 908 ») ; si un texte est illisible, ne devine pas : écris-le dans les remarques.
        """;
}
