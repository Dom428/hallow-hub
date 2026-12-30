// Hallow Hub v2.36 - Big Picture's cards, next to the selected game: its achievements (Steam's own files), your Up next queue and
// your week of play. Made for the controller: Up (d-pad / stick / arrow key) moves into the cards, Left / Right between them and the
// Up next games, A on an Up next game jumps to it in the cover row, Down or B goes back to the covers.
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
        StackPanel bigCards; readonly List<Border> bigFocus = new List<Border>(); readonly List<Action> bigActs = new List<Action>();
        int bigCardIdx = -1;   // -1: the cover row has the focus
        Action<Game> bigJump;   // set by Big Picture: show a game in the cover row
        public bool BigCardsFocused { get { return bigCardIdx >= 0; } }

        FrameworkElement BuildBigCards()
        {
            bigCards = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(24, 0, 0, 26) };
            return bigCards;
        }
        Brush BigCardBg() { return HallowLook.Light ? new SolidColorBrush(Color.FromArgb(225, 0xFF, 0xFF, 0xFF)) : new SolidColorBrush(Color.FromArgb(185, 0x18, 0x1B, 0x20)); }
        Border BigCard(string title, string right, out StackPanel body)
        {
            var b = new Border { Width = 300, Height = 214, CornerRadius = new CornerRadius(16), Background = BigCardBg(), Padding = new Thickness(20, 16, 20, 16), Margin = new Thickness(18, 0, 0, 0), BorderThickness = new Thickness(3), BorderBrush = Brushes.Transparent };
            var sp = new StackPanel();
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            if (right != null) { var r = new TextBlock { Text = right, FontSize = 14, Foreground = B("#8F959F"), VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(r, Dock.Right); head.Children.Add(r); }
            head.Children.Add(new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeights.Bold, Foreground = B("#8F959F"), VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(head);
            body = new StackPanel(); sp.Children.Add(body);
            b.Child = sp; return b;
        }
        Brush BigSoft() { return HallowLook.Light ? (Brush)FindResource("Muted") : B("#B9B1C8"); }
        TextBlock BigMuted(string t, double size) { return new TextBlock { Text = t, FontSize = size, Foreground = BigSoft(), TextWrapping = TextWrapping.Wrap }; }

        // the three cards for the game Big Picture shows
        void FillBigCards(Game g)
        {
            if (bigCards == null) return;
            bigCards.Children.Clear(); bigFocus.Clear(); bigActs.Clear();
            // ---- achievements
            StackPanel body; var ach = BigCard("ACHIEVEMENTS", null, out body);
            var set = g == null ? null : AchOf(g); var known = g == null ? null : AchKnown(g);
            if (known != null)
            {
                var big = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
                big.Children.Add(new TextBlock { Text = known.Unlocked.ToString(), FontSize = 40, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Bottom });
                big.Children.Add(new TextBlock { Text = " of " + known.Total, FontSize = 20, Foreground = BigSoft(), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(4, 0, 0, 7) });
                big.Children.Add(new TextBlock { Text = "  " + Math.Floor(known.Pct) + "%", FontSize = 20, FontWeight = FontWeights.SemiBold, Foreground = known.Unlocked == known.Total ? B("#6ED28C") : B("#F07820"), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(6, 0, 0, 7) });
                body.Children.Add(big);
                body.Children.Add(Bar(known.Unlocked / (double)known.Total, 8));
                var last = known.Recent(1).FirstOrDefault();
                var lt = BigMuted(last == null ? "None unlocked yet." : "Last: " + last.Name + (last.When != null ? ", " + HubSettings.Ago(last.When).ToLowerInvariant() : ""), 15);
                lt.Margin = new Thickness(0, 14, 0, 0); lt.TextWrapping = TextWrapping.NoWrap; lt.TextTrimming = TextTrimming.CharacterEllipsis; body.Children.Add(lt);
            }
            else body.Children.Add(BigMuted(set != null && set.Problem != null ? "Open this game's achievements in Steam once - Steam keeps them on this PC after that." : "No Steam achievements for this game.", 16));
            AddBigFocus(ach, null);
            bigCards.Children.Add(ach);
            // ---- Up next
            var queue = UpNextGames();
            var up = BigCard("UP NEXT", queue.Count > 0 ? queue.Count + (queue.Count == 1 ? " game" : " games") : null, out body);
            foreach (var q in queue.Take(3))
            {
                var qg = q;
                var row = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(-6, 0, -6, 2), BorderThickness = new Thickness(2), BorderBrush = Brushes.Transparent, Background = Brushes.Transparent, Cursor = Cursors.Hand, Tag = "row" };
                var dp = new DockPanel();
                var th = new Grid { Width = 58, Height = 27, Margin = new Thickness(0, 0, 10, 0), Clip = new RectangleGeometry(new Rect(0, 0, 58, 27), 4, 4) };
                var art = Img(q.Header, 160) ?? Img(q.Cover, 100);
                if (art != null) th.Children.Add(new Image { Source = art, Stretch = Stretch.UniformToFill }); else th.Children.Add(new Rectangle { Fill = new SolidColorBrush(Accent(q)) { Opacity = 0.4 } });
                DockPanel.SetDock(th, Dock.Left); dp.Children.Add(th);
                dp.Children.Add(new TextBlock { Text = q.Name, FontSize = 16, FontWeight = q == g ? FontWeights.Bold : FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
                row.Child = dp;
                row.MouseLeftButtonUp += (s, e) => { if (bigJump != null) bigJump(qg); };
                body.Children.Add(row);
                AddBigFocus(row, () => { bigCardIdx = -1; PaintBigFocus(); if (bigJump != null) bigJump(qg); });
            }
            if (queue.Count > 3) { var more = BigMuted("+ " + (queue.Count - 3) + " more", 13); more.Margin = new Thickness(0, 2, 0, 0); body.Children.Add(more); }
            if (queue.Count == 0) { body.Children.Add(BigMuted("Nothing lined up. Add games to Up next from their menu in Hub.", 16)); AddBigFocus(up, null); }
            bigCards.Children.Add(up);
            // ---- your week
            var today = (snapNow ?? DateTime.Now).Date; var per = new List<double>();
            for (int i = 6; i >= 0; i--) { var day = today.AddDays(-i); per.Add(S.Games.Values.Sum(x => x.MinutesOn(day))); }
            var wk = BigCard("THIS WEEK", null, out body);
            body.Children.Add(new TextBlock { Text = per.Sum() < 1 ? "0 min" : HubSettings.Duration(per.Sum()), FontSize = 30, FontWeight = FontWeights.Bold, Margin = new Thickness(0, -2, 0, 8) });
            var chart = new Grid { Height = 70 };
            double mx = Math.Max(30, per.Max());
            var fill = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            fill.GradientStops.Add(new GradientStop(C("#FF9A45"), 0)); fill.GradientStops.Add(new GradientStop(C("#F05A8C"), 1));
            var labels = new Grid { Margin = new Thickness(0, 4, 0, 0) };
            for (int i = 0; i < 7; i++)
            {
                chart.ColumnDefinitions.Add(new ColumnDefinition()); labels.ColumnDefinitions.Add(new ColumnDefinition());
                var bar = new Border { Height = per[i] < 1 ? 4 : Math.Max(8, per[i] / mx * 68), VerticalAlignment = VerticalAlignment.Bottom, CornerRadius = new CornerRadius(4), Margin = new Thickness(4, 0, 4, 0),
                    Background = per[i] < 1 ? (Brush)new SolidColorBrush(Color.FromArgb(70, 0x8F, 0x95, 0x9F)) : fill };
                Grid.SetColumn(bar, i); chart.Children.Add(bar);
                var dl = new TextBlock { Text = i == 6 ? "Today" : today.AddDays(i - 6).ToString("ddd").Substring(0, 2), FontSize = 11.5, Foreground = B("#8F959F"), HorizontalAlignment = HorizontalAlignment.Center };
                Grid.SetColumn(dl, i); labels.Children.Add(dl);
            }
            body.Children.Add(chart); body.Children.Add(labels);
            AddBigFocus(wk, null);
            bigCards.Children.Add(wk);
            if (bigCardIdx >= bigFocus.Count) bigCardIdx = bigFocus.Count - 1;
            PaintBigFocus();
        }
        void AddBigFocus(Border b, Action act) { bigFocus.Add(b); bigActs.Add(act); }
        void PaintBigFocus()
        {
            for (int i = 0; i < bigFocus.Count; i++)
            {
                bool on = i == bigCardIdx; var b = bigFocus[i];
                b.BorderBrush = on ? B("#F07820") : Brushes.Transparent;
                if ((b.Tag as string) == "row") b.Background = on ? (Brush)new SolidColorBrush(Color.FromArgb(50, 0xF0, 0x78, 0x20)) : Brushes.Transparent;   // an Up next row
            }
        }
        // the controller / keyboard while the cards have the focus: true when the key was used
        bool BigCardsKey(string k)
        {
            if (k == "up") { if (bigCardIdx < 0 && bigFocus.Count > 0) { var first = bigActs.FindIndex(a => a != null); bigCardIdx = first >= 0 ? first : 0; PaintBigFocus(); } return true; }
            if (bigCardIdx < 0) return false;
            if (k == "left") { bigCardIdx = Math.Max(0, bigCardIdx - 1); PaintBigFocus(); return true; }
            if (k == "right") { bigCardIdx = Math.Min(bigFocus.Count - 1, bigCardIdx + 1); PaintBigFocus(); return true; }
            if (k == "down" || k == "back") { bigCardIdx = -1; PaintBigFocus(); return true; }
            if (k == "a") { var act = bigCardIdx < bigActs.Count ? bigActs[bigCardIdx] : null; if (act != null) act(); return true; }
            return true;   // the cards keep everything else while they have the focus
        }
    }
}
