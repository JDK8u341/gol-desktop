using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

public partial class Studio : Window
{
    [STAThread]
    public static void Main() => new Application().Run(new Studio());

    static readonly string[] Names = ["随机统计", "飞船搜索", "反应搜索", "图案验证", "规则分析", "性能测试", "工具信息"];
    static readonly string[] Modes = ["soup", "ship", "react", "verify", "rule-info", "bench", "rule-info"];
    static readonly string[] Icons = ["\uE9D9", "\uE724", "\uE8D4", "\uE73E", "\uE943", "\uE9F9", "\uE946"];
    static readonly string[] Forms = [
        "soups 样本数 1024|seed 随机种子 golx_seed|sym 对称性 C1|max-gen 最大代数 25000",
        "velocity 速度 c/3|sym 对称性 even|width 起始宽度 6|max-width 最大宽度 8|max-time 限时（秒） 30|max-solutions 解的数量 1",
        "input 输入文件|catalysts 催化剂库（选填）|max-gen 最大代数 64|max-time 限时（秒） 30|max-outcomes 结果上限 64",
        "rle RLE文件|period 周期（0为自动） 0|dx 水平位移 0|dy 垂直位移 0|max-gen 最大代数 1024",
        "", "soups 样本数 8192|gens 代数 256", ""
    ];
    static readonly string[] Help = [
        "运行随机初态，按出现次数统计稳定对象。",
        "设置速度和宽度范围，搜索能周期性平移的图案。",
        "选择 CFG 或 RLE 文件。添加催化剂库可启用催化搜索。",
        "打开 RLE 文件，自动检测周期和位移，或指定参数进行验证。",
        "分析规则的邻域条件、对称性和编译内核。",
        "测量批处理和稀疏网格演化速度。",
        "检测当前设备可用的指令集和所选规则对应的内核。"
    ];
    static readonly Brush Blue = ColorOf("#365AD7"), Muted = ColorOf("#586984"), Ink = ColorOf("#18243D"),
        Line = ColorOf("#E6EBF3"), Teal = ColorOf("#078572"), Tint = ColorOf("#EEF3FF"), Red = ColorOf("#BF373E");
    static Brush ColorOf(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;
    static string Local(string name) => Path.Combine(AppContext.BaseDirectory, name);
    readonly Dictionary<string, TextBox> inputs = new();
    readonly Dictionary<(int, string), string> history = new();
    readonly DispatcherTimer animation = new() { Interval = TimeSpan.FromMilliseconds(280) };
    readonly DispatcherTimer clock = new() { Interval = TimeSpan.FromMilliseconds(120) };
    readonly Stopwatch timer = new();
    readonly Dictionary<int, Report> reports = new();
    record Report(string Rule, string Text, string? Json, string Lut, double Seconds, string Source, bool Sample = false);
    int mode = -1;
    Process? active;
    bool stopped;
    Report? report;

    public Studio()
    {
        InitializeComponent();
        var decoder = new System.Windows.Media.Imaging.IconBitmapDecoder(new Uri("pack://application:,,,/assets/Gol.ico"),
            System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
        Brand.Source = decoder.Frames.MaxBy(frame => frame.PixelWidth);
        Width = Math.Min(Width, SystemParameters.WorkArea.Width - 18);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height - 18);
        for (int i = 0; i < Names.Length; i++)
        {
            int index = i;
            var b = ActionButton(Names[i], Icons[i], () => SelectMode(index));
            b.Margin = new Thickness(2, 0, 0, 0);
            Nav.Children.Add(b);
        }
        SizeChanged += (_, _) =>
        {
            for (int i = 0; i < Names.Length; i++)
            {
                var b = (Button)Nav.Children[i];
                b.Padding = new Thickness(ActualWidth < 1120 ? 9 : 12, 10, ActualWidth < 1120 ? 9 : 12, 10);
                b.Content = ActualWidth < 1120 ? Names[i] : WithIcon(Names[i], Icons[i]);
            }
        };
        clock.Tick += (_, _) => RefreshMeter();
        Save.Content = WithIcon("导出结果", "\uE896");
        Details.Content = WithIcon("原始数据", "\uE943");
        SelectMode(0);
    }

    static TextBlock Label(string value, double size = 13, Brush? color = null, bool bold = false) =>
        new()
        {
            Text = value,
            FontSize = size,
            Foreground = color ?? Muted,
            VerticalAlignment = VerticalAlignment.Center,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
    static TextBlock Glyph(string icon, double size = 15) => new()
    {
        Text = icon,
        FontSize = size,
        FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
        VerticalAlignment = VerticalAlignment.Center
    };
    static StackPanel WithIcon(string caption, string icon)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(Glyph(icon));
        if (caption.Length > 0) row.Children.Add(new TextBlock { Text = caption, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        return row;
    }
    static Button ActionButton(string text, string icon, Action? click = null)
    {
        var button = new Button { Content = WithIcon(text, icon) };
        System.Windows.Automation.AutomationProperties.SetName(button, text);
        if (click != null) button.Click += (_, _) => click();
        return button;
    }
    Border Card(UIElement child, int pad = 20) => new() { Style = (Style)Resources["Card"], Padding = new Thickness(pad), Child = child };
    static void Dock(DockPanel panel, UIElement item, Dock side = System.Windows.Controls.Dock.Top)
    {
        DockPanel.SetDock(item, side);
        panel.Children.Add(item);
    }
    void SetState(string state, string status, Brush? color = null)
    {
        State.Text = state;
        State.Foreground = color ?? Blue;
        Badge.Background = color == Teal ? ColorOf("#E1F7EF") : color == Red ? ColorOf("#FFEEEE") : Tint;
        Status.Text = status;
        Status.ToolTip = status;
    }
    void SelectMode(int index)
    {
        if (mode == index || active != null) return;
        string? rule = inputs.GetValueOrDefault("rule")?.Text;
        foreach (var (key, box) in inputs) history[(mode, key)] = box.Text;
        mode = index;
        if (mode == 6 && !string.IsNullOrWhiteSpace(rule)) history[(mode, "rule")] = rule;
        for (int i = 0; i < Nav.Children.Count; i++)
        {
            var button = (Button)Nav.Children[i];
            button.Background = i == mode ? Tint : Brushes.Transparent;
            button.Foreground = i == mode ? Blue : Muted;
            button.FontWeight = i == mode ? FontWeights.SemiBold : FontWeights.Normal;
        }
        MakeForm();
        Heading.Text = Names[mode];
        PanelTitle.Text = mode == 6 ? "检测设置" : "任务参数";
        Ready();
        if (mode == 6) { Execute(Run, new RoutedEventArgs()); return; }
        if (reports.TryGetValue(mode, out var last)) Display(last);
        else if (mode == 0 && File.Exists(Local("example.json")))
        {
            try { Display(new("B3/S23", "", File.ReadAllText(Local("example.json")), Patterns.Life, 0, "", true)); }
            catch (Exception e) { SetState("示例加载失败", e.Message, Red); }
        }
    }

    void Reset(object sender, RoutedEventArgs e)
    {
        foreach (string key in inputs.Keys) history.Remove((mode, key));
        MakeForm();
        if (mode == 6) Execute(sender, e);
    }
    void MakeForm()
    {
        inputs.Clear();
        Fields.Children.Clear();
        FormScroll.ScrollToTop();
        AddField("rule 演化规则 B3/S23");
        foreach (var spec in Forms[mode].Split('|', StringSplitOptions.RemoveEmptyEntries)) AddField(spec);
        if (mode is 0 or 1 or 2 or 5) AddField("threads 线程数 " + Math.Min(4, Environment.ProcessorCount));
        if (mode is 4 or 6)
        {
            var tip = Label("支持 B/S、INT 和 MAP 规则。");
            tip.Margin = new Thickness(0, 12, 0, 14);
            Fields.Children.Add(tip);
            foreach (string r in new[] { "B3/S23", "B36/S23", "B3/S2-i34q" })
            {
                var b = new Button
                {
                    Content = r,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 6, 0, 0),
                    Background = Tint,
                    Foreground = Blue
                };
                b.Click += (_, _) => { inputs["rule"].Text = r; Execute(b, new RoutedEventArgs()); };
                Fields.Children.Add(b);
            }
        }
        if (mode is 2 or 3 && File.Exists(Local("glider.rle")))
        {
            var sample = ActionButton("载入滑翔机示例", "\uE8E5", () => inputs[mode == 2 ? "input" : "rle"].Text = Local("glider.rle"));
            sample.Background = Brushes.Transparent;
            sample.Foreground = Blue;
            sample.Margin = new Thickness(0, 8, 0, 0);
            Fields.Children.Add(sample);
        }
    }
    void AddField(string spec)
    {
        var parts = spec.Split(' ');
        string key = parts[0];
        var title = Label(parts[1], 13, Muted);
        title.Margin = new Thickness(0, 14, 0, 6);
        Fields.Children.Add(title);
        var row = new DockPanel();
        var box = new TextBox { Text = history.GetValueOrDefault((mode, key), parts.Length > 2 ? parts[2] : ""), Height = 38 };
        System.Windows.Automation.AutomationProperties.SetName(box, parts[1]);
        inputs[key] = box;
        box.KeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Enter && active == null) { e.Handled = true; Execute(Run, e); }
        };
        if (key is "input" or "rle" or "catalysts")
        {
            var browse = ActionButton("", "\uE8E5", () =>
            {
                var dlg = new OpenFileDialog();
                if (dlg.ShowDialog(this) == true) box.Text = dlg.FileName;
            });
            browse.ToolTip = "选择文件";
            browse.Margin = new Thickness(5, 0, 0, 0);
            Dock(row, browse, System.Windows.Controls.Dock.Right);
        }
        row.Children.Add(box);
        Fields.Children.Add(row);
    }

