using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

public partial class Studio : Window
{
    [STAThread]
    public static void Main() => new Application().Run(new Studio());

    static readonly string[] Names = ["随机统计","飞船搜索","反应搜索","图案验证","规则分析","性能测试"];
    static readonly string[] Modes = ["soup","ship","react","verify","rule-info","bench"];
    static readonly string[] Forms = [
        "soups 样本数 1024|seed 随机种子 golx_seed|sym 对称性 C1|max-gen 最大代数 25000",
        "velocity 速度 c/3|sym 对称性 even|width 起始宽度 6|max-width 最大宽度 8|max-time 限时（秒） 30|max-solutions 解的数量 1",
        "input 输入文件|catalysts 催化剂库（选填，启用催化搜索）|max-gen 最大代数 64|max-time 限时（秒） 30|max-outcomes 结果上限 64",
        "rle RLE文件|period 周期（0为自动） 0|dx 水平位移 0|dy 垂直位移 0|max-gen 最大代数 1024",
        "", "soups 样本数 8192|gens 代数 256"
    ];
    static readonly Brush Blue = ColorOf("#3558D7"), Muted = ColorOf("#52617B");
    static Brush ColorOf(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;
    static string Local(string name) => Path.Combine(AppContext.BaseDirectory, name);
    readonly Dictionary<string, TextBox> inputs = new();
    readonly Dictionary<(int,string),string> history = new();
    int mode = -1;
    Process? active;
    bool stopped;
    string? json;
    string output = "";

    public Studio()
    {
        InitializeComponent();
        for(int i=0;i<Names.Length;i++)
        {
            int index=i;
            var button=new Button {Content=Names[i],Padding=new Thickness(11,9,11,9)};
            button.Click+=(_,_)=>SelectMode(index);
            Nav.Children.Add(button);
        }
        SelectMode(0);
    }

    static TextBlock Label(string value, double size=13, Brush? color=null) =>
        new() { Text=value,FontSize=size,Foreground=color??Muted,VerticalAlignment=VerticalAlignment.Center };

    void SelectMode(int index)
    {
        if(mode==index) return;
        foreach(var (key,box) in inputs) history[(mode,key)]=box.Text;
        mode=index;
        for(int i=0;i<Nav.Children.Count;i++)
        {
            var button=(Button)Nav.Children[i];
            button.Background=i==mode?ColorOf("#E9EEFF"):Brushes.Transparent;
            button.Foreground=i==mode?Blue:Muted;
        }
        inputs.Clear();
        Fields.Children.Clear();
        AddField("rule 规则 B3/S23");
        foreach(var spec in Forms[mode].Split('|',StringSplitOptions.RemoveEmptyEntries)) AddField(spec);
        if(mode is 0 or 1 or 2 or 5) AddField("threads 线程数 "+Math.Min(4,Environment.ProcessorCount));
        Clear();
        if(mode==0 && File.Exists(Local("example.json")))
        {
            try {
                json=File.ReadAllText(Local("example.json"));
                Status.Text="示例数据    ·    B3/S23    /    C1    /    1,024 个样本";
                Census(json);
                Save.IsEnabled=true;
            } catch { Clear(); }
        }
    }

    void AddField(string spec)
    {
        var parts=spec.Split(' ');
        string key=parts[0];
        var title=Label(parts[1]);
        title.Margin=new Thickness(0,13,0,6);
        Fields.Children.Add(title);
        var row=new DockPanel();
        var box=new TextBox {Text=history.GetValueOrDefault((mode,key),parts.Length>2?parts[2]:"")};
        inputs[key]=box;
        if(key is "input" or "rle" or "catalysts")
        {
            var browse=new Button { Content="选择",Margin=new Thickness(5,0,0,0) };
            browse.Click+=(_,_)=>{
                var dlg=new OpenFileDialog();
                if(dlg.ShowDialog(this)==true) box.Text=dlg.FileName;
            };
            DockPanel.SetDock(browse,Dock.Right);
            row.Children.Add(browse);
        }
        row.Children.Add(box);
        Fields.Children.Add(row);
    }

    void Clear()
    {
        Heading.Text=Names[mode]+"结果";
        Status.Text="设置参数后点击「开始运行」。";
        Save.IsEnabled=false;
        output="";
        json=null;
        Results.Children.Clear();
    }

    ProcessStartInfo Command(string file)
    {
        var info=new ProcessStartInfo(Local("golx.exe")){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,
            RedirectStandardError=true,RedirectStandardInput=true
        };
        var args=info.ArgumentList;
        args.Add(Modes[mode]);
        foreach(var (key,box) in inputs)
        {
            string value=box.Text.Trim();
            if(key=="catalysts" && value=="") continue;
            if(value=="") throw new Exception("请填写参数或选择输入文件。");
            if(key is "rle" or "input" or "catalysts")
            {
                if(!File.Exists(value)) throw new Exception("找不到文件 "+value);
                if(key=="catalysts"){ args.Add("--mode");args.Add("catalyst"); }
            }
            else if(key is not ("rule" or "seed" or "velocity" or "sym"))
            {
                if(!int.TryParse(value,out int n) || (key is not ("dx" or "dy") && n<(key=="period"?0:1)))
                    throw new Exception("--"+key+" 数值无效");
                if(key=="threads" && n>Environment.ProcessorCount)
                    throw new Exception("线程数上限为 "+Environment.ProcessorCount);
            }
            args.Add("--"+key);
            args.Add(value);
        }
        if(mode<3){args.Add("--json");args.Add(file);}
        return info;
    }

    async void Execute(object sender, RoutedEventArgs e)
    {
        if(active!=null){ Stop();return; }
        string file=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".json");
        Clear();
        try
        {
            var command=Command(file);
            using var process=Process.Start(command)!;
            active=process;
            stopped=false;
            Run.Content="停止运行";
            Fields.IsEnabled=Nav.IsEnabled=false;
            Busy.Visibility=Visibility.Visible;
            Status.Text="正在运行 golx "+Modes[mode]+" …";
            var timer=Stopwatch.StartNew();
            process.StandardInput.Close();
            var stdout=process.StandardOutput.ReadToEndAsync();
            var stderr=process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            output=((await stdout)+"\n"+(await stderr)).Trim();
            Status.Text=(stopped?"已停止":process.ExitCode==0?"运行完成":"引擎退出码 "+process.ExitCode)
                +"    ·    "+timer.Elapsed.TotalSeconds.ToString("0.00")+" 秒";
            if(!stopped && process.ExitCode==0 && File.Exists(file))
            {
                json=await File.ReadAllTextAsync(file);
                if(mode==0) Census(json);
            }
            if(mode!=0 || json==null) Results.Children.Add(Log(output+"\n\n"+json));
            else Results.Children.Add(new Expander {Header="引擎日志",Content=Log(output)});
            Save.IsEnabled=json!=null || output.Length>0;
        }
        catch(Exception ex){Status.Text=ex.Message;Save.IsEnabled=json!=null;}
        finally
        {
            active=null;
            Fields.IsEnabled=Nav.IsEnabled=true;
            Run.Content="开始运行";
            Busy.Visibility=Visibility.Collapsed;
            try{File.Delete(file);}catch(IOException){}
        }
    }

