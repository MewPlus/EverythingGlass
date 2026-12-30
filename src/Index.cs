using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Globalization;

public class Entry
{
    public string Name { get; set; }
    public string Dir { get; set; }

    public bool Folder;
    public string When { get; set; }

    public string Full
    {
        get
        {
            return Dir.Length == 0 ? Name : Dir.TrimEnd('\\') + "\\" + Name;
        }
    }

    // 长目录保留盘符和最后两层，悬停及复制仍使用完整路径。
    public string Location
    {
        get
        {
            var parts = Dir.TrimEnd('\\').Split('\\');
            if (Dir.Length > 36 && parts.Length > 3)
                return parts[0] + "  ›  …  ›  " + parts[parts.Length - 2] + "  ›  " + parts[parts.Length - 1];
            return string.Join("  ›  ", parts);
        }
    }

    public override string ToString()
    {
        return Full;
    }

    public ImageSource Icon
    {
        get
        {
            return ShellIcons.Get(Name, Folder);
        }
    }
}

static class ShellIcons
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Info
    {
        public IntPtr icon;
        public int index, attrs;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string title;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string type;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr SHGetFileInfo(string path, uint attrs, out Info info, int size, uint flags);
    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr h);
    static Dictionary<string, ImageSource> cache = new Dictionary<string, ImageSource>();
    public static ImageSource Get(string name, bool folder)
    {
        int pos = name.LastIndexOf('.');
        string ext = folder ? "folder" : (pos < 0 || name.Length - pos > 16 ? "" : name.Substring(pos).ToLowerInvariant());
        ImageSource image;
        if (cache.TryGetValue(ext, out image))
            return image;
        if (cache.Count >= 256) cache.Clear();
        image = DocumentIcons.Create(ext);
        if (image != null) return cache[ext] = image;

        // 只按文件类型取系统图标，不读取文件内容或网络路径。
        Info info;
        SHGetFileInfo(folder ? "folder" : "file" + ext, folder ? 16u : 128u, out info, Marshal.SizeOf(typeof(Info)), 0x110);
        if (info.icon == IntPtr.Zero)
            return null;
        try
        {
            image = Imaging.CreateBitmapSourceFromHIcon(info.icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            image.Freeze();
            cache[ext] = image;
            return image;
        }
        finally
        {
            DestroyIcon(info.icon);
        }
    }
}

static class Index
{
    [StructLayout(LayoutKind.Sequential)]
    public struct Copy
    {
        public IntPtr id;
        public int size;
        public IntPtr data;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr FindWindow(string name, string title);
    [DllImport("user32.dll", SetLastError = true)]
    static extern IntPtr SendMessageTimeout(IntPtr h, int m, IntPtr w, ref Copy c, int flags, int ms, out IntPtr res);
    public const int Limit = 150;
    // Everything IPC 2，UTF-16，按修改时间从新到旧。窗口句柄在协议中占 32 位。
    public static bool Search(IntPtr server, IntPtr hwnd, int serial, string query)
    {
        byte[] data;
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(unchecked((uint)hwnd.ToInt64()));
            writer.Write(serial);
            writer.Write(query.Contains("\\") ? 4 : 0);
            writer.Write(0);
            writer.Write(Limit);
            writer.Write(0x43);
            writer.Write(14);
            writer.Write(Encoding.Unicode.GetBytes(query + "\0"));
            data = stream.ToArray();
        }

        var c = new Copy
        {
            id = (IntPtr)18,
            size = data.Length,
            data = Marshal.AllocHGlobal(data.Length)
        };
        try
        {
            Marshal.Copy(data, 0, c.data, data.Length);
            IntPtr ok;
            return SendMessageTimeout(server, 74, hwnd, ref c, 2, 400, out ok) != IntPtr.Zero && ok != IntPtr.Zero;
        }
        finally
        {
            Marshal.FreeHGlobal(c.data);
        }
    }

    static string ReadText(BinaryReader r)
    {
        int n = r.ReadInt32();
        if (n < 0 || n > 65535)
            throw new InvalidDataException();
        byte[] bytes = r.ReadBytes(n * 2);
        if (bytes.Length != n * 2 || r.ReadUInt16() != 0)
            throw new InvalidDataException();
        return Encoding.Unicode.GetString(bytes);
    }

    public static List<Entry> Read(Copy c, out int count)
    {
        if (c.size < 20 || c.size > 22000000 || c.data == IntPtr.Zero)
            throw new InvalidDataException();
        byte[] b = new byte[c.size];
        Marshal.Copy(c.data, b, 0, b.Length);
        var rows = new List<Entry>();
        using (var r = new BinaryReader(new MemoryStream(b)))
        {
            count = r.ReadInt32();
            int n = r.ReadInt32();
            r.ReadInt32();
            int fields = r.ReadInt32();
            r.ReadInt32();
            if (n < 0 || n > Limit || n > count || fields != 0x43)
                throw new InvalidDataException();
            for (int i = 0; i < n; i++)
            {
                r.BaseStream.Position = 20 + i * 8;
                int f = r.ReadInt32(), offset = r.ReadInt32();
                if (offset < 20 + 8 * n || offset >= b.Length)
                    throw new InvalidDataException();
                r.BaseStream.Position = offset;
                var item = new Entry
                {
                    Folder = (f & 1) != 0,
                    Name = ReadText(r),
                    Dir = ReadText(r)
                };
                long t = r.ReadInt64();
                if (t > 0 && t < 2650467743999999999L)
                {
                    DateTime d = DateTime.FromFileTime(t);
                    item.When = d.Date == DateTime.Today ? "今天  " + d.ToString("HH:mm") : d.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
                }

                rows.Add(item);
            }
        }

        return rows;
    }
}
