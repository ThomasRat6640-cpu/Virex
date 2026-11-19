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
    static let eclairage   = Category(id: "eclairage", name: "Solaire photovoltaïque", symbol: "sun.max.fill", pole: "Électricité & Énergie")
    // Enveloppe
    static let isolation   = Category(id: "isolation", name: "Isolation & Thermique", symbol: "thermometer.medium", pole: "Enveloppe thermique")
    // Utilitaires
    static let donnees     = Category(id: "donnees", name: "Données & Conversions", symbol: "tablecells", pole: "Données & Utilitaires")

    static let all: [Category] = [chauffage, solaire, ventilation, froid, gaz, plomberie, electricite, eclairage, isolation, donnees]
}

