import SwiftUI

struct WidgetEditor: View {
    @ObservedObject var m: Model
    @State private var tab = "Layout"
    @State private var reset = false
    @State private var previewDark = true
    @State private var measuredHeight: CGFloat = 0
    private let icons = ["Earnings":"banknote","Growth":"arrow.up.right","Chart":"chart.xyaxis.line",
                         "Top apps":"square.grid.2x2","Goal":"target","Metrics":"chart.bar"]
    private var family: String { m.config["Family"] ?? "Medium" }
    private var size: CGSize {
        CGSize(width:family=="Small" ? 170 : 360, height:family=="Large" ? 364 : 170)
    }
    private var isEmpty: Bool { m.components.parts.isEmpty }
    private var template: String { m.config["Template"] ?? "Overview" }
    private var preview: Saved { Saved(config:m.config,report:m.dashboard) }

    private func setting(_ key:String) -> Binding<String> {
        Binding(get:{m.config[key] ?? ""},set:{v in
            if key=="Account" && m.config[key] != v { m.config["App"]="All" }
            m.config[key]=v
        })
    }
    private func options(_ key:String) -> [String] {
        if key=="Account" { return ["All"]+m.dashboard.publishers }
        if key=="App" { return ["All"]+m.dashboard.apps.keys.sorted() }
        return spec.groups.values.compactMap{$0[key]}.first ?? []
    }
    private func title(_ value:String,_ key:String) -> String {
        if value=="All" { return key=="App" ? "All apps" : "All publishers" }
        if key=="Refresh" { return value+" min" }
        if key=="Account" { return m.dashboard.publisherLabels?[value] ?? "Publisher · "+String(value.suffix(4)) }
        return m.dashboard.apps[value] ?? value
    }
    private func menu(_ key:String,_ label:String?=nil) -> some View {
        Picker(label ?? key,selection:setting(key)){
            ForEach(options(key),id:\.self){ value in Text(title(value,key)).tag(value) }
        }.lineLimit(1)
    }
    private func segments(_ key:String,_ values:[String]?=nil) -> some View {
        LabeledContent(key){
            Picker(key,selection:setting(key)){
                ForEach(values ?? options(key),id:\.self){ value in Text(value).tag(value) }
            }.labelsHidden().pickerStyle(.segmented).frame(maxWidth:235)
        }
    }
    private func toggle(_ key:String,_ label:String) -> some View {
        Toggle(label,isOn:Binding(get:{m.config[key]=="On"},set:{m.config[key]=$0 ? "On":"Off"}))
            .toggleStyle(.switch).controlSize(.small)
    }
    private func swatches(_ key:String) -> some View {
        LabeledContent(key) {
            HStack(spacing:7) {
                ForEach(options(key),id:\.self){ value in
                    let isColor = value.hasPrefix("#")
                    let selected = m.config[key]==value
                    Button { m.config[key]=value } label: {
                        Group {
                            if isColor {
                                Circle().fill(Color(hex:value)).frame(width:21,height:21)
                                    .overlay(Circle().strokeBorder(.primary.opacity(0.2)))
                            } else {
                                Text(value).font(.caption.bold()).padding(.horizontal,6)
                            }
                        }.frame(minWidth:24,minHeight:24).padding(2)
                        .overlay(Capsule().strokeBorder(selected ? Color.accentColor : .clear,lineWidth:2))
                        .contentShape(Rectangle())
                    }.buttonStyle(.plain).help(value).accessibilityLabel(key+" "+value)
                        .accessibilityAddTraits(selected ? .isSelected : [])
                }
            }
        }
    }
    private func component(_ name:String) -> some View {
        let visible = m.components.isEnabled(name)
        return HStack(spacing:10){
            Image(systemName:icons[name] ?? "square").frame(width:24)
                .foregroundStyle(visible ? Color.teal : Color.secondary)
            Text(name).foregroundStyle(visible ? Color.primary : Color.secondary)
            Spacer()
            ForEach([-1,1],id:\.self){step in
                let direction = step < 0 ? "up" : "down"
                Button { m.updateComponents { $0.move(name,by:step) } } label: {
                    Image(systemName:"chevron."+direction).font(.callout.bold())
                        .frame(width:26,height:28).contentShape(Rectangle())
                }.buttonStyle(.borderless)
                    .disabled(m.components.neighbor(of:name,by:step)==nil)
                    .help("Move "+name+" "+direction).accessibilityLabel("Move "+name+" "+direction)
            }
            Toggle(name,isOn:Binding(get:{m.components.isEnabled(name)},set:{on in
                m.updateComponents { $0.setEnabled(name,on) }
            })).labelsHidden().toggleStyle(.switch).accessibilityLabel(name)
        }.frame(minHeight:32)
    }

