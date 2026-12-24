using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Win32;

internal record Dispatch(string General, string StageA, string Tile)
{
    // Mirror CPU dispatch in rule_compiler.cpp and soup_engine.cpp.
    internal static Dispatch Select(Func<string, bool> has, bool life, bool b0)
    {
        bool wide = has("avx512f") && has("avx512bw") && has("avx512dq") && has("avx512vl");
        // VPOPCNTDQ determines the Tile24 counting method, not general SIMD support.
        bool avx2 = has("avx2");
        string general = wide && has("bmi2") ? "AVX-512" : avx2 && has("bmi2") ? "AVX2" : "Scalar";
        string stage = b0 ? "跳过（B0）" : !life ? general : wide ? "AVX-512" : avx2 ? "AVX2" : "Scalar";
        string tile = !life || !avx2 ? "未启用" : !wide ? "AVX2" :
            has("avx512vpopcntdq") ? "AVX-512 · VPOPCNTDQ" : "AVX-512 · BW";
        return new(general, stage, tile);
    }
}

public partial class Studio
{
    static readonly (string Key, string Name)[] Flags = [
        ("popcnt","POPCNT"),("avx2","AVX2"),("bmi2","BMI2"),("avx512f","AVX-512F"),("avx512bw","AVX-512BW"),
        ("avx512dq","AVX-512DQ"),("avx512vl","AVX-512VL"),("avx512vpopcntdq","AVX-512 VPOPCNTDQ")
    ];
    static void Section(StackPanel panel, string text, int top = 0)
    {
        var heading = Label(text, 16, Ink, true);
        heading.Margin = new Thickness(0, top, 0, 10);
        panel.Children.Add(heading);
    }
    static void Row(StackPanel panel, string title, string value, Brush? brush = null)
    {
        var line = new DockPanel { Margin = new Thickness(0, 8, 0, 8) };
        var label = Label(title, 14);
        label.Width = 170;
        Dock(line, label, System.Windows.Controls.Dock.Left);
        var result = Label(value, 14, brush ?? Ink, true);
        result.ToolTip = value;
        result.TextWrapping = TextWrapping.Wrap;
        line.Children.Add(result);
        panel.Children.Add(line);
    }
    static void Tags(StackPanel panel, IEnumerable<(string Label, bool Supported)> flags)
    {
        var wrap = new WrapPanel();
        foreach (var (name, available) in flags)
        {
            var text = WithIcon(name, available ? "\uE73E" : "\uE711");
            foreach (TextBlock t in text.Children) { t.Foreground = available ? Teal : Muted; t.FontSize = 13; }
            wrap.Children.Add(new Border
            {
                Background = available ? ColorOf("#E2F7F0") : ColorOf("#EFF2F7"),
                CornerRadius = new CornerRadius(7),
                Child = text,
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(0, 0, 8, 9),
                ToolTip = available ? "可用" : "不可用"
            });
        }
        panel.Children.Add(wrap);
    }
    void RuleReport(JsonElement root)
    {
        string Read(string key) => root.GetProperty(key).ToString();
        var body = new StackPanel();
        string rule = Read("canonical_name"), tier = Read("kernel_tier");
        string table = report!.Lut;
        if (mode == 6)
        {
            string dataGpu = report.Source;
            var cpu = root.GetProperty("cpu_features");
            // golx checks CPUID.1:ECX[23] but omits it from rule-info JSON.
            bool popcnt = System.Runtime.Intrinsics.X86.X86Base.IsSupported &&
                (System.Runtime.Intrinsics.X86.X86Base.CpuId(1, 0).Ecx & (1 << 23)) != 0;
            bool Has(string key) => key == "popcnt" ? popcnt : cpu.GetProperty(key).GetBoolean();
            var dispatch = Dispatch.Select(Has, Read("rule_kind") == "B3S23", table.StartsWith('1'));
            var model = Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0",
                "ProcessorNameString", null)?.ToString()?.Trim() ?? RuntimeInformation.ProcessArchitecture.ToString();
            SetState("已检测", model + "    ·    " + Environment.ProcessorCount + " 个逻辑处理器", Teal);
            Summary(("规则内核", tier, "\uE943"), ("通用计算", dispatch.General, "\uE950"), ("可用指令集", $"{Flags.Count(x => Has(x.Key))} / {Flags.Length}", "\uE73E"));
            Section(body, "GPU 加速");
            Row(body, "本机 CUDA 设备", dataGpu, dataGpu.StartsWith("未") ? Muted : Teal);
            Row(body, "支持的任务", "随机统计、催化搜索、枪搜索");
            Section(body, "CPU 内核", 16);
            Row(body, "检测规则", rule);
            Row(body, "批处理与稀疏网格", dispatch.General, Blue);
            Row(body, "随机统计 · 阶段 A", dispatch.StageA, Blue);
            Row(body, "随机统计 · Tile24", dispatch.Tile, Blue);
            Section(body, "本机指令集", 18);
            Tags(body, Flags.Select(x => (x.Name, Has(x.Key))));
            var note = Label("通用 AVX-512 内核需要 F、BW、DQ、VL 和 BMI2。缺少 VPOPCNTDQ 时，Life 的 Tile24 可用 AVX-512 BW 计数。");
            note.TextWrapping = TextWrapping.Wrap;
            note.LineHeight = 22;
            note.Margin = new Thickness(0, 4, 0, 12);
            body.Children.Add(note);
            Row(body, "版本", "Gol Desktop 0.5.1   /   golx bd6344f · CUDA");
        }
        else
        {
            SetState("已完成", rule + "    ·    " + Read("rule_kind"), Teal);
            Summary(("规则内核", tier, "\uE943"), ("LUT3 操作", Read("lut3_ops_count"), "\uE9D9"),
                ("输出为 0 的素蕴含项", Read("prime_implicants_0"), "\uE8FD"), ("输出为 1 的素蕴含项", Read("prime_implicants_1"), "\uE8FD"));
            if (table.Length == 512)
            {
                Section(body, "邻域规则");
                var matrix = new UniformGrid { Columns = 10 };
                for (int state = -1; state <= 1; state++)
                {
                    matrix.Children.Add(Label(state < 0 ? "邻居" : state == 0 ? "诞生" : "存活", 13, Ink, true));
                    for (int n = 0; n <= 8; n++)
                    {
                        var masks = Enumerable.Range(0, 256).Where(i => BitOperations.PopCount((uint)i) == n).ToArray();
                        int yes = state < 0 ? 0 : masks.Count(i => table[256 * state + i] == '1');
                        string value = state < 0 ? n.ToString() : yes == 0 ? "—" : yes == masks.Length ? "全部" : $"{yes}/{masks.Length}";
                        var text = Label(value, 12, yes == 0 ? Muted : Blue, true);
                        text.HorizontalAlignment = HorizontalAlignment.Center;
                        matrix.Children.Add(new Border
                        {
                            Child = text,
                            Margin = new Thickness(2),
                            Height = 34,
                            CornerRadius = new CornerRadius(6),
                            Background = yes > 0 ? Tint : ColorOf("#F6F8FB")
                        });
                    }
                }
                body.Children.Add(matrix);
                body.Children.Add(Label("分数表示符合条件的邻域排列数占该列全部排列的比例。", 12));
            }
            Section(body, "规则与对称性", 22);
            var sym = root.GetProperty("symmetry");
            var names = new Dictionary<string, string>
            {
                ["is_totalistic"] = "总和型",
                ["is_isotropic"] = "各向同性",
                ["rot90"] = "旋转 90°",
                ["rot180"] = "旋转 180°",
                ["flip_h"] = "水平翻转",
                ["flip_v"] = "垂直翻转",
                ["flip_diag"] = "主对角线",
                ["flip_anti"] = "副对角线"
            };
            Tags(body, names.Select(x => (x.Value, sym.GetProperty(x.Key).GetBoolean())));
            Row(body, "CNF 编码", root.GetProperty("use_tseitin_cnf").GetBoolean() ? "Tseitin" : "直接编码");
        }
        Body(Card(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }));
    }
    void Bench(string text)
    {
        string batch = text.Split('\n').First(x => x.Contains("BatchGrid8x64"));
        string sparse = text.Split('\n').First(x => x.Contains("SparseTileGrid"));
        Summary(("十亿格步 / 秒", Field(batch, "throughput"), "\uE9D9"), ("稀疏网格 · 代 / 秒", Field(sparse, "rate"), "\uE917"),
            ("计算线程", Field(text, "threads"), "\uE8FD"), ("编译内核", Field(text, "tier"), "\uE943"));
        var body = new StackPanel();
        Section(body, "批处理网格   ·   BatchGrid8x64");
        Row(body, "实际样本数", Pretty(Field(batch, "soups")) + "    ·    每个样本 " + Pretty(Field(batch, "gens")) + " 代");
        Row(body, "演化耗时", Field(batch, "elapsed"));
        Section(body, "稀疏网格   ·   SparseTileGrid", 16);
        Row(body, "演化代数", Pretty(Field(sparse, "gens")) + "    ·    最终 " + Field(sparse, "final_pop").TrimEnd(')') + " 个活细胞");
        Row(body, "演化耗时", Field(sparse, "elapsed"));
        Section(body, "初始化耗时", 16);
        double Ms(string key) => double.Parse(Field(text, key), System.Globalization.CultureInfo.InvariantCulture);
        double a = Ms("compile_ms"), b = Ms("tri_tables_ms");
        foreach (var (name, duration) in new[] { ("规则编译", a), ("三态表构建", b) })
        {
            var row = Columns(110, -1, 95);
            row.Height = 33;
            At(row, Label(name), 0);
            At(row, new ProgressBar { Value = 100 * duration / Math.Max(.00001, a + b), VerticalAlignment = VerticalAlignment.Center }, 1);
            var time = Label($"{duration:F3} ms", 13, Ink);
            time.HorizontalAlignment = HorizontalAlignment.Right;
            At(row, time, 2);
            body.Children.Add(row);
        }
        Body(Card(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }));
    }
}
