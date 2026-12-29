using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Threading;

partial class Glass
{
    // 仅在用户唤起浮窗时启动。登录时 --background 只注册热键。
    readonly DispatcherTimer startupPoll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(160) };
    readonly Stopwatch startupAge = new Stopwatch();
    Task<string> launch;
    bool triedStartup;
    string startupError;
    Func<IntPtr> findEngine = Engine.Window;
    Func<IntPtr, bool> indexReady = Engine.IsReady;
    Func<string> startEngine = Engine.StartBackground;

    void OnOpen()
    {
        if (startupAge.Elapsed.TotalSeconds >= 30)
        {
            startupAge.Reset();
            launch = null;
        }
        triedStartup = false;
        startupError = null;
        CheckEngine();
    }

    void CheckEngine()
    {
        IntPtr window = findEngine();
        if (window != IntPtr.Zero && indexReady(window))
        {
            startupPoll.Stop();
            startupAge.Reset();
            launch = null;
            startupError = null;
            if (input.Text.Trim().Length == 0)
            {
                pending = false;
                Display("Body", false);
            }
            else
            {
                debounce.Stop();
                Search();
            }
            return;
        }

        if (!startupAge.IsRunning) startupAge.Start();
        if (window == IntPtr.Zero && launch == null && !triedStartup)
        {
            triedStartup = true;
            launch = Task.Run(startEngine);
        }

        if (window == IntPtr.Zero && launch != null && launch.IsCompleted)
        {
            string message = launch.IsFaulted || launch.IsCanceled ? "Everything 启动失败" : launch.Result;
            if (message != null)
            {
                StartupFailed(message);
                return;
            }
        }
        if (startupAge.Elapsed.TotalSeconds >= 30)
        {
            StartupFailed("等待 Everything 超时，请检查授权或重新唤起");
            return;
        }

        if (!startupPoll.IsEnabled)
        {
            list.ItemsSource = null;
            Display("Body", true);
            Display("Footer", false);
            startupPoll.Start();
        }
        status.Text = window == IntPtr.Zero ? "正在启动 Everything…" : "正在加载索引…";
    }

    void StartupFailed(string message)
    {
        startupPoll.Stop();
        startupAge.Reset();
        launch = null;
        startupError = message;
        Error(message);
    }

    void OnHide()
    {
        startupPoll.Stop();
        // 快速收起再唤起时复用同一次启动，不重复请求管理员权限。
        if (launch != null && launch.IsCompleted &&
            (launch.IsFaulted || launch.IsCanceled || launch.Result != null))
        {
            startupAge.Reset();
            launch = null;
        }
    }
}
