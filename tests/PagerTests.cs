using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

internal static class PagerTests
{
    public static void Run()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            try { Exercise(); }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error != null) throw new Exception("Pagination failed", error);
        Console.WriteLine("OK pagination");
    }

    static IEnumerable<DependencyObject> Descendants(DependencyObject element)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
        {
            var child = VisualTreeHelper.GetChild(element, i);
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }

    static void Pump(int ms)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    static void Exercise()
    {
        var window = new Studio
        {
            ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -20000, Top = -20000
        };
        try
        {
            window.Show();
            Pump(100);
            var controls = Descendants(window).OfType<Control>().ToArray();
            Control Find(string name) => controls.First(c => AutomationProperties.GetName(c) == name);
            var number = (TextBox)Find("页码");
            var next = (RepeatButton)Find("下一页");
            var prev = (RepeatButton)Find("上一页");
            void Expect(string page)
            {
                if (number.Text != page) throw new Exception($"Expected {page}, got {number.Text}");
            }
            void KeyEvent(Control control, Key key, RoutedEvent routed) =>
                control.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(control),
                    Environment.TickCount, key) { RoutedEvent = routed });
            void Jump(string page, Key key = Key.Enter)
            {
                number.Text = page;
                KeyEvent(number, key, Keyboard.KeyDownEvent);
            }
            Expect("1");
            Jump("18"); Expect("18");
            Jump("27", Key.Escape); Expect("18");
            Jump("abc"); Expect("18");
            Jump("5000"); Expect("33");
            if (next.IsEnabled) throw new Exception("Last page should disable next");
            Find("第一页").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Expect("1");
            if (prev.IsEnabled) throw new Exception("First page should disable previous");
            Find("最后一页").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Expect("33");
            Jump("10");
            foreach (var button in new[] { next, prev })
            {
                int start = int.Parse(number.Text);
                KeyEvent(button, Key.Space, Keyboard.KeyDownEvent);
                Pump(740);
                KeyEvent(button, Key.Space, Keyboard.KeyUpEvent);
                string stopped = number.Text;
                if ((int.Parse(stopped) - start) * (button == next ? 1 : -1) < 2)
                    throw new Exception("Hold did not repeat");
                Pump(240);
                Expect(stopped);
            }
            var search = controls.OfType<TextBox>().First(c => Equals(c.ToolTip, "搜索名称或 apgcode"));
            search.Text = "xq4_153";
            Expect("1");
            if (prev.IsEnabled || next.IsEnabled) throw new Exception("Single-page filter");
            search.Text = "no match";
            if (number.IsEnabled) throw new Exception("Empty filter");

            void Click(string label)
            {
                var button = Descendants(window).OfType<Button>().First(b => b.IsVisible &&
                    (AutomationProperties.GetName(b) == label || Equals(b.Content, label)));
                button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Pump(80);
            }
            void CheckResult(string expected, bool checkCensus = false)
            {
                for (int n = 0; n < 200 && window.State.Text == "运行中"; ++n) Pump(50);
                bool warn = checkCensus && window.Status.Text.StartsWith("GPU · CUDA");
                if (warn ? window.State.Text != "已完成 · 建议 CPU 复核" :
                    window.State.Text != "已完成" && window.State.Text != "已检测")
                    throw new Exception(window.State.Text + " " + window.Status.Text);
                if ((window.Badge.ToolTip != null) != warn) throw new Exception("Incorrect census warning");
                if (!Descendants(window).OfType<TextBlock>().Any(t => t.Text.Contains(expected)))
                    throw new Exception("Missing result " + expected);
            }
            void Shot(string name)
            {
                if (Environment.GetEnvironmentVariable("GOL_CAPTURE") is not { } folder) return;
                var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96,96,PixelFormats.Pbgra32);
                bitmap.Render(window);
                var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
                png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
                using var stream = System.IO.File.Create(System.IO.Path.Combine(folder,name+".png"));
                png.Save(stream);
            }
            Click("枪搜索");
            Shot("gun");
            Click("GPU");
            Click("载入反应示例");
            window.Run.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            CheckResult("滑翔机枪");
            Shot("gun-found");
            Click("CPU");
            window.Run.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            CheckResult("滑翔机枪");
            if (!window.Status.Text.StartsWith("CPU")) throw new Exception("CPU selection ignored");
            window.Width = 1000;
            window.Height = 640;
            Pump(120);
            Shot("narrow");
            Click("图案验证");
            var toggle = Descendants(window).OfType<CheckBox>().Single(c => Equals(c.Content, "验证飞船枪"));
            toggle.IsChecked = true;
            Click("滑翔机枪示例");
            window.Run.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            CheckResult("P30");
            window.Width = 1240;
            window.Height = 824;
            Click("工具信息");
            CheckResult("本机 CUDA 设备");
            Shot("device");
            Click("飞船搜索");
            var sym = Descendants(window).OfType<ComboBox>().Single(c => AutomationProperties.GetAutomationId(c) == "sym");
            sym.SelectedValue = "c1";
            window.Run.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            CheckResult("局部图案 · 未完成");
            Click("随机统计");
            Click("GPU");
            var ruleBox = Descendants(window).OfType<ComboBox>().Single(c => AutomationProperties.GetAutomationId(c) == "rule");
            ruleBox.Text = "B3/S2-i34q";
            window.Run.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            CheckResult("对象总数", checkCensus: true);
            Click("CPU");
            window.Run.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            CheckResult("对象总数");
            Console.WriteLine("OK gun search, verification, CUDA info and ship partial UI");
        }
        finally { window.Close(); }
    }
}
