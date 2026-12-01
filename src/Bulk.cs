// Hallow Hub v2.35 - change many games at once. In the covers and the list, Ctrl+click picks a game (or lets it go), Shift+click picks
// the run from the last one, Ctrl+A picks every game the current filter shows; a plain click opens a game as before (and lets the
// picked ones go), Esc lets them go too. A bar at the bottom says how many are picked and what you can do with them: add them to a
// collection (or a new one), take them out of one, set their play status, make them favorites (or not), hide them (or bring them
// back). The last bulk change can be undone - Undo on the bar, Ctrl+Z, or More > Undo. Only Hub's own data changes; no game is touched.
using System;
using System.Collections.Generic;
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
        readonly HashSet<string> picked = new HashSet<string>(); string pickAnchor; bool bulkShown;
        readonly Dictionary<Border, UIElement> pickBadges = new Dictionary<Border, UIElement>();
        Border bulkBar; TextBlock bulkCount; WrapPanel bulkActs; Button bulkUndoBtn, bulkHideBtn, bulkRemoveBtn;
        Button bulkAddBtn, bulkStatusBtn, bulkFavBtn, bulkNextBtn;
        class BulkUndo { public string What; public Dictionary<string, object[]> Was = new Dictionary<string, object[]>(); public List<string> Collections, UpNext; }   // v2.36: Up next too
        BulkUndo lastBulk;
        public Func<string, string> askName;   // tests: the name for a new collection without a dialog

        // a tick in a corner of a cover or a list row's picture, shown while it's picked
        UIElement PickBadge(Border card, double margin)
        {
            var b = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Background = BF("#F07820"), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(margin), Child = Icons.Make("check", 11, Brushes.White), Visibility = Visibility.Collapsed, IsHitTestVisible = false };
            pickBadges[card] = b;
            return b;
        }

        // a click on a cover or a list row: Ctrl picks it (or lets it go), Shift picks the run from the last one; a plain click opens it
        void ClickGame(Game g, ModifierKeys mods)
        {
            if ((mods & ModifierKeys.Control) != 0) { TogglePick(g); return; }
            if ((mods & ModifierKeys.Shift) != 0) { PickRange(g); return; }
            if (picked.Count > 0 || bulkShown) ClearPicks();
            Open(g);
        }
        void TogglePick(Game g)
        {
            if (g == null) return;
            if (!picked.Remove(g.Id)) picked.Add(g.Id);
            pickAnchor = g.Id; bulkShown = picked.Count > 0; PaintPicks();
        }
        void PickRange(Game g)
        {
            var list = Visible(); int to = list.IndexOf(g); if (to < 0) return;
            var from = list.FindIndex(x => x.Id == (pickAnchor ?? (sel == null ? null : sel.Id))); if (from < 0) from = to;
            for (int i = Math.Min(from, to); i <= Math.Max(from, to); i++) picked.Add(list[i].Id);
            if (pickAnchor == null) pickAnchor = list[from].Id;
            bulkShown = true; PaintPicks();
        }
        void PickAll()
        {
            var list = Visible(); if (list.Count == 0) return;
            foreach (var g in list) picked.Add(g.Id);
            bulkShown = true; PaintPicks();
            Status(list.Count + (list.Count == 1 ? " game" : " games") + " picked - Esc lets them go.");
        }
        void ClearPicks() { picked.Clear(); pickAnchor = null; bulkShown = false; PaintPicks(); }
        // after the library is drawn again: only games still shown stay picked
        void KeepPicks(List<Game> shown)
        {
            if (picked.Count > 0) { var ids = new HashSet<string>(shown.Select(x => x.Id)); picked.RemoveWhere(id => !ids.Contains(id)); }
            if (picked.Count == 0 && lastBulk == null) bulkShown = false;
            ShowBulkBar();
        }
        void PaintPicks()
        {
            foreach (var c in cards.Values) Paint(c, c.IsMouseOver);
            ShowBulkBar();
        }
        List<Game> Picked() { return games.Where(g => picked.Contains(g.Id)).ToList(); }

        // ---- the bar
        FrameworkElement BuildBulkBar()
        {
            bulkCount = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 14, 0) };
            bulkActs = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            Func<string, string, Button> act = (text, tip) => { var b = new Button { Content = text, Style = (Style)FindResource("Ghost"), Margin = new Thickness(0, 2, 2, 2), ToolTip = tip }; bulkActs.Children.Add(b); return b; };
            bulkAddBtn = act("Add to collection", "Put the picked games in a collection - or a new one");
            bulkAddBtn.Click += (s, e) => OpenAt(bulkAddBtn, AddMenu());
            bulkRemoveBtn = act("Remove from collection", "Take the picked games out of a collection (the collection stays)");
            bulkRemoveBtn.Click += (s, e) => OpenAt(bulkRemoveBtn, RemoveMenu());
            bulkStatusBtn = act("Set status", "Playing, plan to play, beaten...");
            bulkStatusBtn.Click += (s, e) => OpenAt(bulkStatusBtn, StatusMenu());
            bulkFavBtn = act("Favorite", "Make them favorites - or not");
            bulkFavBtn.Click += (s, e) => OpenAt(bulkFavBtn, FavMenu());
            bulkNextBtn = act("Up next", "Add them to Up next, in this order - or take them off it");   // v2.36
            bulkNextBtn.Click += (s, e) => OpenAt(bulkNextBtn, UpNextMenu());
            bulkHideBtn = act("Hide", "Hide them from the library (nothing is uninstalled) - or bring them back");
            bulkHideBtn.Click += (s, e) => { var all = Picked(); bool hide = !all.All(g => S.For(g.Id).Hidden); BulkChange((hide ? "Hid " : "Brought back ") + Count(all), d => d.Hidden = hide); };
            bulkUndoBtn = act("Undo", "Put the last bulk change back (Ctrl+Z)");
            bulkUndoBtn.Click += (s, e) => UndoBulk();
            var clear = new Button { Content = "Clear selection", Tag = "icon", Width = 32, Height = 32, Padding = new Thickness(0), Style = (Style)FindResource("Ghost"), ToolTip = "Let them go (Esc)", VerticalAlignment = VerticalAlignment.Center };
            clear.Click += (s, e) => ClearPicks();
            var dp = new DockPanel();
            DockPanel.SetDock(clear, Dock.Right); dp.Children.Add(clear);
            DockPanel.SetDock(bulkCount, Dock.Left); dp.Children.Add(bulkCount);
            dp.Children.Add(bulkActs);
            bulkBar = new Border { Background = (Brush)FindResource("PanelHi"), BorderBrush = (Brush)FindResource("Line"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 6, 6, 6),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(PadX, 0, PadX, 14), MaxWidth = 980, Child = dp, Visibility = Visibility.Collapsed };
            return bulkBar;
        }
        static string Count(List<Game> l) { return l.Count == 1 ? l[0].Name : l.Count + " games"; }
        void OpenAt(Button b, ContextMenu m) { m.PlacementTarget = b; m.Placement = PlacementMode.Top; m.IsOpen = true; }
        void ShowBulkBar()
        {
            if (bulkBar == null) return;
            bool show = picked.Count > 0 || (bulkShown && lastBulk != null);
            bulkBar.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (!show) return;
            var all = Picked(); bool any = all.Count > 0;
            bulkCount.Text = any ? all.Count + " picked" : lastBulk.What;
            foreach (var b in new[] { bulkAddBtn, bulkRemoveBtn, bulkStatusBtn, bulkFavBtn, bulkNextBtn, bulkHideBtn }) b.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
            bulkRemoveBtn.IsEnabled = all.Any(g => S.For(g.Id).Tags.Count > 0);
            bulkHideBtn.Content = any && all.All(g => S.For(g.Id).Hidden) ? "Unhide" : "Hide";
            bulkUndoBtn.Visibility = lastBulk != null ? Visibility.Visible : Visibility.Collapsed;
            bulkUndoBtn.ToolTip = lastBulk == null ? null : "Undo: " + lastBulk.What + " (Ctrl+Z)";
        }

        // ---- the menus on the bar
        ContextMenu AddMenu()
        {
            var m = new ContextMenu();
            foreach (var c in S.Collections) { var name = c; m.Items.Add(MI(c, "tag", () => BulkChange("Added " + Count(Picked()) + " to " + name, d => { if (!d.Tags.Contains(name)) d.Tags.Add(name); }))); }
            if (S.Collections.Count > 0) m.Items.Add(new Separator());
            m.Items.Add(MI("New collection...", "plus", () =>
            {
                var n = ((askName ?? AskName)("New collection") ?? "").Trim(); if (n.Length == 0) return;
                if (n.Length > 24) n = n.Substring(0, 24);
                var existing = S.Collections.FirstOrDefault(x => string.Equals(x, n, StringComparison.OrdinalIgnoreCase)) ?? n;
                BulkChange("Added " + Count(Picked()) + " to " + existing, d => { if (!d.Tags.Contains(existing)) d.Tags.Add(existing); }, existing);
            }));
            return m;
        }
        ContextMenu RemoveMenu()
        {
            var m = new ContextMenu(); var all = Picked();
            foreach (var c in S.Collections.Where(c => all.Any(g => S.For(g.Id).Tags.Contains(c)))) { var name = c; m.Items.Add(MI(c, "tag", () => BulkChange("Took " + Count(Picked()) + " out of " + name, d => d.Tags.Remove(name)))); }
            if (m.Items.Count == 0) m.Items.Add(new MenuItem { Header = "They aren't in a collection", IsEnabled = false });
            return m;
        }
        ContextMenu StatusMenu()
        {
            var m = new ContextMenu();
            foreach (var st in Statuses.Where(x => x[0] != "")) { var k = st[0]; var label = st[1]; m.Items.Add(MI(label, "flag-checkered", () => BulkChange("Set " + Count(Picked()) + " to " + label.ToLowerInvariant(), d => SetStatusData(d, k)))); }
            m.Items.Add(new Separator());
            m.Items.Add(MI("No status", "xmark", () => BulkChange("Cleared the status of " + Count(Picked()), d => SetStatusData(d, ""))));
            return m;
        }
        ContextMenu FavMenu()
        {
            var m = new ContextMenu();
            m.Items.Add(MI("Add to favorites", "star", () => BulkChange("Made " + Count(Picked()) + " favorites", d => d.Favorite = true)));
            m.Items.Add(MI("Remove from favorites", "star", () => BulkChange("Took " + Count(Picked()) + " out of favorites", d => d.Favorite = false)));
            return m;
        }

        // ---- one bulk change, remembered so it can be undone (collections, status, favorite and hidden of each picked game)
        void BulkChange(string what, Action<GameData> change) { BulkChange(what, change, null); }
        void BulkChange(string what, Action<GameData> change, string newCollection) { BulkChange(what, change, newCollection, null); }
        void BulkChange(string what, Action<GameData> change, string newCollection, Action<List<Game>> also)   // v2.36: also = a change outside each game's data (Up next)
        {
            var all = Picked(); if (all.Count == 0) return;
            var u = new BulkUndo { What = what, Collections = S.Collections.ToList(), UpNext = S.UpNext.ToList() };
            foreach (var g in all) { var d = S.For(g.Id); u.Was[g.Id] = new object[] { d.Tags.ToList(), d.Status ?? "", d.Favorite, d.Hidden, d.StatusAt ?? "" }; }
            if (newCollection != null && !S.Collections.Contains(newCollection)) S.Collections.Add(newCollection);
            foreach (var g in all) change(S.For(g.Id));
            if (also != null) also(all);
            foreach (var g in all) if (Finished(S.For(g.Id).Status)) S.UpNext.Remove(g.Id);   // v2.36: beaten / completed games leave Up next
            lastBulk = u; bulkShown = true; S.Save();
            RebuildChips(); RebuildGrid(); ShowHero(); UpdateTrayMenu();
            Status(what + ". Undo puts it back (Ctrl+Z).");
        }
        void UndoBulk()
        {
            var u = lastBulk; if (u == null) return;
            foreach (var kv in u.Was)
            {
                var d = S.For(kv.Key);
                d.Tags = ((List<string>)kv.Value[0]).ToList(); d.Status = (string)kv.Value[1]; d.Favorite = (bool)kv.Value[2]; d.Hidden = (bool)kv.Value[3];
                if (kv.Value.Length > 4) d.StatusAt = (string)kv.Value[4];
            }
            S.Collections = u.Collections.ToList();
            if (u.UpNext != null) S.UpNext = u.UpNext.ToList();   // v2.36
            lastBulk = null; S.Save();
            RebuildChips(); RebuildGrid(); ShowHero(); UpdateTrayMenu();
            Status("Undone: " + u.What + ".");
        }

        // a name for a new collection (a small dialog)
        string AskName(string title)
        {
            var w = new Window { Title = title, Width = 340, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = this, ShowInTaskbar = false,
                Background = (Brush)FindResource("Bg"), Foreground = (Brush)FindResource("Text"), FontFamily = FontFamily, FontSize = 12.5 };
            HallowLook.Dress(w);
            var sp = new StackPanel { Margin = new Thickness(20, 16, 20, 16) };
            sp.Children.Add(new TextBlock { Text = "Name", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) });
            var box = new TextBox { Style = (Style)FindResource("Field"), MaxLength = 24 }; sp.Children.Add(box);
            var foot = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            var cancel = new Button { Content = "Cancel", Style = (Style)FindResource("Btn"), Margin = new Thickness(0, 0, 8, 0), IsCancel = true };
            var ok = new Button { Content = "Add", Style = (Style)FindResource("Accent"), MinWidth = 84, IsDefault = true };
            ok.Click += (s, e) => w.DialogResult = true;
            foot.Children.Add(cancel); foot.Children.Add(ok); sp.Children.Add(foot);
            w.Content = sp; w.Loaded += (s, e) => box.Focus();
            return w.ShowDialog() == true ? box.Text : null;
        }
    }
}
