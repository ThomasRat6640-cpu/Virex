// swift-tools-version:5.10
import PackageDescription

let package = Package(
    name: "CalculLibre",
    platforms: [.macOS(.v14)],
    targets: [
        .executableTarget(name: "CalculLibre", path: "Sources/CalculLibre")
    ]
)