    @ViewBuilder private var layout: some View {
        Section("Components") {
            ForEach(m.components.rows,id:\.self){name in component(name)}
        }
        Section("Arrangement") {
            segments("Alignment")
            segments("Density")
            segments("Spacing",["4","8","12"])
        }
    }
    private func backgroundSample(_ name:String) -> some View {
        let base = Color(hex:m.config["Surface"] ?? "#152336")
        let accent = Color(hex:m.config["Accent"] ?? "#16B891")
        return Button { m.config["Background"]=name } label: {
            VStack(spacing:6){
                RoundedRectangle(cornerRadius:10)
                    .fill(LinearGradient(colors:[.blue,.teal],startPoint:.topLeading,endPoint:.bottomTrailing))
                    .overlay {
                        switch name {
                        case "System": Color(nsColor:.windowBackgroundColor)
                        case "Solid": base
                        case "Gradient": LinearGradient(colors:[base,accent],startPoint:.topLeading,endPoint:.bottomTrailing)
                        case "OLED": Color.black
                        default: Rectangle().fill(.thinMaterial)
                        }
                    }
                    .overlay(Image(systemName:"waveform.path.ecg").foregroundStyle(name=="System" ? Color.primary : .white))
                    .frame(height:43).clipShape(RoundedRectangle(cornerRadius:10))
                    .overlay(RoundedRectangle(cornerRadius:10).strokeBorder(m.config["Background"]==name ? Color.accentColor : .primary.opacity(0.15),lineWidth:2))
                Text(name).font(.caption).lineLimit(1).minimumScaleFactor(0.8)
            }
        }.buttonStyle(.plain).accessibilityAddTraits(m.config["Background"]==name ? .isSelected : [])
    }
    @ViewBuilder private var style: some View {
        Section("Background"){
            HStack(spacing:8){ForEach(options("Background"),id:\.self){backgroundSample($0)}}.padding(.vertical,5)
            if ["Solid","Gradient"].contains(m.config["Background"]) {swatches("Surface")}
            swatches("Accent")
            swatches("Text")
        }
        Section("Earnings"){
            segments("Font")
            segments("Weight")
            segments("Size",["24","32","40","48"])
        }
        if m.components.isEnabled("Chart"){
            Section("Chart"){
                segments("Type")
                if m.config["Type"]=="Line" {
                    segments("Thickness",["1","3","5"])
                    toggle("Fill","Shade below line")
                }
                toggle("Labels","Show axis values")
                swatches("Chart color")
            }
        }
        if m.components.isEnabled("Growth") {Section("Growth"){swatches("Gain");swatches("Loss")}}
        if m.components.isEnabled("Goal") {Section("Goal"){swatches("Goal color")}}
    }
    @ViewBuilder private var data: some View {
        Section("Report"){
            menu("Account","Publisher")
            menu("App")
            menu("Period")
            menu("Currency")
            if m.components.isEnabled("Growth"){menu("Comparison")}
            if m.components.isEnabled("Chart"){menu("Trend window")}
        }
        Section("Numbers"){
            segments("Decimals",["0","1","2","3"])
            toggle("Compact","Abbreviate large numbers")
        }
        if m.components.isEnabled("Top apps"){
            Section("Top apps"){
                menu("Rank by")
                segments("Count",["1","2","3","4","5"])
                toggle("Names","Show app names")
            }
        }
        if m.components.isEnabled("Goal"){
            Section("Goal"){menu("Target");segments("Cycle")}
        }
        Section("Behavior"){
            menu("Destination","Open on click")
            menu("Refresh","Refresh interval")
            toggle("Privacy","Hide amounts")
        }
    }
    private var inspector: some View {
        VStack(spacing:0){
            VStack(alignment:.leading,spacing:16){
                TextField("Widget name",text:setting("Name")).textFieldStyle(.roundedBorder).controlSize(.large)
                Picker("Inspector",selection:$tab){
                    ForEach(["Layout","Style","Data"],id:\.self){ Text($0).tag($0) }
                }.labelsHidden().pickerStyle(.segmented).controlSize(.large)
            }.padding(.horizontal,20).padding(.top,18)
            Form {
                switch tab {
                case "Style": style
                case "Data": data
                default: layout
                }
            }.formStyle(.grouped).id(tab)
            Divider()
            HStack {
                Button("Reset template",systemImage:"arrow.counterclockwise"){reset=true}.buttonStyle(.borderless)
                Spacer()
                Text(template).foregroundStyle(.secondary)
            }.padding(18)
        }.frame(width:410)
    }
    private var canvas: some View {
        ZStack {
            LinearGradient(colors:previewDark ? [Color(hex:"#101935"),Color(hex:"#214678"),Color(hex:"#137578")] : [Color(hex:"#DDEAFF"),Color(hex:"#9CC9F4"),Color(hex:"#86E9D9")],startPoint:.topLeading,endPoint:.bottomTrailing)
            RadialGradient(colors:[Color.indigo.opacity(0.55),.clear],center:.leading,startRadius:0,endRadius:390)
            VStack(spacing:20) {
                HStack {
                    Text("Live preview").font(.headline)
                    if m.busy { ProgressView().controlSize(.small) }
                    Spacer()
                    Button { previewDark.toggle() } label:{
                        Image(systemName:previewDark ? "sun.max":"moon").frame(width:34,height:34).contentShape(Circle())
                    }.buttonStyle(.plain).controlGlass().help("Switch preview appearance")
                }
                Spacer(minLength:0)
                if isEmpty {
                    Label("Enable a component to begin",systemImage:"plus.circle").padding(18).controlGlass()
                } else {
                    Tile(item:preview,previewSize:size)
                        .shadow(color:.black.opacity(0.2),radius:18,y:8)
                        .background {
                            Tile(item:preview).frame(width:size.width).fixedSize(horizontal:false,vertical:true)
                                .onGeometryChange(for:CGFloat.self){$0.size.height} action:{measuredHeight=$0}
                                .hidden()
                        }
                }
                Spacer(minLength:0)
                if m.dashboard.status.contains("failed") || m.dashboard.status.contains("unavailable") || m.dashboard.status.contains("No cached") {
                    Text(m.dashboard.status).font(.callout).lineLimit(2)
                }
                if !isEmpty && measuredHeight > size.height+1 {
                    Label("Content is clipped. Try a larger size or compact density.",systemImage:"exclamationmark.triangle")
                        .font(.callout).multilineTextAlignment(.center)
                }
                HStack(spacing:4){
                    ForEach(["Small","Medium","Large"],id:\.self){ option in
                        Button { withAnimation(.easeInOut(duration:0.2)){m.config["Family"]=option} } label:{
                            Text(option).foregroundStyle(previewDark ? Color.white : Color.black).fontWeight(.medium).frame(width:90,height:34)
                                .background(.primary.opacity(family==option ? 0.15 : 0),in:Capsule()).contentShape(Capsule())
                        }.buttonStyle(.plain).accessibilityAddTraits(family==option ? .isSelected : [])
                    }
                }.padding(4).controlGlass()
            }.padding(24)
        }.environment(\.colorScheme,previewDark ? .dark : .light)
    }
    var body: some View {
        HStack(spacing:0){ canvas; Divider(); inspector }
            .navigationTitle(m.index==nil ? "New widget" : "Edit widget")
            .toolbar {
                ToolbarItem(placement:.cancellationAction){Button("Cancel"){m.finish(false)}.keyboardShortcut(.cancelAction)}
                ToolbarItem(placement:.confirmationAction){
                    Button("Done"){m.finish(true)}.keyboardShortcut(.defaultAction).glassAction()
                        .disabled(isEmpty || m.busy || (m.config["Name"] ?? "").trimmingCharacters(in:.whitespacesAndNewlines).isEmpty)
                }
            }
            .alert("Reset to the \(template) template?",isPresented:$reset){
                Button("Reset",role:.destructive){m.loadDraft(spec.make(template))}
                Button("Cancel",role:.cancel){}
            } message:{Text("This replaces the current draft. Your saved widget stays unchanged until you click Done.")}
    }
}

