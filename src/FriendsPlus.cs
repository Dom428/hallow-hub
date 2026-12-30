// v2.41: friends and games together - who owns a game (the game page's Friends card and the wishlist), your achievements next to a
// friend's (Compare), and Popular with your friends in the library. The asking is in FriendGames.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace HallowHub
{
    public partial class HubWindow
    {
        string compareWith, compareFor; bool compareBusy;
        DateTime friendsLibAt = DateTime.MinValue;
        UIElement popLabel; UniformGrid popRow;

        // ---------------------------------------------------------------- who owns it (game page)
        void AddOwners(StackPanel sp, Game g, string appid, HashSet<string> shown, bool anyAbove)
        {
            var me = MySteamId();
            var owners = FriendGames.Owners(appid, me).Select(o => Tuple.Create(Friends.Of(o.Item1), o.Item2)).Where(o => o.Item1 != null && !shown.Contains(o.Item1.Id)).ToList();
            int known = FriendGames.Known(me), pub = Friends.All().Count(f => f.Public);
            if (owners.Count == 0)
            {
                if (known < pub) sp.Children.Add(MutedText("Hub is still learning which games your friends own (" + known + " of " + pub + ").", 11));
                return;
            }
            var lbl = Label11("ALSO OWN IT  " + owners.Count); lbl.Margin = new Thickness(0, anyAbove ? 8 : 0, 0, 8); sp.Children.Add(lbl);
            var wrap = new WrapPanel();
            foreach (var o in owners.OrderByDescending(x => S.StarredFriends.Contains(x.Item1.Id)).ThenByDescending(x => x.Item2).Take(8))
            {
                var f = o.Item1; var fid = f.Id;
                var chip = new Border { CornerRadius = new CornerRadius(16), Padding = new Thickness(3, 3, 11, 3), Margin = new Thickness(0, 0, 6, 6), Cursor = Cursors.Hand,
                    Background = new SolidColorBrush(HallowLook.Light ? Color.FromArgb(14, 0, 0, 0) : Color.FromArgb(20, 255, 255, 255)),
                    ToolTip = f.Name + (o.Item2 > 0 ? " - " + Hours(o.Item2) + " played" : " - not played yet") };
                var cp = new StackPanel { Orientation = Orientation.Horizontal };
                var av = Avatar(f, 22); ((FrameworkElement)av).Margin = new Thickness(0, 0, 7, 0); cp.Children.Add(av);
                cp.Children.Add(new TextBlock { Text = f.Name, FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
                if (o.Item2 > 0) cp.Children.Add(new TextBlock { Text = "  " + Hours(o.Item2), FontSize = 11, Foreground = (Brush)FindResource("Muted"), VerticalAlignment = VerticalAlignment.Center });
                chip.Child = cp;
                chip.MouseLeftButtonUp += (s, e) => { friendOpen = fid; OpenFriends(); AskRecent(fid, true); };
                wrap.Children.Add(chip);
            }
            sp.Children.Add(wrap);
            if (owners.Count > 8) sp.Children.Add(new TextBlock { Text = "+ " + (owners.Count - 8) + " more", FontSize = 11, Foreground = (Brush)FindResource("Muted"),
                ToolTip = string.Join(", ", owners.Skip(8).Select(x => x.Item1.Name)) });
        }

        // ---------------------------------------------------------------- Compare
        bool CanCompare(Game g, Friend f) { return f != null && f.Public && AchKnown(g) != null; }
        Button CompareButton(Game g, string appid, Friend f)
        {
            bool open = compareWith == f.Id && compareFor == appid;
            var b = new Button { Content = open ? "Comparing" : "Compare", Style = (Style)FindResource("Btn"), Padding = new Thickness(10, 3, 10, 4), FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "Your achievements next to " + f.Name + "'s" };
            var fid = f.Id;
            b.Click += (s, e) => { e.Handled = true; if (compareWith == fid && compareFor == appid) { compareWith = null; compareFor = null; FillFriendsCard(g, appid); } else StartCompare(g, appid, fid); };
            return b;
        }
        void StartCompare(Game g, string appid, string fid)
        {
            compareWith = fid; compareFor = appid;
            if (FriendGames.CachedAch(fid, appid, LiveNet.Now()) != null || compareBusy) { FillFriendsCard(g, appid); return; }
            var key = SteamKey.Get(); if (key == null) return;
            if (!LiveCanAsk && !friendsSync) return;
            compareBusy = true; FillFriendsCard(g, appid);
            Action work = () => FriendGames.FetchAch(key, fid, appid);
            Action done = () => { compareBusy = false; if (sel != null && SteamAppId(sel) == appid) FillFriendsCard(sel, appid); };
            if (friendsSync) { try { work(); } catch { } done(); return; }
            new Thread(() => { try { work(); } catch { } Dispatcher.BeginInvoke(done); }) { IsBackground = true }.Start();
        }
        FrameworkElement ComparePanel(Game g, string appid)
        {
            var f = Friends.Of(compareWith); var mine = AchKnown(g); if (f == null || mine == null) return null;
            var box = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 12, 14, 12), Margin = new Thickness(0, 10, 0, 0),
                Background = new SolidColorBrush(HallowLook.Light ? Color.FromArgb(10, 0, 0, 0) : Color.FromArgb(14, 255, 255, 255)) };
            var sp = new StackPanel(); box.Child = sp;
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var close = new Button { Content = "Close", Style = (Style)FindResource("Btn"), Padding = new Thickness(8, 2, 8, 3), FontSize = 11 };
            close.Click += (s, e) => { compareWith = null; compareFor = null; FillFriendsCard(g, appid); };
            DockPanel.SetDock(close, Dock.Right); head.Children.Add(close);
            head.Children.Add(Label11("ACHIEVEMENTS WITH " + f.Name.ToUpperInvariant()));
            sp.Children.Add(head);
            var theirs = FriendGames.CachedAch(f.Id, appid, LiveNet.Now());
            if (theirs == null) { sp.Children.Add(MutedText(compareBusy ? "Asking Steam..." : "Couldn't ask Steam - try again.", 12)); return box; }
            if (theirs.Problem != null) { sp.Children.Add(MutedText(theirs.Problem, 12)); return box; }
            var keys = new HashSet<string>(mine.All.Select(a => a.Key));
            int theyHave = theirs.Got.Count(k => keys.Contains(k));
            var both = mine.All.Where(a => a.Unlocked && theirs.Got.Contains(a.Key)).ToList();
            var onlyMe = mine.All.Where(a => a.Unlocked && !theirs.Got.Contains(a.Key)).ToList();
            var onlyThem = mine.All.Where(a => !a.Unlocked && theirs.Got.Contains(a.Key)).ToList();
            var score = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            score.ColumnDefinitions.Add(new ColumnDefinition()); score.ColumnDefinitions.Add(new ColumnDefinition());
            Action<int, string, int, Brush> side = (col, who, n, brush) =>
            {
                var p = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
                p.Children.Add(new TextBlock { Text = who, FontSize = 11.5, Foreground = (Brush)FindResource("Muted") });
                var line = new WrapPanel();
                line.Children.Add(new TextBlock { Text = n.ToString(), FontSize = 22, FontWeight = FontWeights.SemiBold });
                line.Children.Add(new TextBlock { Text = "  of " + mine.Total, FontSize = 13, Foreground = (Brush)FindResource("Muted"), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 3) });
                p.Children.Add(line);
                var bar = new Grid { Height = 5, Margin = new Thickness(0, 6, 0, 0) };
                bar.Children.Add(new Border { CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(HallowLook.Light ? Color.FromArgb(25, 0, 0, 0) : Color.FromArgb(30, 255, 255, 255)) });
                bar.Children.Add(new Border { CornerRadius = new CornerRadius(3), Background = brush, HorizontalAlignment = HorizontalAlignment.Left, Width = 0, Tag = mine.Total == 0 ? 0.0 : n / (double)mine.Total });
                bar.SizeChanged += (s, e) => { foreach (var c in bar.Children.OfType<Border>()) if (c.Tag is double) c.Width = bar.ActualWidth * (double)c.Tag; };
                p.Children.Add(bar);
                Grid.SetColumn(p, col); score.Children.Add(p);
            };
            side(0, "You", mine.Unlocked, BF("#F07820")); side(1, f.Name, theyHave, B("#7A5AF0"));
            sp.Children.Add(score);
            sp.Children.Add(MutedText(both.Count + " you both have", 12));
            Action<string, List<Achievement>> list = (title, l) =>
            {
                if (l.Count == 0) return;
                var t = Label11(title + "  " + l.Count); t.Margin = new Thickness(0, 10, 0, 4); sp.Children.Add(t);
                foreach (var a in l.Take(5))
                {
                    bool secret = a.Hidden && !a.Unlocked;
                    sp.Children.Add(new TextBlock { Text = secret ? "A hidden achievement" : a.Name, FontSize = 12.5, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = secret ? "Hidden until you unlock it" : a.Desc, Margin = new Thickness(0, 1, 0, 1) });
                }
                if (l.Count > 5) sp.Children.Add(new TextBlock { Text = "+ " + (l.Count - 5) + " more", FontSize = 11, Foreground = (Brush)FindResource("Muted") });
            };
            list("ONLY YOU", onlyMe);
            list("ONLY " + f.Name.ToUpperInvariant() + " - WORTH ASKING HOW", onlyThem);
            sp.Children.Add(MutedText("Yours from Steam's files on this PC, theirs from Steam " + LowerFirst(HubSettings.Ago(theirs.At)) + ".", 10.5));
            return box;
        }

        // ---------------------------------------------------------------- Popular with your friends (library)
        void BuildPopular(StackPanel lib)
        {
            popLabel = SectionLabel("POPULAR WITH YOUR FRIENDS", "user-group"); ((FrameworkElement)popLabel).Margin = new Thickness(PadX, 22, PadX, 10);
            popRow = new UniformGrid { Rows = 1, Columns = 4, Margin = new Thickness(PadX - 8, 0, PadX - 8, 4) };
            lib.Children.Add(popLabel); lib.Children.Add(popRow);
        }
        List<PopularGame> PopularNow() { return S.FriendsOn && S.FriendsPopular && SteamKey.Have ? FriendGames.Popular(Friends.All(), 2, 4) : new List<PopularGame>(); }
        void FillPopular(bool mainView)
        {
            if (popRow == null) return;
            popRow.Children.Clear();
            var list = mainView ? PopularNow() : new List<PopularGame>();
            foreach (var p in list) popRow.Children.Add(PopularTile(p));
            var show = list.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            popLabel.Visibility = show; popRow.Visibility = show;
        }
        Game GameForApp(string appid) { return games.FirstOrDefault(x => SteamAppId(x) == appid) ?? OwnedById("steam:" + appid); }
        Border PopularTile(PopularGame p)
        {
            var g = GameForApp(p.AppId);
            var w = new Border { Height = 156, Margin = new Thickness(8, 0, 8, 0), Background = Brushes.Transparent, Cursor = Cursors.Hand, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform(1, 1),
                ToolTip = p.Name + " - " + string.Join(", ", p.Who.Select(id => { var f = Friends.Of(id); return f == null ? null : f.Name; }).Where(n => n != null)) };
            var gi = new Grid();
            gi.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); gi.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var pic = new Border { CornerRadius = new CornerRadius(12), Background = (Brush)FindResource("Panel") };
            var pg = new Grid();
            pic.SizeChanged += (s, e) => pg.Clip = new RectangleGeometry(new Rect(0, 0, pic.ActualWidth, pic.ActualHeight), 12, 12);
            string header = g != null ? (g.Header ?? g.Hero) : null;
            if (header == null) { var dir = Owned.ArtDir(p.AppId); var f = dir == null ? null : System.IO.Path.Combine(dir, "header.jpg"); if (f != null && System.IO.File.Exists(f)) header = f; }
            var art = Img(header, 520) ?? (g != null ? Img(g.Cover, 320) : null);
            if (art != null) pg.Children.Add(new Image { Source = art, Stretch = Stretch.UniformToFill, VerticalAlignment = VerticalAlignment.Center });
            else pg.Children.Add(new TextBlock { Text = p.Name, FontSize = 16, FontWeight = FontWeights.Bold, Margin = new Thickness(12), TextWrapping = TextWrapping.Wrap });
            // who: up to 3 faces, bottom left
            var faces = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(10, 0, 0, 10) };
            foreach (var id in p.Who.Take(3)) { var f = Friends.Of(id); if (f == null) continue; var av = Avatar(f, 26); ((FrameworkElement)av).Margin = new Thickness(0, 0, -6, 0); faces.Children.Add(av); }
            pg.Children.Add(faces);
            string tag = g == null ? "Not in your library" : g.NotInstalled ? "Not installed" : null;
            if (tag != null)
                pg.Children.Add(new Border { CornerRadius = new CornerRadius(9), Padding = new Thickness(7, 2, 7, 3), Margin = new Thickness(0, 8, 8, 0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                    Background = new SolidColorBrush(Color.FromArgb(210, 0x0F, 0x11, 0x14)), Child = new TextBlock { Text = tag, FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = BD("#ECEEF1") } });
            var veil = new System.Windows.Shapes.Rectangle { Fill = new SolidColorBrush(Color.FromArgb(22, 255, 255, 255)), Opacity = 0, IsHitTestVisible = false };
            pg.Children.Add(veil);
            pic.Child = pg; gi.Children.Add(pic);
            var foot = new DockPanel { Margin = new Thickness(2, 7, 2, 0) };
            var right = new TextBlock { Text = Hours(p.Minutes) + " in 2 weeks", FontSize = 11.5, Foreground = (Brush)FindResource("Muted"), Margin = new Thickness(8, 0, 0, 0) };
            var left = new TextBlock { Text = p.Friends + (p.Friends == 1 ? " friend" : " friends"), FontSize = 11.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
            DockPanel.SetDock(right, Dock.Right); foot.Children.Add(right); foot.Children.Add(left);
            Grid.SetRow(foot, 1); gi.Children.Add(foot);
            w.Child = gi; w.Tag = p.AppId;
            w.MouseEnter += (s, e) => { Zoom(w, 1.03); veil.Opacity = 1; };
            w.MouseLeave += (s, e) => { Zoom(w, 1.0); veil.Opacity = 0; };
            var appid = p.AppId;
            w.MouseLeftButtonUp += (s, e) => OpenPopular(appid);
            return w;
        }
        public List<string> storeOpened = new List<string>();   // tests: store pages Hub would have opened
        void OpenPopular(string appid)
        {
            var g = GameForApp(appid);
            if (g != null) { Open(g); return; }
            if (Snap.On) { storeOpened.Add("steam://store/" + appid); return; }
            OpenUrl("steam://store/" + appid);
        }
        // a picture for a popular game Hub has no art for (Steam's image server, the same rules as 2.40)
        Tuple<string, string> NextPopularArt()
        {
            foreach (var p in PopularNow())
            {
                var g = GameForApp(p.AppId); if (g != null && (g.Header != null || g.Hero != null || g.Cover != null)) continue;
                var dir = Owned.ArtDir(p.AppId); if (dir == null) continue;
                if (System.IO.File.Exists(System.IO.Path.Combine(dir, "header.jpg")) || System.IO.File.Exists(System.IO.Path.Combine(dir, "header.jpg.none"))) continue;
                return Tuple.Create(p.AppId, "header.jpg");
            }
            return null;
        }

        // ---------------------------------------------------------------- the wishlist: friends who own it
        FrameworkElement WishTitle(WishItem w, string name, bool hot)
        {
            var t = new TextBlock { Text = name, FontSize = 13.5, FontWeight = hot ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            if (!S.FriendsOn || !SteamKey.Have) return t;
            var own = FriendGames.Owners(w.AppId, MySteamId()).Select(o => Friends.Of(o.Item1)).Where(f => f != null).ToList();
            if (own.Count == 0) return t;
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(t);
            var names = own.OrderByDescending(f => S.StarredFriends.Contains(f.Id)).Select(f => f.Name).ToList();
            sp.Children.Add(new TextBlock { Text = (own.Count == 1 ? names[0] + " owns it" : own.Count + " friends own it - " + string.Join(", ", names.Take(3)) + (own.Count > 3 ? "..." : "")),
                FontSize = 11, Foreground = B("#7FB8E8"), TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = string.Join(", ", names) });
            return sp;
        }
    }
}
