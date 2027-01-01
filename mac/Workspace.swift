import SwiftUI
import Charts

private let symbols = ["Overview":"rectangle.grid.2x2.fill","Apps":"square.stack.3d.up.fill","Reports":"chart.bar.fill","Widgets":"rectangle.3.group.fill","Settings":"gearshape.fill"]
private let colors: [Color] = [.teal,.blue,.indigo,.orange,.pink]
extension View {
    @ViewBuilder func glassAction() -> some View {
        if #available(macOS 26, *) { self.buttonStyle(.glassProminent).tint(.teal) }
        else { self.buttonStyle(.borderedProminent) }
    }
    @ViewBuilder func controlGlass() -> some View {
        if #available(macOS 26, *) { self.glassEffect(.regular, in: .capsule) }
        else { self.background(.regularMaterial,in: Capsule()) }
    }
    func panel() -> some View {
        self.padding(20).frame(maxWidth:.infinity,alignment:.leading)
            .background(Color(nsColor:.controlBackgroundColor).opacity(0.65),in:RoundedRectangle(cornerRadius:20))
            .overlay(RoundedRectangle(cornerRadius:20).strokeBorder(.primary.opacity(0.07)))
    }
}

private struct FilterStyle: ButtonStyle {
    let active: Bool
    @Environment(\.isFocused) private var focused
    @State private var hovered = false

    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .padding(.horizontal, 14)
            .frame(height: 36)
            .background {
                Capsule().fill(active ? Color.teal.opacity(0.16) : Color.clear)
                Capsule().fill(.primary.opacity(configuration.isPressed ? 0.14 : hovered ? 0.08 : 0))
            }
            .overlay { Capsule().strokeBorder(Color.accentColor.opacity(focused ? 0.7 : 0), lineWidth: 2) }
            .contentShape(Rectangle())
            .onHover { hovered = $0 }
            .animation(.easeOut(duration:0.12), value:hovered)
    }
}

struct RevenueChart: View {
    let points: [Double]
    let reportDay: String?
    let yesterday: Bool
    let currency: String
    @State private var selected: Int?
    private func day(_ i:Int) -> String {
        var cal = Calendar(identifier:.gregorian)
        cal.timeZone = TimeZone(identifier:"America/Los_Angeles")!
        let formatter = DateFormatter()
        formatter.calendar = cal
        formatter.timeZone = cal.timeZone
        formatter.locale = Locale(identifier:"en_US_POSIX")
        formatter.dateFormat = "yyyy-MM-dd"
        let anchor = reportDay.flatMap { formatter.date(from:$0) } ?? Date()
        let date = cal.date(byAdding:.day,value:i-points.count+(yesterday ? 0 : 1),to:anchor)!
        return date.formatted(Date.FormatStyle(timeZone:cal.timeZone).month(.abbreviated).day())
    }
    var body: some View {
        Chart {
            ForEach(points.indices,id:\.self) { i in
                AreaMark(x:.value("Day",i),y:.value("Earnings",points[i]))
                    .interpolationMethod(.monotone)
                    .foregroundStyle(LinearGradient(colors:[.teal.opacity(0.32),.teal.opacity(0.01)],startPoint:.top,endPoint:.bottom))
                LineMark(x:.value("Day",i),y:.value("Earnings",points[i]))
                    .interpolationMethod(.monotone).lineStyle(.init(lineWidth:3,lineCap:.round)).foregroundStyle(.teal)
                    .accessibilityLabel(day(i))
            }
            if let i = selected, points.indices.contains(i) {
                RuleMark(x:.value("Day",i)).foregroundStyle(.secondary.opacity(0.5))
                    .annotation(position:.top,overflowResolution:.init(x:.fit(to:.chart),y:.disabled)){
                        Text(day(i)+" · "+points[i].formatted(.currency(code:currency))).font(.caption.bold()).padding(8).controlGlass()
                    }
                PointMark(x:.value("Day",i),y:.value("Earnings",points[i])).foregroundStyle(.teal)
            }
        }
        .chartXAxis {
            AxisMarks(values:Array(stride(from:0,to:points.count,by:max(1,Int(ceil(Double(points.count)/7)))))) { value in
                AxisValueLabel { if let i = value.as(Int.self) { Text(day(i)).font(.caption2) } }
            }
        }
        .chartYAxis { AxisMarks(position:.trailing,values:.automatic(desiredCount:4)){ _ in
            AxisGridLine(stroke:.init(dash:[3,4]))
            AxisValueLabel()
        }}
        .chartXScale(range:.plotDimension(padding:18))
        .chartOverlay { proxy in
            GeometryReader { geo in
                Rectangle().fill(.clear).contentShape(Rectangle()).onContinuousHover { phase in
                    if case let .active(pt) = phase, let frame = proxy.plotFrame {
                        selected = proxy.value(atX:pt.x-geo[frame].minX,as:Int.self)
                    } else { selected = nil }
                }
            }
        }.frame(height:158)
    }
}

