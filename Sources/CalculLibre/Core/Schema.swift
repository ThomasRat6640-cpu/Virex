import AppKit

// MARK: - Primitives vectorielles des symboles (repère local, unité = pixel de conception, y vers le haut)

enum Prim {
    case line(CGPoint, CGPoint)
    case poly([CGPoint], closed: Bool, filled: Bool)
    case circle(CGPoint, CGFloat, filled: Bool)
    case arc(CGPoint, CGFloat, CGFloat, CGFloat)          // centre, rayon, angle début, angle fin (degrés)
    case text(String, CGPoint, CGFloat)                    // texte centré, hauteur
    case dashed(CGPoint, CGPoint)
}

private func p(_ x: CGFloat, _ y: CGFloat) -> CGPoint { CGPoint(x: x, y: y) }

/// Familles de symboles.
enum SymbolFamily: String, CaseIterable, Codable {
    case robinetterie = "Robinetterie"
    case securite = "Sécurité et mesure"
    case production = "Production et émission"
    case frigo = "Froid"
    case regulation = "Régulation"
    case raccord = "Raccords"
}

/// Symboles normalisés (NF E 04-051, ISO 14617, pratiques des schémas de chauffage et de froid).
enum SymbolKind: String, Codable, CaseIterable, Identifiable {
    case vanne, vanneTA, vanne3V, vanne2VMot, clapet, filtre, detendeurPression
    case soupape, vase, purgeur, manometre, thermometre, sonde, debitmetre, groupeSecu, disconnecteur
    case pompe, chaudiere, pac, ballon, echangeur, radiateur, plancher, capteurSolaire, bouteilleMelange, mitigeur, puisage, eauFroide
    case compresseur, condenseur, evaporateur, detendeurFrigo, deshydrateur, voyant, reservoirLiquide, pressostat, electrovanne, separateurHuile
    case regulateur, aquastat
    case vanneNF, robinetThermo, teReglage, soupapeDiff, desembouer, compteurCalo
    case nourrice, ballonTampon, batterieChaude, batterieFroide, groupeFroid
    case noeud

    var id: String { rawValue }

    var nom: String {
        switch self {
        case .vanne: return "Vanne d'isolement"
        case .vanneTA: return "Vanne d'équilibrage (TA)"
        case .vanne3V: return "Vanne 3 voies"
        case .vanne2VMot: return "Vanne 2 voies motorisée"
        case .clapet: return "Clapet anti-retour"
        case .filtre: return "Filtre à tamis"
        case .detendeurPression: return "Réducteur de pression"
        case .soupape: return "Soupape de sécurité"
        case .vase: return "Vase d'expansion"
        case .purgeur: return "Purgeur d'air"
        case .manometre: return "Manomètre"
        case .thermometre: return "Thermomètre"
        case .sonde: return "Sonde de température"
        case .debitmetre: return "Débitmètre"
        case .groupeSecu: return "Groupe de sécurité"
        case .disconnecteur: return "Disconnecteur"
        case .pompe: return "Circulateur, pompe"
        case .chaudiere: return "Chaudière"
        case .pac: return "Pompe à chaleur"
        case .ballon: return "Ballon de stockage"
        case .echangeur: return "Échangeur à plaques"
        case .radiateur: return "Radiateur"
        case .plancher: return "Plancher chauffant"
        case .capteurSolaire: return "Capteur solaire"
        case .bouteilleMelange: return "Bouteille de découplage"
        case .mitigeur: return "Mitigeur thermostatique"
        case .puisage: return "Point de puisage"
        case .eauFroide: return "Arrivée d'eau froide"
        case .compresseur: return "Compresseur"
        case .condenseur: return "Condenseur"
        case .evaporateur: return "Évaporateur"
        case .detendeurFrigo: return "Détendeur"
        case .deshydrateur: return "Filtre déshydrateur"
        case .voyant: return "Voyant liquide"
        case .reservoirLiquide: return "Réservoir de liquide"
        case .pressostat: return "Pressostat HP / BP"
        case .electrovanne: return "Électrovanne"
        case .separateurHuile: return "Séparateur d'huile"
        case .regulateur: return "Régulateur"
        case .aquastat: return "Thermostat de sécurité (aquastat)"
        case .vanneNF: return "Vanne normalement fermée (vidange, remplissage)"
        case .robinetThermo: return "Robinet thermostatique"
        case .teReglage: return "Té de réglage (radiateur)"
        case .soupapeDiff: return "Soupape différentielle (bipasse)"
        case .desembouer: return "Pot à boues, désemboueur magnétique"
        case .compteurCalo: return "Compteur d'énergie thermique"
        case .nourrice: return "Nourrice, collecteur 4 départs"
        case .ballonTampon: return "Ballon tampon 4 piquages"
        case .batterieChaude: return "Batterie chaude"
        case .batterieFroide: return "Batterie froide"
        case .groupeFroid: return "Groupe froid, refroidisseur d'eau"
        case .noeud: return "Piquage, té"
        }
    }

    var prefixe: String {
        switch self {
        case .vanne: return "V"; case .vanneTA: return "TA"; case .vanne3V: return "V3V"; case .vanne2VMot: return "V2V"
        case .clapet: return "CL"; case .filtre: return "F"; case .detendeurPression: return "RP"; case .soupape: return "SS"
        case .vase: return "VE"; case .purgeur: return "PA"; case .manometre: return "M"; case .thermometre: return "T"
        case .sonde: return "S"; case .debitmetre: return "D"; case .groupeSecu: return "GS"; case .disconnecteur: return "BA"
        case .pompe: return "P"; case .chaudiere: return "CH"; case .pac: return "PAC"; case .ballon: return "B"
        case .echangeur: return "E"; case .radiateur: return "R"; case .plancher: return "PC"; case .capteurSolaire: return "CS"
        case .bouteilleMelange: return "BD"; case .mitigeur: return "MT"; case .puisage: return "ECS"; case .eauFroide: return "EF"
        case .compresseur: return "CP"; case .condenseur: return "CD"; case .evaporateur: return "EV"; case .detendeurFrigo: return "DT"
        case .deshydrateur: return "FD"; case .voyant: return "VL"; case .reservoirLiquide: return "RL"; case .pressostat: return "HP"
        case .electrovanne: return "EV"; case .separateurHuile: return "SH"; case .regulateur: return "RG"; case .noeud: return "N"
        case .aquastat: return "AQ"; case .vanneNF: return "VNF"; case .robinetThermo: return "RT"; case .teReglage: return "TR"
        case .soupapeDiff: return "SD"; case .desembouer: return "DE"; case .compteurCalo: return "CE"; case .nourrice: return "NR"
        case .ballonTampon: return "BT"; case .batterieChaude: return "BC"; case .batterieFroide: return "BF"; case .groupeFroid: return "GF"
        }
    }

    var famille: SymbolFamily {
        switch self {
        case .vanne, .vanneTA, .vanne3V, .vanne2VMot, .clapet, .filtre, .detendeurPression: return .robinetterie
        case .soupape, .vase, .purgeur, .manometre, .thermometre, .sonde, .debitmetre, .groupeSecu, .disconnecteur: return .securite
        case .pompe, .chaudiere, .pac, .ballon, .echangeur, .radiateur, .plancher, .capteurSolaire, .bouteilleMelange, .mitigeur, .puisage, .eauFroide: return .production
        case .compresseur, .condenseur, .evaporateur, .detendeurFrigo, .deshydrateur, .voyant, .reservoirLiquide, .pressostat, .electrovanne, .separateurHuile: return .frigo
        case .regulateur, .aquastat: return .regulation
        case .vanneNF, .robinetThermo, .teReglage, .desembouer: return .robinetterie
        case .soupapeDiff, .compteurCalo: return .securite
        case .nourrice: return .raccord
        case .ballonTampon, .batterieChaude, .batterieFroide: return .production
        case .groupeFroid: return .frigo
        case .noeud: return .raccord
        }
    }

