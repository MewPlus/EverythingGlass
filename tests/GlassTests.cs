using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Text;

class GlassTests
{
    public static void Check(bool ok, string test)
    {
        if (!ok)
            throw new Exception(test);
        Console.WriteLine("PASS  " + test);
    }

    static void Packet()
    {
        // 构造一条 UTF-16 文件记录，覆盖长度字段、偏移量和截断数据。
        const string name = "报告 1.pdf", dir = @"C:\示例";
        byte[] data;
        using (var ms = new MemoryStream())
        using (var writer = new BinaryWriter(ms))
        {
            foreach (int v in new[]
            {
                3,
                1,
                0,
                0x43,
                14,
                0,
                28
            }

            )
                writer.Write(v);
            foreach (string s in new[]
            {
                name,
                dir
            }

            )
            {
                writer.Write(s.Length);
                writer.Write(Encoding.Unicode.GetBytes(s + "\0"));
            }

            writer.Write(0L);
            data = ms.ToArray();
        }

        var c = new Index.Copy
        {
            size = data.Length,
            data = Marshal.AllocHGlobal(data.Length)
        };
        try
        {
            Marshal.Copy(data, 0, c.data, data.Length);
            int count;
            var items = Index.Read(c, out count);
            Check(count == 3 && items.Count == 1 && items[0].Full == Path.Combine(dir, name), "IPC Unicode result");
            c.size--;
            bool rejected = false;
            try
            {
                Index.Read(c, out count);
            }
            catch (IOException)
            {
                rejected = true;
            }
            catch (InvalidDataException)
            {
                rejected = true;
            }

            Check(rejected, "Reject truncated packet");
            c.size++;
            Marshal.WriteInt32(c.data, 24, int.MaxValue);
            rejected = false;
            try
            {
                Index.Read(c, out count);
            }
            catch (InvalidDataException)
            {
                rejected = true;
            }

            Check(rejected, "Reject invalid offset");
        }
        finally
        {
            Marshal.FreeHGlobal(c.data);
        }
    }

    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            Packet();
            Check(Engine.Arguments("  \"one two\"  ") == "-n -s \"\"\"\"one two\"\"\"\"", "Quoted search text");
            var app = new Application
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown
            };
            new Glass().Smoke(args.Length == 1 && args[0] == "--live", args.Length == 1 && args[0] == "--cold");
            app.Shutdown();
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }
}

partial class Glass
{
    void StartupTests()
    {
        int starts = 0;
        findEngine = () => IntPtr.Zero;
        startEngine = () => { System.Threading.Interlocked.Increment(ref starts); return null; };
        indexReady = window => window != IntPtr.Zero;
        OnOpen();
        GlassTests.Check(launch != null && launch.Wait(2000) && starts == 1 && input.Text == "", "Launch on open before typing");
        input.Text = "first";
        input.Text = "last";
        CheckEngine();
        GlassTests.Check(pending && !debounce.IsEnabled && !timeout.IsEnabled, "Hold latest query while starting");
        OnHide();
        input.Clear();
        OnOpen();
        GlassTests.Check(starts == 1 && startupPoll.IsEnabled, "Coalesce repeated opens");
        findEngine = () => (IntPtr)1;
        indexReady = window => false;
        CheckEngine();
        GlassTests.Check(startupPoll.IsEnabled && starts == 1, "Wait for existing database");
        indexReady = window => true;
        CheckEngine();
        OnOpen();
        GlassTests.Check(!startupPoll.IsEnabled && launch == null && starts == 1, "Reuse ready instance");
        findEngine = () => IntPtr.Zero;
        startEngine = () => "模拟启动失败";
        OnOpen();
        if (launch != null) { launch.Wait(2000); CheckEngine(); }
        GlassTests.Check(startupError == "模拟启动失败" && !startupPoll.IsEnabled, "End polling after launch error");
        OnHide();
        startEngine = Engine.StartBackground;
        indexReady = Engine.IsReady;
        findEngine = Engine.Window;
        startupError = null;
        triedStartup = false;
        GlassTests.Check(Engine.LocalPath(@"\\server\share\Everything.exe") == null &&
            Engine.LocalPath(@"C:\Other.exe") == null, "Reject UNC and unexpected executable names");
    }

