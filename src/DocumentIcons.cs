using System.Windows;
using System.Windows.Media;

// 常用文件类型使用与浮窗一起缩放的矢量图。未覆盖的类型交给系统。
static class DocumentIcons
{
    static SolidColorBrush Ink(string value)
    {
        return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#" + value));
    }

    static LinearGradientBrush Tint(string top, string bottom)
    {
        return new LinearGradientBrush(Ink(top).Color, Ink(bottom).Color, 90);
    }

    static void DrawFolder(DrawingContext c)
    {
        c.DrawGeometry(Tint("64C7FF", "1378DA"), new Pen(Ink("400268D9"), .55),
            Geometry.Parse("M1,8 Q1,5 4,5 H11 C13,5 13,8 16,8 H28 Q31,8 31,11 V24 Q31,27 28,27 H4 Q1,27 1,24 Z"));
        c.DrawRoundedRectangle(Ink("328CE5"), null, new Rect(1, 9, 30, 15), 2, 2);
        c.DrawRoundedRectangle(Ink("F6FCFF"), null, new Rect(2.5, 10.2, 27, 14), 1.3, 1.3);
        c.DrawRoundedRectangle(Tint("88E1FF", "299EF9"), new Pen(Ink("602788D2"), .45),
            new Rect(.8, 11.6, 30.4, 15.8), 3, 3);
        c.DrawLine(new Pen(Ink("AAFFFFFF"), .7), new Point(3, 12), new Point(29, 12));
    }

    static void DrawDocument(DrawingContext c, string label, string top, string bottom)
    {
        c.DrawGeometry(Tint("FFFFFF", "E9EEF5"), new Pen(Ink("8099A5B3"), .65),
            Geometry.Parse("M8,1.5 H20 L27,8.5 V28 Q27,30.5 24.5,30.5 H8 Q5.5,30.5 5.5,28 V4 Q5.5,1.5 8,1.5Z"));
        c.DrawGeometry(Tint("B9C7D9", "D7E1EF"), null,
            Geometry.Parse("M20,1.5 V6.5 Q20,8.5 22,8.5 H27 Z"));
        var lines = new Pen(Ink("BBC5D0"), 1);
        c.DrawLine(lines, new Point(9, 8), new Point(16, 8));
        c.DrawLine(lines, new Point(9, 11), new Point(23, 11));
        c.DrawLine(lines, new Point(9, 14), new Point(20, 14));
        c.DrawRoundedRectangle(Tint(top, bottom), null, new Rect(2, 16.5, 23, 10.5), 2.3, 2.3);
        var text = new FormattedText(label, System.Globalization.CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal,
                FontWeights.Bold, FontStretches.Normal), 7.8, Brushes.White, 1.0);
        c.DrawText(text, new Point(13.5 - text.Width / 2, 21.5 - text.Height / 2));
    }

    public static ImageSource Create(string ext)
    {
        var group = new DrawingGroup();
        using (var c = group.Open())
        {
            c.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 32, 32));
            switch (ext)
            {
                case "folder": DrawFolder(c); break;
                case ".doc": case ".docx": DrawDocument(c, "DOC", "3C9BFF", "1B61DE"); break;
                case ".xls": case ".xlsx": DrawDocument(c, "XLS", "24BF81", "068258"); break;
                case ".ppt": case ".pptx": DrawDocument(c, "PPT", "FF9F4C", "E55A20"); break;
                case ".pdf": DrawDocument(c, "PDF", "FF635D", "DD303E"); break;
                default: return null;
            }
        }
        var image = new DrawingImage(group);
        image.Freeze();
        return image;
    }
}