    /// Demi-taille de la boîte englobante.
    var half: CGSize {
        switch self {
        case .chaudiere, .pac: return CGSize(width: 26, height: 32)
        case .ballon: return CGSize(width: 24, height: 48)
        case .echangeur, .condenseur, .evaporateur: return CGSize(width: 22, height: 28)
        case .radiateur, .plancher: return CGSize(width: 28, height: 18)
        case .capteurSolaire: return CGSize(width: 30, height: 22)
        case .bouteilleMelange: return CGSize(width: 12, height: 36)
        case .regulateur: return CGSize(width: 26, height: 18)
        case .vase: return CGSize(width: 12, height: 22)
        case .reservoirLiquide, .separateurHuile: return CGSize(width: 24, height: 12)
        case .nourrice: return CGSize(width: 50, height: 9)
        case .ballonTampon: return CGSize(width: 24, height: 50)
        case .batterieChaude, .batterieFroide: return CGSize(width: 18, height: 22)
        case .groupeFroid: return CGSize(width: 34, height: 26)
        case .desembouer: return CGSize(width: 20, height: 20)
        case .aquastat: return CGSize(width: 9, height: 18)
        case .noeud: return CGSize(width: 5, height: 5)
        default: return CGSize(width: 20, height: 16)
        }
    }

    /// Points de raccordement (repère local).
    var ports: [CGPoint] {
        let h = half
        switch self {
        case .vanne3V: return [p(-20, 0), p(20, 0), p(0, -20), p(0, 15)]       // 3 : moteur (signal)
        case .vanne2VMot: return [p(-20, 0), p(20, 0), p(0, 19)]                // 2 : moteur (signal)
        case .pompe: return [p(-20, 0), p(20, 0), p(0, 12)]                     // 2 : alimentation / commande
        case .soupape: return [p(0, -20), p(20, 0)]
        case .vase, .purgeur, .manometre, .thermometre, .aquastat: return [p(0, -h.height)]
        case .sonde: return [p(0, -h.height), p(0, h.height)]                   // 1 : câble vers la régulation
        case .nourrice: return [p(-50, 0), p(-30, 9), p(-10, 9), p(10, 9), p(30, 9), p(50, 0)]
        case .ballonTampon: return [p(-24, 34), p(-24, -34), p(24, 34), p(24, -34), p(0, 50), p(0, -50)]
        case .batterieChaude, .batterieFroide: return [p(-9, -22), p(9, -22)]
        case .groupeFroid: return [p(-16, -26), p(16, -26)]
        case .groupeSecu: return [p(-20, 0), p(20, 0), p(0, -20)]
        case .chaudiere, .pac: return [p(-12, -h.height), p(12, -h.height), p(0, h.height)]   // 2 : commande (signal)
        // 0-1 : échangeur d'appoint (haut) ; 2 : sortie ECS ; 3 : entrée EF ; 4-5 : échangeur solaire (bas) ; 6 : doigt de gant sonde
        case .ballon: return [p(-h.width, 32), p(-h.width, 4), p(h.width, 36), p(h.width, -36), p(-h.width, -16), p(-h.width, -40), p(h.width, 6)]
        case .echangeur, .condenseur, .evaporateur: return [p(-h.width, 18), p(-h.width, -18), p(h.width, 18), p(h.width, -18)]
        case .radiateur: return [p(-h.width, 10), p(h.width, -10)]          // bitube : aller en haut d'un côté, retour en bas de l'autre
        case .plancher: return [p(-h.width + 4, -h.height), p(h.width - 4, -h.height)]
        case .capteurSolaire: return [p(-h.width, -h.height + 2), p(h.width, h.height - 2)]
        case .bouteilleMelange: return [p(-h.width, 24), p(-h.width, -24), p(h.width, 24), p(h.width, -24)]
        case .mitigeur: return [p(-20, 0), p(20, 0), p(0, -20)]
        case .puisage: return [p(-20, 0)]
        case .eauFroide: return [p(20, 0)]
        case .regulateur: return [p(0, -h.height), p(-h.width, 0), p(h.width, 0), p(0, h.height)]
        case .reservoirLiquide, .separateurHuile: return [p(-h.width, 0), p(h.width, 0)]
        case .pressostat: return [p(0, -16)]
        case .noeud: return [p(0, 0)]
        default: return [p(-20, 0), p(20, 0)]
        }
    }

    /// Perte de charge propre par défaut (kPa) au débit nominal, ou nil si calculée par Kvs.
    var dpDefaut: Double {
        switch self {
        case .chaudiere: return 10; case .pac: return 25; case .echangeur: return 20; case .radiateur: return 2
        case .plancher: return 20; case .capteurSolaire: return 3; case .filtre: return 5; case .clapet: return 2
        case .ballon: return 3; case .bouteilleMelange: return 0.5; case .debitmetre: return 2; case .vanne: return 0.3
        case .condenseur, .evaporateur: return 15
        case .desembouer: return 3; case .compteurCalo: return 5; case .ballonTampon: return 0.5; case .nourrice: return 0.5
        case .batterieChaude, .batterieFroide: return 15; case .groupeFroid: return 35
        default: return 0
        }
    }

    /// Kvs par défaut (m³/h) pour les organes de réglage.
    var kvsDefaut: Double? {
        switch self {
        case .vanne3V: return 4.0; case .vanne2VMot: return 2.5; case .vanneTA: return 5.7; case .mitigeur: return 1.6
        case .robinetThermo: return 0.9; case .teReglage: return 1.6
        default: return nil
        }
    }

