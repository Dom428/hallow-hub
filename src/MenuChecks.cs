// Hallow Hub v2.32.1 - menus with submenus (Steam account, Pick one from..., Links) and the Overlay card's switch, drawn and checked
// by --snap into menus-2321-*.png, overlay-card-*.png and menus-2321-checks.txt ("ok" / "FAIL" per line, the count at the end).
// Test runs only: the Steam accounts are SteamAccounts.TestAccounts (never loginusers.vdf or the registry), no account is ever
// switched, Steam is never started, and no menu or pop-up is opened on screen - each is laid out and drawn on its own.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace HallowHub
{
    public partial class HubWindow
    {
        Button moreBtn;

        static MenuItem Item(ItemsControl m, string startsWith) { return m.Items.OfType<MenuItem>().FirstOrDefault(x => (x.Header as string ?? "").StartsWith(startsWith)); }
        static T Part<T>(MenuItem mi, string name) where T : class { mi.ApplyTemplate(); return mi.Template == null ? null : mi.Template.FindName(name, mi) as T; }
        static FrameworkElement Laid(FrameworkElement el)
        {
            el.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); el.Arrange(new Rect(el.DesiredSize)); el.UpdateLayout(); return el;
        }
        // shows an item the way it looks under the mouse while its submenu is open (IsHighlighted has no public setter)
        static void Highlight(MenuItem mi)
        {
            var f = typeof(MenuItem).GetField("IsHighlightedPropertyKey", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            var key = f == null ? null : f.GetValue(null) as DependencyPropertyKey; if (key != null) mi.SetValue(key, true);
        }
        // the More menu under the ••• button, and (open) one of its submenus to the right - or to the left when the window's edge is near
        Func<UIElement, IList<Tuple<UIElement, Point>>> MenuOver(string open, double width)
        {
            return host =>
            {
                var r = new List<Tuple<UIElement, Point>>();
                var cm = MoreMenu(); Laid(cm);
                var p = moreBtn.TranslatePoint(new Point(0, moreBtn.ActualHeight), host);
                double mx = Math.Min(p.X, width - 6 - cm.DesiredSize.Width), my = p.Y + 2;
                r.Add(Tuple.Create((UIElement)cm, new Point(mx, my)));
                var mi = open == null ? null : Item(cm, open);
                if (mi != null)
                {
                    Highlight(mi); Laid(cm);
                    var pop = Part<Popup>(mi, "PART_Popup"); var sub = pop == null ? null : pop.Child as FrameworkElement;
                    if (sub != null)
                    {
                        Laid(sub);
                        var at = mi.TranslatePoint(new Point(0, 0), cm);
                        double sx = mx + at.X + mi.ActualWidth + pop.HorizontalOffset, sy = my + at.Y + pop.VerticalOffset;
                        if (sx + sub.DesiredSize.Width > width - 2) sx = mx + at.X - pop.HorizontalOffset - sub.DesiredSize.Width;
                        r.Add(Tuple.Create((UIElement)sub, new Point(sx, sy)));
                    }
                }
                return r;
            };
        }

        // made-up family cards on the game page: Saves, Clips and Overlay (three cards), or all six (compact, like a PC with every app)
        void FakeFamilyRow(bool six, bool overlayRunning)
        {
            var g = sel ?? games[0];
            compactCards = six;
            var ov = new Dictionary<string, object> { { "offGames", new System.Collections.ArrayList() } };
            var cards = new List<Tuple<FrameworkElement, double>> {
                Tuple.Create(SavesCard(g, null, null, false), 1.0), Tuple.Create(ClipsCard(g, null, NamesOf(g), false), 1.5),
                Tuple.Create(OverlayCard(g, ov, NamesOf(g), overlayRunning), OverlayShare) };
            if (six)
            {
                cards.Add(Tuple.Create(GuardTile(new GuardWeek { Running = false, Score = 82, HasReport = true, Delta = 3, Fixed = 1, HardScore = 100 }), 0.85));
                cards.Add(Tuple.Create(ShieldTile(new ShieldInfo { Sharing = true, Today = 1234, Week = 8810 }), 0.85));
                cards.Add(Tuple.Create(AssistTile(new List<AssistPc> { new AssistPc { Name = "Den PC", Online = "waiting" } }), 0.95));
            }
            familyRow.Visibility = Visibility.Visible; familySig = null;
            LayFamilyRow(cards);
        }

        public void SnapMenus2321(string dir)
        {
            var keepSel = sel; var df = games.FirstOrDefault(x => x.Name.StartsWith("Delta")); if (df != null) Select(df);
            ShowLibrary();
            foreach (var w in new[] { new { n = "", w = 1180.0, h = 780.0 }, new { n = "-narrow", w = 960.0, h = 640.0 } })
            {
                Snap.Save(this, System.IO.Path.Combine(dir, "menus-2321-more" + w.n + ".png"), w.w, w.h, MenuOver(null, w.w));
                Snap.Save(this, System.IO.Path.Combine(dir, "menus-2321-steam" + w.n + ".png"), w.w, w.h, MenuOver("Steam account", w.w));
                Snap.Save(this, System.IO.Path.Combine(dir, "menus-2321-pick" + w.n + ".png"), w.w, w.h, MenuOver("Pick one from", w.w));
            }
            // a game's own menu with its Links submenu open
            if (df != null)
                Snap.Save(this, System.IO.Path.Combine(dir, "menus-2321-links.png"), 1180, 780, host =>
                {
                    var cm = GameMenu(df); Laid(cm); var mi = Item(cm, "Links"); var r = new List<Tuple<UIElement, Point>>();
                    var p = new Point(1180 - 40 - cm.DesiredSize.Width - 260, 90);   // high enough for the submenu to fit
                    r.Add(Tuple.Create((UIElement)cm, p));
                    if (mi != null) { Highlight(mi); Laid(cm); var pop = Part<Popup>(mi, "PART_Popup"); var sub = (FrameworkElement)pop.Child; Laid(sub); var at = mi.TranslatePoint(new Point(0, 0), cm);
                        r.Add(Tuple.Create((UIElement)sub, new Point(p.X + at.X + mi.ActualWidth + pop.HorizontalOffset, p.Y + at.Y + pop.VerticalOffset))); }
                    return r;
                });
            // the Overlay card's switch: three cards and six (compact), on a normal and a narrow window (tall, so the cards show)
            // (each picture also measures the switch, for Checks2321)
            switchRows.Clear();
            foreach (var six in new[] { false, true })
                foreach (var w in new[] { new { n = "", w = 1180.0 }, new { n = "-narrow", w = 960.0 } })
                {
                    FakeFamilyRow(six, true);
                    var name = (six ? "six cards" : "three cards") + " at " + w.w + " px";
                    Snap.Save(this, System.IO.Path.Combine(dir, "overlay-card-" + (six ? "6" : "3") + w.n + ".png"), w.w, 1150, host => { MeasureSwitch(name); return null; });
                }
            FakeFamilyRow(true, false); Snap.Save(this, System.IO.Path.Combine(dir, "overlay-card-6-off-narrow.png"), 960, 1150);
            ShowFamily(true);
            if (keepSel != null) Select(keepSel);
        }

        public string Checks2321()
        {
            var lines = new List<string>(); int pass = 0, fail = 0;
            Action<bool, string> ok = (cond, name) => { if (cond) pass++; else fail++; lines.Add((cond ? "ok   " : "FAIL ") + name); };
            try
            {
                // ---- test runs never read or switch real Steam accounts
                ok(TestLibrary.On, "test run (HALLOW_FAMILY_TEST set)");
                var list = SteamAccounts.List();
                ok(list.Count == 3 && list.Select(a => a.AccountName).SequenceEqual(SteamAccounts.TestAccounts.Select(a => a.AccountName)), "Steam accounts are the made-up ones: " + string.Join(", ", list.Select(a => a.Persona)));
                var cur = SteamAccounts.Current(list);
                ok(cur != null && cur.Persona == "Hollow", "signed in (made up): " + (cur == null ? "none" : cur.Persona));
                string said = null; bool? done = null;
                SteamAccounts.Switch(list[1], m => said = m, d => done = d);
                ok(done == false && said != null && said.StartsWith("Test run"), "Switch refuses in a test run, right away: " + said);
                ok(Library.SteamPath() == null, "Library.SteamPath() is null in a test run (no registry read)");

                // ---- the More menu: Steam account and Pick one from... open on the right
                var cm = MoreMenu(); Laid(cm);
                var steam = Item(cm, "Steam account");
                ok(steam != null, "More menu has Steam account (made-up accounts)");
                if (steam != null)
                {
                    ok(steam.Role == MenuItemRole.SubmenuHeader, "Steam account is a submenu header (role " + steam.Role + ")");
                    var arrow = Part<Path>(steam, "arrow"); ok(arrow != null && arrow.Visibility == Visibility.Visible, "Steam account shows a chevron");
                    var pop = Part<Popup>(steam, "PART_Popup");
                    ok(pop != null && pop.Placement == PlacementMode.Right, "Steam account has a pop-up placed Right");
                    ok(pop != null && System.Windows.Data.BindingOperations.GetBinding(pop, Popup.IsOpenProperty) != null && System.Windows.Data.BindingOperations.GetBinding(pop, Popup.IsOpenProperty).Path.Path == "IsSubmenuOpen", "the pop-up opens with IsSubmenuOpen");
                    var sub = pop == null ? null : pop.Child as Border;
                    ok(sub != null && sub.CornerRadius.TopLeft == 10 && sub.BorderThickness.Left == 1 && sub.Padding.Left == 4, "the pop-up is drawn like the menu (corner 10, 1 px line, padding 4)");
                    var menuBorder = VisualTreeHelper.GetChildrenCount(cm) > 0 ? VisualTreeHelper.GetChild(cm, 0) as Border : null;
                    ok(sub != null && menuBorder != null && sub.Background.ToString() == menuBorder.Background.ToString() && sub.BorderBrush.ToString() == menuBorder.BorderBrush.ToString(), "the pop-up's colours match the menu's (" + (sub == null ? "?" : sub.Background.ToString()) + ")");
                    ItemsPresenter ip = null; if (sub != null) { Laid(sub); ip = sub.Child as ItemsPresenter; }
                    ok(ip != null && KeyboardNavigation.GetDirectionalNavigation(ip) == KeyboardNavigationMode.Cycle, "the submenu's items: arrow keys cycle through them");
                    var subs = steam.Items.OfType<MenuItem>().ToList();
                    ok(sub != null && sub.ActualHeight > 100 && subs.All(x => x.IsArrangeValid && x.ActualHeight > 0), "the submenu lays out every item (" + subs.Count + ", " + (sub == null ? 0 : Math.Round(sub.ActualHeight)) + " px tall)");
                    var head = subs.FirstOrDefault();
                    ok(head != null && !head.IsEnabled && head.Header as string == "Signed in: Hollow", "the first line is \"Signed in: Hollow\", not clickable");
                    ok(head != null && head.Foreground is SolidColorBrush && ((SolidColorBrush)head.Foreground).Color == ((SolidColorBrush)FindResource("Muted")).Color, "...in muted text (" + (head == null ? "?" : head.Foreground.ToString()) + ")");
                    ok(head != null && head.Opacity == 1, "...not faded out (opacity 1)");
                    var me = subs.FirstOrDefault(x => (x.Header as string ?? "").StartsWith("Hollow "));
                    var check = me == null ? null : Part<Path>(me, "check");
                    ok(me != null && me.IsChecked && check != null && check.Visibility == Visibility.Visible, "the signed-in account has a check mark");
                    var other = subs.FirstOrDefault(x => (x.Header as string ?? "").StartsWith("Pinecone"));
                    ok(other != null && !other.IsChecked && Part<Path>(other, "check").Visibility != Visibility.Visible, "another account has none");
                    var ember = subs.FirstOrDefault(x => (x.Header as string ?? "").StartsWith("Ember"));
                    ok(ember != null && (ember.Header as string).EndsWith("asks for the password"), "an account without a saved password says so");
                    ok(subs.Count > 0 && subs.Last().Header as string == "Sign in with another account...", "the last item: Sign in with another account...");
                    var sep = steam.Items.OfType<Separator>().FirstOrDefault();
                    ok(sep != null && sep.ActualHeight > 0 && sep.ActualHeight <= 12 && VisualTreeHelper.GetChildrenCount(sep) == 1 && VisualTreeHelper.GetChild(sep, 0) is Border, "the line in the submenu uses Hub's separator (" + (sep == null ? 0 : sep.ActualHeight) + " px)");
                    ok(subs.All(x => x.Role == MenuItemRole.SubmenuItem && Part<Path>(x, "arrow").Visibility != Visibility.Visible), "the accounts are plain items (no chevron)");
                }
                var pick = Item(cm, "Pick one from");
                ok(pick != null && pick.Role == MenuItemRole.SubmenuHeader && pick.Items.Count == PickModes.Length, "Pick one from... is a submenu header with " + (pick == null ? 0 : pick.Items.Count) + " ways to pick");
                if (pick != null) { var ps = Part<Popup>(pick, "PART_Popup").Child as FrameworkElement; Laid(ps); ok(ps.ActualHeight > 60, "Pick one from... lays out its submenu (" + Math.Round(ps.ActualHeight) + " px)"); }
                // ---- plain items keep their look
                var big = Item(cm, "Big Picture");
                var bb = big == null ? null : Part<Border>(big, "b");
                ok(big != null && big.Role == MenuItemRole.SubmenuItem && bb != null && bb.Padding == new Thickness(10, 7, 18, 7) && bb.CornerRadius.TopLeft == 6, "a plain item: same padding (10,7,18,7) and corners (6) as before");
                ok(big != null && Part<Path>(big, "arrow").Visibility == Visibility.Collapsed && Part<Path>(big, "check").Visibility == Visibility.Collapsed && Part<ContentPresenter>(big, "icon").Visibility == Visibility.Visible, "a plain item: icon, no chevron, no check mark");
                ok(cm.Items.OfType<MenuItem>().Where(x => x.Items.Count == 0).All(x => x.Role == MenuItemRole.SubmenuItem), "every item without children is a plain item");
                ok(cm.Items.OfType<MenuItem>().Where(x => x.Items.Count > 0).All(x => x.Role == MenuItemRole.SubmenuHeader && Part<Popup>(x, "PART_Popup") != null), "every item with children opens a submenu (" + string.Join(", ", cm.Items.OfType<MenuItem>().Where(x => x.Items.Count > 0).Select(x => x.Header)) + ")");
                // a game's menu: Links
                var g = sel ?? games[0]; var gm = GameMenu(g); Laid(gm); var links = Item(gm, "Links");
                ok(links != null && links.Role == MenuItemRole.SubmenuHeader && Part<Path>(links, "arrow").Visibility == Visibility.Visible, "the game menu's Links is a submenu header with a chevron");

                // ---- the Overlay card's switch: one line, the label takes the room next to the switch
                ok(switchRows.Count == 4, "the Overlay card was measured in " + switchRows.Count + " of 4 layouts (SnapMenus2321)");
                foreach (var s in switchRows)
                {
                    ok(s.Found && s.NoWrap, s.Name + ": the switch's label never wraps");
                    ok(s.LabelH > 0 && s.LabelH < 22, s.Name + ": one line (" + Math.Round(s.LabelH) + " px tall)");
                    ok(Math.Abs(s.LabelW - s.Room) < 1.5, s.Name + ": the label has the rest of the row (" + Math.Round(s.LabelW) + " of " + Math.Round(s.Room) + " px next to the switch; card " + Math.Round(s.CardW) + " px)");
                    ok(s.TextW <= s.Room + 0.5, s.Name + ": \"" + s.Text + "\" fits whole (" + Math.Round(s.TextW) + " px)");
                    ok(s.Tip, s.Name + ": the switch has a tooltip");
                }
            }
            catch (Exception e) { fail++; lines.Add("FAIL exception: " + e); }
            lines.Add(""); lines.Add(pass + " passed, " + fail + " failed");
            return string.Join("\r\n", lines);
        }
        class SwitchRow { public string Name, Text; public bool Found, NoWrap, Tip; public double LabelW, LabelH, Room, TextW, CardW; }
        readonly List<SwitchRow> switchRows = new List<SwitchRow>();
        // the Overlay card's switch as laid out in the window right now
        void MeasureSwitch(string name)
        {
            var r = new SwitchRow { Name = name }; switchRows.Add(r);
            var sw = FindSwitch(familyRow); var label = sw == null ? null : sw.Content as TextBlock; if (label == null) return;
            r.Found = true; r.NoWrap = label.TextWrapping == TextWrapping.NoWrap; r.Tip = sw.ToolTip is string && ((string)sw.ToolTip).Length > 0;
            r.LabelW = label.ActualWidth; r.LabelH = label.ActualHeight; r.Room = sw.ActualWidth - 52;   // the track (40) and its gap (12)
            r.Text = label.Text;
            var full = new TextBlock { Text = label.Text, FontSize = label.FontSize, FontFamily = label.FontFamily, FontWeight = label.FontWeight }; Laid(full); r.TextW = full.DesiredSize.Width;
            var card = familyRow.Children.OfType<FrameworkElement>().FirstOrDefault(c => c.IsAncestorOf(sw)); r.CardW = card == null ? 0 : card.ActualWidth;
        }
        static CheckBox FindSwitch(DependencyObject o)
        {
            var cb = o as CheckBox; if (cb != null) return cb;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { var r = FindSwitch(VisualTreeHelper.GetChild(o, i)); if (r != null) return r; }
            return null;
        }
    }
}
