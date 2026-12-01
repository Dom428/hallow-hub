// Hallow Hub - developer snapshots: "HallowMixer.exe --snap <folder>" renders the windows to PNGs without showing them.
// Nothing is changed in this mode: no audio, devices, EQ file, settings, tray, hotkeys or local API.
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HallowHub
{
    public static class Snap
    {
        public static bool On;

        public static void Save(Window win, string path, double width, double height) { Save(win, path, width, height, null); }

        // v2.32.1: the same with pop-ups drawn on top (an open menu and its submenu). place gets the laid-out window content and
        // returns what to draw where; each element is drawn at its own desired size (pop-ups are never opened, so nothing shows on screen).
        public static void Save(Window win, string path, double width, double height, Func<UIElement, IList<Tuple<UIElement, Point>>> place)
        {
            var c = win.Content as UIElement; win.Content = null;
            var host = new System.Windows.Controls.Border { Background = win.Background, Child = c, Width = width };
            if (height > 0) host.Height = height;
            TextElement.SetForeground(host, win.Foreground); TextElement.SetFontFamily(host, win.FontFamily); TextElement.SetFontSize(host, win.FontSize);
            foreach (var k in win.Resources.Keys) host.Resources[k] = win.Resources[k];
            host.Measure(new Size(width, height > 0 ? height : double.PositiveInfinity));
            var sz = host.DesiredSize; if (height <= 0) host.Height = sz.Height;
            host.Arrange(new Rect(0, 0, width, host.Height)); host.UpdateLayout();
            var bmp = new RenderTargetBitmap((int)Math.Ceiling(width), (int)Math.Ceiling(host.Height), 96, 96, PixelFormats.Pbgra32);
            bmp.Render(host);
            BitmapSource shot = bmp;
            var over = place == null ? null : place(host);
            if (over != null && over.Count > 0)
            {
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                {
                    dc.DrawImage(bmp, new Rect(0, 0, bmp.PixelWidth, bmp.PixelHeight));
                    foreach (var o in over)
                    {
                        var el = o.Item1; el.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                        el.Arrange(new Rect(el.DesiredSize)); el.UpdateLayout();
                        var eb = new RenderTargetBitmap(Math.Max(1, (int)Math.Ceiling(el.DesiredSize.Width)), Math.Max(1, (int)Math.Ceiling(el.DesiredSize.Height)), 96, 96, PixelFormats.Pbgra32);
                        eb.Render(el);
                        dc.DrawImage(eb, new Rect(Math.Round(o.Item2.X), Math.Round(o.Item2.Y), eb.PixelWidth, eb.PixelHeight));
                    }
                }
                var all = new RenderTargetBitmap(bmp.PixelWidth, bmp.PixelHeight, 96, 96, PixelFormats.Pbgra32); all.Render(dv); shot = all;
            }
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(shot));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var f = File.Create(path)) enc.Save(f);
            host.Child = null; win.Content = c;
        }
    }
}