    var primitives: [Prim] {
        let h = half
        func bowtie(_ w: CGFloat = 10, _ ht: CGFloat = 8) -> [Prim] {
            [.poly([p(-w, ht), p(-w, -ht), p(0, 0)], closed: true, filled: false),
             .poly([p(w, ht), p(w, -ht), p(0, 0)], closed: true, filled: false),
             .line(p(-20, 0), p(-w, 0)), .line(p(w, 0), p(20, 0))]
        }
        switch self {
        case .vanne:
            return bowtie() + [.line(p(0, 0), p(0, 10)), .line(p(-5, 10), p(5, 10))]
        case .vanneTA:
            return bowtie() + [.line(p(-12, -12), p(12, 12)), .poly([p(12, 12), p(6, 11), p(11, 6)], closed: true, filled: true)]
        case .vanne3V:
            return bowtie() + [.poly([p(-8, -10), p(8, -10), p(0, 0)], closed: true, filled: true), .line(p(0, -10), p(0, -20)),
                               .line(p(0, 0), p(0, 9)), .poly([p(-6, 9), p(6, 9), p(6, 15), p(-6, 15)], closed: true, filled: false), .text("M", p(0, 12), 6)]
        case .vanne2VMot:
            return bowtie() + [.line(p(0, 0), p(0, 9)), .circle(p(0, 14), 5, filled: false), .text("M", p(0, 14), 6)]
        case .clapet:
            // Doctrine : trait vertical en amont, triangle dont la pointe touche le trait (écoulement de gauche à droite)
            return [.line(p(-20, 0), p(-8, 0)), .line(p(-8, 9), p(-8, -9)), .poly([p(-8, 0), p(8, 8), p(8, -8)], closed: true, filled: false), .line(p(8, 0), p(20, 0))]
        case .filtre:
            return [.line(p(-20, 0), p(-10, 0)), .poly([p(-10, 0), p(0, 10), p(10, 0), p(0, -10)], closed: true, filled: false), .dashed(p(-5, -5), p(5, 5)), .line(p(10, 0), p(20, 0))]
        case .detendeurPression:
            return bowtie() + [.line(p(0, 0), p(0, 8)), .poly([p(-6, 8), p(6, 8), p(6, 12), p(-6, 12)], closed: true, filled: false),
                               .line(p(-4, 12), p(-2, 16)), .line(p(-2, 16), p(2, 12)), .line(p(2, 12), p(4, 16))]
        case .soupape:
            return [.line(p(0, -20), p(0, -10)), .poly([p(-8, -10), p(8, -10), p(0, 0)], closed: true, filled: false),
                    .poly([p(10, -8), p(10, 8), p(0, 0)], closed: true, filled: false), .line(p(10, 0), p(20, 0)),
                    .line(p(0, 0), p(0, 4)), .poly([p(0, 4), p(-4, 6), p(4, 9), p(-4, 12), p(4, 15)], closed: false, filled: false)]
        case .vase:
            return [.poly([p(-10, -14), p(10, -14), p(10, 14), p(-10, 14)], closed: true, filled: false), .arc(p(0, 14), 10, 0, 180),
                    .arc(p(0, -14), 10, 180, 360), .poly([p(-10, 0), p(-5, 3), p(0, 0), p(5, -3), p(10, 0)], closed: false, filled: false), .line(p(0, -24), p(0, -h.height))]
        case .purgeur:
            return [.line(p(0, -h.height), p(0, -6)), .circle(p(0, 0), 6, filled: false), .line(p(0, 6), p(0, 14)),
                    .poly([p(0, 16), p(-4, 10), p(4, 10)], closed: true, filled: true)]
        case .manometre:
            return [.line(p(0, -h.height), p(0, -8)), .circle(p(0, 0), 8, filled: false), .line(p(-4, -3), p(4, 4)), .text("P", p(0, 13), 6)]
        case .thermometre:
            return [.line(p(0, -h.height), p(0, -8)), .circle(p(0, 0), 8, filled: false), .text("T", p(0, 0), 8)]
        case .sonde:
            // Carré = capteur (doctrine)
            return [.line(p(0, -h.height), p(0, -6)), .poly([p(-7, -6), p(7, -6), p(7, 8), p(-7, 8)], closed: true, filled: false), .text("ST", p(0, 1), 6)]
        case .debitmetre:
            return [.line(p(-20, 0), p(-9, 0)), .poly([p(-9, -7), p(9, -7), p(9, 7), p(-9, 7)], closed: true, filled: false),
                    .circle(p(0, 0), 3, filled: true), .line(p(9, 0), p(20, 0))]
        case .groupeSecu:
            return bowtie(8, 7) + [.poly([p(-6, -8), p(6, -8), p(0, 0)], closed: true, filled: false), .line(p(0, -8), p(0, -20)),
                                   .poly([p(0, 0), p(-4, 6), p(4, 9), p(-4, 12)], closed: false, filled: false), .text("GS", p(12, 12), 6)]
        case .disconnecteur:
            return [.line(p(-20, 0), p(-10, 0)), .poly([p(-10, -8), p(10, -8), p(10, 8), p(-10, 8)], closed: true, filled: false),
                    .text("BA", p(0, 0), 7), .line(p(10, 0), p(20, 0))]
        case .pompe:
            // Cercle + triangle isocèle inscrit, pointe = refoulement ; le trait s'arrête au cercle
            return [.line(p(-20, 0), p(-12, 0)), .circle(p(0, 0), 12, filled: false), .poly([p(12, 0), p(-6, 10.4), p(-6, -10.4)], closed: true, filled: false), .line(p(12, 0), p(20, 0))]
        case .chaudiere:
            return [.poly([p(-h.width, -h.height), p(h.width, -h.height), p(h.width, h.height), p(-h.width, h.height)], closed: true, filled: false),
                    .poly([p(-8, -12), p(-4, 4), p(0, -6), p(4, 8), p(8, -12)], closed: false, filled: false)]
        case .pac:
            return [.poly([p(-h.width, -h.height), p(h.width, -h.height), p(h.width, h.height), p(-h.width, h.height)], closed: true, filled: false),
                    .circle(p(0, 6), 12, filled: false), .line(p(-9, -2), p(9, 14)), .line(p(-9, 14), p(9, -2)), .text("PAC", p(0, -20), 7)]
        case .ballon:
            return [.poly([p(-h.width, -38), p(-h.width, 38)], closed: false, filled: false), .poly([p(h.width, -38), p(h.width, 38)], closed: false, filled: false),
                    .arc(p(0, 38), h.width, 0, 180), .arc(p(0, -38), h.width, 180, 360),
                    .poly([p(-h.width, 32), p(10, 27), p(-10, 21), p(10, 15), p(-10, 9), p(-h.width, 4)], closed: false, filled: false),
                    .poly([p(-h.width, -16), p(10, -21), p(-10, -27), p(10, -33), p(-h.width, -40)], closed: false, filled: false)]
        case .echangeur:
            return [.poly([p(-h.width, -h.height), p(h.width, -h.height), p(h.width, h.height), p(-h.width, h.height)], closed: true, filled: false),
                    .line(p(-h.width, -h.height), p(h.width, h.height)), .poly([p(-12, 18), p(12, 8), p(-12, -2), p(12, -12)], closed: false, filled: false)]
        case .radiateur:
            var r: [Prim] = [.poly([p(-h.width, -h.height + 4), p(h.width, -h.height + 4), p(h.width, h.height), p(-h.width, h.height)], closed: true, filled: false)]
            for k in 1..<6 { let x = -h.width + CGFloat(k) * h.width / 3; r.append(.line(p(x, -h.height + 4), p(x, h.height))) }
            return r
        case .plancher:
            var pts: [CGPoint] = [p(-h.width + 4, -h.height)]
            for k in 0..<5 { let y = -h.height + 6 + CGFloat(k) * 6; pts.append(p(-h.width + 4, y)); pts.append(p(k % 2 == 0 ? h.width - 4 : -h.width + 4, y)) }
            pts.append(p(h.width - 4, -h.height + 30)); pts.append(p(h.width - 4, -h.height))
            return [.poly(pts, closed: false, filled: false), .text("PC", p(0, h.height + 4), 6)]
        case .capteurSolaire:
            var r: [Prim] = [.poly([p(-h.width, -h.height), p(h.width - 14, -h.height), p(h.width, h.height), p(-h.width + 14, h.height)], closed: true, filled: false)]
            for k in 1..<4 { let t = CGFloat(k) / 4; r.append(.line(p(-h.width + (h.width - 14 + h.width) * t, -h.height), p(-h.width + 14 + (2 * h.width - 14) * t, h.height))) }
            return r
        case .bouteilleMelange:
            return [.poly([p(-h.width, -h.height), p(h.width, -h.height), p(h.width, h.height), p(-h.width, h.height)], closed: true, filled: false), .dashed(p(0, -h.height + 4), p(0, h.height - 4))]
        case .mitigeur:
            return bowtie() + [.poly([p(-8, -10), p(8, -10), p(0, 0)], closed: true, filled: false), .line(p(0, -10), p(0, -20)),
                               .line(p(0, 0), p(0, 8)), .circle(p(0, 12), 4, filled: false), .text("MT", p(13, 12), 6)]
        case .puisage:
            return [.line(p(-20, 0), p(0, 0)), .line(p(0, 0), p(0, -6)), .poly([p(-4, -6), p(4, -6), p(0, -12)], closed: true, filled: true), .text("ECS", p(10, 6), 6)]
        case .eauFroide:
            return [.line(p(-6, 0), p(20, 0)), .poly([p(-6, 6), p(-6, -6), p(-14, 0)], closed: true, filled: false), .text("EF", p(-10, 10), 6)]
        case .compresseur:
            return [.line(p(-20, 0), p(-12, 0)), .circle(p(0, 0), 12, filled: false), .line(p(-8, -9), p(9, -4)), .line(p(-8, 9), p(9, 4)), .line(p(12, 0), p(20, 0))]
        case .condenseur, .evaporateur:
            var r: [Prim] = [.poly([p(-h.width, -h.height), p(h.width, -h.height), p(h.width, h.height), p(-h.width, h.height)], closed: true, filled: false)]
            r.append(.poly([p(-h.width, 18), p(10, 18), p(10, 6), p(-10, 6), p(-10, -6), p(10, -6), p(10, -18), p(-h.width, -18)], closed: false, filled: false))
            r.append(.text(self == .condenseur ? "COND" : "EVAP", p(0, h.height + 5), 6))
            return r
        case .detendeurFrigo:
            return bowtie() + [.line(p(-10, -10), p(10, 10)), .poly([p(10, 10), p(4, 9), p(9, 4)], closed: true, filled: true)]
        case .deshydrateur:
            return [.line(p(-20, 0), p(-12, 0)), .poly([p(-12, -6), p(12, -6), p(12, 6), p(-12, 6)], closed: true, filled: false), .dashed(p(-10, 0), p(10, 0)), .line(p(12, 0), p(20, 0))]
        case .voyant:
            return [.line(p(-20, 0), p(-7, 0)), .circle(p(0, 0), 7, filled: false), .circle(p(0, 0), 3, filled: true), .line(p(7, 0), p(20, 0))]
        case .reservoirLiquide, .separateurHuile:
            return [.poly([p(-h.width + 10, -h.height), p(h.width - 10, -h.height)], closed: false, filled: false),
                    .poly([p(-h.width + 10, h.height), p(h.width - 10, h.height)], closed: false, filled: false),
                    .arc(p(-h.width + 10, 0), h.height, 90, 270), .arc(p(h.width - 10, 0), h.height, 270, 450),
                    .text(self == .reservoirLiquide ? "RL" : "SH", p(0, 0), 7)]
        case .pressostat:
            return [.line(p(0, -16), p(0, -6)), .poly([p(-10, -6), p(10, -6), p(10, 8), p(-10, 8)], closed: true, filled: false), .text("HP", p(0, 1), 7)]
        case .electrovanne:
            return bowtie() + [.line(p(0, 0), p(0, 8)), .poly([p(-5, 8), p(5, 8), p(5, 16), p(-5, 16)], closed: true, filled: false), .line(p(-5, 8), p(5, 16))]
        case .regulateur:
            return [.poly([p(-h.width, -h.height), p(h.width, -h.height), p(h.width, h.height), p(-h.width, h.height)], closed: true, filled: false),
                    .text("RÉGUL.", p(0, 3), 7), .text("ΔT", p(0, -8), 6)]
        case .aquastat:
            return [.line(p(0, -h.height), p(0, -6)), .poly([p(-8, -6), p(8, -6), p(8, 10), p(-8, 10)], closed: true, filled: false), .text("AQ", p(0, 2), 6)]
        case .vanneNF:
            return [.poly([p(-10, 8), p(-10, -8), p(0, 0)], closed: true, filled: true), .poly([p(10, 8), p(10, -8), p(0, 0)], closed: true, filled: true), .line(p(-20, 0), p(-10, 0)), .line(p(10, 0), p(20, 0))]
        case .robinetThermo:
            return bowtie(8, 7) + [.line(p(0, 0), p(0, 8)), .circle(p(0, 13), 5, filled: false), .text("θ", p(0, 13), 6)]
        case .teReglage:
            return bowtie(8, 6) + [.line(p(0, 0), p(0, 7)), .line(p(-4, 7), p(4, 7)), .text("TR", p(0, 13), 5)]
        case .soupapeDiff:
            return [.line(p(-20, 0), p(-10, 0)), .poly([p(-10, 8), p(-10, -8), p(0, 0)], closed: true, filled: false), .poly([p(10, 8), p(10, -8), p(0, 0)], closed: true, filled: false),
                    .line(p(10, 0), p(20, 0)), .line(p(0, 0), p(0, 5)), .poly([p(0, 5), p(-4, 7), p(4, 10), p(-4, 13), p(4, 16)], closed: false, filled: false), .text("ΔP", p(12, 13), 5)]
        case .desembouer:
            return [.line(p(-20, 0), p(-8, 0)), .poly([p(-8, -14), p(8, -14), p(8, 14), p(-8, 14)], closed: true, filled: false), .arc(p(0, 14), 8, 0, 180),
                    .line(p(8, 0), p(20, 0)), .line(p(0, -14), p(0, -20)), .poly([p(-4, -20), p(4, -20), p(0, -16)], closed: true, filled: true), .text("M", p(0, 2), 6)]
        case .compteurCalo:
            return [.line(p(-20, 0), p(-10, 0)), .poly([p(-10, -8), p(10, -8), p(10, 8), p(-10, 8)], closed: true, filled: false), .text("kWh", p(0, 0), 5), .line(p(10, 0), p(20, 0))]
        case .nourrice:
            return [.line(p(-50, 0), p(-44, 0)), .poly([p(-44, -6), p(44, -6)], closed: false, filled: false), .poly([p(-44, 6), p(44, 6)], closed: false, filled: false),
                    .arc(p(-44, 0), 6, 90, 270), .arc(p(44, 0), 6, 270, 450), .line(p(44, 0), p(50, 0)),
                    .line(p(-30, 6), p(-30, 9)), .line(p(-10, 6), p(-10, 9)), .line(p(10, 6), p(10, 9)), .line(p(30, 6), p(30, 9))]
        case .ballonTampon:
            return [.poly([p(-24, -40), p(-24, 40)], closed: false, filled: false), .poly([p(24, -40), p(24, 40)], closed: false, filled: false),
                    .arc(p(0, 40), 24, 0, 180), .arc(p(0, -40), 24, 180, 360), .line(p(0, 64), p(0, 50)), .line(p(0, -64), p(0, -50)),
                    .line(p(-18, -50), p(-22, -58)), .line(p(18, -50), p(22, -58)), .text("TAMPON", p(0, 0), 6)]
        case .batterieChaude, .batterieFroide:
            return [.poly([p(-18, -16), p(18, -16), p(18, 22), p(-18, 22)], closed: true, filled: false), .line(p(-18, -16), p(18, 22)),
                    .line(p(-9, -22), p(-9, -16)), .line(p(9, -22), p(9, -16)), .text(self == .batterieChaude ? "+" : "−", p(8, 12), 12)]
        case .groupeFroid:
            return [.poly([p(-34, -20), p(34, -20), p(34, 26), p(-34, 26)], closed: true, filled: false), .circle(p(-14, 8), 9, filled: false), .circle(p(14, 8), 9, filled: false),
                    .line(p(-16, -26), p(-16, -20)), .line(p(16, -26), p(16, -20)), .text("GROUPE FROID", p(0, -12), 6)]
        case .noeud:
            return [.circle(p(0, 0), 3, filled: true)]
        }
    }
}

