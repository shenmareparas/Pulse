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
    var large: Bool { c["Family"]=="Large" }
    var chartHeight: CGFloat {
        if small { return 26 }
        if large { return c["Density"]=="Compact" ? 76 : 116 }
        return c["Density"]=="Compact" ? 30 : 40
    }
    func stat(_ name:String, _ value:String) -> some View {
        HStack(spacing:6) {
            Text(name).foregroundStyle(.secondary).lineLimit(1)
            Spacer(minLength:0)
            Text(value).monospacedDigit().lineLimit(1).minimumScaleFactor(0.7)
        }.font(large ? .callout : .caption)
    }
    var accent: Color { Color(hex:c["Accent"] ?? "#16B891") }
    func tint(_ key:String)->Color {
        guard let hex = c[key], hex.hasPrefix("#") else { return accent }
        return Color(hex:hex)
    }
    var body: some View {
        VStack(alignment:c["Alignment"]=="Center" ? .center : c["Alignment"]=="End" ? .trailing : .leading,
               spacing:(Double(c["Spacing"] ?? "") ?? 8) * (c["Density"]=="Compact" ? 0.5 : 1)) {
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
                            if c["Fill"]=="On" {
                                AreaMark(x:.value("Day",i),y:.value("Revenue",r.trend[i]))
                                    .foregroundStyle(LinearGradient(colors:[tint("Chart color").opacity(0.3),.clear],startPoint:.top,endPoint:.bottom))
                            }
                            LineMark(x:.value("Day",i),y:.value("Revenue",r.trend[i])).lineStyle(StrokeStyle(lineWidth:Double(c["Thickness"] ?? "") ?? 3))
                        }
                    }.foregroundStyle(tint("Chart color")).chartXAxis(.hidden).chartYAxis(c["Labels"]=="On" ? .visible : .hidden).frame(height:chartHeight)
                case "Top apps":
                    ForEach(0..<min(r.ranking.count,small ? 1 : Int(c["Count"] ?? "") ?? 3),id:\.self) { i in
                        stat(c["Names"]=="Off" ? "#\(i+1)" : r.ranking[i][0],r.ranking[i][1])
                    }
                case "Metrics":
                    ForEach(r.metrics.keys.sorted(),id:\.self) { k in stat(k,r.metrics[k]!) }
                case "Goal": ProgressView(value:min(1,max(0,r.goal))).tint(tint("Goal color"))
                default: EmptyView()
                }
            }
        }.frame(maxWidth:.infinity,alignment:c["Alignment"]=="Center" ? .center : c["Alignment"]=="End" ? .trailing : .leading)
    }
}
struct Tile: View {
    let item: Saved
    var previewSize: CGSize? = nil
    var ink: Color {
        if let text = item.config["Text"], text.hasPrefix("#") { return Color(hex:text) }
        return ["System","Glass"].contains(item.config["Background"] ?? "System") ? .primary : .white
    }
    var body: some View {
        Card(c:item.config,r:item.report,small:item.config["Family"]=="Small")
            .fixedSize(horizontal:false,vertical:true)
            .padding(item.config["Density"]=="Compact" ? 12 : 16)
            .frame(width:previewSize?.width,height:previewSize?.height,alignment:.topLeading)
            .foregroundStyle(ink)
            .background {
                switch item.config["Background"] {
                case "Glass":
                    if #available(macOS 26, *) {
                        Color.clear.glassEffect(.regular,in:RoundedRectangle(cornerRadius:22))
                    } else { Rectangle().fill(.ultraThinMaterial) }
                case "OLED": Color.black
                case "Gradient": LinearGradient(colors:[Color(hex:item.config["Surface"] ?? "#152336"),Color(hex:item.config["Accent"] ?? "#16B891")],startPoint:.topLeading,endPoint:.bottomTrailing)
                case "Solid": Color(hex:item.config["Surface"] ?? "#152336")
                default: Color(nsColor:.controlBackgroundColor)
                }
            }.clipShape(RoundedRectangle(cornerRadius:22))
    }
}
