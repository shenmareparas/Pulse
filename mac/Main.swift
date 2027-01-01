import SwiftUI
import WidgetKit
import UniformTypeIdentifiers

struct Spec: Decodable {
    let templates: Config
    let groups: [String:[String:[String]]]
    func make(_ name:String) -> Config {
        var c = ["Name":name,"Template":name,"Parts":templates[name] ?? "","Family":"Medium"]
        for group in groups.values { for (k,v) in group { c[k] = v.first } }
        if ["OLED","Glass"].contains(name) { c["Background"] = name }
        return c
    }
}
let spec = try! JSONDecoder().decode(Spec.self,from:Data(contentsOf:Bundle.main.url(forResource:"studio",withExtension:"json")!))
let pages = ["Overview","Apps","Reports","Widgets","Settings"]
let parts = ["Earnings","Growth","Chart","Top apps","Goal","Metrics"]

func request(_ c:Config, _ op:String, _ kind:String="network", _ dim:String="", _ id:String="") async throws -> Report {
    let process = Process()
    process.executableURL = Bundle.main.bundleURL.appendingPathComponent("Contents/Helpers/pulse-report")
    let input = Pipe(), output = Pipe()
    process.standardInput = input
    process.standardOutput = output
    try process.run()
    input.fileHandleForWriting.write(try JSONSerialization.data(withJSONObject:["config":c,"op":op,"kind":kind,"dim":dim,"id":id] as [String:Any]))
    try input.fileHandleForWriting.close()
    let data = output.fileHandleForReading.readDataToEndOfFile()
    process.waitUntilExit()
    return try JSONDecoder().decode(Report.self,from:data)
}