// MARK: - Schéma

enum SchemaKind: String, Codable, CaseIterable { case hydraulique = "Hydraulique", frigorifique = "Frigorifique" }

enum PipeRole: String, Codable, CaseIterable {
    case aller = "Départ chauffage", retour = "Retour chauffage", ecs = "Eau chaude sanitaire", ef = "Eau froide"
    case egAller = "Eau glacée aller", egRetour = "Eau glacée retour"
    case aspiration = "Aspiration (BP vapeur)", refoulement = "Refoulement (HP vapeur)", liquide = "Ligne liquide"
    case signal = "Liaison électrique, sonde"

    var color: NSColor {
        switch self {
        // Couleurs de la charte de Thomas : départ rouge, retour chaud orange, EG violet / bleu foncé, eau froide verte
        case .aller, .refoulement: return NSColor(calibratedRed: 0.86, green: 0.12, blue: 0.10, alpha: 1)
        case .retour: return NSColor(calibratedRed: 0.95, green: 0.55, blue: 0.08, alpha: 1)
        case .aspiration: return NSColor(calibratedRed: 0.12, green: 0.42, blue: 0.85, alpha: 1)
        case .ecs: return NSColor(calibratedRed: 0.72, green: 0.10, blue: 0.40, alpha: 1)
        case .ef: return NSColor(calibratedRed: 0.10, green: 0.58, blue: 0.25, alpha: 1)
        case .egAller: return NSColor(calibratedRed: 0.52, green: 0.20, blue: 0.78, alpha: 1)
        case .egRetour: return NSColor(calibratedRed: 0.10, green: 0.20, blue: 0.60, alpha: 1)
        case .liquide: return NSColor(calibratedRed: 0.93, green: 0.50, blue: 0.10, alpha: 1)
        case .signal: return NSColor(calibratedWhite: 0.45, alpha: 1)
        }
    }
    var dxfColor: Int {
        switch self { case .aller, .refoulement: return 1; case .retour: return 30; case .aspiration: return 5; case .ecs: return 1; case .ef: return 3; case .egAller: return 202; case .egRetour: return 174; case .liquide: return 30; case .signal: return 8 }
    }
    static func pour(_ k: SchemaKind) -> [PipeRole] {
        k == .hydraulique ? [.aller, .retour, .egAller, .egRetour, .ecs, .ef, .signal] : [.aspiration, .refoulement, .liquide, .signal]
    }
}

