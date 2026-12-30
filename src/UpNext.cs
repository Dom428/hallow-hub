// Hallow Hub v2.36 - Up next: the games you want to play next, in your order. "Add to Up next" on any game (its menu, the game
// page's More menu, the bulk bar for many at once), a shelf on the Library home you drag to reorder (or right-click: to the front,
// earlier, later, off the list), the same queue in Big Picture. Beating or completing a game takes it off Up next and offers the
// next one on its page. Only Hub's own list changes (hub.json) - nothing is installed, started or bought.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace HallowHub
{
    public partial class HubWindow
    {
        StackPanel upNextShelf; WrapPanel upNextRow; TextBlock upNextHint; Border upNextOffer; TextBlock upNextOfferText; Button upNextOfferPlay, upNextOfferOpen;
        string offerFor, offerNext;   // the game you just finished, and the one offered after it
        Point dragFrom; string dragId;

        // ---- the queue (ids in hub.json; games that aren't in the library right now are kept, just not shown)
        List<Game> UpNextGames()
        {
            var r = new List<Game>();
            foreach (var id in S.UpNext) { var g = games.FirstOrDefault(x => x.Id == id); if (g != null && !S.For(g.Id).Hidden && !r.Contains(g)) r.Add(g); }
            return r;
        }
        bool InUpNext(Game g) { return g != null && S.UpNext.Contains(g.Id); }
        void AddUpNext(IEnumerable<Game> list, bool front)
        {
            var ids = list.Where(x => x != null).Select(x => Main(x).Id).Distinct().ToList();
            if (front) { S.UpNext.RemoveAll(ids.Contains); S.UpNext.InsertRange(0, ids); }
            else foreach (var id in ids) if (!S.UpNext.Contains(id)) S.UpNext.Add(id);
        }
        // moves a game to a place among the games the shelf shows (hidden / missing ones keep their spot at the end)
        void MoveUpNext(string id, int to)
        {
            var shown = UpNextGames().Select(x => x.Id).ToList(); int from = shown.IndexOf(id); if (from < 0) return;
            to = Math.Max(0, Math.Min(shown.Count - 1, to)); if (to == from) return;
            shown.RemoveAt(from); shown.Insert(to, id);
            var rest = S.UpNext.Where(x => !shown.Contains(x)).ToList();
            S.UpNext = shown.Concat(rest).ToList(); S.Save();
            RebuildUpNext();
        }
        void ToggleUpNext(Game g)
        {
            if (g == null) return;
            if (InUpNext(g)) { S.UpNext.Remove(g.Id); Status(g.Name + " is off Up next."); }
            else { AddUpNext(new[] { g }, false); var n = UpNextGames().IndexOf(g) + 1; Status(g.Name + " is on Up next" + (n > 0 ? " (#" + n + ")" : "") + "."); }
            S.Save(); RebuildUpNext(); ShowUpNextOffer(); UpdateTrayMenu();
        }
        // the bulk bar's menu
        ContextMenu UpNextMenu()
        {
            var m = new ContextMenu();
            m.Items.Add(MI("Add to Up next", "list", () => BulkChange("Added " + Count(Picked()) + " to Up next", d => { }, null, all => AddUpNext(VisibleOrder(all), false))));
            m.Items.Add(MI("Add to the front of Up next", "list", () => BulkChange("Put " + Count(Picked()) + " at the front of Up next", d => { }, null, all => AddUpNext(VisibleOrder(all), true))));
            var off = MI("Take off Up next", "xmark", () => BulkChange("Took " + Count(Picked()) + " off Up next", d => { }, null, all => S.UpNext.RemoveAll(id => all.Any(x => x.Id == id))));
            off.IsEnabled = Picked().Any(InUpNext);
            m.Items.Add(off);
            return m;
        }
        // picked games in the order the library shows them
        List<Game> VisibleOrder(List<Game> l) { var v = Visible(); return l.OrderBy(x => { var i = v.IndexOf(x); return i < 0 ? int.MaxValue : i; }).ToList(); }

        // a game beaten or completed: off Up next, and the next one offered on its page
        void FinishedGame(Game g)
        {
            var was = InUpNext(g); S.UpNext.Remove(g.Id); S.Save();
            var next = UpNextGames().FirstOrDefault(x => x != g);
            offerFor = next != null ? g.Id : null; offerNext = next != null ? next.Id : null;
            RebuildUpNext(); ShowUpNextOffer();
            if (next != null) Status("Nice - " + g.Name + " is " + StatusName(S.For(g.Id).Status).ToLowerInvariant() + ". Up next: " + next.Name + ".");
            else if (was) Status("Nice - " + g.Name + " is off Up next. Nothing else is lined up.");
        }

        // ---- the shelf on the Library home
        FrameworkElement BuildUpNextShelf()
        {
            upNextShelf = new StackPanel { Margin = new Thickness(PadX, 20, PadX, 0), Visibility = Visibility.Collapsed };
            var head = new DockPanel();
            upNextHint = new TextBlock { FontSize = 11, Foreground = (Brush)FindResource("Muted"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6, 0, 10) };
            DockPanel.SetDock(upNextHint, Dock.Right); head.Children.Add(upNextHint);
            head.Children.Add(SectionLabel("UP NEXT", "list"));
            upNextShelf.Children.Add(head);
            upNextRow = new WrapPanel { Margin = new Thickness(-6, 0, -6, 0), AllowDrop = true, Background = Brushes.Transparent };
            upNextRow.DragOver += (s, e) => { e.Effects = e.Data.GetDataPresent("HallowUpNext") ? DragDropEffects.Move : DragDropEffects.None; e.Handled = true; };
            upNextRow.DragLeave += (s, e) => ShowDropMark(null, false);
            upNextShelf.Children.Add(upNextRow);
            return upNextShelf;
        }
        void RebuildUpNext()
        {
            if (upNextRow == null) return;
            upNextRow.Children.Clear();
            var list = UpNextGames();
            bool home = S.Filter == "all" && (search == null || search.Text.Trim().Length == 0);
            upNextShelf.Visibility = home && list.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            upNextHint.Text = list.Count == 1 ? "1 game" : list.Count + " games  ·  drag to reorder";
            for (int i = 0; i < list.Count; i++) upNextRow.Children.Add(UpNextTile(list[i], i));
        }
        Border UpNextTile(Game g, int i)
        {
            const double W = 104, H = 156;
            var t = new Border { Width = W + 12, Padding = new Thickness(6, 4, 6, 4), CornerRadius = new CornerRadius(12), Background = Brushes.Transparent, Cursor = Cursors.Hand, Tag = g, AllowDrop = true,
                ToolTip = g.Name + "\n#" + (i + 1) + " on Up next - click to open, drag to move, right-click for more" };
            var sp = new StackPanel();
            var pic = new Grid { Width = W, Height = H, Clip = new RectangleGeometry(new Rect(0, 0, W, H), 12, 12) };
            var art = Img(g.Cover, 220);
            if (art != null) pic.Children.Add(new Image { Source = art, Stretch = Stretch.UniformToFill });
            else
            {
                pic.Children.Add(new Rectangle { Fill = (Brush)FindResource("Panel") });
                pic.Children.Add(new TextBlock { Text = g.Name, FontSize = 12, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Margin = new Thickness(8), VerticalAlignment = VerticalAlignment.Center });
            }
            pic.Children.Add(new Border { MinWidth = 22, Height = 22, CornerRadius = new CornerRadius(11), Padding = new Thickness(6, 0, 6, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(6),
                Background = i == 0 ? BF("#F07820") : new SolidColorBrush(Color.FromArgb(200, 0x0F, 0x11, 0x14)),
                Child = new TextBlock { Text = (i + 1).ToString(), FontSize = 11, FontWeight = FontWeights.Bold, Foreground = i == 0 ? B("#1A0E04") : BD("#ECEEF1"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } });
            sp.Children.Add(pic);
            sp.Children.Add(new TextBlock { Text = g.Name, FontSize = 11.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(1, 6, 0, 0) });
            var st = S.For(g.Id).Status;
            sp.Children.Add(new TextBlock { Text = IsRunning(g) ? "Playing now" : st != "" ? StatusName(st) : Total(g) < 1 ? "Not started" : HubSettings.Duration(Total(g)), FontSize = 10.5, Foreground = (Brush)FindResource("Muted"), TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(1, 1, 0, 0) });
            t.Child = sp;
            t.MouseEnter += (s, e) => t.Background = (Brush)FindResource("PanelHi");
            t.MouseLeave += (s, e) => t.Background = Brushes.Transparent;
            // drag to reorder: press, move a few pixels, drop on another tile (before it, or after it on its right half)
            t.PreviewMouseLeftButtonDown += (s, e) => { dragFrom = e.GetPosition(upNextRow); dragId = g.Id; };
            t.PreviewMouseMove += (s, e) =>
            {
                if (e.LeftButton != MouseButtonState.Pressed || dragId != g.Id) return;
                var p = e.GetPosition(upNextRow);
                if (Math.Abs(p.X - dragFrom.X) < 6 && Math.Abs(p.Y - dragFrom.Y) < 6) return;
                var id = dragId; dragId = null;
                t.Opacity = 0.5;
                try { DragDrop.DoDragDrop(t, new DataObject("HallowUpNext", id), DragDropEffects.Move); } catch { }
                t.Opacity = 1; ShowDropMark(null, false);
            };
            t.DragOver += (s, e) =>
            {
                if (!e.Data.GetDataPresent("HallowUpNext")) return;
                e.Effects = DragDropEffects.Move; e.Handled = true;
                ShowDropMark(t, e.GetPosition(t).X > t.ActualWidth / 2);
            };
            t.Drop += (s, e) =>
            {
                var id = e.Data.GetData("HallowUpNext") as string; ShowDropMark(null, false); if (id == null) return;
                e.Handled = true;
                var shown = UpNextGames().Select(x => x.Id).ToList(); int target = shown.IndexOf(g.Id), from = shown.IndexOf(id);
                if (target < 0 || from < 0 || id == g.Id) return;
                bool after = e.GetPosition(t).X > t.ActualWidth / 2;
                int to = target + (after ? 1 : 0); if (from < to) to--;
                MoveUpNext(id, to);
                var mg = games.FirstOrDefault(x => x.Id == id); if (mg != null) Status(mg.Name + " is #" + (to + 1) + " on Up next.");
            };
            t.MouseLeftButtonUp += (s, e) => { dragId = null; Open(g); };
            t.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) { Select(g); Play(g); } };
            t.ContextMenu = UpNextTileMenu(g, i);
            return t;
        }
        ContextMenu UpNextTileMenu(Game g, int i)
        {
            var m = new ContextMenu(); int n = UpNextGames().Count;
            m.Items.Add(MI("Play", "play", () => { Select(g); Play(g); }));
            var front = MI("Move to the front", "arrow-down-wide-short", () => MoveUpNext(g.Id, 0)); front.IsEnabled = i > 0; m.Items.Add(front);
            var earlier = MI("Move earlier", "minus", () => MoveUpNext(g.Id, i - 1)); earlier.IsEnabled = i > 0; m.Items.Add(earlier);
            var later = MI("Move later", "plus", () => MoveUpNext(g.Id, i + 1)); later.IsEnabled = i < n - 1; m.Items.Add(later);
            m.Items.Add(new Separator());
            m.Items.Add(MI("Take off Up next", "xmark", () => ToggleUpNext(g)));
            return m;
        }
        // a thin accent line where a dragged game would land
        void ShowDropMark(Border over, bool after)
        {
            foreach (var b in upNextRow.Children.OfType<Border>()) { b.BorderThickness = new Thickness(0); b.BorderBrush = null; }
            if (over == null) return;
            over.BorderBrush = B("#F07820"); over.BorderThickness = after ? new Thickness(0, 0, 2, 0) : new Thickness(2, 0, 0, 0);
        }

        // ---- on a game's page after you beat it: the next one, one click away
        FrameworkElement BuildUpNextOffer()
        {
            var dp = new DockPanel();
            var close = new Button { Content = "x", Tag = "icon", Width = 28, Height = 28, Padding = new Thickness(0), Style = (Style)FindResource("Ghost"), ToolTip = "Not now", VerticalAlignment = VerticalAlignment.Center };
            close.Click += (s, e) => { offerFor = null; offerNext = null; ShowUpNextOffer(); };
            DockPanel.SetDock(close, Dock.Right); dp.Children.Add(close);
            upNextOfferPlay = new Button { Content = "Play", Style = (Style)FindResource("Ghost"), Margin = new Thickness(6, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center };
            upNextOfferPlay.Click += (s, e) => { var n = games.FirstOrDefault(x => x.Id == offerNext); offerFor = null; offerNext = null; if (n != null) { Open(n); Play(n); } };
            upNextOfferOpen = new Button { Content = "Open", Style = (Style)FindResource("Ghost"), Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            upNextOfferOpen.Click += (s, e) => { var n = games.FirstOrDefault(x => x.Id == offerNext); offerFor = null; offerNext = null; if (n != null) Open(n); };
            DockPanel.SetDock(upNextOfferPlay, Dock.Right); DockPanel.SetDock(upNextOfferOpen, Dock.Right);
            dp.Children.Add(upNextOfferPlay); dp.Children.Add(upNextOfferOpen);
            var ic = Icons.Make("flag-checkered", 13, BI("#6ED28C")); ic.Margin = new Thickness(2, 0, 12, 0); ic.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(ic, Dock.Left); dp.Children.Add(ic);
            upNextOfferText = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
            dp.Children.Add(upNextOfferText);
            upNextOffer = new Border { Background = (Brush)FindResource("Panel"), CornerRadius = new CornerRadius(16), Padding = new Thickness(14, 8, 8, 8), Margin = new Thickness(PadX, 10, PadX, 0), Child = dp, Visibility = Visibility.Collapsed };
            return upNextOffer;
        }
        void ShowUpNextOffer()
        {
            if (upNextOffer == null) return;
            var next = offerNext == null ? null : games.FirstOrDefault(x => x.Id == offerNext);
            bool show = sel != null && sel.Id == offerFor && next != null;
            upNextOffer.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (!show) return;
            upNextOfferText.Inlines.Clear();
            upNextOfferText.Inlines.Add(new System.Windows.Documents.Run("Nice - " + sel.Name + " is " + StatusName(S.For(sel.Id).Status).ToLowerInvariant() + ".  Up next: ") { Foreground = (Brush)FindResource("Muted") });
            upNextOfferText.Inlines.Add(new System.Windows.Documents.Run(next.Name) { FontWeight = FontWeights.SemiBold });
            upNextOfferPlay.IsEnabled = !IsRunning(next);
            upNextOfferPlay.ToolTip = "Play " + next.Name; upNextOfferOpen.ToolTip = "Open " + next.Name + "'s page";
        }
    }
}