    void CheckAppearance()
    {
        var surfacePanel = Find<System.Windows.Controls.Grid>("Surface");
        var rim = Find<System.Windows.Controls.Border>("Rim");
        var sample = new Entry { Name = "报告.docx", Dir = @"D:\Documents\Projects\Research\2026\设计\样例" };
        var folder = new Entry { Name = "设计", Dir = @"D:\文档", Folder = true };
        GlassTests.Check(sample.Location.EndsWith("设计  ›  样例") &&
            sample.Full == Path.Combine(sample.Dir, sample.Name), "Condensed path preserves original full path");
        GlassTests.Check(folder.Icon != null && sample.Icon != null && sample.Icon.IsFrozen,
            "Vector folder and document icons");
        foreach (int theme in new[] { 1, 2 })
        {
            mode = theme;
            Theme();
            surfacePanel.Measure(new Size(win.Width, 900));
            GlassTests.Check(Math.Abs(surfacePanel.DesiredSize.Height - 98) <= 2 &&
                rim.CornerRadius.TopLeft == 27, "Compact capsule, theme " + theme);
            input.Text = "报告";
            debounce.Stop();
            pending = false;
            ShowRows(new System.Collections.Generic.List<Entry> { sample, folder }, 2);
            surfacePanel.Measure(new Size(win.Width, 900));
            GlassTests.Check(rim.CornerRadius.TopLeft == 22 && list.SelectedIndex == 0 &&
                Find<FrameworkElement>("Footer").Visibility == Visibility.Visible &&
                Find<FrameworkElement>("Clear").Visibility == Visibility.Visible &&
                Find<FrameworkElement>("Confirm").Visibility == Visibility.Collapsed,
                "Expanded panel and selected item, theme " + theme);
            ShowRows(new System.Collections.Generic.List<Entry>(), 0);
            GlassTests.Check(Find<FrameworkElement>("Footer").Visibility == Visibility.Collapsed,
                "Hide unavailable actions on no results");
            input.Clear();
            GlassTests.Check(Find<FrameworkElement>("Panel").Visibility == Visibility.Collapsed &&
                Find<FrameworkElement>("Confirm").Visibility == Visibility.Visible, "Clear to compact view");
        }
    }

    public void Smoke(bool live, bool cold)
    {
        Setup();
        GlassTests.Check(!win.IsVisible && input != null && list != null, "Load embedded XAML without showing the window");
        foreach (int value in new[]
        {
            1,
            2,
            0
        }

        )
        {
            mode = value;
            Theme();
        }

        GlassTests.Check(win.Resources.Contains("Base"), "Light, dark and system themes");
        CheckAppearance();
        StartupTests();
        if (!live && !cold)
            return;
        if (cold)
        {
            GlassTests.Check(Engine.Window() == IntPtr.Zero, "Cold start requires a stopped default instance");
            OnOpen();
            GlassTests.Check(launch != null && input.Text.Length == 0, "Real startup requested before typing");
        }
        string engine = Engine.FindExecutable();
        GlassTests.Check(engine != null && File.Exists(engine), "Locate Everything");
        // 只在用户指定实时测试时向现有索引发送查询，不注册热键，不打开文件。
        var frame = new DispatcherFrame();
        var poll = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(40)
        };
        int ticks = 0;
        poll.Tick += delegate
        {
            if (!pending || ++ticks > (cold ? 930 : 160))
                frame.Continue = false;
        };
        input.Text = "exact:everything.exe";
        input.Text = "\"" + engine + "\"";
        poll.Start();
        Dispatcher.PushFrame(frame);
        poll.Stop();
        bool match = false;
        foreach (Entry item in list.Items)
        {
            if (string.Equals(item.Full, engine, StringComparison.OrdinalIgnoreCase))
                match = true;
        }

        if (!match) Console.Error.WriteLine(status.Text);
        GlassTests.Check(!pending && match, "Find the live Everything executable through IPC");
        GlassTests.Check(Engine.IsReady(Engine.Window()), "Index ready signal");
    }
}