struct SchemaItem: Codable, Identifiable, Equatable {
    var id = UUID()
    var kind: SymbolKind
    var x: Double
    var y: Double
    var rotation: Int = 0            // 0, 90, 180, 270 (sens trigonométrique)
    var label: String
    var dp: Double                   // kPa (perte propre au débit nominal)
    var kvs: Double?                 // m³/h
    var mirror: Bool = false
    /// Émetteur, batterie, échangeur : puissance (kW) et écart aller / retour (K). Les débits en découlent.
    var puissance: Double = 0
    var deltaT: Double = 0
    /// Indication écrite près du symbole : tarage, volume, réglage.
    var info: String = ""

    init(kind: SymbolKind, x: Double, y: Double, rotation: Int = 0, label: String, dp: Double, kvs: Double?, mirror: Bool = false, puissance: Double = 0, deltaT: Double = 0, info: String = "") {
        self.kind = kind; self.x = x; self.y = y; self.rotation = rotation; self.label = label; self.dp = dp; self.kvs = kvs
        self.mirror = mirror; self.puissance = puissance; self.deltaT = deltaT; self.info = info
    }
    enum CodingKeys: String, CodingKey { case id, kind, x, y, rotation, label, dp, kvs, mirror, puissance, deltaT, info }
    init(from d: Decoder) throws {
        let c = try d.container(keyedBy: CodingKeys.self)
        id = try c.decode(UUID.self, forKey: .id); kind = try c.decode(SymbolKind.self, forKey: .kind)
        x = try c.decode(Double.self, forKey: .x); y = try c.decode(Double.self, forKey: .y)
        rotation = try c.decodeIfPresent(Int.self, forKey: .rotation) ?? 0
        label = try c.decodeIfPresent(String.self, forKey: .label) ?? ""
        dp = try c.decodeIfPresent(Double.self, forKey: .dp) ?? 0
        kvs = try c.decodeIfPresent(Double.self, forKey: .kvs)
        mirror = try c.decodeIfPresent(Bool.self, forKey: .mirror) ?? false
        puissance = try c.decodeIfPresent(Double.self, forKey: .puissance) ?? 0
        deltaT = try c.decodeIfPresent(Double.self, forKey: .deltaT) ?? 0
        info = try c.decodeIfPresent(String.self, forKey: .info) ?? ""
    }

    /// Terminal : reçoit un débit fixé par sa puissance.
    var estTerminal: Bool { [.radiateur, .plancher, .batterieChaude, .batterieFroide, .ballon, .echangeur, .evaporateur, .condenseur].contains(kind) && puissance > 0 }
}

struct SchemaPipe: Codable, Identifiable, Equatable {
    var id = UUID()
    var from: UUID
    var fromPort: Int
    var to: UUID
    var toPort: Int
    var label: String
    var role: PipeRole
    var materiau: String = "cuivre"
    var dn: String = "22 × 1"
    var longueur: Double = 5
    var puissance: Double = 10       // kW (chaleur transportée, ou puissance frigorifique)
    var deltaT: Double = 10          // K
    var debitManuel: Double = 0      // L/h (0 = calculé)
    var coudes: Int = 2
    var tesPassage: Int = 0
    var tesDerivation: Int = 0
    var vannes: Int = 0
    var zetaAutre: Double = 0
    var indice: Bool = true
    /// Pli horizontal : x du segment vertical (nil = milieu).
    var bendX: Double? = nil
}

struct Schema: Codable, Identifiable, Equatable {
    var id = UUID()
    var name: String
    var kind: SchemaKind = .hydraulique
    var items: [SchemaItem] = []
    var pipes: [SchemaPipe] = []
    var fluide: String = "eau"           // eau, mpg30, mpg40 ; frigo : r32, r410a, r134a, r290, r744
    var temperature: Double = 60
    var created = Date()

    func item(_ id: UUID) -> SchemaItem? { items.first { $0.id == id } }

    func nextLabel(_ k: SymbolKind) -> String {
        let n = items.filter { $0.kind == k }.count + 1
        return "\(k.prefixe)\(n)"
    }
    func nextPipeLabel() -> String { "T\(pipes.count + 1)" }
}

// MARK: - Géométrie

