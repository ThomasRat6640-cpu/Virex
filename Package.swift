// swift-tools-version:5.10
import PackageDescription

let package = Package(
    name: "Virex",
    platforms: [.macOS(.v14)],
    targets: [
        .executableTarget(name: "Virex", path: "Sources/Virex")
    ]
)
