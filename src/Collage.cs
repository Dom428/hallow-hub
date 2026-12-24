// Hallow Hub v2.35 - Share my library: a picture of your covers to share - your favorites, this year's most played (Hub's own
// day-by-day playtime) or a collection, 3 to 5 covers a row, with or without the playtime under each. Save picture puts a PNG in
// Pictures\Hallow; Copy puts it on the clipboard - only when you click it. Nothing is posted or uploaded anywhere.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HallowHub
{
    public class CollageItem { public string Cover, Name, Line; }

    public static class Collage
    {
        // where pictures are saved: Pictures\Hallow (tests: <test folder>\Pictures\Hallow - never your real Pictures)
        public static string Folder { get { return TestLibrary.On ? Path.Combine(TestLibrary.Root, "Pictures", "Hallow") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Hallow"); } }
        // the clipboard: tests and --snap only record what would have been copied
        public static readonly List<string> Copied = new List<string>();
        public static Func<BitmapSource, string> Clip = RealClip;   // -> null when copied, or what went wrong
        static string RealClip(BitmapSource b)
        {
            if (Snap.On || TestLibrary.On) { Copied.Add(b.PixelWidth + "x" + b.PixelHeight); return null; }
            try { Clipboard.SetImage(b); return null; } catch (Exception ex) { return ex.Message; }
        }

        public const int TileW = 180, TileH = 270, Gap = 14, Pad = 32;
        // the picture: a title, the covers in rows, a line under each (optional), Hallow Hub at the bottom. Always dark - it's for sharing.
        public static BitmapSource Render(IList<CollageItem> items, int cols, bool lines, string title, string sub)
        {
            cols = Math.Max(2, Math.Min(6, cols));
            int n = Math.Max(1, items.Count), rows = (n + cols - 1) / cols;
            double lineH = lines ? 40 : 0, headH = 84, footH = 44;
            int w = (int)(Pad * 2 + cols * TileW + (cols - 1) * Gap), h = (int)(headH + rows * (TileH + lineH) + (rows - 1) * Gap + footH + Pad);
            var face = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
            var bold = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
            Color accent; try { accent = (Color)ColorConverter.ConvertFromString(HallowLook.Accent); } catch { accent = Color.FromRgb(0xF0, 0x78, 0x20); }   // the accent itself - the picture is always dark
            Func<string, Typeface, double, Brush, double, FormattedText> T = (s, tf, size, br, max) =>
                new FormattedText(s ?? "", System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, tf, size, br, 1.0) { MaxTextWidth = Math.Max(10, max), MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0x1C, 0x16, 0x26), Color.FromRgb(0x12, 0x0F, 0x18), 90), null, new Rect(0, 0, w, h));
                dc.DrawRectangle(new SolidColorBrush(accent), null, new Rect(Pad, 30, 4, 34));
                dc.DrawText(T(title, bold, 24, Brushes.White, w - Pad * 2 - 16), new Point(Pad + 16, 26));
                dc.DrawText(T(sub, face, 13, new SolidColorBrush(Color.FromRgb(0xB9, 0xB1, 0xC8)), w - Pad * 2 - 16), new Point(Pad + 16, 56));
                for (int i = 0; i < items.Count; i++)
                {
                    var it = items[i]; int r = i / cols, c = i % cols;
                    var rect = new Rect(Pad + c * (TileW + Gap), headH + r * (TileH + lineH + Gap), TileW, TileH);
                    var img = Load(it.Cover);
                    if (img != null) dc.DrawRoundedRectangle(new ImageBrush(img) { Stretch = Stretch.UniformToFill }, null, rect, 8, 8);
                    else
                    {
                        dc.DrawRoundedRectangle(new LinearGradientBrush(Color.FromRgb(0x3A, 0x30, 0x4A), Color.FromRgb(0x1E, 0x19, 0x28), 60), null, rect, 8, 8);
                        var nt = new FormattedText(it.Name ?? "", System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, bold, 20, Brushes.White, 1.0) { MaxTextWidth = TileW - 24, MaxLineCount = 4, TextAlignment = TextAlignment.Center, Trimming = TextTrimming.CharacterEllipsis };
                        dc.DrawText(nt, new Point(rect.X + 12, rect.Y + (TileH - nt.Height) / 2));
                    }
                    if (lines)
                    {
                        dc.DrawText(T(it.Name, face, 13, Brushes.White, TileW), new Point(rect.X + 2, rect.Bottom + 6));
                        dc.DrawText(T(it.Line, face, 12, new SolidColorBrush(Color.FromRgb(0xB9, 0xB1, 0xC8)), TileW), new Point(rect.X + 2, rect.Bottom + 23));
                    }
                }
                if (items.Count == 0) dc.DrawText(T("No games here yet", face, 16, new SolidColorBrush(Color.FromRgb(0xB9, 0xB1, 0xC8)), w - Pad * 2), new Point(Pad, headH + 20));
                var hh = T("HALLOW HUB", bold, 12, new SolidColorBrush(accent), 200);
                dc.DrawText(hh, new Point(w - Pad - hh.Width, h - Pad - 8));
            }
            var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); bmp.Render(dv); bmp.Freeze();
            return bmp;
        }
        static BitmapSource Load(string f)
        {
            if (string.IsNullOrEmpty(f) || !File.Exists(f)) return null;
            try { var bi = new BitmapImage(); bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.UriSource = new Uri(f); bi.DecodePixelWidth = TileW * 2; bi.EndInit(); bi.Freeze(); return bi; } catch { return null; }
        }
        // saves it as a PNG in Pictures\Hallow ("Hallow Hub - Favorites - 2026-12-01 2130.png"); returns the file
        public static string Save(BitmapSource b, string what, DateTime now)
        {
            Directory.CreateDirectory(Folder);
            var safe = new string((what ?? "Library").Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '-' : ch).ToArray()).Trim();
            var f = Path.Combine(Folder, "Hallow Hub - " + safe + " - " + now.ToString("yyyy-MM-dd HHmm") + ".png");
            for (int i = 2; File.Exists(f); i++) f = Path.Combine(Folder, "Hallow Hub - " + safe + " - " + now.ToString("yyyy-MM-dd HHmm") + " (" + i + ").png");   // never over an earlier one
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(b));
            using (var s = File.Create(f)) enc.Save(s);
            return f;
        }
    }

    public partial class HubWindow
    {
        // the games for the picture: up to cols x cols of them, the most played first
        List<CollageItem> CollageItems(string from, int cols, out string title, out string sub)
        {
            int year = DateTime.Today.Year; var start = new DateTime(year, 1, 1);
            var pool = games.Where(g => !S.For(g.Id).Hidden).ToList(); List<Tuple<Game, double>> picked1;
            if (from == "year")
            {
                picked1 = pool.Select(g => Tuple.Create(g, S.For(g.Id).MinutesSince(start))).Where(t => t.Item2 >= 1).OrderByDescending(t => t.Item2).ToList();
                title = "My most played of " + year; sub = "Playtime Hub saw this year";
            }
            else if (from != null && from.StartsWith("col:"))
            {
                var c = from.Substring(4);
                picked1 = pool.Where(g => S.For(g.Id).Tags.Contains(c)).Select(g => Tuple.Create(g, Total(g))).OrderByDescending(t => t.Item2).ThenBy(t => t.Item1.Name).ToList();
                title = c; sub = "A collection from my library";
            }
            else
            {
                picked1 = pool.Where(g => S.For(g.Id).Favorite).Select(g => Tuple.Create(g, Total(g))).OrderByDescending(t => t.Item2).ThenBy(t => t.Item1.Name).ToList();
                title = "My favorite games"; sub = "From my library";
            }
            var all = picked1.Count; var list = picked1.Take(cols * cols).ToList();
            sub += "  ·  " + (all == 1 ? "1 game" : all + " games") + (all > list.Count ? " (top " + list.Count + ")" : "");
            return list.Select(t => new CollageItem { Cover = t.Item1.Cover ?? t.Item1.Header, Name = t.Item1.Name,
                Line = t.Item2 < 1 ? "Not played yet" : HubSettings.Duration(t.Item2) + (from == "year" ? " this year" : " played") }).ToList();
        }

        Window collageWin; Image collagePic; TextBlock collageNote; BitmapSource collageShot; string collageWhat; Button collageSave, collageCopy;
        ComboBox collageFrom, collageGrid; CheckBox collageTime;
        void OpenCollage() { var w = BuildCollage(); w.Owner = this; w.ShowDialog(); collageWin = null; }
        Window BuildCollage()
        {
            var w = collageWin = new Window { Title = "Share my library", Width = 560, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false,
                Background = (Brush)FindResource("Bg"), Foreground = (Brush)FindResource("Text"), FontFamily = new FontFamily("Segoe UI"), FontSize = 12.5 };
            HallowLook.Dress(w);
            var sp = new StackPanel { Margin = new Thickness(24, 18, 24, 20) };
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
            var hi = Icons.Make("images", 16, B("#F07820")); hi.Margin = new Thickness(0, 0, 10, 0); head.Children.Add(hi);
            head.Children.Add(new TextBlock { Text = "Share my library", FontSize = 17, FontWeight = FontWeights.SemiBold });
            sp.Children.Add(head);
            sp.Children.Add(new TextBlock { Text = "A picture of your covers. Saved to Pictures\\Hallow - copied only when you click Copy.", Foreground = (Brush)FindResource("Muted"), FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 14) });
            // the choices: which games, how many a row, the playtime
            var opts = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
            Func<string, FrameworkElement, FrameworkElement> labelled = (label, el) => { var s = new StackPanel { Margin = new Thickness(0, 0, 14, 6) }; s.Children.Add(new TextBlock { Text = label, FontSize = 11, Foreground = (Brush)FindResource("Muted"), Margin = new Thickness(0, 0, 0, 4) }); s.Children.Add(el); return s; };
            collageFrom = new ComboBox { Style = (Style)FindResource("Combo"), Width = 210 };
            collageFrom.Items.Add(new ComboBoxItem { Content = "My favorites", Tag = "fav" });
            collageFrom.Items.Add(new ComboBoxItem { Content = "Most played this year", Tag = "year" });
            foreach (var c in S.Collections) collageFrom.Items.Add(new ComboBoxItem { Content = "Collection: " + c, Tag = "col:" + c });
            collageFrom.SelectedItem = collageFrom.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == S.CollageFrom) ?? collageFrom.Items[0];
            opts.Children.Add(labelled("Games", collageFrom));
            collageGrid = new ComboBox { Style = (Style)FindResource("Combo"), Width = 110 };
            foreach (var n in new[] { 3, 4, 5 }) collageGrid.Items.Add(new ComboBoxItem { Content = n + " × " + n, Tag = n });
            collageGrid.SelectedItem = collageGrid.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (int)i.Tag == S.CollageGrid) ?? collageGrid.Items[1];
            opts.Children.Add(labelled("Grid", collageGrid));
            collageTime = new SwitchBox { Content = new TextBlock { Text = "Playtime", TextWrapping = TextWrapping.Wrap }, Style = (Style)FindResource("Switch"), IsChecked = S.CollageTime, Margin = new Thickness(0, 4, 0, 0) };
            opts.Children.Add(labelled("Under each cover", collageTime));
            sp.Children.Add(opts);
            // the preview
            collagePic = new Image { Stretch = Stretch.Uniform, MaxHeight = 420, HorizontalAlignment = HorizontalAlignment.Center };
            sp.Children.Add(new Border { Background = (Brush)FindResource("Panel"), CornerRadius = new CornerRadius(10), Padding = new Thickness(10), Child = collagePic, Margin = new Thickness(0, 0, 0, 10) });
            collageNote = new TextBlock { Foreground = (Brush)FindResource("Muted"), FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) };
            sp.Children.Add(collageNote);
            var foot = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var close = new Button { Content = "Close", Style = (Style)FindResource("Btn"), Margin = new Thickness(0, 0, 8, 0), IsCancel = true };
            collageCopy = new Button { Content = "Copy", Style = (Style)FindResource("Btn"), Margin = new Thickness(0, 0, 8, 0), ToolTip = "Copy the picture, to paste into a chat or a post" };
            collageSave = new Button { Content = "Save picture", Style = (Style)FindResource("Accent"), MinWidth = 120, ToolTip = "Save it as a PNG in Pictures\\Hallow" };
            collageCopy.Click += (s, e) => CopyCollage(); collageSave.Click += (s, e) => SaveCollage(DateTime.Now);
            foot.Children.Add(close); foot.Children.Add(collageCopy); foot.Children.Add(collageSave); sp.Children.Add(foot);
            collageFrom.SelectionChanged += (s, e) => { var it = collageFrom.SelectedItem as ComboBoxItem; if (it != null) { S.CollageFrom = (string)it.Tag; S.Save(); } DrawCollage(); };
            collageGrid.SelectionChanged += (s, e) => { var it = collageGrid.SelectedItem as ComboBoxItem; if (it != null) { S.CollageGrid = (int)it.Tag; S.Save(); } DrawCollage(); };
            collageTime.Click += (s, e) => { S.CollageTime = collageTime.IsChecked == true; S.Save(); DrawCollage(); };
            w.Content = sp; DrawCollage();
            return w;
        }
        void DrawCollage()
        {
            if (collagePic == null) return;
            var it = collageFrom.SelectedItem as ComboBoxItem; var from = it == null ? "fav" : (string)it.Tag;
            var gi = collageGrid.SelectedItem as ComboBoxItem; int cols = gi == null ? 4 : (int)gi.Tag;
            string title, sub; var items = CollageItems(from, cols, out title, out sub);
            collageWhat = from == "year" ? "Most played " + DateTime.Today.Year : from.StartsWith("col:") ? from.Substring(4) : "Favorites";
            collageShot = items.Count == 0 ? null : Collage.Render(items, Math.Min(cols, Math.Max(2, items.Count)), collageTime.IsChecked == true, title, sub);
            collagePic.Source = collageShot;
            collagePic.Visibility = collageShot == null ? Visibility.Collapsed : Visibility.Visible;
            collageSave.IsEnabled = collageCopy.IsEnabled = collageShot != null;
            collageNote.Text = collageShot != null ? collageShot.PixelWidth + " × " + collageShot.PixelHeight + " px, " + (items.Count == 1 ? "1 cover" : items.Count + " covers") + "." :
                from == "fav" ? "No favorites yet - star a few games first." : from == "year" ? "Hub hasn't seen you play anything this year yet." : "Nothing in this collection yet.";
        }
        void SaveCollage(DateTime now)
        {
            if (collageShot == null) return;
            try { var f = Collage.Save(collageShot, collageWhat, now); collageNote.Text = "Saved to Pictures\\Hallow\\" + Path.GetFileName(f); Status("Saved " + Path.GetFileName(f) + " in Pictures\\Hallow."); }
            catch (Exception ex) { collageNote.Text = "Couldn't save it: " + ex.Message; }
        }
        void CopyCollage()
        {
            if (collageShot == null) return;
            var err = Collage.Clip(collageShot);
            collageNote.Text = err == null ? "Copied - paste it into a chat or a post." : "Couldn't copy it: " + err;
        }
    }
}