enum SchemaGeo {
    static func rotate(_ q: CGPoint, _ deg: Int, mirror: Bool = false) -> CGPoint {
        let m = mirror ? CGPoint(x: -q.x, y: q.y) : q
        switch ((deg % 360) + 360) % 360 {
        case 90: return CGPoint(x: -m.y, y: m.x)
        case 180: return CGPoint(x: -m.x, y: -m.y)
        case 270: return CGPoint(x: m.y, y: -m.x)
        default: return m
        }
    }
    static func port(_ it: SchemaItem, _ k: Int) -> CGPoint {
        let ps = it.kind.ports
        let q = ps[min(max(0, k), ps.count - 1)]
        let r = rotate(q, it.rotation, mirror: it.mirror)
        return CGPoint(x: it.x + r.x, y: it.y + r.y)
    }
    /// Port le plus proche d'un point.
    static func nearestPort(_ it: SchemaItem, to pt: CGPoint) -> Int {
        var best = 0, d = CGFloat.infinity
        for k in it.kind.ports.indices {
            let q = port(it, k), dd = hypot(q.x - pt.x, q.y - pt.y)
            if dd < d { d = dd; best = k }
        }
        return best
    }
    /// Tracé orthogonal d'un tuyau.
    static func route(_ s: Schema, _ pp: SchemaPipe) -> [CGPoint] {
        guard let a = s.item(pp.from), let b = s.item(pp.to) else { return [] }
        let pa = port(a, pp.fromPort), pb = port(b, pp.toPort)
        if abs(pa.x - pb.x) < 1 || abs(pa.y - pb.y) < 1 { return [pa, pb] }
        let mx = pp.bendX.map { CGFloat($0) } ?? (pa.x + pb.x) / 2
        return [pa, CGPoint(x: mx, y: pa.y), CGPoint(x: mx, y: pb.y), pb]
    }
    /// Demi-encombrement du symbole une fois tourné.
    static func extent(_ it: SchemaItem) -> CGSize {
        let h = it.kind.half
        return it.rotation % 180 == 0 ? h : CGSize(width: h.height, height: h.width)
    }
    /// Repère à droite : organes posés sur un tuyau vertical et instruments.
    static func labelADroite(_ it: SchemaItem) -> Bool {
        if [.sonde, .aquastat, .manometre, .thermometre, .purgeur, .soupape, .vase, .pressostat].contains(it.kind) { return it.rotation % 180 != 0 }
        if [.chaudiere, .pac, .ballon, .ballonTampon, .radiateur, .plancher, .regulateur, .bouteilleMelange, .echangeur, .capteurSolaire, .groupeFroid, .nourrice].contains(it.kind) { return false }
        return it.rotation % 180 != 0
    }
    static func bounds(_ s: Schema) -> CGRect {
        var r = CGRect.null
        for it in s.items {
            let h = it.kind.half
            r = r.union(CGRect(x: it.x - h.width - 30, y: it.y - h.height - 20, width: 2 * h.width + 60, height: 2 * h.height + 40))
            // place des libellés
            let lw = CGFloat(max(it.label.count, Int(Double(it.info.count) * 0.85))) * 5.2, e = extent(it)
            if labelADroite(it) { r = r.union(CGRect(x: it.x, y: it.y - 10, width: e.width + 8 + lw, height: 20)) }
            else { r = r.union(CGRect(x: it.x - lw / 2, y: it.y, width: lw, height: e.height + 24)) }
        }
        for pp in s.pipes { for q in route(s, pp) { r = r.union(CGRect(x: q.x - 10, y: q.y - 10, width: 20, height: 20)) } }
        return r.isNull ? CGRect(x: 0, y: 0, width: 400, height: 300) : r
    }
}

// MARK: - Rendu AppKit (repère non retourné)

enum SchemaRenderer {
    /// Dessine le schéma ; `world → écran` = translation puis échelle.
    static func draw(_ s: Schema, in rect: CGRect, origin: CGPoint, scale: CGFloat, selected: UUID? = nil, grid: Bool = false, results: [UUID: PipeResult] = [:]) {
        NSColor.white.setFill(); rect.fill()
        func T(_ q: CGPoint) -> CGPoint { CGPoint(x: rect.minX + (q.x - origin.x) * scale, y: rect.minY + (q.y - origin.y) * scale) }
        if grid {
            let step: CGFloat = 20 * scale
            var x = rect.minX - ((origin.x * scale).truncatingRemainder(dividingBy: step))
            while x < rect.maxX { Sk.line(CGPoint(x: x, y: rect.minY), CGPoint(x: x, y: rect.maxY), NSColor(calibratedWhite: 0.93, alpha: 1), w: 0.5); x += step }
            var y = rect.minY - ((origin.y * scale).truncatingRemainder(dividingBy: step))
            while y < rect.maxY { Sk.line(CGPoint(x: rect.minX, y: y), CGPoint(x: rect.maxX, y: y), NSColor(calibratedWhite: 0.93, alpha: 1), w: 0.5); y += step }
        }
        // Tuyaux : ponts aux croisements, flèche de sens sur chaque branche (doctrine)
        let routes = s.pipes.map { (pp: $0, pts: SchemaGeo.route(s, $0).map(T)) }
        var verticales: [(UUID, CGFloat, CGFloat, CGFloat)] = []          // pipe, x, yMin, yMax
        for r in routes where r.pp.role != .signal && r.pts.count >= 2 {
            for k in 0..<(r.pts.count - 1) where abs(r.pts[k].x - r.pts[k + 1].x) < 0.5 {
                verticales.append((r.pp.id, r.pts[k].x, min(r.pts[k].y, r.pts[k + 1].y), max(r.pts[k].y, r.pts[k + 1].y)))
            }
        }
        let rPont = 3.5 * max(scale, 0.6)
        for (pp, pts) in routes {
            guard pts.count >= 2 else { continue }
            let w = (pp.role == .signal ? 0.8 : 1.6) * max(scale, 0.6)
            if pp.id == selected { Sk.path(pts, stroke: NSColor.systemYellow.withAlphaComponent(0.6), w: 7 * max(scale, 0.6)) }
            if pp.role == .signal { Sk.path(pts, stroke: pp.role.color, w: w, dash: [4, 3]); continue }
            pp.role.color.setStroke()
            let path = NSBezierPath(); path.lineWidth = w; path.lineJoinStyle = .round
            path.move(to: pts[0])
            for k in 0..<(pts.count - 1) {
                let a = pts[k], b = pts[k + 1]
                if abs(a.y - b.y) < 0.5 && abs(a.x - b.x) > 4 * rPont {
                    let sens: CGFloat = b.x > a.x ? 1 : -1
                    let xs = verticales.filter { $0.0 != pp.id && $0.1 > min(a.x, b.x) + rPont * 1.5 && $0.1 < max(a.x, b.x) - rPont * 1.5 && $0.2 < a.y - 1 && $0.3 > a.y + 1 }
                        .map(\.1).sorted { sens > 0 ? $0 < $1 : $0 > $1 }
                    for xc in xs {
                        path.line(to: CGPoint(x: xc - sens * rPont, y: a.y))
                        path.appendArc(withCenter: CGPoint(x: xc, y: a.y), radius: rPont, startAngle: sens > 0 ? 180 : 0, endAngle: sens > 0 ? 0 : 180, clockwise: sens > 0)
                    }
                }
                path.line(to: b)
            }
            path.stroke()
            // Flèche et libellé sur le plus long segment
            var best = 0; var len: CGFloat = 0
            for k in 0..<(pts.count - 1) { let l = hypot(pts[k + 1].x - pts[k].x, pts[k + 1].y - pts[k].y); if l > len { len = l; best = k } }
            let a = pts[best], b = pts[best + 1]
            let versB = results[pp.id]?.sens ?? true
            let (p1, p2) = versB ? (a, b) : (b, a)
            let mid = CGPoint(x: (a.x + b.x) / 2, y: (a.y + b.y) / 2)
            if len > 56 * scale && (results[pp.id]?.debit ?? 1) > 0 {
                let ang = atan2(p2.y - p1.y, p2.x - p1.x), hd = 6 * max(scale, 0.6)
                let tip = CGPoint(x: mid.x + cos(ang) * hd * 0.6, y: mid.y + sin(ang) * hd * 0.6)
                Sk.path([tip, CGPoint(x: tip.x - hd * cos(ang - 0.4), y: tip.y - hd * sin(ang - 0.4)), CGPoint(x: tip.x - hd * cos(ang + 0.4), y: tip.y - hd * sin(ang + 0.4))], close: true, fill: pp.role.color, stroke: nil)
            }
            if len > 34 * scale {
                var txt = pp.label
                if !results.isEmpty, len > 90 * scale { txt += " · \(pp.dn)" }
                let vertical = abs(a.x - b.x) < 0.5
                let at = vertical ? CGPoint(x: mid.x + 5, y: mid.y - 12 * scale) : CGPoint(x: mid.x + 14 * scale, y: mid.y + 3)
                Sk.text(txt, at, size: 6.5 * max(scale, 0.7), color: Sk.ink, h: vertical ? .left : .left, bg: NSColor(calibratedWhite: 1, alpha: 0.85))
            }
        }
        // Symboles
        for it in s.items {
            let sel = it.id == selected
            let c = T(CGPoint(x: it.x, y: it.y))
            if sel {
                let h = it.kind.half
                Sk.rect(CGRect(x: c.x - (h.width + 6) * scale, y: c.y - (h.height + 6) * scale, width: (2 * h.width + 12) * scale, height: (2 * h.height + 12) * scale),
                        fill: NSColor.systemYellow.withAlphaComponent(0.18), stroke: NSColor.systemOrange, w: 1, radius: 4)
            }
            drawSymbol(it.kind, at: c, rotation: it.rotation, mirror: it.mirror, scale: scale, fill: NSColor.white)
            if it.kind != .noeud {
                // Repère centré au-dessus pour un organe horizontal, à droite pour un organe vertical
                let e = SchemaGeo.extent(it)
                let fs = 7.5 * max(scale, 0.7), fi = 6.5 * max(scale, 0.7)
                if SchemaGeo.labelADroite(it) {
                    let at = CGPoint(x: c.x + (e.width + 4) * scale, y: c.y)
                    Sk.text(it.label, at, size: fs, color: Sk.ink, bold: true, v: it.info.isEmpty ? .middle : .bottom, bg: NSColor.white)
                    if !it.info.isEmpty { Sk.text(it.info, at, size: fi, color: Sk.soft, v: .top) }
                } else {
                    var at = CGPoint(x: c.x, y: c.y + (e.height + 3) * scale)
                    if !it.info.isEmpty { Sk.text(it.info, at, size: fi, color: Sk.soft, h: .center); at.y += fi * 1.25 }
                    Sk.text(it.label, at, size: fs, color: Sk.ink, bold: true, h: .center, bg: NSColor.white)
                }
            }
        }
    }

