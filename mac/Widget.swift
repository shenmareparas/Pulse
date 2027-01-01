import SwiftUI
import WidgetKit
import AppIntents

struct Select: WidgetConfigurationIntent {
    static var title: LocalizedStringResource = "Pulse widget"
    @Parameter(title:"Saved design number",default:1) var number:Int
}
struct Entry:TimelineEntry {
    var date = Date()
    let index:Int
    let item:Saved?
}
struct Provider:AppIntentTimelineProvider {
    func placeholder(in context:Context)->Entry { Entry(index:0,item:nil) }
    func snapshot(for configuration:Select,in context:Context) async -> Entry {
        let i = configuration.number - 1
        let all = saved()
        return Entry(index:i,item:all.indices.contains(i) ? all[i] : nil)
    }
    func timeline(for configuration:Select,in context:Context) async -> Timeline<Entry> {
        let e = await snapshot(for:configuration,in:context)
        return Timeline(entries:[e],policy:.after(Date().addingTimeInterval(1800)))
    }
}
@main struct PulseWidget: Widget {
    var body: some WidgetConfiguration {
        AppIntentConfiguration(kind:"Pulse",intent:Select.self,provider:Provider()){ e in
            Group {
                if let item = e.item {
                    Tile(item:item).widgetURL(URL(string:"pulse-admob://open/\(e.index)"))
                } else { Text("Save a design in Pulse") }
            }.containerBackground(.clear,for:.widget)
        }.configurationDisplayName("Pulse").supportedFamilies([.systemSmall,.systemMedium,.systemLarge]).contentMarginsDisabled()
    }
}
