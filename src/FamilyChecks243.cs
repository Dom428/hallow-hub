// Hallow Hub v2.43 - checks for this round's catch-up (Gear 1.6, Fonts 1.4, Clock 1.6, Switch 1.5, Photos 1.2) on the cards and in the
// tray menu, run by --snap into family-243-checks.txt, plus snapshots of the cards (cards-243*.png) and the submenus (tray-243*.png / .txt).
// Made-up status dictionaries in memory only - no file, pipe, registry or app of this PC is read, and no action is sent.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using WF = System.Windows.Forms;

namespace HallowHub
{
    public static class FamilyChecks243
    {
        static Dictionary<string, object> Raw(string json) { return new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json); }
        public static Dictionary<string, object> St(string app, string json) { return FamilyBoard.Safe(app, Raw(json)); }
        public static AppCard Card(string app, string json) { return FamilyBoard.Describe(app, true, true, null, St(app, json), null); }
        public static readonly DateTime NowLocal = new DateTime(2026, 12, 22, 21, 1, 0, DateTimeKind.Local);
        static string Iso(DateTime t) { return t.ToString("yyyy-MM-ddTHH:mm:ss"); }

        // the made-up statuses (shared with the snapshots)
        public const string GearOld = "{\"running\":true,\"version\":\"1.5\",\"devices\":[{\"kind\":\"mouse\",\"name\":\"G Pro\",\"battery\":64,\"connected\":true},{\"kind\":\"headset\",\"name\":\"Arctis 7\",\"battery\":80,\"connected\":true}]}";
        public const string GearNew = "{\"running\":true,\"version\":\"1.6\",\"devices\":[{\"kind\":\"mouse\",\"name\":\"G Pro\",\"battery\":64,\"connected\":true,\"lowAt\":20,\"timeLeftMinutes\":4320,\"fullInMinutes\":null,\"estimate\":\"about 3 days left\"},"
            + "{\"kind\":\"headset\",\"name\":\"Arctis 7\",\"battery\":80,\"charging\":true,\"connected\":true,\"lowAt\":15,\"timeLeftMinutes\":null,\"fullInMinutes\":40,\"estimate\":\"full in ~40 min\"},"
            + "{\"kind\":\"controller\",\"name\":\"Xbox pad\",\"battery\":90,\"connected\":true,\"lowAt\":20,\"timeLeftMinutes\":null,\"fullInMinutes\":null}]}";
        public const string GearNoEst = "{\"running\":true,\"devices\":[{\"kind\":\"mouse\",\"name\":\"G Pro\",\"battery\":64,\"lowAt\":20,\"timeLeftMinutes\":null,\"fullInMinutes\":null},{\"kind\":\"headset\",\"name\":\"Arctis 7\",\"battery\":80,\"lowAt\":20,\"timeLeftMinutes\":null,\"fullInMinutes\":null}]}";
        public const string ClockOld = "{\"running\":true,\"version\":\"1.5\",\"timers\":1,\"timersRunning\":0,\"timersPaused\":0,\"alarms\":1,\"alarmsOn\":1,\"nextAlarmMinutes\":30,\"ringing\":0,\"reminders\":0}";
        public static string ClockSleepOn() { return "{\"running\":true,\"version\":\"1.6\",\"updated\":\"" + Iso(NowLocal.AddSeconds(-60)) + "\",\"timers\":0,\"timersRunning\":0,\"timersPaused\":0,\"ringing\":0,\"alarms\":0,\"alarmsOn\":0,\"reminders\":0,"
            + "\"focusToday\":3,\"focusMinutesToday\":75,\"sleepTimerOn\":true,\"sleepTimerSeconds\":1500,\"sleepCountdown\":false,\"worldClocksPinned\":2,\"pomodoroOn\":false}"; }
        public const string ClockFocusDay = "{\"running\":true,\"version\":\"1.6\",\"timers\":2,\"timersRunning\":0,\"timersPaused\":0,\"ringing\":0,\"alarms\":0,\"alarmsOn\":0,\"reminders\":0,"
            + "\"focusToday\":3,\"focusMinutesToday\":75,\"sleepTimerOn\":false,\"sleepTimerSeconds\":null,\"sleepCountdown\":false,\"worldClocksPinned\":0,\"pomodoroOn\":false}";
        public const string ClockPomo = "{\"running\":true,\"version\":\"1.6\",\"timers\":1,\"timersRunning\":1,\"nextTimerSeconds\":754,\"timersPaused\":0,\"ringing\":0,\"alarms\":0,\"alarmsOn\":0,\"reminders\":0,"
            + "\"pomodoroOn\":true,\"pomodoroRound\":2,\"pomodoroRounds\":4,\"pomodoroBreak\":false,\"focusToday\":1,\"focusMinutesToday\":25,\"sleepTimerOn\":false}";
        public const string FontsOld = "{\"running\":true,\"version\":\"1.3\",\"families\":412,\"styles\":1388,\"files\":1500,\"systemFiles\":1300,\"userFiles\":200,\"duplicateGroups\":0}";
        public const string FontsNew = "{\"running\":true,\"version\":\"1.4\",\"families\":412,\"styles\":1388,\"files\":1500,\"systemFiles\":1300,\"userFiles\":200,\"duplicateGroups\":0,\"sets\":3,\"setsOn\":1,\"historyEntries\":12}";
        public const string SwitchNew = "{\"running\":true,\"version\":\"1.5\",\"hotkey\":\"Alt+`\",\"replaceAltTab\":false,\"windows\":14,\"monitors\":2,\"switches\":40,\"preview\":true,\"neverGames\":1,\"alwaysGames\":2,\"batchCloses\":3,\"minimizes\":1,\"pinMoves\":4}";
        public static string PhotosNew(bool v12) { return "{\"running\":true,\"photos\":1234,\"videos\":56,\"bytes\":12000000000,\"albums\":4,\"phones\":1,\"lastBackup\":\"" + Iso(DateTime.Now.AddHours(-2)) + "\",\"receiving\":true" + (v12 ? ",\"favourites\":12,\"trash\":3" : "") + "}"; }