    static func drawSymbol(_ k: SymbolKind, at c: CGPoint, rotation: Int = 0, mirror: Bool = false, scale: CGFloat, fill: NSColor? = nil) {
        func T(_ q: CGPoint) -> CGPoint { let r = SchemaGeo.rotate(q, rotation, mirror: mirror); return CGPoint(x: c.x + r.x * scale, y: c.y + r.y * scale) }
        let w = 1.1 * max(scale, 0.5)
        if let fill, k != .noeud {
            let h = k.half
            // fond blanc pour masquer les tuyaux sous les grands symboles
            if [.chaudiere, .pac, .ballon, .echangeur, .radiateur, .regulateur, .condenseur, .evaporateur, .bouteilleMelange, .vase].contains(k) {
                let corners = [CGPoint(x: -h.width, y: -h.height), CGPoint(x: h.width, y: -h.height), CGPoint(x: h.width, y: h.height), CGPoint(x: -h.width, y: h.height)].map(T)
                Sk.path(corners, close: true, fill: fill, stroke: nil)
            }
        }
        for pr in k.primitives {
            switch pr {
            case .line(let a, let b): Sk.line(T(a), T(b), Sk.ink, w: w)
            case .dashed(let a, let b): Sk.line(T(a), T(b), Sk.ink, w: w * 0.8, dash: [2, 2])
            case .poly(let pts, let closed, let filled): Sk.path(pts.map(T), close: closed, fill: filled ? Sk.ink : (closed ? NSColor.white : nil), stroke: Sk.ink, w: w)
            case .circle(let ctr, let r, let filled): Sk.circle(T(ctr), r: r * scale, fill: filled ? Sk.ink : NSColor.white, stroke: Sk.ink, w: w)
            case .arc(let ctr, let r, let a0, let a1):
                let path = NSBezierPath()
                let rot = CGFloat(rotation)
                var s0 = a0, s1 = a1
                if mirror { s0 = 180 - a1; s1 = 180 - a0 }
                path.appendArc(withCenter: T(ctr), radius: r * scale, startAngle: s0 + rot, endAngle: s1 + rot)
                path.lineWidth = w; Sk.ink.setStroke(); path.stroke()
            case .text(let s, let at, let size): Sk.text(s, T(at), size: size * max(scale, 0.6), color: Sk.ink, bold: true, h: .center, v: .middle)
            }
        }
    }

    static func image(_ s: Schema, size: CGSize, results: [UUID: PipeResult] = [:]) -> NSImage {
        NSImage(size: size, flipped: false) { r in
            let b = SchemaGeo.bounds(s).insetBy(dx: -10, dy: -10)
            let sc = min(r.width / b.width, r.height / b.height, 1.6)
            let ox = b.midX - r.width / 2 / sc, oy = b.midY - r.height / 2 / sc
            draw(s, in: r, origin: CGPoint(x: ox, y: oy), scale: sc, results: results)
            return true
        }
    }

    /// Figure imprimable.
    static func figure(_ s: Schema, title: String = "Schéma de principe", results: [UUID: PipeResult] = [:]) -> Figure {
        let b = SchemaGeo.bounds(s).insetBy(dx: -10, dy: -10)
        let aspect = max(1.1, min(2.4, b.width / max(b.height, 1)))
        var legend: [String] = []
        let roles = Set(s.pipes.map(\.role))
        let couleurs = PipeRole.allCases.filter { roles.contains($0) }.map { r -> String in
            let n: String
            switch r { case .aller, .refoulement: n = "rouge"; case .retour: n = "orange"; case .aspiration: n = "bleu"; case .ecs: n = "rouge foncé"; case .ef: n = "vert"; case .egAller: n = "violet"; case .egRetour: n = "bleu foncé"; case .liquide: n = "orange"; case .signal: n = "pointillé gris" }
            return "\(n) : \(r.rawValue.lowercased())"
        }
        if !couleurs.isEmpty { legend.append("Traits — " + couleurs.joined(separator: " ; ") + ".") }
        return Figure(title: title, aspect: aspect, legend: legend) { r in
            let sc = min(r.width / b.width, r.height / b.height)
            draw(s, in: r, origin: CGPoint(x: b.midX - r.width / 2 / sc, y: b.midY - r.height / 2 / sc), scale: sc, results: results)
        }
    }
}

// MARK: - Export DXF (AutoCAD R12, ASCII)

