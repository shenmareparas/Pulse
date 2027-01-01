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


func request(_ c:Config, _ op:String, _ kind:String="network", _ dim:String="", _ id:String="", settings:Bool=false, dashboard:Bool=true) async throws -> Report {
    let process = Process()
    process.executableURL = Bundle.main.bundleURL.appendingPathComponent("Contents/Helpers/pulse-report")
    let input = Pipe(), output = Pipe()
    process.standardInput = input
    process.standardOutput = output
    try process.run()
    input.fileHandleForWriting.write(try JSONSerialization.data(withJSONObject:["config":c,"op":op,"kind":kind,"dim":dim,"id":id,"settings":settings,"dashboard":dashboard] as [String:Any]))
    try input.fileHandleForWriting.close()
    let data = output.fileHandleForReading.readDataToEndOfFile()
    process.waitUntilExit()
    return try JSONDecoder().decode(Report.self,from:data)
}

@MainActor final class Model: ObservableObject {
    @Published var config = (UserDefaults.standard.dictionary(forKey:"dashboard") as? Config)
        ?? (store.dictionary(forKey:"dashboard") as? Config)
        ?? spec.make("Overview")
    private var started = false
    func start() {
        guard !started else { return }
        started = true
        refresh("sync")
    }
    @Published var page = "Overview"
    @Published var dashboard = Report()
    @Published private var breakdownReport: Report?
    private var breakdownTask: Task<Void,Never>?
    @Published private var loadingBreakdown = false
    private var customReport: Bool {
        kind != "network" || !["","AD_UNIT"].contains(dim)
    }
    var report: Report {
        guard page=="Reports", customReport, !editing else { return dashboard }
        return breakdownReport ?? Report(accounts:dashboard.accounts, publishers:dashboard.publishers,
                                         publisherLabels:dashboard.publisherLabels, apps:dashboard.apps)
    }
    var showingProgress: Bool {
        busy || (page=="Reports" && loadingBreakdown)
    }
    func loadBreakdown(force:Bool=false) {
        breakdownTask?.cancel()
        loadingBreakdown = false
        if !force { breakdownReport = nil }
        guard customReport, !editing, config["Privacy"] != "On" else { return }
        let source = kind, group = dim, filters = config
        loadingBreakdown = true
        breakdownTask = Task {
            defer { if !Task.isCancelled { loadingBreakdown = false } }
            do {
                var result = try await request(filters,force ? "sync":"read",source,group)
                if !force && !Task.isCancelled && result.status=="No cached report" {
                    result = try await request(filters,"sync",source,group)
                }
                if !Task.isCancelled { breakdownReport = result }
            } catch {
                if !Task.isCancelled { breakdownReport = Report(status:"Report unavailable") }
            }
        }
    }
    @Published var widgets = saved()
    @Published var kind = "network"
    @Published var dim = ""
    @Published var editing = false
    var index:Int?
    var previous = Config()
    @Published var busy = false
    @Published var connecting = false
    var serial = 0
    func refresh(_ op:String="read",_ id:String=""){
        if connecting { return }
        busy = true
        connecting = op == "connect"
        serial += 1
        let version = serial
        let requestConfig = config
        if config["Privacy"]=="On" { dashboard = Report(earnings:"••••") }
        if op=="read" { loadBreakdown() }
        if op=="remove" || op=="connect" {
            breakdownTask?.cancel()
            loadingBreakdown = false
            breakdownReport = nil
        }
        let source = "network"
        let breakdown = "AD_UNIT"
        let includeEmails = !editing
        Task {
            defer { if serial == version { busy = false; connecting = false } }
            do {
                if op=="read" {
                    try await Task.sleep(for:.milliseconds(120))
                    guard version==serial else { return }
                }
                if op=="sync" && dashboard.trend.isEmpty && requestConfig["Privacy"] != "On" {
                    if let cached = try? await request(requestConfig,"read",source,breakdown,settings:includeEmails),
                       serial == version, !cached.trend.isEmpty { dashboard = cached }
                }
                var result = try await request(requestConfig,op,source,breakdown,id,settings:includeEmails)
                if op=="read" && serial==version && result.status=="No cached report" && !editing {
                    result = try await request(requestConfig,"sync",source,breakdown,settings:includeEmails)
                }
                if serial == version {
                    dashboard = result
                    if op != "read" && customReport && !editing { loadBreakdown(force:true) }
                }
                if op != "read" && version==serial {
                    for i in widgets.indices {
                        guard serial==version, widgets.indices.contains(i) else { break }
                        let c = widgets[i].config
                        let reuse = source=="network" && breakdown=="AD_UNIT" && c["Currency"]==requestConfig["Currency"]
                        let next = try await request(c,op=="sync" && !reuse ? "sync" : "read","network","AD_UNIT",dashboard:false)
                        if widgets.indices.contains(i), widgets[i].config==c { widgets[i].report = next }
                    }
                    persist()
                }
            } catch { if version==serial { dashboard.status = "Reporting helper unavailable" } }
        }
    }
    func persist(){
        store.set(try? JSONEncoder().encode(widgets),forKey:"saved")
        WidgetCenter.shared.reloadAllTimelines()
    }
    @Published private(set) var components = WidgetComponents()
    func loadDraft(_ draft: Config) {
        components = WidgetComponents(draft["Parts"] ?? "")
        config = draft.merging(["Parts":components.parts]) { _, normalized in normalized }
    }
    func updateComponents(_ change: (inout WidgetComponents) -> Void) {
        guard editing else { return }
        var draft = components
        change(&draft)
        components = draft
        config["Parts"] = draft.parts
    }
    func edit(_ c:Config,_ i:Int?=nil){
        previous = config
        editing = true
        index = i
        loadDraft(c)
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
    @AppStorage("todayRefreshMinutes") var todayRefresh = 5
    var interval: Int {
        m.config["Period"]=="Today" ? todayRefresh : Int(m.config["Refresh"] ?? "") ?? 30
    }
    @State var hoveringSetup = false
    @State var reconnectKey:String?
    @State var removeKey:String?
    @State var showSetup = !FileManager.default.fileExists(atPath:FileManager.default.homeDirectoryForCurrentUser.appendingPathComponent(".pulse/client.json").path)
    @ObservedObject var m:Model
    func importClient() {
        let panel = NSOpenPanel()
        panel.allowedContentTypes = [.json]
        guard panel.runModal() == .OK, let url = panel.url else { return }
        do {
            let data = try Data(contentsOf: url)
            guard let json = try JSONSerialization.jsonObject(with: data) as? [String:Any],
                  let client = json["installed"] as? [String:Any],
                  let id = client["client_id"] as? String, id.hasSuffix(".apps.googleusercontent.com"),
                  let secret = client["client_secret"] as? String, !secret.isEmpty,
                  client["auth_uri"] as? String == "https://accounts.google.com/o/oauth2/auth",
                  client["token_uri"] as? String == "https://oauth2.googleapis.com/token" else {
                m.dashboard.status = "Choose a Google Desktop app OAuth JSON file with a client secret."
                return
            }
            let folder = FileManager.default.homeDirectoryForCurrentUser.appendingPathComponent(".pulse")
            try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true,
                                                    attributes: [.posixPermissions: 0o700])
            let file = folder.appendingPathComponent("client.json")
            try data.write(to: file, options: .atomic)
            try FileManager.default.setAttributes([.posixPermissions: 0o600], ofItemAtPath: file.path)
            m.dashboard.status = "OAuth client saved. Select Connect Google account."
        } catch {
            m.dashboard.status = "Could not import the file. Check the JSON and file permissions."
        }
    }
    func binding(_ k:String) -> Binding<String> {
        Binding(get:{m.config[k] ?? ""},set:{m.config[k]=$0})
    }
    func componentRow(_ name: String) -> some View {
        HStack(spacing: 12) {
            Toggle(name, isOn: Binding(
                get: { m.components.isEnabled(name) },
                set: { on in m.updateComponents { $0.setEnabled(name, on) } }
            )).toggleStyle(.switch)
            ForEach([-1, 1], id: \.self) { step in
                let direction = step < 0 ? "up" : "down"
                Button {
                    m.updateComponents { $0.move(name, by: step) }
                } label: {
                    Image(systemName: "arrow." + direction)
                        .frame(width: 24, height: 24).contentShape(Rectangle())
                }
                .buttonStyle(.borderless)
                .accessibilityLabel("Move " + name + " " + direction)
                .help("Move " + name + " " + direction)
                .disabled(m.components.neighbor(of: name, by: step) == nil)
            }
        }
    }
    func field(_ k:String,_ values:[String]) -> some View {
        let items = k=="Account" ? ["All"]+m.report.publishers : k=="App" ? ["All"]+m.report.apps.keys.sorted() : values
        return Picker(k,selection:binding(k)){
            ForEach(items,id:\.self){ v in Text(m.report.publisherLabels?[v] ?? m.report.apps[v] ?? v).tag(v) }
        }
    }
    var editor: some View {
        VStack {
            HStack {
                Button("Cancel"){ m.finish(false) }
                Spacer()
                Text("Edit Widget").font(.headline)
                Spacer()
                Button("Done"){ m.finish(true) }.glassAction().keyboardShortcut(.defaultAction)
            }
            Divider()
            HStack(spacing:0){
                VStack(spacing:24){
                    Text("Live preview").font(.headline).foregroundStyle(.secondary)
                    ScrollView {
                        Tile(item:Saved(config:m.config,report:m.report))
                            .frame(maxWidth:m.config["Family"]=="Small" ? 170 : 340)
                    }.frame(maxHeight:340)
                    Picker("Size",selection:binding("Family")){
                        ForEach(["Small","Medium","Large"],id:\.self){ Text($0) }
                    }.pickerStyle(.segmented).labelsHidden().padding(6).controlGlass()
                }.padding(16).frame(maxWidth:380)
                Divider()
            Form {
                TextField("Name",text:binding("Name"))
                Section("Components") {
                    ForEach(m.components.rows, id: \.self) { name in componentRow(name) }
                }
                ForEach(spec.groups.keys.sorted(),id:\.self){ g in
                    Section(g){
                        ForEach(spec.groups[g]!.keys.sorted(),id:\.self){ k in field(k,spec.groups[g]![k]!) }
                    }
                }
                Button("Reset"){ m.loadDraft(spec.make(m.config["Template"] ?? "Overview")) }
            }.formStyle(.grouped)
            }
        }.padding().navigationTitle("Widgets")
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
            Text("Templates").font(.title2.bold())
            LazyVGrid(columns:[GridItem(.adaptive(minimum:275),spacing:16)]){
                ForEach(spec.templates.keys.sorted(),id:\.self){ name in
                    Button { m.edit(spec.make(name)) } label: {
                        VStack(alignment:.leading,spacing:10){
                            HStack {Text(name).font(.headline);Spacer();Image(systemName:"plus.circle").foregroundStyle(.teal)}
                            if name=="Custom" {
                                Label("Start with an empty widget",systemImage:"slider.horizontal.3").foregroundStyle(.secondary).frame(maxWidth:.infinity,minHeight:206)
                            } else {
                                Tile(item:Saved(config:spec.make(name),report:m.report))
                                    .frame(width:320,height:285).scaleEffect(0.72).frame(width:232,height:206).frame(maxWidth:.infinity)
                            }
                        }.panel()
                    }.buttonStyle(.plain).padding(.bottom,8)
                }
            }
        }
    }
    func importWidget() {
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
                    base[k] = WidgetComponents(v).parts
                } else if ["App","Account","Name"].contains(k) {
                    base[k] = String(v.prefix(256))
                } else if (k=="Family" && ["Small","Medium","Large"].contains(v)) || spec.groups.values.contains(where: { $0[k]?.contains(v)==true }) {
                    base[k] = v
                }
            }
            m.edit(base)
        }
    }
    var body: some View {
        NavigationSplitView {
            sidebar
        } detail: {
            if m.editing { editor } else { content }
        }
        .frame(minWidth:880,minHeight:640)
        .alert("Remove this Google account?",isPresented:Binding(get:{removeKey != nil},set:{if !$0 {removeKey=nil}}),presenting:removeKey){ key in
            Button("Remove",role:.destructive){m.refresh("remove",key)}
            Button("Cancel",role:.cancel){}
        } message: { _ in Text("This removes the local connection and clears cached reports.") }
        .alert("Reconnect Google account?", isPresented: Binding(get:{reconnectKey != nil},set:{if !$0 { reconnectKey = nil }})) {
            Button("Cancel", role:.cancel) {}
            Button("Reconnect") { if let key = reconnectKey { m.refresh("connect",key) } }
        } message: {
            Text("Choose the same Google account. A successful sign-in replaces this connection and clears cached reports.")
        }
        .onChange(of:m.config){old,new in
            if !m.editing { UserDefaults.standard.set(new,forKey:"dashboard") }
            let changed = ["Currency","App","Account","Period","Target","Cycle","Privacy","Compact","Decimals","Comparison","Rank by","Trend window"].contains { old[$0] != new[$0] }
            if changed { m.refresh(old["Currency"] != new["Currency"] ? "sync" : "read") }
        }
        .onChange(of:[m.kind,m.dim]) { _,_ in m.loadBreakdown() }
        .onOpenURL { url in if let i = Int(url.lastPathComponent){ m.open(i) } }
        .task { m.start() }
        .task(id:interval) {
            while !Task.isCancelled {
                do { try await Task.sleep(for:.seconds(60*interval)) } catch { return }
                if !m.showingProgress && !m.editing { m.refresh("sync") }
            }
        }
    }
}
@main struct Pulse:App {
    @StateObject var model = Model()
    var body: some Scene {
        Window("Pulse",id:"pulse"){Dashboard(m:model)}.defaultSize(width:1120,height:800)
        MenuBarExtra(model.dashboard.earnings,systemImage:"chart.xyaxis.line"){
            Text(model.dashboard.status)
            Button("Refresh"){model.refresh("sync")}
            Button("Quit"){NSApplication.shared.terminate(nil)}
        }
    }
}
