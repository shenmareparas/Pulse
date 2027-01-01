using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Microsoft.UI.Windowing;
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Text.Json;
using Forms=System.Windows.Forms;
using Config=System.Collections.Generic.Dictionary<string,string>;
using Path=System.IO.Path;

namespace Pulse;
record Spec(Config templates,Dictionary<string,Dictionary<string,string[]>> groups);
record Report(string earnings,string growth,string status,double[] trend,double goal,
    string[][] ranking,Config metrics,Config apps,string[] publishers,string[] accounts,Config detail);
public partial class App:Application {
    Window main = null!;
    readonly NavigationView nav = new(){IsSettingsVisible=false,PaneTitle="Pulse",IsBackButtonVisible=NavigationViewBackButtonVisible.Collapsed};
    readonly Spec spec=JsonSerializer.Deserialize<Spec>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"studio.json")))!;
    readonly string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Pulse");
    readonly string[] pages=["Overview","Apps","Reports","Widgets","Settings"];
    readonly string[] parts=["Earnings","Growth","Chart","Top apps","Metrics","Goal"];
    readonly Dictionary<int,Window> windows=new();
    readonly DispatcherTimer timer=new();
    static readonly string IconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Pulse.ico");
    Forms.NotifyIcon tray=new();
    List<Config> saved=new();
    Config config=new();
    string page="Overview",kind="network",dim="";
    int version;
    Report? report;

    public App(){InitializeComponent();}
    Config Template(string name){
        var c=new Config {["Template"]=name,["Parts"]=spec.templates[name],["Name"]=name,["Family"]="Medium"};
        foreach(var group in spec.groups.Values)foreach(var (key,values) in group)c[key]=values[0];
        if(name is "Glass" or "OLED")c["Background"]=name;
        return c;
    }
    string FileAt(string name)=>Path.Combine(root,name+".json");
    void Save(){
        File.WriteAllText(FileAt("widgets"),JsonSerializer.Serialize(saved));
        File.WriteAllText(FileAt("dashboard"),JsonSerializer.Serialize(config));
        timer.Interval=TimeSpan.FromMinutes(int.Parse(config["Refresh"]));
    }
    protected override void OnLaunched(LaunchActivatedEventArgs args){
        Directory.CreateDirectory(root);
        saved=File.Exists(FileAt("widgets"))?JsonSerializer.Deserialize<List<Config>>(File.ReadAllText(FileAt("widgets")))!:new();
        config=File.Exists(FileAt("dashboard"))?JsonSerializer.Deserialize<Config>(File.ReadAllText(FileAt("dashboard")))!:Template("Overview");
        main=new Window{Title="Pulse"};
        main.Content=nav;
        var symbols=new[]{Symbol.Home,Symbol.AllApps,Symbol.Calendar,Symbol.Edit,Symbol.Setting};
        for(int i=0;i<pages.Length;i++)nav.MenuItems.Add(new NavigationViewItem{Content=pages[i],Icon=new SymbolIcon(symbols[i])});
        nav.SelectionChanged+=(_,e)=>{editing=false;page=(string)((NavigationViewItem)e.SelectedItem).Content;Refresh("sync");};
        nav.SelectedItem=nav.MenuItems[0];
        main.AppWindow.SetIcon(IconPath);
        main.Activate();
        tray.Icon=new System.Drawing.Icon(IconPath,Forms.SystemInformation.SmallIconSize);
        tray.Text="Pulse";
        tray.Visible=true;
        tray.DoubleClick+=(_,_)=>main.DispatcherQueue.TryEnqueue(()=>{main.AppWindow.Show();main.Activate();});
        main.Closed+=(_,_)=>{tray.Dispose();Exit();};
        timer.Interval=TimeSpan.FromMinutes(int.Parse(config["Refresh"]));
        timer.Tick+=(_,_)=>{if(editing)return;Refresh("sync");foreach(int i in windows.Keys.ToArray())Float(i);};
        timer.Start();
    }
    async Task<Report> Read(Config c,string op="read",string id="",bool detailed=false){
        var start=new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"pulse-report.exe")){
            UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,CreateNoWindow=true,
            StandardInputEncoding=new System.Text.UTF8Encoding(false)
        };
        using var p=Process.Start(start)!;
        await p.StandardInput.WriteAsync(JsonSerializer.Serialize(new{config=c,op,id,kind=detailed?kind:"network",dim=detailed?dim:""}));
        p.StandardInput.Close();
        string output=await p.StandardOutput.ReadToEndAsync();
        await p.WaitForExitAsync();
        return JsonSerializer.Deserialize<Report>(output)!;
    }
    static StackPanel Stack(double gap=10)=>new(){Spacing=gap};
    static TextBlock Label(string s,double size=15)=>new(){Text=s,FontSize=size,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center};
    static Button ButtonFor(string s,Action click){
        var b=new Button{Content=s};
        b.Click+=(_,_)=>click();
        return b;
    }
    static ComboBox Choose(string label,string current,IEnumerable<string> values,Action<string> change){
        var b=new ComboBox{Header=label,ItemsSource=values.ToArray(),SelectedItem=current,HorizontalAlignment=HorizontalAlignment.Stretch};
        b.SelectionChanged+=(_,_)=>{if(b.SelectedItem is string value)change(value);};
        return b;
    }
    static SolidColorBrush Brush(string hex){
        uint n=Convert.ToUInt32(hex.TrimStart('#'),16);
        return new(Microsoft.UI.ColorHelper.FromArgb(255,(byte)(n>>16),(byte)(n>>8),(byte)n));
    }
    Border Tile(Config c,Report r){
        var box=Stack(int.Parse(c["Spacing"]));
        SolidColorBrush Tint(string key)=>Brush(c[key]=="Accent"?c["Accent"]:c[key]);
        var accent=Tint("Chart color");
        box.Children.Add(Label((r.status.Contains("Sample")?"Sample · ":"")+c["Period"],13));
        foreach(var part in c["Parts"].Split(','))switch(part){
            case "Earnings":
                var text=Label(r.earnings,int.Parse(c["Size"]));
                text.FontWeight=c["Weight"]=="Bold"?Microsoft.UI.Text.FontWeights.Bold:Microsoft.UI.Text.FontWeights.Normal;
                text.FontFamily=new FontFamily(c["Font"] switch{"Serif"=>"Georgia","Mono"=>"Consolas",_=>"Segoe UI Variable"});
                box.Children.Add(text);break;
            case "Growth":
                var growth=Label(r.growth);growth.Foreground=Tint(r.growth.Contains("-")?"Loss":"Gain");box.Children.Add(growth);break;
            case "Metrics":
                foreach(var (k,v) in r.metrics)box.Children.Add(Label(k+"    "+v));break;
            case "Goal":box.Children.Add(new ProgressBar{Maximum=1,Value=Math.Clamp(r.goal,0,1),Foreground=Tint("Goal color")});break;
            case "Chart" when r.trend.Length>0:
                var plot=new Canvas{Height=60};
                plot.SizeChanged+=(_,_)=>{
                    plot.Children.Clear();
                    double step=plot.ActualWidth/r.trend.Length;
                    var line=new Polyline{Stroke=accent,StrokeThickness=int.Parse(c["Thickness"])};
                    for(int i=0;i<r.trend.Length;i++){
                        double h=60*r.trend[i]/Math.Max(.01,r.trend.Max());
                        if(c["Type"]=="Bars"){
                            var bar=new Rectangle{Height=h,Width=step*.7,Fill=accent};
                            Canvas.SetLeft(bar,i*step);Canvas.SetTop(bar,60-h);plot.Children.Add(bar);
                        }else line.Points.Add(new((i+.5)*step,60-h));
                    }
                    plot.Children.Add(line);
                };
                box.Children.Add(plot);break;
            case "Top apps":
                foreach(var app in r.ranking.Take(int.Parse(c["Count"])))box.Children.Add(Label(app[1]+"    "+(c["Names"]=="On"?app[0]:"")));
                break;
        }
        var tile=new Border{CornerRadius=new(22),Padding=new(20),Child=box};
        if(c["Background"]!="System"){
            tile.RequestedTheme=ElementTheme.Dark;
            tile.Background=Brush(c["Background"]=="OLED"?"#000000":c["Surface"]);
            if(c["Background"]=="Glass")tile.Background.Opacity=.78;
            if(c["Background"]=="Gradient"){
                var gradient=new LinearGradientBrush{EndPoint=new(1,1)};
                gradient.GradientStops.Add(new GradientStop{Color=Brush(c["Surface"]).Color});
                gradient.GradientStops.Add(new GradientStop{Color=accent.Color,Offset=1});
                tile.Background=gradient;
            }
        }
        foreach(var child in box.Children.OfType<TextBlock>()){
            child.TextAlignment=c["Alignment"] switch{"Center"=>TextAlignment.Center,"End"=>TextAlignment.Right,_=>TextAlignment.Left};
            if(c["Text"]!="Auto")child.Foreground=Brush(c["Text"]);
        }
        return tile;
    }
    async void Float(int index){
        var c=saved[index];
        if(!windows.TryGetValue(index,out var w)){
            windows[index]=w=new Window();
            w.Closed+=(_,_)=>windows.Remove(index);
            if(w.AppWindow.Presenter is OverlappedPresenter presenter)presenter.IsAlwaysOnTop=true;
            w.AppWindow.SetIcon(IconPath);
            w.Activate();
        }
        w.Title=c["Name"];
        w.AppWindow.Resize(new(c["Family"]=="Small"?260:410,c["Family"]=="Large"?500:310));
        try{
            var tile=Tile(c,await Read(c,"sync"));
            tile.Tapped+=(_,_)=>{
                config=new(c);main.Activate();
                nav.SelectedItem=nav.MenuItems[Math.Max(0,Array.IndexOf(pages,c["Destination"]))];
                Refresh();
            };
            w.Content=new ScrollViewer{Content=tile};
        }catch{w.Content=Label("Refresh failed");}
    }
    async void Refresh(string op="read",string id=""){
        int current=++version;
        try{
            var r=await Read(config,op,id,page=="Reports");
            if(current!=version)return;
            report=r;
            tray.Text="Pulse · "+r.earnings;
            var body=Stack(15);
            body.Margin=new(28);
            body.Children.Add(Label(page,32));
            body.Children.Add(Label(r.status+" · Pacific"));
            body.Children.Add(ButtonFor("Refresh",()=>Refresh("sync")));
            if(page=="Widgets")Gallery(body);
            else if(page=="Settings"){
                body.Children.Add(ButtonFor("Connect Google account",()=>Refresh("connect")));
                foreach(string key in r.accounts)body.Children.Add(ButtonFor("Remove "+key[..8],()=>Refresh("remove",key)));
                foreach(var k in new[]{"Currency","Target","Cycle","Privacy","Refresh"})Field(body,k);
            }else{
                foreach(string key in new[]{"Period","Account","App"})Field(body,key);
                if(page=="Reports"){
                    body.Children.Add(Choose("Report",kind,["network","mediation"],v=>{kind=v;Refresh("sync");}));
                    body.Children.Add(Choose("Breakdown",dim,["","COUNTRY","FORMAT","AD_UNIT"],v=>{dim=v;Refresh("sync");}));
                }
                var c=new Config(config){["Parts"]=page switch{"Apps"=>"Top apps","Reports"=>"Earnings,Chart,Metrics",_=>"Earnings,Growth,Chart,Goal,Top apps"},["Count"]=page=="Apps"?"1000":"3"};
                body.Children.Add(Tile(c,r));
                if(page=="Reports"&&dim!="")foreach(var (k,v) in r.detail)body.Children.Add(Label(k+"    "+v));
            }
            nav.Content=new ScrollViewer{Content=body};
        }catch(Exception ex){nav.Content=Label("Report unavailable · "+ex.GetType().Name);}
    }
    IEnumerable<string> Options(string key)=>key switch {
        "Account"=>report!.publishers.Prepend("All"),
        "App"=>report!.apps.Keys.Prepend("All"),
        "Family"=>["Small","Medium","Large"],
        _=>spec.groups.Values.First(g=>g.ContainsKey(key))[key]
    };
    void Field(StackPanel body,string key)=>body.Children.Add(Choose(key,config[key],Options(key),v=>{config[key]=v;Save();Refresh(key=="Currency"?"sync":"read");}));
    void Gallery(StackPanel body){
        foreach(int i in Enumerable.Range(0,saved.Count)){
            var c=saved[i];
            body.Children.Add(Label(c["Name"],21));
            var row=Stack();row.Orientation=Orientation.Horizontal;
            row.Children.Add(ButtonFor("Open",()=>Float(i)));
            row.Children.Add(ButtonFor("Edit",()=>Edit(new(c),i)));
            row.Children.Add(ButtonFor("Duplicate",()=>Edit(new(c))));
            row.Children.Add(ButtonFor("Export",()=>{
                using var d=new Forms.SaveFileDialog{Filter="JSON|*.json",FileName="Pulse.json"};
                if(d.ShowDialog()==Forms.DialogResult.OK)File.WriteAllText(d.FileName,JsonSerializer.Serialize(c));
            }));
            body.Children.Add(row);
        }
        body.Children.Add(Label("Templates",22));
        foreach(string name in spec.templates.Keys)body.Children.Add(ButtonFor(name,()=>Edit(Template(name))));
        body.Children.Add(ButtonFor("Import",()=>{
            using var d=new Forms.OpenFileDialog{Filter="JSON|*.json"};
            if(d.ShowDialog()!=Forms.DialogResult.OK)return;
            try {
                var input=JsonSerializer.Deserialize<Config>(File.ReadAllText(d.FileName))!;
                var c=Template(input["Template"]);
                foreach(string k in c.Keys.ToArray()){
                    if(!input.TryGetValue(k,out var v))continue;
                    if(k=="Parts")c[k]=string.Join(",",v.Split(',').Intersect(parts));
                    else if(k is "Template" or "Name" or "App" or "Account" || Options(k).Contains(v))c[k]=v;
                }
                Edit(c);
            }catch{body.Children.Add(Label("Invalid widget file"));}
        }));
    }
    bool editing;
    void Edit(Config c,int index=-1){
        editing=true;
        version++;
        var grid=new Grid{Margin=new(24),RowSpacing=12};
        grid.RowDefinitions.Add(new(){Height=GridLength.Auto});
        grid.RowDefinitions.Add(new(){Height=new(2,GridUnitType.Star)});
        grid.RowDefinitions.Add(new(){Height=new(3,GridUnitType.Star)});
        var header=Stack();header.Orientation=Orientation.Horizontal;
        header.Children.Add(ButtonFor("Cancel",()=>{editing=false;Refresh();}));
        header.Children.Add(Label("Edit Widget",22));
        header.Children.Add(ButtonFor("Done",()=>{
            editing=false;
            if(index<0)saved.Add(c);else saved[index]=c;
            Save();Refresh();
            if(windows.ContainsKey(index))Float(index);
        }));
        grid.Children.Add(header);
        var preview=new ScrollViewer();Grid.SetRow(preview,1);grid.Children.Add(preview);
        int generation=0;
        Report? cached=null;
        string signature="";
        async void Update(){
            int n=++generation;
            try {
                string key=JsonSerializer.Serialize(new[]{"Currency","App","Account","Period","Cycle","Target","Privacy","Decimals","Compact","Comparison","Rank by","Trend window"}.Select(k=>c[k]));
                var data=(key==signature && cached!=null)?cached:await Read(c,config["Currency"]!=c["Currency"]?"sync":"read");
                if(n!=generation)return;
                signature=key;
                cached=data;
                preview.Width=c["Family"]=="Small"?220:370;
                preview.Content=Tile(c,data);
            }catch{preview.Content=Label("Preview unavailable");}
        }
        var form=Stack();
        var name=new TextBox{Header="Name",Text=c["Name"]};
        name.TextChanged+=(_,_)=>c["Name"]=name.Text;
        form.Children.Add(name);
        form.Children.Add(Choose("Size",c["Family"],Options("Family"),v=>{c["Family"]=v;Update();}));
        var components=Stack();
        void Reorder(){
            components.Children.Clear();
            var order=c["Parts"].Split(',').Intersect(parts).ToList();
            foreach(var part in order.Union(parts)){
                var row=Stack();row.Orientation=Orientation.Horizontal;
                var check=new CheckBox{Content=part,IsChecked=order.Contains(part)};
                void Apply(){c["Parts"]=string.Join(",",order);Reorder();Update();}
                check.Click+=(_,_)=>{if(!order.Remove(part))order.Add(part);Apply();};
                row.Children.Add(check);
                if(order.IndexOf(part)>0)row.Children.Add(ButtonFor("Move up",()=>{int i=order.IndexOf(part);order.RemoveAt(i);order.Insert(i-1,part);Apply();}));
                components.Children.Add(row);
            }
        }
        Reorder();form.Children.Add(components);
        foreach(var (group,fields) in spec.groups){
            form.Children.Add(Label(group,20));
            foreach(var key in fields.Keys)form.Children.Add(Choose(key,c[key],Options(key),v=>{c[key]=v;Update();}));
        }
        form.Children.Add(ButtonFor("Reset",()=>Edit(Template(c["Template"]),index)));
        var scroll=new ScrollViewer{Content=form};Grid.SetRow(scroll,2);grid.Children.Add(scroll);
        nav.Content=grid;
        Update();
    }
}
