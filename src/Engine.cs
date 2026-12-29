using System;
using System.IO;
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
    public static string FindExecutable()
    {
        var window = Index.FindWindow("EVERYTHING_TASKBAR_NOTIFICATION", null);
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

        foreach (var dir in new[]
        {
            Environment.SpecialFolder.ProgramFiles,
            Environment.SpecialFolder.ProgramFilesX86
        }

        )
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

    public static string Arguments(string input)
    {
        // 按 Everything 的命令行规则，用三个引号表示搜索表达式中的一个引号。
        return "-n -s \"" + input.Trim().Replace("\"", "\"\"\"") + "\"";
    }
}