extension Dashboard {
    var sidebar: some View {
        List(selection:Binding<String?>(get:{m.page},set:{ if let page = $0 { m.page = page } })){
            HStack(spacing:10){
                Image(nsImage:NSApplication.shared.applicationIconImage)
                    .resizable().scaledToFit().frame(width:46,height:46).accessibilityHidden(true)
                Text("Pulse").font(.system(size:22,weight:.bold,design:.rounded))
            }.padding(.vertical,14).selectionDisabled()
            Section("Dashboard"){
                ForEach(pages.prefix(3),id:\.self){page in navRow(page)}
            }
            Section("Workspace"){
                ForEach(pages.suffix(2),id:\.self){page in navRow(page)}
            }
        }.listStyle(.sidebar).navigationSplitViewColumnWidth(min:168,ideal:202,max:270)
        .safeAreaInset(edge:.bottom){
            Label(m.report.accounts.isEmpty ? (m.busy ? "Loading" : "Sample data") : "\(m.report.accounts.count) connected",
                  systemImage:m.report.accounts.isEmpty ? "tray" : "person.crop.circle.badge.checkmark")
                .font(.callout).foregroundStyle(.secondary).frame(maxWidth:.infinity,alignment:.leading).padding(18)
        }.disabled(m.editing || m.connecting)
    }
    func navRow(_ page:String) -> some View {
        Label(page,systemImage:symbols[page]!).padding(.vertical,5).tag(page)
    }
    var subtitle: String {
        if m.connecting { return "Waiting for Google…" }
        let status = m.report.status
        if status.isEmpty { return m.showingProgress ? "Loading…" : "" }
        let parser = DateFormatter()
        parser.locale = Locale(identifier:"en_US_POSIX")
        parser.dateFormat = "yyyy-MM-dd'T'HH:mm"
        guard let date = parser.date(from:status) else { return status }
        let style: Date.FormatStyle.DateStyle = Calendar.current.isDateInToday(date) ? .omitted : .abbreviated
        return "Updated " + date.formatted(date:style,time:.shortened)
    }
    func filterMenu(_ key:String, _ entries:[String], _ title:String, _ icon:String) -> some View {
        let value = m.config[key] ?? "All"
        func label(_ id:String) -> String {
            if key=="App" { return m.report.apps[id] ?? id }
            let fallback = id.hasPrefix("accounts/") ? "Publisher •"+String(id.suffix(4)) : id
            guard let email = m.report.publisherLabels?[id] else { return fallback }
            return entries.filter { m.report.publisherLabels?[$0]==email }.count>1 ? email+" · "+String(id.suffix(4)) : email
        }
        let current = value == "All" ? title : label(value)
        return Menu {
            Picker(key,selection:Binding(get:{value},set:{ selection in
                guard selection != value else { return }
                m.config[key]=selection
                if key=="Account" {m.config["App"]="All"}
            })){
                Text(title).tag("All")
                ForEach(entries,id:\.self){id in Text(label(id)).tag(id)}
            }.pickerStyle(.inline)
        } label: {
            HStack(spacing:9) {
                Image(systemName:icon)
                    .font(.system(size:14, weight:.medium))
                    .symbolRenderingMode(.monochrome).foregroundStyle(value=="All" ? Color(nsColor:.secondaryLabelColor) : Color.teal)
                    .frame(width:18)
                Text(current).foregroundStyle(Color(nsColor:.labelColor)).font(.system(size:13,weight:.medium))
                    .lineLimit(1).truncationMode(.middle)
                Image(systemName:"chevron.down").font(.system(size:10,weight:.semibold))
                    .foregroundStyle(Color(nsColor:.secondaryLabelColor))
            }
        }
        .menuStyle(.button).menuIndicator(.hidden)
        .buttonStyle(FilterStyle(active:value != "All"))
        .focusEffectDisabled()
        .accessibilityLabel(key=="Account" ? "Publisher" : "App")
        .accessibilityValue(current)
        .help(current)
    }
    var filters: some View {
        HStack(spacing:12) {
            HStack(spacing:2) {
                filterMenu("Account",m.report.publishers,"All publishers","person.2")
                Divider().frame(height:18)
                filterMenu("App",m.report.apps.keys.sorted(),"All apps","square.grid.2x2")
            }
            .padding(4).controlGlass()
            if m.config["App"] != "All" || m.config["Account"] != "All" {
                Button {
                    m.config["App"]="All"
                    m.config["Account"]="All"
                } label: {
                    Label("Clear filters",systemImage:"xmark.circle.fill")
                        .font(.callout).foregroundStyle(.secondary)
                }.buttonStyle(.plain).fixedSize().help("Show all publishers and apps")
            }
            Spacer(minLength:0)
        }
    }
    var earnings: some View {
        VStack(alignment:.leading,spacing:10){
            HStack{
                Text("Estimated earnings").font(.headline).foregroundStyle(.secondary)
                Spacer()
                Text("\(m.report.trend.count)-day trend").font(.caption).foregroundStyle(.secondary)
            }
            HStack(alignment:.firstTextBaseline,spacing:12){
                Text(m.report.earnings).font(.system(size:36,weight:.semibold,design:.rounded)).minimumScaleFactor(0.55).lineLimit(1)
                    .contentTransition(.numericText())
                let change = m.report.growth
                if !change.isEmpty && change != "—" {
                    let loss = change.contains("-")
                    Label(change,systemImage:loss ? "arrow.down.right" : "arrow.up.right")
                        .font(.callout.bold()).foregroundStyle(loss ? Color.red : Color.green)
                        .padding(.horizontal,9).padding(.vertical,5).background((loss ? Color.red : Color.green).opacity(0.12),in:Capsule())
                        .help("Change from the previous period")
                }
            }
            RevenueChart(points:m.report.trend,reportDay:m.report.reportDay,yesterday:["Yesterday","7 days","30 days"].contains(m.config["Period"] ?? ""),currency:m.config["Currency"] ?? "USD").padding(.top,10)
        }.panel()
    }
    var goal: some View {
        VStack(spacing:16){
            Text((m.config["Cycle"] ?? "Daily")+" goal").font(.headline)
            ZStack {
                Circle().stroke(.teal.opacity(0.13),lineWidth:13)
                Circle().trim(from:0,to:max(0,min(1,m.report.goal)))
                    .stroke(.teal.gradient,style:.init(lineWidth:13,lineCap:.round)).rotationEffect(.degrees(-90))
                Text(m.report.goal.formatted(.percent.precision(.fractionLength(0))))
                    .font(.system(size:26,weight:.bold,design:.rounded)).minimumScaleFactor(0.5).lineLimit(1).padding(14)
            }.frame(width:120,height:120).padding(.vertical,10)
            Text("Target "+(m.config["Currency"] ?? "USD")+" "+(m.config["Target"] ?? "500")).foregroundStyle(.secondary)
            Button("Edit goal"){m.page="Settings"}.buttonStyle(.link)
        }.frame(maxWidth:.infinity,maxHeight:.infinity).panel().frame(width:198)
    }
    var metrics: some View {
        let keys = m.page=="Overview" ? ["Impressions","Clicks","CTR","eCPM"] : ["Impressions","Clicks","CTR","eCPM","Requests","Match rate","Show rate"]
        let icons = ["eye","cursorarrow.click","percent","banknote","arrow.up.right","link","play.rectangle"]
        return LazyVGrid(columns:Array(repeating:GridItem(.flexible(),spacing:12),count:4),spacing:12){
            ForEach(keys.indices,id:\.self){i in
                VStack(alignment:.leading,spacing:10){
                    Label(keys[i],systemImage:icons[i]).font(.callout).foregroundStyle(.secondary,colors[i%5])
                    let value = m.report.metrics[keys[i]] ?? "—"
                    Text(Int(value)?.formatted() ?? value).font(.system(size:21,weight:.semibold,design:.rounded)).lineLimit(1).minimumScaleFactor(0.55)
                }.panel()
            }
        }
    }
    var appList: some View {
        VStack(alignment:.leading,spacing:14){
            HStack {
                Text(m.page=="Apps" ? "App earnings" : "Top apps").font(.title3.bold())
                Spacer()
                if m.page=="Overview" { Button("View all"){m.page="Apps"}.buttonStyle(.link) }
                else {field("Rank by",spec.groups["Top apps"]!["Rank by"]!).fixedSize()}
            }
            let rows = m.report.ranking
            if rows.isEmpty { Text("No app activity for this period").foregroundStyle(.secondary) }
            ForEach(0..<min(rows.count,m.page=="Apps" ? rows.count : 5),id:\.self){i in
                Divider()
                HStack(spacing:12){
                    Text("\(i+1)").foregroundStyle(.secondary).monospacedDigit().frame(width:22)
                    Text(String(rows[i][0].prefix(1)).uppercased()).font(.headline).foregroundStyle(.white)
                        .frame(width:30,height:30).background(colors[i%5].gradient,in:RoundedRectangle(cornerRadius:9))
                    Text(rows[i][0]).lineLimit(2)
                    Spacer()
                    Text(rows[i][1]).monospacedDigit().fontWeight(.medium)
                }
            }
        }.panel()
    }
    @ViewBuilder var analytics: some View {
        if m.config["Privacy"]=="On" {
            ContentUnavailableView("Privacy mode is on",systemImage:"eye.slash",description:Text("Use the eye in the toolbar to show earnings."))
        } else {
            filters
            if m.page=="Reports" {
                HStack {
                    Picker("Source",selection:$m.kind){Text("Network").tag("network");Text("Mediation").tag("mediation")}.pickerStyle(.segmented).frame(maxWidth:320)
                    Spacer()
                    Picker("Group by",selection:$m.dim){
                        Text("None").tag("")
                        Text("Country").tag("COUNTRY")
                        Text("Format").tag("FORMAT")
                        Text("Ad unit").tag("AD_UNIT")
                    }.fixedSize()
                }
            }
            if m.report.trend.isEmpty {
                if m.showingProgress { ProgressView().frame(maxWidth:.infinity,minHeight:260) }
                else { ContentUnavailableView("No report available",systemImage:"chart.xyaxis.line",description:Text("Refresh to load this report.")) }
            } else if m.page=="Apps" { appList }
            else {
                HStack(spacing:14){ earnings; if m.page=="Overview"{goal} }.fixedSize(horizontal:false,vertical:true)
                if m.page=="Overview" {
                    if let summary = m.report.summary, summary.count==4 {
                        VStack(alignment:.leading,spacing:16){
                            HStack {
                                Text("Total estimated earnings").font(.headline)
                                Spacer()
                                Text(m.report.reportZone ?? "").font(.caption).foregroundStyle(.secondary)
                            }
                            HStack(spacing:12){
                                ForEach(0..<4,id:\.self){i in
                                    if i>0 { Divider() }
                                    VStack(alignment:.leading,spacing:6){
                                        Text(["Today so far","Yesterday","This month so far","Last month"][i]).font(.callout).foregroundStyle(.secondary)
                                        Text(summary[i]).font(.system(size:20,weight:.semibold,design:.rounded)).lineLimit(1).minimumScaleFactor(0.55)
                                    }.frame(maxWidth:.infinity,alignment:.leading)
                                }
                            }.fixedSize(horizontal:false,vertical:true)
                        }.panel()
                    }
                    metrics
                    appList
                    WeeklyActivity(report:m.report,currency:m.config["Currency"] ?? "USD")
                } else { metrics }
                if m.page=="Reports" && !m.dim.isEmpty {
                    VStack(spacing:12){
                        ForEach(m.report.detail.keys.sorted(),id:\.self){ key in LabeledContent(key,value:m.report.detail[key]!) }
                    }.panel()
                }
            }
        }
    }
}

