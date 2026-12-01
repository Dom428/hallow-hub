// Hallow Hub v2.33 - pictures for Microsoft Store / Xbox app games. Their packages carry their own art: the tiles and splash named in
// MicrosoftGame.config (ShellVisuals) or AppxManifest.xml (VisualElements), each in several sizes (Logo.scale-200.png,
// Logo.targetsize-256.png ...). Hub reads the largest one it is allowed to read - from the game's folder (XboxGames\<game>\Content), or
// the package's installed location Windows lists for this account - and draws a cover and a banner from it in Hub's style. Packages
// are only ever read, never changed. When nothing is readable (WindowsApps is often locked), the cover is the name on the tile colour.
// Your own "Cover picture..." (Game settings > Look) always wins.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml.Linq;
using Microsoft.Win32;

namespace HallowHub
{
    public static class StoreArt
    {
        // the attributes that name a picture, best first (a bigger square tile beats a smaller one only by its real size, below)
        static readonly string[] SquareKeys = { "Square480x480Logo", "Square310x310Logo", "Square150x150Logo", "StoreLogo", "Logo", "Square71x71Logo", "Square44x44Logo" };
        static readonly string[] WideKeys = { "Wide310x150Logo", "SplashScreenImage", "Image" };

        // package family prefix ("Microsoft.4297127D64EC6") -> the package folders Windows lists for this account (tests: made-up folders)
        public static Func<string, List<string>> PackageFolders = RealPackageFolders;
        static List<string> RealPackageFolders(string idName)
        {
            var list = new List<string>(); if (TestLibrary.On || string.IsNullOrEmpty(idName)) return list;
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages"))
                {
                    if (k == null) return list;
                    foreach (var name in k.GetSubKeyNames().Where(n => n.StartsWith(idName + "_", StringComparison.OrdinalIgnoreCase)))
                        using (var p = k.OpenSubKey(name)) { var root = p == null ? null : p.GetValue("PackageRootFolder") as string; if (!string.IsNullOrEmpty(root)) list.Add(root); }
                }
            }
            catch { }
            return list;
        }

        // fills g.StoreLogo / StoreWide / StoreBg from the first folder that has readable art
        public static void Find(Game g, string idName, params string[] folders)
        {
            var all = folders.Where(f => !string.IsNullOrEmpty(f)).Concat(PackageFolders(idName)).Distinct(StringComparer.OrdinalIgnoreCase);
            foreach (var f in all)
            {
                var a = Read(f); if (a == null || (a[0] == null && a[1] == null)) continue;
                g.StoreLogo = a[0]; g.StoreWide = a[1]; g.StoreBg = a[2]; return;
            }
        }

