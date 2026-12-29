using System;
using System.IO;
using System.Diagnostics;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Text;

// 优先定位提供 IPC 的实例，兼容没有注册安装路径的便携版。
static class Engine
{
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    [DllImport("kernel32.dll")]
    static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder path, ref int length);
    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(IntPtr handle);
    public static IntPtr Window()
    {
        return Index.FindWindow("EVERYTHING_TASKBAR_NOTIFICATION", null);
    }

    [DllImport("user32.dll")]
    static extern IntPtr SendMessageTimeout(IntPtr window, uint msg, IntPtr w, IntPtr l, uint flags, uint ms, out IntPtr result);

    public static bool IsReady(IntPtr window)
    {
        // Everything 的通知窗口可能早于索引就绪。使用有超时的 IPC_IS_DB_LOADED 查询。
        IntPtr result;
        return window != IntPtr.Zero &&
            SendMessageTimeout(window, 0x400, (IntPtr)401, IntPtr.Zero, 2, 65, out result) != IntPtr.Zero &&
            result != IntPtr.Zero;
    }

    public static string FindExecutable()
    {
        var window = Window();
        uint pid;
        if (window != IntPtr.Zero && GetWindowThreadProcessId(window, out pid) != 0)
        {
            const uint QueryLimitedInformation = 0x1000;
            var process = OpenProcess(QueryLimitedInformation, false, pid);
            if (process != IntPtr.Zero)
            {
                try
                {
                    int length = 32768;
                    var path = new StringBuilder(length);
                    if (QueryFullProcessImageName(process, 0, path, ref length))
                    {
                        var full = path.ToString();
                        if (string.Equals(Path.GetFileName(full), "Everything.exe", StringComparison.OrdinalIgnoreCase) && File.Exists(full))
                            return full;
                    }
                }
                finally
                {
                    CloseHandle(process);
                }
            }
        }

        return StartupPath();
    }

    // 只接受本地盘符下的 Everything.exe，绝不执行启动项中附带的命令或参数。
    internal static string LocalPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        path = path.Trim().Trim('"');
        if (path.Length < 4 || !char.IsLetter(path[0]) || path[1] != ':' || path[2] != '\\'
            || path.IndexOf('"') >= 0 || !path.EndsWith(@"\Everything.exe", StringComparison.OrdinalIgnoreCase))
            return null;
        return File.Exists(path) ? path : null;
    }

    public static string StartupPath()
    {
        string config = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "everything-path.txt");
        if (File.Exists(config))
        {
            try { return LocalPath(File.ReadAllText(config)); }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        // 系统级 Everything 启动项也可能指向便携版。
        try
        {
            const string run = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
            string value = Registry.GetValue(run, "Everything", null) as string;
            if (value != null)
            {
                value = value.Trim();
                const string suffix = " -startup";
                if (value.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    value = value.Substring(0, value.Length - suffix.Length);
                string file = LocalPath(value);
                if (file != null) return file;
            }
        }
        catch (System.Security.SecurityException) { }
        catch (UnauthorizedAccessException) { }
        catch (IOException) { }

        foreach (var dir in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 })
        {
            var root = Environment.GetFolderPath(dir);
            if (string.IsNullOrEmpty(root))
                continue;
            var file = Path.Combine(root, "Everything", "Everything.exe");
            if (File.Exists(file))
                return file;
        }

        return null;
    }

    public static string StartBackground()
    {
        string file = StartupPath();
        if (file == null) return "未找到 Everything，请检查安装位置或 everything-path.txt";
        // 查找路径期间可能已有其他进程启动了 Everything。
        if (Window() != IntPtr.Zero) return null;
        try
        {
            using (Process.Start(new ProcessStartInfo(file, "-startup")
            {
                WorkingDirectory = Path.GetDirectoryName(file),
                UseShellExecute = true
            })) { }
            return null;
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            return ex.NativeErrorCode == 1223 ? "已取消启动 Everything" : "启动失败，请检查 Everything 的运行权限";
        }
        catch (InvalidOperationException) { return "Everything 启动失败"; }
    }

    public static string Arguments(string input)
    {
        // 按 Everything 的命令行规则，用三个引号表示搜索表达式中的一个引号。
        return "-n -s \"" + input.Trim().Replace("\"", "\"\"\"") + "\"";
    }
}