        public static string Run()
        {
            var lines = new List<string>(); int pass = 0, fail = 0;
            Action<bool, string> ok = (cond, name) => { if (cond) pass++; else fail++; lines.Add((cond ? "ok   " : "FAIL ") + name); };
            var keepNow = FamilyBoard.ClockNowUtc;
            try
            {
                FamilyBoard.ClockNowUtc = NowLocal.ToUniversalTime();
                // ---- Gear
                var go = Card("Gear", GearOld);
                ok(go.Line == "G Pro 64% \u00B7 Arctis 7 80%" && go.Sub == null && go.LineLevel == 0 && !go.Tip.Contains("left") && !go.Tip.Contains("alerts at"), "Gear 1.5: as before (" + go.Line + ")");
                ok(!FamilyBoard.TrayExtras("Gear", St("Gear", GearOld), null).Any(), "Gear 1.5: nothing added to its tray submenu");
                var gn = Card("Gear", GearNew);
                ok(gn.Line == "G Pro 64% - about 3 days left", "Gear 1.6: the lowest device with its time left (" + gn.Line + ")");
                ok(gn.Sub == "Arctis 7 80% - full in ~40 min \u00B7 1 more", "Gear 1.6: the next one on the second line (" + gn.Sub + ")");
                ok(gn.Tip.Contains("G Pro: 64%, about 3 days left (alerts at 20%)") && gn.Tip.Contains("Arctis 7: 80%, charging, full in ~40 min (alerts at 15%)") && gn.Tip.Contains("Xbox pad: 90% (alerts at 20%)"), "Gear 1.6: every device's estimate and own low level in the tooltip");
                var gt = FamilyBoard.TrayExtras("Gear", St("Gear", GearNew), null);
                ok(gt.Count == 1 && gt[0].Label == "G Pro 64% - about 3 days left" && gt[0].Line == "open" && gt[0].Hide == null, "Gear 1.6: \"G Pro 64% - about 3 days left\" in its tray submenu (opens Gear)");
                var ge = Card("Gear", GearNoEst);
                ok(ge.Line == "G Pro 64% \u00B7 Arctis 7 80%", "Gear 1.6 with no estimate yet: the two lowest, as before");
                ok(FamilyBoard.TrayExtras("Gear", St("Gear", GearNoEst), null).Select(x => x.Label).SequenceEqual(new[] { "G Pro 64% \u00B7 Arctis 7 80%" }), "Gear 1.6 with no estimate yet: the batteries in its submenu");
                ok(Card("Gear", "{\"running\":true,\"devices\":[{\"kind\":\"mouse\",\"battery\":25,\"lowAt\":30,\"timeLeftMinutes\":90,\"fullInMinutes\":null}]}").LineLevel == 2, "Gear 1.6: amber at the device's own low level (25% <= 30%)");
                ok(Card("Gear", "{\"running\":true,\"devices\":[{\"kind\":\"mouse\",\"battery\":25,\"lowAt\":30}]}").LineLevel == 0, "Gear 1.5 (no estimate fields): amber at 20% as before - its lowAt is ignored");
                ok(Card("Gear", "{\"running\":true,\"devices\":[{\"kind\":\"mouse\",\"battery\":40,\"timeLeftMinutes\":95,\"fullInMinutes\":null}]}").Line == "Mouse 40% - about 1 h 40 min left", "Gear 1.6: Gear's own rounding (95 min = 1 h 40 min)");
                var gf = St("Gear", "{\"devices\":[{\"kind\":\"mouse\",\"name\":\"M\",\"battery\":50,\"timeLeftMinutes\":\"lots\",\"fullInMinutes\":-5,\"lowAt\":400,\"estimate\":\"<b>x</b>\",\"id\":\"AA:BB\"}]}");
                var gd = ((List<Dictionary<string, object>>)gf["devices"])[0];
                ok(gd["leftMin"] == null && gd["fullMin"] == null && gd["lowAt"] == null && !gd.ContainsKey("estimate") && !gd.ContainsKey("id"), "Gear: the filter keeps only sane numbers (never Gear's text or an id)");
                ok(FamilyBoard.GearSpan(20) == "20 min" && FamilyBoard.GearSpan(180) == "3 h" && FamilyBoard.GearSpan(4320) == "3 days" && FamilyBoard.GearSpan(1440 * 1) == "24 h" && FamilyBoard.GearSpan(2200) == "2 days", "Gear: spans round like Gear's");

                // ---- Clock
                var co = Card("Clock", ClockOld);
                ok(co.Sub == "Next alarm in 30 min" && !co.Actions.Any(a => a.Line.StartsWith("sleep") || a.Line.StartsWith("invoke sleep")) && !co.Tip.Contains("Focus") && !co.Tip.Contains("pinned"), "Clock 1.5: as before - no sleep timer, no focus (" + co.Sub + ")");
                ok(!FamilyBoard.TrayExtras("Clock", St("Clock", ClockOld), new[] { "open", "timer5" }).Any(), "Clock 1.5: nothing added to its tray submenu");
                var cs = Card("Clock", ClockSleepOn());
                ok(cs.Line == "No timer running" && cs.Sub == "Sleep timer 24 min left", "Clock 1.6: the sleep timer, counted from when Clock wrote it (" + cs.Sub + ")");
                ok(cs.Actions.Any(a => a.Label == "Cancel sleep timer" && a.Line == "sleep cancel" && a.IconOnly && a.Tip.Contains("24 min left")) && !cs.Actions.Any(a => a.Label == "Sleep timer"), "Clock 1.6: Cancel sleep timer (sleep cancel)");
                ok(cs.Tip.Contains("Focus today: 3 sessions, 1 h 15 min") && cs.Tip.Contains("2 world clocks pinned"), "Clock 1.6: focus and pinned clocks in the tooltip");
                var ct = FamilyBoard.TrayExtras("Clock", St("Clock", ClockSleepOn()), new[] { "open", "sleep-cancel", "focus" });
                ok(ct.Count == 2 && ct[0].Label == "Sleep timer 24 min left - Cancel" && ct[0].Line == "sleep cancel" && ct[0].Hide == "sleep-cancel" && ct[1].Label == "Focus: 3 today \u00B7 1 h 15 min" && ct[1].Line == "invoke focus", "Clock 1.6: \"Sleep timer 24 min left - Cancel\" and \"Focus: 3 today\" in its submenu");
                var cf = Card("Clock", ClockFocusDay);
                ok(cf.Sub == "Focus: 3 today \u00B7 1 h 15 min" && cf.Actions.Any(a => a.Label == "Sleep timer" && a.Line == "invoke sleep30"), "Clock 1.6: focus on the second line when nothing else is, and Sleep timer (" + cf.Sub + ")");
                var cft = FamilyBoard.TrayExtras("Clock", St("Clock", ClockFocusDay), new[] { "open", "sleep30" });
                ok(cft.Count == 1 && cft[0].Line == "invoke focus", "Clock 1.6: its own Sleep timer item stays (Hub doesn't add a second)");
                var cft2 = FamilyBoard.TrayExtras("Clock", St("Clock", ClockFocusDay), new[] { "open" });
                ok(cft2.Count == 2 && cft2[0].Label == "Sleep timer 30 min" && cft2[0].Line == "invoke sleep30", "Clock: Start a sleep timer from the submenu when its own menu has none");
                ok(Card("Clock", ClockSleepOn().Replace("\"sleepCountdown\":false", "\"sleepCountdown\":true")).Sub == "Sleep timer ending now", "Clock 1.6: the last-minute countdown");
                var cp = Card("Clock", ClockPomo);
                ok(cp.Line == "Pomodoro 2 of 4 - 12:34 left", "Clock: the pomodoro round on the line (" + cp.Line + ")");
                ok(Card("Clock", ClockPomo.Replace("\"pomodoroBreak\":false", "\"pomodoroBreak\":true")).Line == "Pomodoro break - 12:34 left", "Clock: a pomodoro break");
                ok(Card("Clock", ClockPomo.Replace("\"timersRunning\":1", "\"timersRunning\":2")).Line == "2 timers running - 12:34 left", "Clock: with another timer running too, as before");
                var cr = Card("Clock", ClockSleepOn().Replace("\"ringing\":0", "\"ringing\":1"));
                ok(cr.Actions.Any(a => a.Label == "Dismiss") && !cr.Actions.Any(a => a.Line == "sleep cancel"), "Clock 1.6: while something rings, Dismiss / Snooze only");
                var cl = St("Clock", "{\"sleepTimerSeconds\":\"soon\",\"focusToday\":-1,\"cities\":[\"Paris\"],\"sleepThen\":\"shutdown\"}");
                ok(!cl.ContainsKey("sleepTimerSeconds") && !cl.ContainsKey("focusToday") && !cl.ContainsKey("cities") && !cl.ContainsKey("sleepThen"), "Clock: the filter keeps numbers only (no city, no plan)");

                // ---- Fonts
                var fo = Card("Fonts", FontsOld);
                ok(fo.Sub == "200 fonts installed just for you" && !fo.Actions.Any(a => a.Line == "open sets") && !fo.Tip.Contains("sets"), "Fonts 1.3: as before (" + fo.Sub + ")");
                ok(!FamilyBoard.TrayExtras("Fonts", St("Fonts", FontsOld), new[] { "fonts" }).Any(), "Fonts 1.3: nothing added to its tray submenu");
                var fn = Card("Fonts", FontsNew);
                ok(fn.Sub == "1 activation set on" && fn.Actions.Any(a => a.Label == "Sets" && a.Line == "open sets" && a.IconOnly), "Fonts 1.4: sets on and Sets (open sets)");
                ok(fn.Tip.Contains("Activation sets: 3 (1 on)") && fn.Tip.Contains("History: 12 changes"), "Fonts 1.4: sets and history in the tooltip");
                var ft = FamilyBoard.TrayExtras("Fonts", St("Fonts", FontsNew), new[] { "fonts", "sets", "history" });
                ok(ft.Count == 1 && ft[0].Label == "Fonts: 1 set on" && ft[0].Line == "open sets" && ft[0].Hide == "sets", "Fonts 1.4: \"Fonts: 1 set on\" in its submenu (instead of its own Activation sets line)");
                ok(!FamilyBoard.TrayExtras("Fonts", St("Fonts", FontsNew.Replace("\"setsOn\":1", "\"setsOn\":0")), new[] { "sets" }).Any(), "Fonts 1.4 with no set on: its own Activation sets line only");
                ok(Card("Fonts", FontsNew.Replace("\"duplicateGroups\":0", "\"duplicateGroups\":2")).Sub == "2 duplicates to clean up", "Fonts 1.4: duplicates still come first");
                ok(!St("Fonts", "{\"sets\":1,\"setNames\":[\"Wedding\"],\"lastSet\":\"Wedding\"}").ContainsKey("setNames"), "Fonts: the filter drops set names");

                // ---- Switch
                var so = Card("Switch", "{\"running\":true,\"hotkey\":\"Alt+`\",\"replaceAltTab\":false,\"windows\":14}");
                ok(!so.Tip.Contains("preview") && !so.Tip.Contains("exceptions"), "Switch 1.4: tooltip as before");
                var sn = Card("Switch", SwitchNew);
                ok(sn.Line == "Alt+` to switch windows" && sn.Sub == "Alt+Tab: Windows' own" && sn.Tip.Contains("Larger preview on") && sn.Tip.Contains("Game exceptions: 2 apps always a game, 1 never") && sn.Tip.Contains("closed 3 times, minimized 1 time"), "Switch 1.5: preview, game exceptions and several at once in the tooltip");
                ok(!St("Switch", "{\"neverGames\":[\"game.exe\"],\"preview\":\"yes\"}").Any(), "Switch: the filter drops game lists and odd values");

                // ---- Photos
                var po = Card("Photos", PhotosNew(false));
                ok(po.Sub == "Last backup 2 h ago" && po.Tip.Contains("4 albums") && !po.Tip.Contains("favourite") && !po.Tip.Contains("Trash"), "Photos 1.1: as before (" + po.Sub + ")");
                var pn = Card("Photos", PhotosNew(true));
                ok(pn.Sub == "Last backup 2 h ago \u00B7 3 in Trash" && pn.Tip.Contains("4 albums \u00B7 12 favourites") && pn.Tip.Contains("3 items in Trash - Hallow Photos empties it after 30 days"), "Photos 1.2: favourites and the Trash (" + pn.Sub + ")");
                ok(!FamilyBoard.HasTrayLine("Photos") && !FamilyBoard.HasTrayLine("Switch") && FamilyBoard.HasTrayLine("Gear"), "the tray lines: Gear, Clock and Fonts only");
            }
            catch (Exception e) { fail++; lines.Add("FAIL exception: " + e); }
            finally { FamilyBoard.ClockNowUtc = keepNow; }
            lines.Add(pass + " passed, " + fail + " failed");
            return string.Join("\r\n", lines) + "\r\n";
        }
    }

    public partial class HubWindow
    {
        // the submenus as text, an app's own items made up (like their real "menu" answers)
        static List<Dictionary<string, object>> Items243(params string[] idLabel)
        {
            var r = new List<Dictionary<string, object>>();
            for (int i = 0; i + 1 < idLabel.Length; i += 2) r.Add(new Dictionary<string, object> { { "id", idLabel[i] }, { "label", idLabel[i + 1] } });
            return r;
        }
        static string MenuDump243(WF.ToolStripItem it)
        {
            var sb = new System.Text.StringBuilder();
            Action<WF.ToolStripItem, string> dump = null;
            dump = (x, ind) =>
            {
                var mi = x as WF.ToolStripMenuItem;
                sb.AppendLine(ind + (x is WF.ToolStripSeparator ? "----" : x.Text + (mi != null && mi.Checked ? "  [x]" : "") + (x.Enabled ? "" : "  (disabled)")));
                if (mi != null) foreach (WF.ToolStripItem c in mi.DropDownItems) dump(c, ind + "    ");
            };
            dump(it, "");
            return sb.ToString();
        }
        List<Tuple<string, FamilyApp>> TrayApps243(bool newer)
        {
            var clockItems = Items243("open", "Open Hallow Clock", "-", "-", "timer5", "Timer 5 min", "pomodoro", "Start a pomodoro", newer ? "sleep-cancel" : "stopwatch", newer ? "Cancel the sleep timer" : "Start the stopwatch", "-", "-", "settings", "Settings");
            var fontsItems = Items243("fonts", "Fonts", newer ? "sets" : "recent", newer ? "Activation sets (1 on)" : "Recent", "duplicates", "Duplicates", "settings", "Settings");
            var gearItems = Items243("alerts", "Low-battery alerts", "refresh", "Refresh now", "settings", "Settings");
            return new List<Tuple<string, FamilyApp>> {
                Tuple.Create("Gear", new FamilyApp { App = "Gear", Running = true, Answered = true, Items = gearItems, Status = FamilyChecks243.St("Gear", newer ? FamilyChecks243.GearNew : FamilyChecks243.GearOld) }),
                Tuple.Create("Clock", new FamilyApp { App = "Clock", Running = true, Answered = true, Items = clockItems, Status = FamilyChecks243.St("Clock", newer ? FamilyChecks243.ClockSleepOn() : FamilyChecks243.ClockOld) }),
                Tuple.Create("Fonts", new FamilyApp { App = "Fonts", Running = true, Answered = true, Items = fontsItems, Status = FamilyChecks243.St("Fonts", newer ? FamilyChecks243.FontsNew : FamilyChecks243.FontsOld) }) };
        }
        // run by --snap: the checks above, the tray submenus (text + pictures) and the cards, old and new, wide and narrow
        void Snap243(string dir)
        {
            var keepNow = FamilyBoard.ClockNowUtc; FamilyBoard.ClockNowUtc = FamilyChecks243.NowLocal.ToUniversalTime();
            try
            {
                var res = FamilyChecks243.Run();
                // the tray: the same submenu with the status (new) and without it (what an older app gets) - and an older app's must not change
                var sb = new System.Text.StringBuilder(); int pass = 0, fail = 0;
                foreach (var newer in new[] { false, true })
                    foreach (var t in TrayApps243(newer))
                    {
                        var with = MenuDump243(FamilyMenuFor(t.Item2));
                        var bare = new FamilyApp { App = t.Item2.App, Running = true, Answered = true, Items = t.Item2.Items, Status = null };
                        var without = MenuDump243(FamilyMenuFor(bare));
                        sb.AppendLine("== " + t.Item1 + (newer ? " (new)" : " (older)")); sb.Append(with); sb.AppendLine();
                        if (!newer) { if (with == without) pass++; else { fail++; sb.AppendLine("FAIL: the older app's submenu changed"); } }
                        RenderMenu243(FamilyMenuFor(t.Item2) as WF.ToolStripMenuItem, Path.Combine(dir, "tray-243-" + t.Item1.ToLowerInvariant() + (newer ? "" : "-older") + ".png"));
                    }
                var clockNew = MenuDump243(FamilyMenuFor(TrayApps243(true)[1].Item2)); var fontsNew = MenuDump243(FamilyMenuFor(TrayApps243(true)[2].Item2));
                if (clockNew.Contains("Sleep timer 24 min left - Cancel") && !clockNew.Contains("Cancel the sleep timer")) pass++; else { fail++; sb.AppendLine("FAIL: Clock's submenu"); }
                if (fontsNew.Contains("Fonts: 1 set on") && !fontsNew.Contains("Activation sets (1 on)")) pass++; else { fail++; sb.AppendLine("FAIL: Fonts' submenu"); }
                File.WriteAllText(Path.Combine(dir, "tray-243.txt"), sb.ToString());
                res = MergeCounts243(res, pass, fail);
                File.WriteAllText(Path.Combine(dir, "family-243-checks.txt"), res);
                // the cards
                var states = new List<Tuple<string, string, string>> {
                    Tuple.Create("Gear", "1.5", FamilyChecks243.GearOld), Tuple.Create("Gear", "1.6", FamilyChecks243.GearNew), Tuple.Create("Gear", "1.6", FamilyChecks243.GearNoEst),
                    Tuple.Create("Clock", "1.5", FamilyChecks243.ClockOld), Tuple.Create("Clock", "1.6", FamilyChecks243.ClockSleepOn()), Tuple.Create("Clock", "1.6", FamilyChecks243.ClockFocusDay),
                    Tuple.Create("Clock", "1.6", FamilyChecks243.ClockPomo), Tuple.Create("Fonts", "1.3", FamilyChecks243.FontsOld), Tuple.Create("Fonts", "1.4", FamilyChecks243.FontsNew),
                    Tuple.Create("Switch", "1.5", FamilyChecks243.SwitchNew), Tuple.Create("Photos", "1.1", FamilyChecks243.PhotosNew(false)), Tuple.Create("Photos", "1.2", FamilyChecks243.PhotosNew(true)) };
                foreach (var width in new[] { 1180, 960 })
                {
                    var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(15) };
                    var tips = new System.Text.StringBuilder();
                    foreach (var s in states)
                    {
                        var c = FamilyBoard.Describe(s.Item1, true, true, s.Item2, FamilyChecks243.St(s.Item1, s.Item3), null);
                        grid.Children.Add(CardView(c));
                        tips.AppendLine("== Hallow " + s.Item1 + " " + s.Item2 + "\r\n" + c.Line + "\r\n" + c.Sub + "\r\n[" + string.Join("] [", c.Actions.Select(a => a.Label + " = " + a.Line)) + "]\r\n" + c.Tip + "\r\n");
                    }
                    var win = new Window { Background = (Brush)FindResource("Bg"), Foreground = Foreground, FontFamily = FontFamily, FontSize = FontSize, Content = grid };
                    foreach (var k in Resources.Keys) win.Resources[k] = Resources[k];
                    Snap.Save(win, Path.Combine(dir, "cards-243" + (width < 1000 ? "-narrow" : "") + ".png"), width, 0);
                    win.Content = null;
                    if (width > 1000) File.WriteAllText(Path.Combine(dir, "cards-243.txt"), tips.ToString());
                }
            }
            finally { FamilyBoard.ClockNowUtc = keepNow; }
        }
        static string MergeCounts243(string res, int pass, int fail)
        {
            var ls = res.TrimEnd('\r', '\n').Split(new[] { "\r\n" }, StringSplitOptions.None).ToList();
            var last = ls[ls.Count - 1].Split(' ');   // "N passed, M failed"
            int p = int.Parse(last[0]), f = int.Parse(last[2]);
            ls[ls.Count - 1] = (pass > 0 ? "ok   tray: older apps' submenus unchanged, Clock's and Fonts' lines replace their own (" + pass + ")\r\n" : "") + (fail > 0 ? "FAIL tray: " + fail + " (see tray-243.txt)\r\n" : "") + (p + pass) + " passed, " + (f + fail) + " failed";
            return string.Join("\r\n", ls) + "\r\n";
        }
        // a submenu as the tray shows it, drawn into a PNG (WinForms' own renderer; nothing is shown on screen)
        static void RenderMenu243(WF.ToolStripMenuItem sub, string file)
        {
            try
            {
                var dd = sub.DropDown; dd.PerformLayout();
                var size = dd.GetPreferredSize(System.Drawing.Size.Empty); dd.Size = size;
                using (var bmp = new System.Drawing.Bitmap(Math.Max(1, size.Width), Math.Max(1, size.Height)))
                {
                    dd.DrawToBitmap(bmp, new System.Drawing.Rectangle(0, 0, bmp.Width, bmp.Height));
                    bmp.Save(file, System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            catch (Exception e) { try { File.WriteAllText(file + ".err.txt", e.ToString()); } catch { } }
        }
    }
}