        // one package folder -> { largest square picture, largest wide picture, tile colour } (null when nothing is readable)
        public static string[] Read(string folder)
        {
            try
            {
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return null;
                var attrs = new List<Tuple<string, string>>();   // attribute name, relative path
                string bg = null;
                foreach (var file in new[] { "MicrosoftGame.config", "AppxManifest.xml" })
                {
                    var p = Path.Combine(folder, file); if (!File.Exists(p)) continue;
                    XDocument x; try { x = XDocument.Load(p); } catch { continue; }
                    foreach (var el in x.Descendants())
                    {
                        var local = el.Name.LocalName;
                        if (local == "Logo" && !el.HasElements && !string.IsNullOrWhiteSpace(el.Value)) attrs.Add(Tuple.Create("Logo", el.Value.Trim()));   // <Properties><Logo>
                        foreach (var at in el.Attributes())
                        {
                            var n = at.Name.LocalName;
                            if (n == "BackgroundColor" && bg == null) bg = at.Value;
                            else if (SquareKeys.Contains(n) || WideKeys.Contains(n) && (n != "Image" || local == "SplashScreen")) attrs.Add(Tuple.Create(n, at.Value));
                        }
                    }
                }
                if (attrs.Count == 0) return null;
                Func<IEnumerable<string>, string> best = keys => attrs.Where(a => keys.Contains(a.Item1)).SelectMany(a => Variants(folder, a.Item2))
                    .Select(f => Tuple.Create(f, Area(f))).Where(t => t.Item2 > 0).OrderByDescending(t => t.Item2).Select(t => t.Item1).FirstOrDefault();
                var sq = best(SquareKeys); var wide = best(WideKeys);
                if (sq == null && wide == null) return null;
                return new[] { sq, wide, Colour(bg) };
            }
            catch { return null; }   // a locked WindowsApps folder: try the next place
        }
        // "Assets\Logo.png" -> Assets\Logo.png, Assets\Logo.scale-200.png, Assets\Logo.targetsize-256_altform-unplated.png, Assets\scale-200\Logo.png
        // (high-contrast versions are left out)
        public static List<string> Variants(string folder, string rel)
        {
            var list = new List<string>();
            try
            {
                rel = rel.Replace('/', '\\').TrimStart('\\'); if (rel.Contains("..")) return list;   // stays inside the package
                var full = Path.Combine(folder, rel); var dir = Path.GetDirectoryName(full); var stem = Path.GetFileNameWithoutExtension(full); var ext = Path.GetExtension(full);
                if (!Directory.Exists(dir)) return list;
                if (File.Exists(full)) list.Add(full);
                list.AddRange(Directory.GetFiles(dir, stem + ".*" + ext));
                foreach (var sub in Directory.GetDirectories(dir)) { var f = Path.Combine(sub, stem + ext); if (File.Exists(f)) list.Add(f); }
            }
            catch { }
            return list.Distinct(StringComparer.OrdinalIgnoreCase).Where(f => f.IndexOf("contrast-", StringComparison.OrdinalIgnoreCase) < 0).ToList();
        }
        // the picture's size in pixels, read from its header (PNG) - other formats count by file size
        public static long Area(string f)
        {
            try
            {
                using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    var h = new byte[24]; if (s.Read(h, 0, 24) < 24) return 0;
                    if (h[0] == 0x89 && h[1] == 'P' && h[2] == 'N' && h[3] == 'G')
                    {
                        long w = (h[16] << 24) | (h[17] << 16) | (h[18] << 8) | h[19], ht = (h[20] << 24) | (h[21] << 16) | (h[22] << 8) | h[23];
                        return w * ht;
                    }
                    return s.Length / 4;   // a JPEG: roughly by size
                }
            }
            catch { return 0; }
        }
        static string Colour(string v)
        {
            if (string.IsNullOrEmpty(v) || v.Equals("transparent", StringComparison.OrdinalIgnoreCase)) return null;
            try { var c = (Color)ColorConverter.ConvertFromString(v); return c.A < 200 ? null : "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); } catch { return null; }
        }

        // ---- the cover and banner Hub draws (once, kept in Hub's own folder next to the Steam details)
        public static string Folder { get { return Path.Combine(Path.GetDirectoryName(SteamMeta.Dir), "storeart"); } }
        public static string Cover(Game g) { return Draw(g, 600, 900, "cover"); }
        public static string Banner(Game g) { return Draw(g, 920, 430, "banner"); }
        public static string Hero(Game g) { return Draw(g, 1920, 620, "hero"); }   // the game page's big banner, sharp at full width
        static string Draw(Game g, int w, int h, string kind)
        {
            try
            {
                var name = g.Name ?? "";   // your own name for it, when you gave one
                var key = kind + "|" + name + "|" + g.StoreLogo + "|" + g.StoreWide + "|" + g.StoreBg + "|" + Stamp(g.StoreLogo) + "|" + Stamp(g.StoreWide) + "|1";
                var safe = new string((g.Id ?? "game").Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());
                Directory.CreateDirectory(Folder);
                var path = Path.Combine(Folder, safe + "-" + kind + "-" + Hash(key) + ".png");
                if (File.Exists(path)) return path;
                var logo = Load(g.StoreLogo); var wide = Load(g.StoreWide);
                var bg = g.StoreBg != null ? (Color)ColorConverter.ConvertFromString(g.StoreBg) : logo != null ? Average(logo) : Color.FromRgb(0x1E, 0x4A, 0x2C);   // no colour: the logo's own, else Xbox green
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                {
                    dc.DrawRectangle(new LinearGradientBrush(Mix(bg, Colors.Black, 0.12), Mix(bg, Colors.Black, 0.72), 90), null, new Rect(0, 0, w, h));
                    var glow = new RadialGradientBrush(Color.FromArgb(110, 255, 255, 255), Color.FromArgb(0, 255, 255, 255));
                    var face = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
                    if (kind == "cover")
                    {
                        double y = h * 0.40;
                        var art = logo ?? wide;
                        if (art != null)
                        {
                            dc.DrawEllipse(glow, null, new Point(w / 2.0, y), w * 0.55, w * 0.55);
                            var fit = Fit(art, w * 0.62, h * 0.40); dc.DrawImage(art, new Rect((w - fit.Width) / 2, y - fit.Height / 2, fit.Width, fit.Height));
                        }
                        var ft = Text(name, face, art != null ? 46 : 64, w * 0.84);
                        dc.DrawText(ft, new Point(w * 0.08, art != null ? h * 0.70 : (h - ft.Height) / 2));
                    }
                    else if (kind == "hero")   // the game page's banner: the art on the right, the left free for Hub's title
                    {
                        var art = wide ?? logo;
                        if (art != null)
                        {
                            dc.DrawEllipse(glow, null, new Point(w * 0.70, h * 0.42), w * 0.26, h * 0.75);
                            var fit = Fit(art, w * 0.36, h * 0.56); dc.DrawImage(art, new Rect(w * 0.70 - fit.Width / 2, h * 0.42 - fit.Height / 2, fit.Width, fit.Height));
                        }
                    }
                    else
                    {
                        if (wide != null)
                        {
                            dc.DrawEllipse(glow, null, new Point(w / 2.0, h / 2.0), w * 0.45, h * 0.8);
                            var fit = Fit(wide, w * 0.78, h * 0.78); dc.DrawImage(wide, new Rect((w - fit.Width) / 2, (h - fit.Height) / 2, fit.Width, fit.Height));
                        }
                        else
                        {
                            double x = w * 0.08;
                            if (logo != null)
                            {
                                dc.DrawEllipse(glow, null, new Point(w * 0.22, h / 2.0), h * 0.55, h * 0.55);
                                var fit = Fit(logo, h * 0.62, h * 0.62); dc.DrawImage(logo, new Rect(w * 0.22 - fit.Width / 2, (h - fit.Height) / 2, fit.Width, fit.Height)); x = w * 0.40;
                            }
                            var ft = Text(name, face, 44, w - x - w * 0.06); ft.TextAlignment = TextAlignment.Left;
                            dc.DrawText(ft, new Point(x, (h - ft.Height) / 2));
                        }
                    }
                }
                var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); bmp.Render(dv);
                var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bmp));
                using (var f = File.Create(path)) enc.Save(f);
                return path;
            }
            catch { return null; }
        }
        static FormattedText Text(string s, Typeface face, double size, double width)
        {
            return new FormattedText(s, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, size, Brushes.White, 1.0) { MaxTextWidth = width, TextAlignment = TextAlignment.Center, MaxLineCount = 3, Trimming = TextTrimming.CharacterEllipsis };
        }
        static Size Fit(BitmapSource b, double mw, double mh)
        {
            double k = Math.Min(mw / b.PixelWidth, mh / b.PixelHeight);
            k = Math.Min(k, Math.Max(1, 4.0));   // small tiles may grow up to 4x, never more
            return new Size(b.PixelWidth * k, b.PixelHeight * k);
        }
        static BitmapSource Load(string f)
        {
            if (string.IsNullOrEmpty(f) || !File.Exists(f)) return null;
            try { var bi = new BitmapImage(); bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.UriSource = new Uri(f); bi.EndInit(); bi.Freeze(); return bi; } catch { return null; }
        }
        // the average colour of the picture's solid pixels (for a tile without a colour of its own)
        static Color Average(BitmapSource b)
        {
            try
            {
                BitmapSource s = b; if (s.PixelWidth > 64) s = new TransformedBitmap(s, new ScaleTransform(64.0 / s.PixelWidth, 64.0 / s.PixelWidth));
                var fb = new FormatConvertedBitmap(s, PixelFormats.Bgra32, null, 0); int w = fb.PixelWidth, h = fb.PixelHeight; var px = new byte[w * h * 4]; fb.CopyPixels(px, w * 4, 0);
                double r = 0, gg = 0, bb = 0, n = 0;
                for (int i = 0; i < px.Length; i += 4) { if (px[i + 3] < 160) continue; bb += px[i]; gg += px[i + 1]; r += px[i + 2]; n++; }
                if (n == 0) return Color.FromRgb(0x1E, 0x4A, 0x2C);
                var c = Color.FromRgb((byte)(r / n), (byte)(gg / n), (byte)(bb / n));
                return Mix(c, Color.FromRgb(0x16, 0x12, 0x1C), 0.35);   // calmer than the logo itself
            }
            catch { return Color.FromRgb(0x1E, 0x4A, 0x2C); }
        }
        static Color Mix(Color x, Color y, double k) { return Color.FromRgb((byte)(x.R + (y.R - x.R) * k), (byte)(x.G + (y.G - x.G) * k), (byte)(x.B + (y.B - x.B) * k)); }
        static string Stamp(string f) { try { return f != null && File.Exists(f) ? File.GetLastWriteTimeUtc(f).Ticks.ToString() : ""; } catch { return ""; } }
        static string Hash(string s) { uint h = 2166136261; foreach (var ch in Encoding.UTF8.GetBytes(s)) { h ^= ch; h *= 16777619; } return h.ToString("x8"); }
    }
}
