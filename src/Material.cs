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
    SpriteVisual topBar, lowerPanel;
    CompositionRoundedRectangleGeometry topClip, panelClip;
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
            root.Opacity = .72f;
            topBar = Layer(out topClip);
            lowerPanel = Layer(out panelClip);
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

    // 桌面背景分两层裁切，输入框与结果面板之间保留透明间隙。
    void Shape(int width, int height)
    {
        if (root == null || width == 0)
            return;
        float scale = (float)source.CompositionTarget.TransformToDevice.M11;
        float cap = (float)Math.Round(54 * scale), y = (float)Math.Round(61 * scale);
        root.Size = new Vector2(width, Math.Max(cap, height));
        topClip.Size = topBar.Size = new Vector2(width, cap);
        topClip.CornerRadius = new Vector2(cap / 2, cap / 2);
        lowerPanel.IsVisible = height > y;
        if (height > y)
        {
            lowerPanel.Offset = new Vector3(0, y, 0);
            panelClip.Size = lowerPanel.Size = new Vector2(width, height - y);
            panelClip.CornerRadius = new Vector2(19 * scale, 19 * scale);
        }
    }
}