extension Dashboard {
    var preferences: some View {
        Form {
            Section {
                ForEach(m.report.accounts,id:\.self){key in
                    HStack(spacing:12){
                        Image(systemName:"person.crop.circle.fill").font(.title).foregroundStyle(.teal)
                        if m.config["Privacy"]=="On" { Text("Google account ••••") }
                        else if let address = m.report.emails?[key] {
                            Text(address).textSelection(.enabled)
                        } else {
                            VStack(alignment:.leading,spacing:4){
                                Text("Google account · "+String(key.prefix(8)))
                                Button("Reconnect to show email"){reconnectKey=key}.buttonStyle(.link)
                            }
                        }
                        Spacer()
                        Button("Remove",role:.destructive){removeKey=key}.buttonStyle(.borderless)
                    }.padding(.vertical,4).disabled(m.connecting)
                }
                HStack {
                    Button {m.refresh("connect")} label: {
                        Label(m.report.accounts.isEmpty ? "Connect Google account" : "Add account",systemImage:"plus")
                    }.glassAction().controlSize(.large).disabled(m.connecting)
                    Spacer()
                }
            } header: { Label("Google accounts",systemImage:"person.2.fill") }
            Section {
                field("Currency",spec.groups["Content"]!["Currency"]!)
                Picker("Today refresh",selection:$todayRefresh){
                    ForEach([1,5,10,15,30],id:\.self){ n in Text(n==1 ? "Every minute" : "Every \(n) minutes").tag(n) }
                }
                Picker("Other periods",selection:binding("Refresh")){
                    Text("30 minutes").tag("30"); Text("1 hour").tag("60"); Text("3 hours").tag("180")
                }
                Toggle("Privacy mode",isOn:privacy).toggleStyle(.switch)
            } header: {Label("Dashboard",systemImage:"slider.horizontal.3")}
            Section {
                Picker("Goal period",selection:binding("Cycle")){
                    Text("Daily").tag("Daily");Text("Monthly").tag("Monthly")
                }.pickerStyle(.segmented)
                Picker("Earnings target",selection:binding("Target")){
                    ForEach(spec.groups["Goal"]!["Target"]!,id:\.self){amount in
                        Text((m.config["Currency"] ?? "USD")+" "+amount).tag(amount)
                    }
                }
            } header: { Label("Earnings goal",systemImage:"target") }
            Section {
                Button {
                    withAnimation(.easeInOut(duration:0.18)) { showSetup.toggle() }
                } label: {
                    HStack(spacing:12) {
                        Image(systemName:"cloud").foregroundStyle(.secondary)
                        Text("Google Cloud setup").fontWeight(.medium)
                        Spacer()
                        Image(systemName:"chevron.right").font(.callout.bold())
                            .rotationEffect(.degrees(showSetup ? 90 : 0)).foregroundStyle(.secondary)
                    }
                    .padding(.horizontal,8).frame(maxWidth:.infinity,minHeight:44)
                    .background(.primary.opacity(hoveringSetup ? 0.06 : 0),in:RoundedRectangle(cornerRadius:10))
                    .contentShape(Rectangle())
                }.buttonStyle(.plain).onHover { hoveringSetup = $0 }
                    .accessibilityValue(showSetup ? "Expanded":"Collapsed")
                if showSetup {
                    Text("Create a Desktop app OAuth client and import its JSON file. Each Google account needs test access while the project is in testing.").foregroundStyle(.secondary)
                    HStack {
                        Link("Google Cloud clients",destination:URL(string:"https://console.cloud.google.com/auth/clients")!)
                        Spacer()
                        Button("Import OAuth JSON…"){importClient()}
                    }
                }
            }
        }.formStyle(.grouped).frame(maxWidth:820).disabled(m.connecting)
    }
    var privacy: Binding<Bool> {
        Binding(get:{m.config["Privacy"]=="On"},set:{m.config["Privacy"]=$0 ? "On":"Off"})
    }
    var content: some View {
        Group {
            if m.page=="Settings" { preferences }
            else {
                ScrollView {
                    VStack(alignment:.leading,spacing:16) {
                        if m.page=="Widgets" {gallery} else {analytics}
                    }.frame(maxWidth:1180).padding(.horizontal,24).padding(.bottom,28).padding(.top,10)
                }
            }
        }
        .frame(maxWidth:.infinity,maxHeight:.infinity)
        .navigationTitle(m.page)
        .navigationSubtitle(subtitle)
        .toolbar {
            if m.page=="Widgets" {
                ToolbarItem(placement:.primaryAction) {
                    Button(action:importWidget) { Label("Import",systemImage:"square.and.arrow.down") }
                        .labelStyle(.titleAndIcon).help("Import widget design")
                }
            }
            if pages.prefix(3).contains(m.page) {
                ToolbarItem(placement:.primaryAction){
                    Menu {
                        Picker("Period",selection:binding("Period")){
                            ForEach(spec.groups["Content"]!["Period"]!,id:\.self){ Text($0=="Month" ? "This month" : $0).tag($0) }
                        }.pickerStyle(.inline)
                    } label: {
                        HStack(spacing:10) {
                            Image(systemName:"calendar")
                            Text(m.config["Period"] ?? "Today").fontWeight(.medium)
                        }.frame(minWidth:108,minHeight:30).padding(.horizontal,9)
                    }.labelStyle(.titleAndIcon).fixedSize().help("Reporting period")
                }
            }
            ToolbarItemGroup(placement:.primaryAction){
                Button { privacy.wrappedValue.toggle() } label: {
                    Label(privacy.wrappedValue ? "Show earnings":"Hide earnings",systemImage:privacy.wrappedValue ? "eye.slash":"eye")
                }.help("Toggle privacy mode").disabled(m.connecting)
                Button { m.refresh("sync") } label:{
                    Label {
                        Text("Refresh")
                    } icon: {
                        if m.showingProgress { ProgressView().controlSize(.small) }
                        else { Image(systemName:"arrow.clockwise") }
                    }
                }.keyboardShortcut("r").disabled(m.showingProgress).help("Refresh reports")
            }
        }
    }
}

