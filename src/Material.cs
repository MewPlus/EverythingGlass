using System;
using System.Runtime.InteropServices;
using System.Numerics;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;

partial class Glass
{
    [ComImport, Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface DesktopInterop
    {
        void CreateDesktopWindowTarget(IntPtr window, [MarshalAs(UnmanagedType.Bool)] bool top, out IntPtr result);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct QueueOptions
    {
        public int size, thread, apartment;
    }

    [DllImport("CoreMessaging.dll")]
    static extern int CreateDispatcherQueueController(QueueOptions options, out IntPtr controller);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr CreateWindowEx(int ex, string cls, string title, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr module, IntPtr p);
    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int height, uint flags);
    [DllImport("user32.dll")]
    static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr h, out Bounds rc);
    struct Bounds
    {
        public int left, top, right, bottom;
    }

    IntPtr backdrop;
    void Sync()
    {
        if (backdrop == IntPtr.Zero)
            return;
        if (!win.IsVisible || !glass)
        {
            ShowWindow(backdrop, 0);
            return;
        }

        Bounds b;
        GetWindowRect(hwnd, out b);
        SetWindowPos(backdrop, hwnd, b.left, b.top, b.right - b.left, b.bottom - b.top, 0x50);
    }

    IntPtr controller;
    Compositor compositor;
    DesktopWindowTarget target;
    ContainerVisual root;
    SpriteVisual surface;
    CompositionRoundedRectangleGeometry outline;
    SpriteVisual Layer(out CompositionRoundedRectangleGeometry rect)
    {
        rect = compositor.CreateRoundedRectangleGeometry();
        var layer = compositor.CreateSpriteVisual();
        layer.Brush = compositor.CreateHostBackdropBrush();
        layer.Clip = compositor.CreateGeometricClip(rect);
        root.Children.InsertAtTop(layer);
        return layer;
    }

    bool Material(bool clear)
    {
        if (root != null)
        {
            root.IsVisible = clear;
            return clear;
        }

        if (!clear)
            return false;
        try
        {
            backdrop = CreateWindowEx(0x082000A8, "STATIC", "", 0x80000000, 0, 0, 1, 1, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            int on = 1;
            if (backdrop == IntPtr.Zero || DwmSetWindowAttribute(backdrop, 17, ref on, 4) != 0)
                return false;
            win.IsVisibleChanged += delegate
            {
                Sync();
            };
            win.LocationChanged += delegate
            {
                Sync();
            };
            win.SizeChanged += delegate
            {
                win.Dispatcher.BeginInvoke(new Action(Sync));
            };
            if (controller == IntPtr.Zero)
                Marshal.ThrowExceptionForHR(CreateDispatcherQueueController(new QueueOptions { size = 12, thread = 2, apartment = 2 }, out controller));
            compositor = new Compositor();
            IntPtr ptr;
            ((DesktopInterop)(object)compositor).CreateDesktopWindowTarget(backdrop, true, out ptr);
            try
            {
                target = (DesktopWindowTarget)Marshal.GetObjectForIUnknown(ptr);
            }
            finally
            {
                Marshal.Release(ptr);
            }

            root = compositor.CreateContainerVisual();
            root.Opacity = .68f;
            surface = Layer(out outline);
            target.Root = root;
            Shape((int)(win.Width * source.CompositionTarget.TransformToDevice.M11), 0);
            return true;
        }
        catch (Exception)
        {
            // 合成器不可用时使用实色背景。
            root = null;
            return false;
        }
    }

    // 由同一个遮罩承载输入框和结果，留出阴影区域并对齐缩放后的边缘。
    void Shape(int width, int height)
    {
        if (root == null || width == 0 || height == 0) return;
        float scale = (float)source.CompositionTarget.TransformToDevice.M11;
        // 按 WPF 实际内容尺寸计算，底层向内收一个物理像素，防止非整数缩放时露出深边。
        float x = (float)Math.Round(22 * scale), y = (float)Math.Round(16 * scale);
        float w = Math.Min(width - 2 * x, (float)Math.Round((win.Width - 44) * scale)) - 2;
        float h = height - y - (float)Math.Round(28 * scale) - 2;
        if (w <= 0 || h <= 0) return;
        root.Size = new Vector2(width, height);
        surface.Offset = new Vector3(x + 1, y + 1, 0);
        outline.Size = surface.Size = new Vector2(w, h);
        float radius = h < 56 * scale ? h / 2 : 22 * scale - 1;
        outline.CornerRadius = new Vector2(radius, radius);
    }
}