    void Stop()
    {
        try {if(active is {HasExited:false}){active.Kill(true); stopped=true;}}
        catch(InvalidOperationException){}
        catch(System.ComponentModel.Win32Exception ex){Status.Text=ex.Message;}
    }
    protected override void OnClosed(EventArgs e){Stop();base.OnClosed(e);}
    static TextBox Log(string text)=>new(){Text=text.Trim(),IsReadOnly=true,TextWrapping=TextWrapping.Wrap,
        FontFamily=new FontFamily("Consolas"),BorderThickness=new Thickness(0),MaxHeight=420,
        VerticalScrollBarVisibility=ScrollBarVisibility.Auto};

    void Export(object sender,RoutedEventArgs e)
    {
        var dlg=new SaveFileDialog {FileName=Modes[mode], Filter=json==null?"Text|*.txt":"JSON|*.json"};
        if(dlg.ShowDialog(this)!=true)return;
        try{File.WriteAllText(dlg.FileName,json??output);}
        catch(Exception ex){MessageBox.Show(this,ex.Message);}
    }
    void Census(string data)
    {
        using var doc=JsonDocument.Parse(data);
        var root=doc.RootElement;
        var rows=root.GetProperty("census").EnumerateObject()
            .Select(p=>(p.Name,Count:p.Value.GetInt64())).OrderByDescending(p=>p.Count).ToArray();
        var stats=new System.Windows.Controls.Primitives.UniformGrid {Rows=1};
        void Metric(string name,double value)
        {
            var panel=new StackPanel();
            panel.Children.Add(Label(name));
            var number=Label(value.ToString("N0"),26,Blue);
            number.FontFamily=new FontFamily("Segoe UI");
            number.FontWeight=FontWeights.SemiBold;
            panel.Children.Add(number);
            stats.Children.Add(panel);
        }
        Metric("对象总数",root.GetProperty("total_objects").GetDouble());
        Metric("对象种类",rows.Length);
        Metric("样本 / 秒",root.GetProperty("soups_per_sec").GetDouble());
        Results.Children.Add(new Border{Background=ColorOf("#F1F5FF"),CornerRadius=new CornerRadius(10),
            Padding=new Thickness(18,15,0,15),Child=stats});
        var title=Label("常见对象   ·   TOP 10",14);
        title.FontWeight=FontWeights.Bold;
        title.Margin=new Thickness(0,22,0,10);
        Results.Children.Add(title);
        foreach(var item in rows.Take(10))
        {
            var row=new DockPanel {Height=36};
            var name=Label(item.Name,14);
            name.FontFamily=new FontFamily("Consolas");
            name.Width=174;
            name.ToolTip=item.Name;
            name.TextTrimming=TextTrimming.CharacterEllipsis;
            row.Children.Add(name);
            var count=Label(item.Count.ToString("N0"),14);
            count.Width=78;
            count.TextAlignment=TextAlignment.Right;
            DockPanel.SetDock(count,Dock.Right);
            row.Children.Add(count);
            double ratio=(double)item.Count/Math.Max(1,rows[0].Count);
            var track=new Grid();
            track.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(ratio,GridUnitType.Star)});
            track.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1-ratio,GridUnitType.Star)});
            track.Children.Add(new Border{Background=ColorOf("#5274EC"),CornerRadius=new CornerRadius(5),MinWidth=3});
            row.Children.Add(new Border{Background=ColorOf("#EEF2FA"),Height=10,CornerRadius=new CornerRadius(5),Child=track});
            Results.Children.Add(row);
        }
        Results.Children.Add(new Expander{Header="全部统计（JSON）",Content=Log(data),Margin=new Thickness(0,12,0,8)});
    }
}