struct WeeklyActivity: View {
    let report: Report
    let currency: String
    private let titles = ["Estimated earnings","Requests","Impressions","Match rate","eCPM","Clicks"]

    private func formatted(_ number:Double?, index:Int) -> String {
        guard let number else { return "—" }
        switch index {
        case 0,4: return number.formatted(.currency(code:currency).precision(.fractionLength(2)))
        case 3: return (number/100).formatted(.percent.precision(.fractionLength(2)))
        default: return number.formatted(.number.precision(.fractionLength(0)))
        }
    }
    @ViewBuilder func tile(_ i:Int, weeks:[[Double?]], days:[[Double?]]) -> some View {
        HStack {
            VStack(alignment:.leading,spacing:5){
                Text(titles[i]).foregroundStyle(.secondary).font(.callout)
                Text(formatted(weeks[0][i],index:i)).font(.title2.bold()).monospacedDigit()
                if let now=weeks[0][i],let old=weeks[1][i],old>0 {
                    Text((now/old-1).formatted(.percent.precision(.fractionLength(1)).sign(strategy:.always())))
                        .foregroundStyle(now<old ? Color.red : Color.green).font(.callout)
                } else { Text("—").foregroundStyle(.secondary) }
            }.lineLimit(1).minimumScaleFactor(0.65)
            Spacer()
            Chart {
                ForEach(0..<14,id:\.self){ d in
                    if let value = days[d][i] {
                        LineMark(x:.value("Day",d%7),y:.value(titles[i],value),series:.value("Week",d/7))
                            .foregroundStyle(d<7 ? Color.secondary.opacity(0.4) : Color.teal)
                            .lineStyle(.init(lineWidth:2,lineCap:.round,lineJoin:.round))
                    }
                }
            }.chartXAxis(.hidden).chartYAxis(.hidden).frame(width:90,height:48)
        }
    }
    var body: some View {
        if let weeks=report.weekly,let days=report.series,weeks.count==2,days.count==14 {
            VStack(alignment:.leading,spacing:18){
                Text("Ads activity").font(.title3.bold())
                HStack {
                    Label("Last 7 full days",systemImage:"circle.fill").foregroundStyle(.teal)
                    Label("Previous 7 days",systemImage:"circle.fill").foregroundStyle(.secondary)
                }.font(.caption)
                LazyVGrid(columns:[GridItem(.adaptive(minimum:235),spacing:32)],spacing:22){
                    ForEach(titles.indices,id:\.self){i in tile(i,weeks:weeks,days:days)}
                }
            }.panel()
        }
        if let rows=report.unitRows,!rows.isEmpty {
            VStack(alignment:.leading,spacing:12){
                Text("Ad unit performance").font(.title3.bold())
                Text("Last 7 full days compared with the previous 7 days").foregroundStyle(.secondary)
                ForEach(rows.indices,id:\.self){index in
                    let row=rows[index]
                    Divider()
                    HStack {
                        Text(row[0]).lineLimit(2)
                        Spacer()
                        Text(row[1]).monospacedDigit()
                        Text(row[2]).foregroundStyle(row[2]=="—" ? Color.secondary : row[2].hasPrefix("-") ? Color.red : Color.green).frame(width:82,alignment:.trailing)
                    }
                }
            }.panel()
        }
    }
}