@MainActor final class Model: ObservableObject {
    @Published var config = spec.make("Overview")
    @Published var page = "Overview"
    @Published var report = Report()
    @Published var widgets = saved()
    @Published var kind = "network"
    @Published var dim = ""
    @Published var editing = false
    var index:Int?
    var previous = Config()
    var serial = 0
    func refresh(_ op:String="read",_ id:String=""){
        serial += 1
        let version = serial
        let requestConfig = config
        if config["Privacy"]=="On" { report = Report(earnings:"••••") }
        let detailed = page=="Reports" && !editing
        Task {
            do {
                if op=="read" {
                    try await Task.sleep(for:.milliseconds(120))
                    guard version==serial else { return }
                }
                let result = try await request(requestConfig,op,detailed ? kind : "network",detailed ? dim : "",id)
                if serial == version { report = result }
                if op != "read" {
                    for i in widgets.indices {
                        let c = widgets[i].config
                        let next = try await request(c,op=="sync" ? "sync" : "read")
                        if widgets.indices.contains(i), widgets[i].config==c { widgets[i].report = next }
                    }
                    persist()
                }
            } catch { report.status = "Reporting helper unavailable" }
        }
    }
    func persist(){
        store.set(try? JSONEncoder().encode(widgets),forKey:"saved")
        WidgetCenter.shared.reloadAllTimelines()
    }
    func edit(_ c:Config,_ i:Int?=nil){
        previous = config
        editing = true
        index = i
        config = c
        refresh()
    }
    func finish(_ save:Bool){
        if save {
            let item = Saved(config:config,report:Report())
            if let i = index { widgets[i] = item } else { widgets.append(item) }
            persist()
        }
        editing = false
        config = previous
        refresh(save ? "sync" : "read")
    }
    func open(_ i:Int){
        guard widgets.indices.contains(i) else { return }
        config = widgets[i].config
        page = config["Destination"] ?? "Overview"
        editing = false
        refresh("sync")
    }
}
struct Dashboard: View {
    @ObservedObject var m:Model
    func binding(_ k:String) -> Binding<String> {
        Binding(get:{m.config[k] ?? ""},set:{m.config[k]=$0})
    }
    var ordered:[String] { (m.config["Parts"] ?? "").split(separator:",").map(String.init) }
    func field(_ k:String,_ values:[String]) -> some View {
        let items = k=="Account" ? ["All"]+m.report.publishers : k=="App" ? ["All"]+m.report.apps.keys.sorted() : values
        return Picker(k,selection:binding(k)){
            ForEach(items,id:\.self){ v in Text(m.report.apps[v] ?? v).tag(v) }
        }
    }
    var editor: some View {
        VStack {
            HStack {
                Button("Cancel"){ m.finish(false) }
                Spacer()
                Text("Edit Widget").font(.headline)
                Spacer()
                Button("Done"){ m.finish(true) }.keyboardShortcut(.defaultAction)
            }
            ScrollView {
                Tile(item:Saved(config:m.config,report:m.report)).frame(width:m.config["Family"]=="Small" ? 170 : 340)
            }.frame(maxHeight:m.config["Family"]=="Large" ? 320 : 190)
            Picker("Size",selection:binding("Family")){
                ForEach(["Small","Medium","Large"],id:\.self){ Text($0) }
            }.pickerStyle(.segmented).frame(width:330)
            Form {
                TextField("Name",text:binding("Name"))
                Section("Components") {
                    ForEach(ordered+parts.filter{!ordered.contains($0)},id:\.self){ part in
                        HStack {
                            Button("↑"){
                                if let i = ordered.firstIndex(of:part), i>0 {
                                    var a = ordered
                                    a.swapAt(i,i-1)
                                    m.config["Parts"] = a.joined(separator:",")
                                }
                            }.disabled(ordered.first != nil && ordered.first==part || !ordered.contains(part))
                            Toggle(part,isOn:Binding(get:{ordered.contains(part)},set:{ on in
                                m.config["Parts"] = (on ? ordered+[part] : ordered.filter{$0 != part}).joined(separator:",")
                            }))
                        }
                    }
                }
                ForEach(spec.groups.keys.sorted(),id:\.self){ g in
                    Section(g){
                        ForEach(spec.groups[g]!.keys.sorted(),id:\.self){ k in field(k,spec.groups[g]![k]!) }
                    }
                }
                Button("Reset"){ m.config = spec.make(m.config["Template"] ?? "Overview") }
            }.formStyle(.grouped)
        }.padding()
    }
    var gallery: some View {
        VStack(alignment:.leading,spacing:16){
            ForEach(m.widgets.indices,id:\.self){ i in
                let item = m.widgets[i]
                HStack {
                    Text(item.config["Name"] ?? "Widget").font(.headline)
                    Spacer()
                    Button("Edit"){m.edit(item.config,i)}
                    Button("Duplicate"){m.edit(item.config)}
                    Button("Export"){
                        let panel = NSSavePanel()
                        panel.nameFieldStringValue = "Pulse.json"
                        if panel.runModal() == .OK, let url = panel.url {
                            try? JSONEncoder().encode(item.config).write(to:url)
                        }
                    }
                }
                Tile(item:item).onTapGesture {m.open(i)}
            }
            Text("Templates").font(.title2)
            LazyVGrid(columns:[GridItem(.adaptive(minimum:130))]){
                ForEach(spec.templates.keys.sorted(),id:\.self){ name in
                    Button(name){ m.edit(spec.make(name)) }.controlSize(.large)
                }
            }
            Button("Import"){
                let panel = NSOpenPanel()
                panel.allowedContentTypes = [.json]
                if panel.runModal() == .OK, let url = panel.url,
                   let data = try? Data(contentsOf:url), data.count < 32768,
                   let c = try? JSONDecoder().decode(Config.self,from:data),
                   let name = c["Template"], spec.templates[name] != nil {
                    var base = spec.make(name)
                    for k in Array(base.keys) {
                        guard let v = c[k] else { continue }
                        if k=="Parts" {
                            var seen = Set<String>()
                            base[k] = v.components(separatedBy:",").filter{ parts.contains($0) && seen.insert($0).inserted }.joined(separator:",")
                        } else if ["App","Account","Name"].contains(k) {
                            base[k] = String(v.prefix(256))
                        } else if (k=="Family" && ["Small","Medium","Large"].contains(v)) || spec.groups.values.contains(where: { $0[k]?.contains(v)==true }) {
                            base[k] = v
                        }
                    }
                    m.edit(base)
                }
            }
        }
    }
    var content: some View {
        ScrollView {
            VStack(alignment:.leading,spacing:20){
                HStack {
                    Text(m.page).font(.largeTitle.bold())
                    Spacer()
                    Button("Refresh"){m.refresh("sync")}
                }
                Text(m.report.status).foregroundStyle(.secondary)
                switch m.page {
                case "Widgets": gallery
                case "Settings":
                    Button("Connect Google account"){m.refresh("connect")}
                    ForEach(m.report.accounts,id:\.self){ key in
                        Button("Remove account "+String(key.prefix(8))){m.refresh("remove",key)}
                    }
                    ForEach(["Currency","Privacy","Target","Cycle","Refresh"],id:\.self){ key in
                        field(key,spec.groups.values.compactMap{$0[key]}.first!)
                    }
                default:
                    HStack {
                        field("Account",[])
                        field("App",[])
                        field("Period",spec.groups["Content"]!["Period"]!)
                    }
                    if m.page=="Reports" {
                        Picker("Source",selection:$m.kind){Text("Network").tag("network");Text("Mediation").tag("mediation")}.pickerStyle(.segmented)
                        Picker("Group by",selection:$m.dim){
                            Text("None").tag("")
                            ForEach(["COUNTRY","FORMAT","AD_UNIT"],id:\.self){Text($0)}
                        }
                    }
                    let layout = m.page=="Apps" ? "Top apps" : m.page=="Reports" ? "Earnings,Chart,Metrics" : "Earnings,Growth,Chart,Goal,Top apps"
                    Tile(item:Saved(config:m.config.merging(["Parts":layout,"Count":"100"]){_,v in v},report:m.report))
                    if m.page=="Reports" && !m.dim.isEmpty {
                        ForEach(m.report.detail.keys.sorted(),id:\.self){ key in LabeledContent(key,value:m.report.detail[key]!) }
                    }
                }
            }.padding(28)
        }
    }
    var body: some View {
        NavigationSplitView {
            List(pages,id:\.self,selection:Binding<String?>(get:{m.page},set:{m.page=$0 ?? "Overview"})){ p in Text(p) }.disabled(m.editing)
        } detail: {
            if m.editing { editor } else { content }
        }
        .frame(minWidth:750,minHeight:600)
        .onChange(of:m.config){old,new in
            if !m.editing { store.set(new,forKey:"dashboard") }
            let changed = ["Currency","App","Account","Period","Target","Cycle","Privacy","Compact","Decimals","Comparison","Rank by","Trend window"].contains { old[$0] != new[$0] }
            if changed { m.refresh(old["Currency"] != new["Currency"] ? "sync" : "read") }
        }
        .onChange(of:[m.page,m.kind,m.dim]){_,_ in m.refresh("sync")}
        .onOpenURL { url in if let i = Int(url.lastPathComponent){ m.open(i) } }
        .task {
            if let c = store.dictionary(forKey:"dashboard") as? Config { m.config = c }
            while !Task.isCancelled {
                m.refresh("sync")
                try? await Task.sleep(for:.seconds(60*(Double(m.config["Refresh"] ?? "") ?? 30)))
            }
        }
    }
}
@main struct Pulse:App {
    @StateObject var model = Model()
    var body: some Scene {
        Window("Pulse",id:"pulse"){Dashboard(m:model)}
        MenuBarExtra(model.report.earnings,systemImage:"chart.xyaxis.line"){
            Text(model.report.status)
            Button("Refresh"){model.refresh("sync")}
            Button("Quit"){NSApplication.shared.terminate(nil)}
        }
    }
}
