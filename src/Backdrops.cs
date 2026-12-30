// Hallow Hub v2.35 - a game page's look: the game's logo drawn over the banner when there is one (Steam's own logo.png from its
// library cache, or a Store / Xbox game's own tile next to its name), and a background picker - any picture Hub already has for the
// game (the store's banner, its header, its cover) or a picture file of yours. Stored per game; Reset look (here or in Game settings)
// puts the usual background and the logo back. Nothing is downloaded: only pictures already on this PC.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace HallowHub
{
    public partial class HubWindow
    {
        UIElement moreAnchor; ComboBox densityBox; CheckBox compactBox;

        // ---- the backgrounds a game has: key, what to call it, the picture, and whether it's drawn blurred (a cover is tall and small)
        List<Tuple<string, string, string, bool>> Backdrops(Game g)
        {
            var r = new List<Tuple<string, string, string, bool>>(); if (g == null) return r;
            var d = S.For(g.Id);
            Action<string, string, string, bool> add = (k, label, p, blur) =>
            {
                if (string.IsNullOrEmpty(p)) return;
                try { if (!File.Exists(p)) return; } catch { return; }
                if (r.Any(x => string.Equals(x.Item3, p, StringComparison.OrdinalIgnoreCase))) return;
                r.Add(Tuple.Create(k, label, p, blur));
            };
            add("banner", g.Source == "xbox" ? "Store banner" : "Banner", g.LauncherHero ?? (string.IsNullOrEmpty(d.CustomHero) ? g.Hero : null), false);
            add("header", "Header", g.Header, false);
            add("cover", "Cover", g.Cover, true);
            add("mine", "Your picture", d.CustomHero, false);
            return r;
        }
        // what the page shows: your choice while its picture is there, else as before 2.35 (your banner or the store's, else the header
        // or cover, blurred). Item2 = blurred.
        Tuple<string, bool> BackdropOf(Game g)
        {
            if (g == null) return null;
            var d = S.For(g.Id);
            if (!string.IsNullOrEmpty(d.Backdrop)) { var pick = Backdrops(g).FirstOrDefault(x => x.Item1 == d.Backdrop); if (pick != null) return Tuple.Create(pick.Item3, pick.Item4); }
            foreach (var p in new[] { g.Hero, g.Header, g.Cover }) if (!string.IsNullOrEmpty(p) && File.Exists(p)) return Tuple.Create(p, p != g.Hero);
            return null;
        }
        // the logo over the background: Steam's logo.png (this copy's, or the Steam copy's of a merged game) - it stands for the name; else a
        // Store / Xbox package's own tile, drawn above the name. None when you turned it off.
        string LogoOf(Game g, out bool withName)
        {
            withName = false; if (g == null || S.For(g.Id).NoLogo) return null;
            foreach (var c in new[] { g }.Concat(g.Alts)) if (!string.IsNullOrEmpty(c.Logo) && File.Exists(c.Logo)) return c.Logo;
            var bd = BackdropOf(g);   // the banner Hub draws for a Store game already holds its tile - not twice
            if (bd != null && (bd.Item1 == g.Hero || bd.Item1 == g.Header) && bd.Item1.StartsWith(StoreArt.Folder, StringComparison.OrdinalIgnoreCase)) return null;
            foreach (var c in new[] { g }.Concat(g.Alts)) if (!string.IsNullOrEmpty(c.StoreLogo) && File.Exists(c.StoreLogo)) { withName = true; return c.StoreLogo; }
            return null;
        }
        void SetBackdrop(Game g, string key)
        {
            if (g == null) return;
            var d = S.For(g.Id); d.Backdrop = key ?? ""; S.Save(); ShowHero(); FillLook();
            var pick = Backdrops(g).FirstOrDefault(x => x.Item1 == d.Backdrop);
            Status(pick == null ? g.Name + " shows its usual background." : g.Name + "'s background: " + pick.Item2.ToLowerInvariant() + ".");
        }
        // a picture file as the background (copied into Hub's folder, like Banner picture... in Game settings)
        public Func<string> pickPicture = RealPickPicture;
        static string RealPickPicture()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Title = "Pick a background picture", Filter = "Pictures (*.jpg; *.jpeg; *.png; *.webp; *.bmp)|*.jpg;*.jpeg;*.png;*.webp;*.bmp" };
            return dlg.ShowDialog() == true ? dlg.FileName : null;
        }
        void PickBackdropFile(Game g)
        {
            if (g == null) return;
            var f = pickPicture(); if (string.IsNullOrEmpty(f) || !File.Exists(f)) return;
            try
            {
                var dir = Path.Combine(HubSettings.Dir, "art"); Directory.CreateDirectory(dir);
                var safe = new string(g.Id.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());
                var dest = Path.Combine(dir, safe + "-banner-" + DateTime.Now.Ticks + Path.GetExtension(f).ToLowerInvariant());
                File.Copy(f, dest, true);   // a copy, so moving the original doesn't break it
                var d = S.For(g.Id); d.CustomHero = dest; g.Hero = dest;
                SetBackdrop(g, "mine");
            }
            catch (Exception ex) { Status("Couldn't use that picture: " + ex.Message); }
        }
        // Reset look: the store's own background and the logo again - your background picture goes (Game settings' Reset look also puts
        // back the name and the cover)
        void ResetLook(Game g)
        {
            if (g == null) return;
            var d = S.For(g.Id); d.Backdrop = ""; d.NoLogo = false;
            if (!string.IsNullOrEmpty(d.CustomHero)) { var mine = d.CustomHero; d.CustomHero = ""; foreach (var c in new[] { g }.Concat(g.Alts)) if (c.Hero == mine) c.Hero = c.LauncherHero; }
            S.Save(); ShowHero(); FillLook();
            Status(g.Name + " has its usual background and logo again.");
        }

        // ---- the picker: a small pop-up under the button that opened it
        Popup lookPop; WrapPanel lookChoices; CheckBox lookLogo; TextBlock lookNote; Game lookFor; bool lookFilling;
        void ShowLook(UIElement anchor)
        {
            if (sel == null) return;
            if (lookPop == null)
            {
                var sp = new StackPanel();
                var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
                var hi = Icons.Make("image", 13, B("#F07820")); hi.Margin = new Thickness(0, 0, 8, 0); head.Children.Add(hi);
                head.Children.Add(new TextBlock { Text = "Background and logo", FontWeight = FontWeights.Bold, Foreground = (Brush)FindResource("Text") });
                sp.Children.Add(head);
                sp.Children.Add(new TextBlock { Text = "BACKGROUND", FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = (Brush)FindResource("Muted"), Margin = new Thickness(0, 0, 0, 6) });
                lookChoices = new WrapPanel(); sp.Children.Add(lookChoices);
                var file = new Button { Content = "A picture file...", Style = (Style)FindResource("Ghost"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-6, 2, 0, 8), ToolTip = "Use a picture of your own (it's copied into Hub's folder)" };
                file.Click += (s, e) => { lookPop.IsOpen = false; PickBackdropFile(lookFor); };
                sp.Children.Add(file);
                lookLogo = new SwitchBox { Content = new TextBlock { Text = "Show the game's logo", TextWrapping = TextWrapping.Wrap }, Style = (Style)FindResource("Switch"), Margin = new Thickness(0, 2, 0, 0) };
                lookLogo.Click += (s, e) => { if (lookFor == null || lookFilling) return; S.For(lookFor.Id).NoLogo = lookLogo.IsChecked != true; S.Save(); ShowHero(); FillLook(); };
                sp.Children.Add(lookLogo);
                lookNote = new TextBlock { Foreground = (Brush)FindResource("Muted"), FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(52, 2, 0, 10) };
                sp.Children.Add(lookNote);
                var foot = new DockPanel();
                var reset = new Button { Content = "Reset look", Style = (Style)FindResource("Btn"), ToolTip = "The usual background and the logo again" };
                reset.Click += (s, e) => ResetLook(lookFor); DockPanel.SetDock(reset, Dock.Right); foot.Children.Add(reset);
                foot.Children.Add(new TextBlock { Text = "Saved for this game only.", Foreground = (Brush)FindResource("Muted"), FontSize = 11, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
                sp.Children.Add(foot);
                lookPop = new Popup { StaysOpen = false, AllowsTransparency = true, Placement = PlacementMode.Bottom, VerticalOffset = 8,
                    Child = new Border { Width = 404, Background = (Brush)FindResource("Panel"), BorderBrush = (Brush)FindResource("Line"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16), Padding = new Thickness(14, 12, 14, 12), Child = sp } };
            }
            lookFor = sel; FillLook();
            lookPop.PlacementTarget = anchor; lookPop.IsOpen = true;
        }
        void FillLook()
        {
            if (lookPop == null || lookFor == null) return;
            lookFilling = true;
            try
            {
                var g = lookFor; var d = S.For(g.Id);
                lookChoices.Children.Clear();
                var cur = BackdropOf(g); var curKey = Backdrops(g).Where(x => cur != null && x.Item3 == cur.Item1).Select(x => x.Item1).FirstOrDefault();
                bool usual = string.IsNullOrEmpty(d.Backdrop) || !Backdrops(g).Any(x => x.Item1 == d.Backdrop);
                lookChoices.Children.Add(LookTile(g, "", "Usual", cur == null ? null : cur.Item1, usual, cur != null && cur.Item2));
                foreach (var b in Backdrops(g)) lookChoices.Children.Add(LookTile(g, b.Item1, b.Item2, b.Item3, !usual && b.Item1 == d.Backdrop, b.Item4));
                bool withName; var had = d.NoLogo; d.NoLogo = false; var logo = LogoOf(g, out withName); d.NoLogo = had;
                bool tile = logo == null && new[] { g }.Concat(g.Alts).Any(c => !string.IsNullOrEmpty(c.StoreLogo) && File.Exists(c.StoreLogo));
                lookLogo.IsEnabled = logo != null || tile; lookLogo.IsChecked = (logo != null || tile) && !d.NoLogo;
                lookNote.Text = tile ? "Its Store tile is already in the Store banner - with another background it shows above the name." : logo == null ? "This game has no logo on this PC - its name is shown." :
                    withName ? "Its Store tile, above the name." : "Drawn over the background instead of the name (in light mode, only when it reads well).";
            }
            finally { lookFilling = false; }
        }
        FrameworkElement LookTile(Game g, string key, string label, string pic, bool on, bool blur)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 0, 8, 8), Cursor = Cursors.Hand, ToolTip = key == "" ? "The background Hub picks: the banner, else the header or cover" : label };
            var img = Img(pic, 240);
            var tile = new Border { Width = 116, Height = 52, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(2), BorderBrush = on ? B("#F07820") : Brushes.Transparent,
                Background = img != null ? (Brush)new ImageBrush(img) { Stretch = Stretch.UniformToFill } : (Brush)FindResource("PanelHi") };
            if (on) tile.Child = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = BF("#F07820"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 4, 4, 0), Child = Icons.Make("check", 9, Brushes.White) };
            sp.Children.Add(tile);
            sp.Children.Add(new TextBlock { Text = label + (blur && key != "" ? " (soft)" : ""), FontSize = 11, Foreground = on ? (Brush)FindResource("Text") : (Brush)FindResource("Muted"), FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal, Margin = new Thickness(2, 4, 0, 0) });
            sp.MouseLeftButtonUp += (s, e) => SetBackdrop(g, key);
            return sp;
        }

        // ---- v2.35: compact rows (list view and the game list), from Settings > Look or the list's row size
        void SetCompact(bool on)
        {
            S.Compact = on; S.Save(); RebuildGrid();
            if (compactBox != null && compactBox.IsChecked != on) compactBox.IsChecked = on;
            Status(on ? "Compact rows - more games fit in the list and the game list." : "Comfortable rows again.");
        }
    }
}