    void Idle()
    {
        Fields.IsEnabled = Nav.IsEnabled = Defaults.IsEnabled = Run.IsEnabled = true;
        Run.Content = mode == 6 ? WithIcon("重新检测", "\uE72C") : WithIcon("开始运行", "\uE768");
        Run.Background = Blue;
    }
    void Ready()
    {
        animation.Stop();
        Idle();
        SetState("待运行", Help[mode]);
        report = null;
        Save.Visibility = Details.Visibility = Meter.Visibility = Visibility.Collapsed;
        Results.Children.Clear();
        var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        var icon = Glyph(Icons[mode], 36);
        icon.Foreground = Blue;
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        panel.Children.Add(icon);
        var title = Label(Names[mode], 19, Ink, true);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        title.Margin = new Thickness(0, 18, 0, 8);
        panel.Children.Add(title);
        panel.Children.Add(Label(Help[mode], 14));
        Results.Children.Add(Card(panel));
    }

    ProcessStartInfo Command(string file)
    {
        var info = new ProcessStartInfo(Local("golx.exe"))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true
        };
        info.Environment["GOL_DESKTOP_PROGRESS"] = "1";
        var args = info.ArgumentList;
        args.Add(Modes[mode]);
        foreach (var (key, box) in inputs)
        {
            string value = box.Text.Trim();
            if (key == "catalysts" && value == "") continue;
            if (value == "") throw new Exception("请填写参数或选择输入文件。");
            if (key is "rle" or "input" or "catalysts")
            {
                if (!File.Exists(value)) throw new Exception("找不到文件 " + value);
                if (key == "catalysts") { args.Add("--mode"); args.Add("catalyst"); }
            }
            else if (key is not ("rule" or "seed" or "velocity" or "sym"))
            {
                if (!int.TryParse(value, out int n) || (key is not ("dx" or "dy") && n < (key == "period" ? 0 : 1)))
                    throw new Exception("--" + key + " 数值无效");
                if (key == "threads" && n > Environment.ProcessorCount)
                    throw new Exception("线程数上限为 " + Environment.ProcessorCount);
            }
            args.Add("--" + key);
            args.Add(value);
        }
        if (mode is 0 or 1 or 2 or 4 or 6) { args.Add("--json"); args.Add(file); }
        return info;
    }

    async void Execute(object sender, RoutedEventArgs e)
    {
        if (active != null) { Stop(); return; }
        string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var command = Command(file);
            Ready();
            using var process = Process.Start(command)!;
            active = process;
            stopped = false;
            Run.Content = WithIcon("停止运行", "\uE71A");
            Run.Background = Red;
            Fields.IsEnabled = Nav.IsEnabled = Defaults.IsEnabled = false;
            StartProgress();
            process.StandardInput.Close();
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = ReadEvents(process.StandardError);
            await process.WaitForExitAsync();
            string output = ((await stdout) + "\n" + (await stderr)).Trim();
            clock.Stop();
            timer.Stop();
            RefreshMeter();
            if (stopped || process.ExitCode != 0)
            {
                SetState(stopped ? "已停止" : "运行失败", stopped ? $"已运行 {timer.Elapsed.TotalSeconds:F2} 秒" : output, Red);
                if (!stopped)
                {
                    Results.Children.Clear();
                    Results.Children.Add(Card(Log(output)));
                }
                return;
            }
            string? json = File.Exists(file) ? await File.ReadAllTextAsync(file) : null;
            string source = mode == 3 && new FileInfo(inputs["rle"].Text.Trim()).Length < 2000000
                ? await File.ReadAllTextAsync(inputs["rle"].Text.Trim()) : "";
            if (mode == 3 && Number("period") == 0 && done > 0)
            {
                Unit.Text = "已检测到周期";
                Percent.Text = "完成";
                Count.Text = $"已检测 {done:N0} 代，上限 {Number("max-gen"):N0} 代";
                Busy.Value = 100;
            }
            Meter.Visibility = mode == 6 ? Visibility.Collapsed : Visibility.Visible;
            string canonical = Field(output, "rule");
            var data = new Report(canonical.Length > 0 ? canonical : inputs["rule"].Text.Trim(), output, json, lut, timer.Elapsed.TotalSeconds, source);
            Display(data);
            reports[mode] = data;
        }
        catch (Exception ex) { SetState("无法运行", ex.Message, Red); }
        finally
        {
            clock.Stop();
            timer.Stop();
            active = null;
            Idle();
            try { File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    void Stop()
    {
        try { if (active is { HasExited: false }) { active.Kill(true); stopped = true; Run.IsEnabled = false; } }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception ex) { SetState("无法停止", ex.Message, Red); }
    }
    protected override void OnClosed(EventArgs e) { Stop(); clock.Stop(); animation.Stop(); base.OnClosed(e); }
    static TextBox Log(string text) => new()
    {
        Text = text.Trim(),
        IsReadOnly = true,
        TextWrapping = TextWrapping.Wrap,
        FontFamily = new FontFamily("Consolas"),
        VerticalContentAlignment = VerticalAlignment.Top,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto
    };

    void ShowDetails(object sender, RoutedEventArgs e)
    {
        if (report == null) return;
        var win = new Window
        {
            Title = "原始数据 · " + Names[mode],
            Owner = this,
            Width = 760,
            Height = 550,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        var tabs = new TabControl();
        if (report.Json != null) tabs.Items.Add(new TabItem { Header = "JSON", Content = Log(report.Json) });
        if (report.Text != "") tabs.Items.Add(new TabItem { Header = "引擎日志", Content = Log(report.Text) });
        win.Content = tabs;
        win.ShowDialog();
    }
    void Export(object sender, RoutedEventArgs e)
    {
        if (report == null) return;
        var dlg = new SaveFileDialog { FileName = Modes[mode], Filter = report.Json == null ? "Text|*.txt" : report.Sample ? "JSON|*.json" : "JSON|*.json|Text|*.txt" };
        if (dlg.ShowDialog(this) != true) return;
        try { File.WriteAllText(dlg.FileName, dlg.FilterIndex == 1 ? report.Json ?? report.Text : report.Text); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message); }
    }
}
