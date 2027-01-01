struct WidgetComponents {
    static let names = ["Earnings", "Growth", "Chart", "Top apps", "Goal", "Metrics"]
    private(set) var rows: [String]
    private var enabled: Set<String>

    init(_ parts: String = "") {
        var seen = Set<String>()
        let visible = parts.split(separator: ",").map(String.init).filter {
            Self.names.contains($0) && seen.insert($0).inserted
        }
        rows = visible + Self.names.filter { !seen.contains($0) }
        enabled = seen
    }

    var parts: String { rows.filter(isEnabled).joined(separator: ",") }
    func isEnabled(_ name: String) -> Bool { enabled.contains(name) }

    mutating func setEnabled(_ name: String, _ on: Bool) {
        guard rows.contains(name) else { return }
        if on { enabled.insert(name) } else { enabled.remove(name) }
    }

    // Hidden rows stay anchored while the preview swaps adjacent visible components.
    func neighbor(of name: String, by step: Int) -> String? {
        let visible = rows.filter(isEnabled)
        guard let index = visible.firstIndex(of: name),
              step == -1 || step == 1, visible.indices.contains(index + step) else { return nil }
        return visible[index + step]
    }

    mutating func move(_ name: String, by step: Int) {
        guard let other = neighbor(of: name, by: step),
              let from = rows.firstIndex(of: name), let to = rows.firstIndex(of: other) else { return }
        rows.swapAt(from, to)
    }
}
