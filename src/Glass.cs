using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

partial class Glass
{
    const uint HotkeyModifiers = 0x4000 | 0x0002 | 0x0004; // 禁止按住重复触发，Ctrl + Shift
    const uint HotkeyKey = 0x46; // F
    const string options = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    static readonly string folder = AppDomain.CurrentDomain.BaseDirectory;
    static readonly string prefs = Path.Combine(folder, "appearance.txt");
    static readonly string title = "Everything · 快速搜索";
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint key);
    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")]
    static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")]
    static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr h, int key, ref int val, int size);
    Window win;
    IntPtr hwnd, server;
    HwndSource source;
    TextBox input;
    ListBox list;
    TextBlock status;
    int serial = 2000, mode, rows = 7;
    bool pending, registered;
    string applied = "";
    DispatcherTimer debounce = new DispatcherTimer(), timeout = new DispatcherTimer();
    T Find<T>(string id)
        where T : class
    {
        return win.FindName(id) as T;
    }

    void Display(string id, bool show)
    {
        Find<FrameworkElement>(id).Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (id == "Clear") Find<Button>("Confirm").Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        if (id == "Body" || id == "Prefs")
        {
            bool expanded = Find<StackPanel>("Body").Visibility == Visibility.Visible ||
                            Find<DockPanel>("Prefs").Visibility == Visibility.Visible;
            var panel = Find<StackPanel>("Panel");
            bool appearing = expanded && panel.Visibility != Visibility.Visible;
            panel.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
            var radius = new CornerRadius(expanded ? 22 : 27);
            Find<Border>("Frost").CornerRadius = Find<Border>("Rim").CornerRadius = radius;
            if (appearing && win.IsVisible && SystemParameters.ClientAreaAnimation)
                panel.BeginAnimation(UIElement.OpacityProperty,
                    new System.Windows.Media.Animation.DoubleAnimation(.25, 1, TimeSpan.FromMilliseconds(115))
                    { FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop });
        }
    }

    void ActionButton(string id, Action a)
    {
        Find<Button>(id).Click += delegate
        {
            a();
        };
    }

    static Color Col(string hex)
    {
        return (Color)ColorConverter.ConvertFromString("#" + hex);
    }

    static Brush Paint(string hex)
    {
        return new SolidColorBrush(Col(hex));
    }

    static Brush Grad(string a, string b, double angle)
    {
        return new LinearGradientBrush(Col(a), Col(b), angle);
    }

    bool Attr(int key, int val)
    {
        return DwmSetWindowAttribute(hwnd, key, ref val, 4) == 0;
    }

    bool glass;
    void Theme()
    {
        bool dark = mode == 2 || (mode == 0 && (int)Registry.GetValue(options, "AppsUseLightTheme", 1) == 0);
        bool clear = (int)Registry.GetValue(options, "EnableTransparency", 1) == 1 && !SystemParameters.HighContrast;
        string state = mode + "-" + dark + "-" + clear;
        if (applied == state)
            return;
        applied = state;
        Attr(20, dark ? 1 : 0);
        Attr(33, 1);
        Attr(34, unchecked((int)0xfffffffe));
        glass = Material(clear);
        Sync();
        var r = win.Resources;
        r["Base"] = Paint(glass ? (dark ? "C2222329" : "E8F9F9FB") : (dark ? "27282D" : "F6F6F8"));
        r["Ink"] = Paint(dark ? "FAFAFC" : "1B1B1E");
        r["Muted"] = Paint(dark ? "CCCDD3" : "54565E");
        r["Hint"] = Paint(dark ? "BDBFC7" : "63656D");
        r["Reverse"] = Paint(dark ? "2D2D33" : "FAFAFB");
        r["Secondary"] = Paint(dark ? "BBBEC7" : "555961");
        r["Accent"] = Paint(dark ? "82C2FF" : "005FBE");
        r["Chip"] = Paint(dark ? "38000000" : "14000000");
        r["Line"] = Paint(dark ? "24FFFFFF" : "20000000");
        r["Hover"] = Paint(dark ? "17FFFFFF" : "10000000");
        r["Glaze"] = Grad(dark ? "12FFFFFF" : "48FFFFFF", dark ? "027B93BA" : "0DCBD3EA", 88);
        r["Edge"] = Grad(dark ? "62FFFFFF" : "FAFFFFFF", dark ? "24FFFFFF" : "779097A3", 80);
        r["Active"] = Grad(dark ? "573979BD" : "291578EF", dark ? "42477BAF" : "201479F0", 5);
        r["Segment"] = Paint(dark ? "48FFFFFF" : "FAFFFFFF");
        int i = 0;
        foreach (string id in new[]
        {
            "Auto",
            "Light",
            "Dark"
        }

        )
        {
            var bt = Find<Button>(id);
            bool selected = mode == i++;
            bt.Background = selected ? (Brush)r["Segment"] : Brushes.Transparent;
            bt.Foreground = (Brush)r[selected ? "Ink" : "Muted"];
        }
    }

    void Choose(int value)
    {
        mode = value;
        Theme();
        input.Focus();
        try
        {
            File.WriteAllText(prefs, mode.ToString());
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    void TogglePrefs()
    {
        Display("Prefs", Find<DockPanel>("Prefs").Visibility != Visibility.Visible);
        input.Focus();
    }

    void Setup()
    {
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Glass.xaml"))
            win = (Window)XamlReader.Load(stream);
        input = Find<TextBox>("Input");
        list = Find<ListBox>("Results");
        status = Find<TextBlock>("Status");
        if (File.Exists(prefs))
            try
            {
                int.TryParse(File.ReadAllText(prefs), out mode);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }

        if (mode < 0 || mode > 2)
            mode = 0;
        hwnd = new WindowInteropHelper(win).EnsureHandle();
        source = HwndSource.FromHwnd(hwnd);
        source.AddHook(Messages);
        source.CompositionTarget.BackgroundColor = Colors.Transparent;
        Theme();
        win.PreviewKeyDown += Keys;
        win.Deactivated += delegate
        {
            if (win.IsVisible)
                win.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (win.IsVisible && !win.IsActive)
                        Dismiss();
                }));
        };
        win.Closing += delegate (object s, System.ComponentModel.CancelEventArgs e)
        {
            if (registered)
            {
                e.Cancel = true;
                Dismiss();
            }
        };
        startupPoll.Tick += delegate { CheckEngine(); };
        debounce.Interval = TimeSpan.FromMilliseconds(85);
        debounce.Tick += delegate
        {
            debounce.Stop();
            Search();
        };
        timeout.Interval = TimeSpan.FromSeconds(5);
        timeout.Tick += delegate
        {
            Error("搜索超时，请缩小范围或查看原版");
        };
        input.TextChanged += delegate
        {
            serial++;
            pending = false;
            debounce.Stop();
            timeout.Stop();
            bool any = input.Text.Trim().Length != 0;
            Display("Hint", input.Text.Length == 0);
            Display("Clear", input.Text.Length != 0);
            if (startupPoll.IsEnabled)
            {
                pending = any;
                return;
            }
            if (!any)
            {
                list.ItemsSource = null;
                Display("Body", false);
                return;
            }

            status.Text = "正在搜索…";
            pending = true;
            debounce.Start();
        };
        list.PreviewMouseLeftButtonDown += delegate (object sender, MouseButtonEventArgs e)
        {
            var row = ItemsControl.ContainerFromElement(list, e.OriginalSource as DependencyObject) as ListBoxItem;
            if (row != null)
            {
                list.SelectedItem = row.Content;
                input.Focus();
                e.Handled = true;
                if (e.ClickCount == 2)
                    Launch(false);
            }
        };
        ActionButton("Confirm", Native);
        ActionButton("More", TogglePrefs);
        ActionButton("Auto", () => Choose(0));
        ActionButton("Light", () => Choose(1));
        ActionButton("Dark", () => Choose(2));
        ActionButton("Quit", Stop);
        ActionButton("Clear", () =>
        {
            input.Clear();
            input.Focus();
        });
        ActionButton("Native", Native);
        ActionButton("All", Native);
        ActionButton("Open", () => Launch(false));
        ActionButton("Reveal", () => Launch(true));
        ActionButton("Copy", CopyPath);
    }

    void Stop()
    {
        if (registered)
        {
            UnregisterHotKey(hwnd, 1);
            registered = false;
        }

        Application.Current.Shutdown();
    }

    void Present()
    {
        Theme();
        var area = Forms.Screen.FromPoint(Forms.Cursor.Position).WorkingArea;
        var tr = source.CompositionTarget.TransformFromDevice;
        var a = tr.Transform(new Point(area.Left, area.Top));
        var b = tr.Transform(new Point(area.Right, area.Bottom));
        double h = b.Y - a.Y;
        win.Width = Math.Min(506, b.X - a.X);
        rows = Math.Max(1, Math.Min(7, (int)((h * .84 - 210) / 50)));
        list.MaxHeight = 50 * rows;
        win.Left = (a.X + b.X - win.Width) * .5;
        win.Top = a.Y + Math.Max(10, Math.Min(h * .265 - 16, h - rows * 50 - 210));
        win.Show();
        Sync();
        SetForegroundWindow(hwnd);
        win.Activate();
        input.Focus();
        Keyboard.Focus(input);
        OnOpen();
    }

    void Dismiss()
    {
        OnHide();
        win.Hide();
        Display("Prefs", false);
        input.Clear();
        Display("Body", false);
        list.ItemsSource = null;
    }

    IntPtr Messages(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        // WM_SIZE 更新圆角遮罩。热键由系统投递，查询应答按序号匹配。
        if (msg == 5 && source != null)
            Shape((int)(l.ToInt64() & 65535), (int)((l.ToInt64() >> 16) & 65535));
        if ((msg == 0x0312 && w.ToInt64() == 1) || msg == 0x8034)
        {
            handled = true;
            if (win.IsVisible)
                Dismiss();
            else
                Present();
        }
        else if (msg == 0x8035)
        {
            handled = true;
            win.Dispatcher.BeginInvoke(new Action(Stop));
        }
        else if (msg == 26 || msg == 0x31a)
        {
            if (win.IsVisible)
                win.Dispatcher.BeginInvoke(new Action(Theme));
        }
        else if (msg == 0x004A && l != IntPtr.Zero && pending && server != IntPtr.Zero)
        {
            var c = (Index.Copy)Marshal.PtrToStructure(l, typeof(Index.Copy));
            if (c.id.ToInt64() == serial && (w == IntPtr.Zero || w == server))
            {
                pending = false;
                timeout.Stop();
                handled = true;
                try
                {
                    int count;
                    var items = Index.Read(c, out count);
                    ShowRows(items, count);
                }
                catch (InvalidDataException)
                {
                    Error("结果格式异常，请打开原版查看");
                }
                catch (IOException)
                {
                    Error("无法读取结果，请打开原版查看");
                }

                return (IntPtr)1;
            }
        }

        return IntPtr.Zero;
    }

    void ShowRows(List<Entry> items, int count)
    {
        Display("Body", true);
        Display("Footer", items.Count > 0);
        status.Text = count == 0 ? "没有找到匹配项" : (count > items.Count ? string.Format("共 {0:N0} 项 · 显示前 {1} 项", count, items.Count) : string.Format("{0} 项结果", count));
        list.ItemsSource = items;
        if (items.Count > 0)
        {
            list.SelectedIndex = 0;
            list.ScrollIntoView(items[0]);
        }
    }

    void Error(string message)
    {
        pending = false;
        timeout.Stop();
        list.ItemsSource = null;
        Display("Body", true);
        Display("Footer", false);
        status.Text = message;
    }

    void Search()
    {
        server = findEngine();
        if (server == IntPtr.Zero)
        {
            if (startupError != null) Error(startupError);
            else CheckEngine();
            return;
        }
        startupError = null;

        timeout.Start();
        if (list.Items.Count == 0)
        {
            Display("Body", true);
            Display("Footer", false);
        }

        if (!Index.Search(server, hwnd, serial, input.Text.Trim()))
            Error("暂时无法连接 Everything，请打开原版");
    }

    void Keys(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.ImeProcessed || e.Key == Key.DeadCharProcessed)
            return;
        bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
        if (e.Key == Key.Escape)
            Dismiss();
        else if (ctrl && e.Key == Key.OemComma)
            TogglePrefs();
        else if (ctrl && e.Key == Key.E)
            Native();
        else if (e.Key == Key.Enter && !(Keyboard.FocusedElement is Button))
            Launch(ctrl);
        else if (e.Key == Key.Down || e.Key == Key.Up || e.Key == Key.PageDown || e.Key == Key.PageUp)
        {
            if (!pending && list.Items.Count > 0)
            {
                int step = (e.Key == Key.Down ? 1 : e.Key == Key.Up ? -1 : e.Key == Key.PageDown ? rows : -rows);
                list.SelectedIndex = Math.Max(0, Math.Min(list.Items.Count - 1, list.SelectedIndex + step));
                list.ScrollIntoView(list.SelectedItem);
            }

            input.Focus();
        }
        else if (ctrl && e.Key == Key.C && input.SelectionLength == 0)
            CopyPath();
        else
            return;
        e.Handled = true;
    }

    void CopyPath()
    {
        var item = list.SelectedItem as Entry;
        if (pending || item == null)
            return;
        try
        {
            Clipboard.SetText(item.Full);
            status.Text = "已复制完整路径";
        }
        catch (ExternalException)
        {
            status.Text = "剪贴板忙，请再试一次";
        }

        input.Focus();
    }

    void Launch(bool locate)
    {
        var item = list.SelectedItem as Entry;
        if (pending || item == null)
            return;
        string path = item.Full;
        if (path.Length < 3 || path[1] != ':' || path[2] != '\\' || path.IndexOf('"') >= 0)
        {
            status.Text = "请在原版中打开此项";
            return;
        }

        try
        {
            if (locate)
                Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "/select,\"" + path + "\"") { UseShellExecute = false });
            else
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true, ErrorDialog = false });
            Dismiss();
        }
        catch (Exception)
        {
            status.Text = "打开失败，请确认文件仍然存在";
            input.Focus();
        }
    }

    void Native()
    {
        if (startupPoll.IsEnabled) return;
        string engine = Engine.FindExecutable();
        if (engine == null)
        {
            Error("未找到 Everything，请先启动完整版再重试");
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(engine, Engine.Arguments(input.Text)) { UseShellExecute = true });
            Dismiss();
        }
        catch (Exception)
        {
            Error("无法启动原版，请检查 Everything 安装位置");
        }
    }

    [STAThread]
    public static int Main(string[] args)
    {
        bool background = args.Length > 0 && args[0] == "--background";
        bool quit = args.Length > 0 && args[0] == "--quit";
        bool own;
        using (var mutex = new Mutex(true, @"Local\EverythingGlass_v1", out own))
        {
            if (!own || quit)
            {
                var other = Index.FindWindow(null, title);
                if (other != IntPtr.Zero && !background)
                    PostMessage(other, quit ? 0x8035 : 0x8034, IntPtr.Zero, IntPtr.Zero);
                return 0;
            }

            try
            {
                var app = new Application
                {
                    ShutdownMode = ShutdownMode.OnExplicitShutdown
                };
                var g = new Glass();
                g.Setup();
                g.registered = RegisterHotKey(g.hwnd, 1, HotkeyModifiers, HotkeyKey);
                if (!g.registered)
                {
                    if (!background)
                        MessageBox.Show("Ctrl + Shift + F 已被其他程序占用。", title);
                    return 3;
                }

                if (!background)
                    g.Present();
                app.Run();
                return 0;
            }
            catch (Exception ex)
            {
                if (!background)
                    MessageBox.Show(ex.Message, title);
                return 4;
            }
        }
    }
}