enum DXFExport {
    static func data(_ s: Schema) -> Data {
        var out = "0\nSECTION\n2\nHEADER\n9\n$ACADVER\n1\nAC1009\n9\n$INSUNITS\n70\n4\n0\nENDSEC\n"
        out += "0\nSECTION\n2\nTABLES\n0\nTABLE\n2\nLAYER\n70\n6\n"
        // Calques de la charte HYDRO de Thomas
        let layers: [(String, Int)] = [("0-ROBINETTERIE", 7), ("0-REPERES", 7), ("0-TUYAUX-CHAUD-PRIMAIRE", 1), ("0-TUYAUX-RETOUR-CHAUD", 30), ("0-TUYAUX-ECS-PRIMAIRE", 1), ("0-TUYAUX-EAU-FROIDE", 3), ("0-TUYAUX-EG-GLACEE", 202), ("0-TUYAUX-EG-RETOUR", 174), ("0-TUYAUX-FRIGORIGENE", 30), ("0-IMPULSION", 8)]
        for (n, c) in layers { out += "0\nLAYER\n2\n\(n)\n70\n0\n62\n\(c)\n6\nCONTINUOUS\n" }
        out += "0\nENDTAB\n0\nENDSEC\n0\nSECTION\n2\nENTITIES\n"
        let k: CGFloat = 5    // 1 unité de conception = 5 mm
        func f(_ v: CGFloat) -> String { String(format: "%.3f", Double(v * k)) }
        func line(_ a: CGPoint, _ b: CGPoint, _ layer: String, _ color: Int? = nil) {
            out += "0\nLINE\n8\n\(layer)\n" + (color.map { "62\n\($0)\n" } ?? "") + "10\n\(f(a.x))\n20\n\(f(a.y))\n30\n0.0\n11\n\(f(b.x))\n21\n\(f(b.y))\n31\n0.0\n"
        }
        func layer(_ r: PipeRole) -> String {
            switch r { case .aller, .refoulement: return "0-TUYAUX-CHAUD-PRIMAIRE"; case .retour: return "0-TUYAUX-RETOUR-CHAUD"; case .aspiration: return "0-TUYAUX-FRIGORIGENE"; case .ecs: return "0-TUYAUX-ECS-PRIMAIRE"; case .ef: return "0-TUYAUX-EAU-FROIDE"; case .egAller: return "0-TUYAUX-EG-GLACEE"; case .egRetour: return "0-TUYAUX-EG-RETOUR"; case .liquide: return "0-TUYAUX-FRIGORIGENE"; case .signal: return "0-IMPULSION" }
        }
        func text(_ s: String, _ at: CGPoint, _ h: CGFloat, _ layerName: String) {
            let clean = s.replacingOccurrences(of: "×", with: "x").replacingOccurrences(of: "·", with: "-")
            out += "0\nTEXT\n8\n\(layerName)\n10\n\(f(at.x))\n20\n\(f(at.y))\n30\n0.0\n40\n\(String(format: "%.2f", Double(h * k)))\n1\n\(clean)\n72\n1\n11\n\(f(at.x))\n21\n\(f(at.y))\n31\n0.0\n"
        }
        for pp in s.pipes {
            let pts = SchemaGeo.route(s, pp)
            for i in 0..<max(0, pts.count - 1) { line(pts[i], pts[i + 1], layer(pp.role)) }
            if pts.count >= 2 { text("\(pp.label) \(pp.dn)", CGPoint(x: (pts[0].x + pts[1].x) / 2, y: (pts[0].y + pts[1].y) / 2 + 4), 4, "0-REPERES") }
        }
        for it in s.items {
            func T(_ q: CGPoint) -> CGPoint { let r = SchemaGeo.rotate(q, it.rotation, mirror: it.mirror); return CGPoint(x: it.x + r.x, y: it.y + r.y) }
            for pr in it.kind.primitives {
                switch pr {
                case .line(let a, let b), .dashed(let a, let b): line(T(a), T(b), "0-ROBINETTERIE")
                case .poly(let pts, let closed, _):
                    let q = pts.map(T)
                    for i in 0..<max(0, q.count - 1) { line(q[i], q[i + 1], "0-ROBINETTERIE") }
                    if closed, let a = q.last, let b = q.first { line(a, b, "0-ROBINETTERIE") }
                case .circle(let c, let r, _):
                    let cc = T(c); out += "0\nCIRCLE\n8\nSYMBOLES\n10\n\(f(cc.x))\n20\n\(f(cc.y))\n30\n0.0\n40\n\(f(r))\n"
                case .arc(let c, let r, let a0, let a1):
                    let cc = T(c)
                    var s0 = a0, s1 = a1
                    if it.mirror { s0 = 180 - a1; s1 = 180 - a0 }
                    out += "0\nARC\n8\nSYMBOLES\n10\n\(f(cc.x))\n20\n\(f(cc.y))\n30\n0.0\n40\n\(f(r))\n50\n\(Double(s0) + Double(it.rotation))\n51\n\(Double(s1) + Double(it.rotation))\n"
                case .text(let str, let at, let h): text(str, T(at), h, "0-ROBINETTERIE")
                }
            }
            if it.kind != .noeud { text(it.label, CGPoint(x: it.x + it.kind.half.width + 8, y: it.y + it.kind.half.height + 4), 4, "0-REPERES") }
        }
        out += "0\nENDSEC\n0\nEOF\n"
        return Data(out.utf8)
    }
}

// MARK: - Lecture tolérante (anciens schémas enregistrés)

extension SchemaPipe {
    enum CodingKeys: String, CodingKey { case id, from, fromPort, to, toPort, label, role, materiau, dn, longueur, puissance, deltaT, debitManuel, coudes, tesPassage, tesDerivation, vannes, zetaAutre, indice, bendX }
    init(from d: Decoder) throws {
        let c = try d.container(keyedBy: CodingKeys.self)
        id = try c.decode(UUID.self, forKey: .id)
        from = try c.decode(UUID.self, forKey: .from); fromPort = try c.decodeIfPresent(Int.self, forKey: .fromPort) ?? 0
        to = try c.decode(UUID.self, forKey: .to); toPort = try c.decodeIfPresent(Int.self, forKey: .toPort) ?? 0
        label = try c.decodeIfPresent(String.self, forKey: .label) ?? ""
        role = try c.decodeIfPresent(PipeRole.self, forKey: .role) ?? .aller
        materiau = try c.decodeIfPresent(String.self, forKey: .materiau) ?? "cuivre"
        dn = try c.decodeIfPresent(String.self, forKey: .dn) ?? "22 × 1"
        longueur = try c.decodeIfPresent(Double.self, forKey: .longueur) ?? 5
        puissance = try c.decodeIfPresent(Double.self, forKey: .puissance) ?? 0
        deltaT = try c.decodeIfPresent(Double.self, forKey: .deltaT) ?? 10
        debitManuel = try c.decodeIfPresent(Double.self, forKey: .debitManuel) ?? 0
        coudes = try c.decodeIfPresent(Int.self, forKey: .coudes) ?? 0
        tesPassage = try c.decodeIfPresent(Int.self, forKey: .tesPassage) ?? 0
        tesDerivation = try c.decodeIfPresent(Int.self, forKey: .tesDerivation) ?? 0
        vannes = try c.decodeIfPresent(Int.self, forKey: .vannes) ?? 0
        zetaAutre = try c.decodeIfPresent(Double.self, forKey: .zetaAutre) ?? 0
        indice = try c.decodeIfPresent(Bool.self, forKey: .indice) ?? false
        bendX = try c.decodeIfPresent(Double.self, forKey: .bendX)
    }
}

extension Schema {
    enum CodingKeys: String, CodingKey { case id, name, kind, items, pipes, fluide, temperature, created }
    init(from d: Decoder) throws {
        let c = try d.container(keyedBy: CodingKeys.self)
        id = try c.decode(UUID.self, forKey: .id)
        name = try c.decodeIfPresent(String.self, forKey: .name) ?? "Schéma"
        kind = try c.decodeIfPresent(SchemaKind.self, forKey: .kind) ?? .hydraulique
        items = (try? c.decodeIfPresent([SchemaItem].self, forKey: .items)) ?? []
        pipes = (try? c.decodeIfPresent([SchemaPipe].self, forKey: .pipes)) ?? []
        fluide = try c.decodeIfPresent(String.self, forKey: .fluide) ?? "eau"
        temperature = try c.decodeIfPresent(Double.self, forKey: .temperature) ?? 60
        created = try c.decodeIfPresent(Date.self, forKey: .created) ?? Date()
    }
}
