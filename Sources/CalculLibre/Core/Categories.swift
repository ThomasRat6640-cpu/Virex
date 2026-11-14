import Foundation

enum Cat {
    // Génie climatique
    static let chauffage   = Category(id: "chauffage", name: "Chauffage", symbol: "flame", pole: "Génie climatique")
    static let ventilation = Category(id: "ventilation", name: "Traitement d'air", symbol: "wind", pole: "Génie climatique")
    static let froid       = Category(id: "froid", name: "Froid & Chambres froides", symbol: "snowflake", pole: "Génie climatique")
    static let solaire     = Category(id: "solaire", name: "Solaire thermique", symbol: "sun.max", pole: "Génie climatique")
    static let gaz         = Category(id: "gaz", name: "Gaz", symbol: "flame.circle", pole: "Génie climatique")
    // Plomberie
    static let plomberie   = Category(id: "plomberie", name: "Plomberie & Sanitaire", symbol: "drop", pole: "Plomberie")
    // Électricité
    static let electricite = Category(id: "electricite", name: "Électricité", symbol: "bolt", pole: "Électricité & Énergie")
    static let eclairage   = Category(id: "eclairage", name: "Éclairage & Solaire", symbol: "lightbulb", pole: "Électricité & Énergie")
    // Structure
    static let beton       = Category(id: "beton", name: "Béton armé", symbol: "square.stack.3d.up", pole: "Structure")
    static let acierBois   = Category(id: "acierbois", name: "Acier & Bois", symbol: "ruler", pole: "Structure")
    static let mecanique   = Category(id: "mecanique", name: "Mécanique", symbol: "gearshape.2", pole: "Structure")
    static let escaliers   = Category(id: "escaliers", name: "Escaliers & PMR", symbol: "stairs", pole: "Structure")
    // Enveloppe
    static let isolation   = Category(id: "isolation", name: "Isolation & Thermique", symbol: "thermometer.medium", pole: "Enveloppe & Second œuvre")
    static let acoustique  = Category(id: "acoustique", name: "Acoustique", symbol: "speaker.wave.2", pole: "Enveloppe & Second œuvre")
    static let renovation  = Category(id: "renovation", name: "Rénovation & Quantités", symbol: "paintbrush", pole: "Enveloppe & Second œuvre")
    // Utilitaires
    static let donnees     = Category(id: "donnees", name: "Données & Conversions", symbol: "tablecells", pole: "Données & Utilitaires")

    static let all: [Category] = [chauffage, solaire, ventilation, froid, gaz, plomberie, electricite, eclairage,
                                  beton, acierBois, mecanique, escaliers, isolation, acoustique, renovation, donnees]
}

