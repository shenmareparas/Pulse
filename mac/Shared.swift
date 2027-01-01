import SwiftUI
import Charts
import WidgetKit

typealias Config = [String:String]
struct Report: Codable {
    var earnings = "—", growth = "", status = ""
    var accounts: [String] = [], publishers: [String] = []
    var publisherLabels: Config?
    var reportZone: String?
    var reportDay: String?
    var summary: [String]?
    var weekly: [[Double?]]?
    var series: [[Double?]]?
    var unitRows: [[String]]?
    var emails: [String:String]?
    var apps: [String:String] = [:]
    var ranking: [[String]] = []
    var metrics: [String:String] = [:], detail: [String:String] = [:]
    var goal = 0.0
    var trend: [Double] = []
}
struct Saved: Codable {
    var config: Config
    var report: Report
}
let store = UserDefaults(suiteName: (Bundle.main.object(forInfoDictionaryKey: "GroupName") as? String) ?? "studio.pulse.shared")!
func saved() -> [Saved] {
    (try? JSONDecoder().decode([Saved].self,from:store.data(forKey:"saved") ?? Data())) ?? []
}
extension Color {
    init(hex: String) {
        let n = Int(hex.dropFirst(),radix:16) ?? 0
        self.init(red:Double(n >> 16)/255,green:Double((n >> 8)&255)/255,blue:Double(n&255)/255)
    }
}
struct Card: View {
    let c: Config
    let r: Report
    var small = false
    var accent: Color { Color(hex:c["Accent"] ?? "#16B891") }
    func tint(_ key:String)->Color {
        guard let hex = c[key], hex.hasPrefix("#") else { return accent }
        return Color(hex:hex)
    }
    var body: some View {
        VStack(alignment:c["Alignment"]=="Center" ? .center : c["Alignment"]=="End" ? .trailing : .leading,
               spacing:Double(c["Spacing"] ?? "") ?? 8) {
            Text((r.status.contains("Sample") ? "Sample · " : "")+(c["Period"] ?? "Today")).font(.caption).foregroundStyle(.secondary)
            ForEach((c["Parts"] ?? "").components(separatedBy:","),id:\.self) { part in
                switch part {
                case "Earnings":
                    Text(r.earnings).font(.system(size:Double(c["Size"] ?? "") ?? 32,weight:c["Weight"]=="Regular" ? .regular : .bold,design:c["Font"]=="Mono" ? .monospaced : c["Font"]=="Serif" ? .serif : .default)).minimumScaleFactor(0.45).lineLimit(1)
                case "Growth": Text(r.growth).foregroundStyle(tint(r.growth.contains("-") ? "Loss" : "Gain"))
                case "Chart":
                    Chart(Array(r.trend.indices),id:\.self){ i in
                        if c["Type"]=="Bars" {
                            BarMark(x:.value("Day",i),y:.value("Revenue",r.trend[i]))
                        } else {
                            LineMark(x:.value("Day",i),y:.value("Revenue",r.trend[i])).lineStyle(StrokeStyle(lineWidth:Double(c["Thickness"] ?? "") ?? 3))
                        }
                    }.foregroundStyle(tint("Chart color")).chartXAxis(.hidden).chartYAxis(.hidden).frame(height:small ? 26 : 60)
                case "Top apps":
                    ForEach(0..<min(r.ranking.count,small ? 1 : Int(c["Count"] ?? "") ?? 3),id:\.self) { i in
                        LabeledContent(c["Names"]=="Off" ? "#\(i+1)" : r.ranking[i][0],value:r.ranking[i][1]).font(.caption).lineLimit(1)
                    }
                case "Metrics":
                    ForEach(r.metrics.keys.sorted(),id:\.self) { k in LabeledContent(k,value:r.metrics[k]!).font(.caption) }
                case "Goal": ProgressView(value:min(1,max(0,r.goal))).tint(tint("Goal color"))
                default: EmptyView()
                }
            }
        }.frame(maxWidth:.infinity,alignment:.leading)
    }
}
struct Tile: View {
    let item: Saved
    var body: some View {
        Card(c:item.config,r:item.report,small:item.config["Family"]=="Small").padding(20)
            .foregroundStyle(["System","Glass"].contains(item.config["Background"] ?? "System") ? Color.primary : Color.white)
            .background {
                switch item.config["Background"] {
                case "Glass":
                    if #available(macOS 26, *) {
                        Color.clear.glassEffect(.regular,in:RoundedRectangle(cornerRadius:22))
                    } else { Rectangle().fill(.ultraThinMaterial) }
                case "OLED": Color.black
                case "Gradient": LinearGradient(colors:[Color(hex:item.config["Surface"]!),Color(hex:item.config["Accent"]!)],startPoint:.topLeading,endPoint:.bottomTrailing)
                case "Solid": Color(hex:item.config["Surface"]!)
                default: Color.gray.opacity(0.09)
                }
            }.clipShape(RoundedRectangle(cornerRadius:22))
    }
}
