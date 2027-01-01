import Foundation

@main
struct ComponentChecks {
    static func main() throws {
        let names = WidgetComponents.names
        var checks = 0
        for mask in 0..<(1 << names.count) {
            let active = names.enumerated().compactMap { mask & (1 << $0.offset) != 0 ? $0.element : nil }
            let original = WidgetComponents(active.joined(separator: ","))
            for name in names {
                var draft = original
                let before = draft.rows
                let on = !draft.isEnabled(name)
                draft.setEnabled(name, on)
                draft.setEnabled(name, on)
                precondition(draft.rows == before && draft.isEnabled(name) == on)
                for other in names where other != name {
                    precondition(draft.isEnabled(other) == original.isEnabled(other))
                }
                draft.setEnabled(name, !on)
                precondition(draft.parts == original.parts)
                for step in [-1, 1] {
                    var moved = draft
                    moved.move(name, by: step)
                    var expected = active
                    if let i = active.firstIndex(of: name), active.indices.contains(i + step) {
                        expected.swapAt(i, i + step)
                    }
                    precondition(moved.parts == expected.joined(separator: ","))
                }
                checks += 1
            }
        }
        var first = WidgetComponents("Chart,Growth,Earnings,Chart,Unknown")
        first.setEnabled("Growth", false)
        let hiddenRow = first.rows[1]
        first.move("Earnings", by: -1)
        precondition(first.rows[1] == hiddenRow && first.parts == "Earnings,Chart")
        first.setEnabled("Growth", true)
        precondition(first.parts == "Earnings,Growth,Chart")
        var duplicate = first
        duplicate.setEnabled("Metrics", true)
        for design in [first, duplicate] {
            let json = try JSONEncoder().encode(["Parts":design.parts])
            let decoded = try JSONDecoder().decode([String:String].self, from: json)
            precondition(WidgetComponents(decoded["Parts"]!).parts == design.parts)
        }
        precondition(!first.isEnabled("Metrics") && duplicate.isEnabled("Metrics"))
        print("Passed \(checks) component cases plus hidden-row, duplicate and JSON checks")
    }
}