struct WidgetThumbnail: View {
    let item: Saved
    @State private var hover=false
    var body: some View {
        let name = item.config["Template"] ?? "Overview"
        let hues = ["Overview":0.59,"Minimal":0.53,"Glass":0.65,"Top Apps":0.42,
                    "Analytics":0.73,"Goals":0.08,"OLED":0.61,"Custom":0.58]
        let h = hues[name] ?? 0.6
        let width:CGFloat = item.config["Family"]=="Small" ? 170 : 360
        let height:CGFloat = item.config["Family"]=="Large" ? 364 : 170
        let scale:CGFloat = height>200 ? 0.49 : 0.68
        ZStack {
            LinearGradient(colors:[Color(hue:h,saturation:0.59,brightness:0.4),
                                   Color(hue:h+0.06,saturation:0.58,brightness:0.82),
                                   Color(hue:h-0.07,saturation:0.62,brightness:0.67)],
                           startPoint:.topLeading,endPoint:.bottomTrailing)
            if item.config["Parts"]?.isEmpty != false {
                Label("Start from scratch",systemImage:"plus").foregroundStyle(.white)
            } else {
                Tile(item:item,previewSize:CGSize(width:width,height:height))
                    .scaleEffect(scale).frame(width:width*scale,height:height*scale)
                    .shadow(color:.black.opacity(0.24),radius:9,y:5)
                    .scaleEffect(hover ? 1.04 : 1)
            }
        }.frame(maxWidth:.infinity).frame(height:208)
            .clipShape(RoundedRectangle(cornerRadius:18))
            .onHover { hover=$0 }.animation(.easeOut(duration:0.15),value:hover)
    }
}
