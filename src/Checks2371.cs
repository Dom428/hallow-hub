// Hallow Hub v2.37.1 - checks for Hub's own dialog (in place of the Windows message boxes), run by --snap into dialogs-2371-checks.txt
// ("ok" / "FAIL" per line, the count at the end), and its snapshots. The dialog really waits here (its nested frame), answered by the
// test hook; only the safe answer is ever given to a real flow (Uninstall -> "Keep it"), so nothing is uninstalled, opened or started.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace HallowHub
{
    public partial class HubWindow
    {
        // the Windows message box must not come back in src (the exe sits next to src in the repo); the exe itself must not use it either
        public static List<string> MessageBoxUses(string srcDir)
        {
            var hits = new List<string>();
            foreach (var f in Directory.GetFiles(srcDir, "*.cs"))
            {
                var lines = File.ReadAllLines(f);
                for (int i = 0; i < lines.Length; i++)
                    if (Regex.IsMatch(lines[i], @"MessageBox\s*\.\s*Show") && !lines[i].Contains("last-resort")) hits.Add(Path.GetFileName(f) + ":" + (i + 1));
            }
            return hits;
        }
        static bool ExeRefersToMsgBoxType()
        {
            var bytes = File.ReadAllBytes(Assembly.GetExecutingAssembly().Location);
            var needle = Encoding.ASCII.GetBytes("MessageBox\0");   // the type name in the metadata (System.Windows / Forms MessageBox)
            for (int i = 0; i + needle.Length <= bytes.Length; i++)
            {
                int j = 0; while (j < needle.Length && bytes[i + j] == needle[j]) j++;
                if (j == needle.Length) return true;
            }
            return false;
        }

        public string Checks2371(string dir)
        {
            var lines = new List<string>(); int pass = 0, fail = 0;
            Action<bool, string> ok = (cond, name) => { if (cond) pass++; else fail++; lines.Add((cond ? "ok   " : "FAIL ") + name); };
            var tag = HallowLook.Light ? "-light" : "-dark";
            var keepShown = HallowDialog.Shown; var keepOff = HallowDialog.Offscreen; var keepSel = sel;
            try
            {
                // ---- 1. no message boxes left
                var src = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "src");
                if (Directory.Exists(src)) { var hits = MessageBoxUses(src); ok(hits.Count == 0, "no Windows message box call in src (" + (hits.Count == 0 ? "none" : string.Join(", ", hits)) + ")"); }
                else ok(false, "src folder next to the exe (run --snap from the repo): " + src);
                ok(!ExeRefersToMsgBoxType(), "the exe doesn't reference MessageBox at all");

                // ---- 2. the dialog waits, and answers like the message box did
                HallowDialog.Offscreen = true;
                var content = Content; int seen = 0, forced = 0; HallowDialog last = null;
                // answer: a button index, or -1 when it answered by itself (a key); a dialog still waiting after that is closed safely and counted
                Func<Func<HallowDialog, int>, Func<int>, int> run = (answer, show) =>
                {
                    HallowDialog.Shown = d => { seen++; last = d; int a = answer(d); if (a >= 0) d.Press(a); if (d.Waiting) { forced++; d.Cancel(); } };
                    try { return show(); } finally { HallowDialog.Shown = null; }
                };
                Func<HallowDialog, int, bool> esc = (d, k) =>
                {
                    var e = new KeyEventArgs(Keyboard.PrimaryDevice, new HwndSourceless(), 0, k == 0 ? Key.Escape : Key.Enter) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
                    d.Card.RaiseEvent(e); return e.Handled;
                };
                ok(run(d => 0, () => HallowDialog.Confirm(this, "Delete it?", "Made-up question.", "Delete for good", "Cancel", true) ? 1 : 0) == 1, "Confirm: the action -> true");
                ok(run(d => 1, () => HallowDialog.Confirm(this, "Delete it?", "Made-up question.", "Delete for good", "Cancel", true) ? 1 : 0) == 0, "Confirm: the safe choice -> false");
                bool escHandled = false;
                ok(run(d => { escHandled = esc(d, 0); return -1; }, () => HallowDialog.Confirm(this, "Delete it?", "", "Delete for good", "Cancel", true) ? 1 : 0) == 0 && escHandled && forced == 0, "Esc -> the safe choice (false)");
                ok(run(d => { esc(d, 1); return -1; }, () => HallowDialog.Confirm(this, "Delete it?", "", "Delete for good", "Cancel", true) ? 1 : 0) == 0 && forced == 0, "Enter with nothing focused -> the safe choice, never the action");
                ok(run(d => 0, () => { HallowDialog.Info(this, "Couldn't read that backup", "Made-up error."); return 7; }) == 7 && last.Labels.Length == 1, "Info: one button, returns after it");
                ok(last != null && !last.InWindow, "with the window there, the dialog sits inside it (not a window of its own)");
                var layer = last == null ? null : last.Card.Parent as Grid;
                ok(seen == 5 && Content == content && layer != null && layer.Parent == null && !((Grid)Content).Children.Contains(layer), "the dimmed layer goes away after each answer and the window keeps its own content");
                ok(((Grid)Content).Children.OfType<UIElement>().All(c => c.IsEnabled), "everything under the dialog is switched back on");
                HallowDialog dd = null;
                run(d => { dd = d; return 1; }, () => HallowDialog.Show(this, "Delete it?", "", true, "Delete for good", "Cancel"));
                var red = dd.Buttons[0].Background as SolidColorBrush;
                ok(red != null && red.Color == HallowDialog.Red && dd.Buttons[1].Style == (Style)FindResource("Ghost"), "the destructive action is red, the safe one a quiet Ghost button");
                ok(dd.Safe == 1 && dd.Labels[dd.Safe] == "Cancel", "the safe choice is the last label (focused at the start)");
                run(d => { dd = d; return 1; }, () => HallowDialog.Show(this, "Install it?", "", false, "Install update", "Not now"));
                ok(dd.Buttons[0].Style == (Style)FindResource("Accent"), "a non-destructive action uses the accent button");

                bool still = false, moved = false; var c0 = Content;
                run(d => { ApplyAccent(true); var lay = d.Card.Parent as Grid; still = d.Waiting; moved = Content != c0 && lay != null && lay.Parent == Content; return d.Safe; },
                    () => HallowDialog.Confirm(this, "Delete it?", "", "Delete for good", "Cancel", true) ? 1 : 0);
                ok(still && moved && ((Grid)Content).Children.OfType<UIElement>().All(c => c.IsEnabled), "the window rebuilt itself (a theme change) while asking: still waiting, the layer moved onto the new content, all back on after");

                // ---- 3. the real flows: Uninstall asks first, and "Keep it" changes nothing (never the action here)
                var g0 = games.FirstOrDefault(x => x.Source == "steam") ?? games.FirstOrDefault();
                if (g0 != null)
                {
                    Select(g0); var before = statusText.Text; HallowDialog asked = null;
                    run(d => { asked = d; return d.Safe; }, () => { Uninstall(g0); return 0; });
                    ok(asked != null && asked.Title.StartsWith("Uninstall " + Main(g0).Name) && asked.Danger && asked.Labels.SequenceEqual(new[] { "Uninstall", "Keep it" }), "Uninstall asks first: \"" + (asked == null ? "-" : asked.Title) + "\" [Uninstall (red)] [Keep it]");
                    ok(statusText.Text == before, "Keep it: nothing handed to the launcher");
                }
                else ok(false, "a test game to uninstall");

                // ---- 4. snapshots: the dialogs as they show (normal and narrow), and the tray / no-window form
                Func<string, double, double, Action<HallowDialog>> snap = (name, w, h) => d => Snap.Save(this, Path.Combine(dir, name + tag + ".png"), w, h);
                if (g0 != null)
                {
                    run(d => { snap("dialog-uninstall", 1180, 780)(d); snap("dialog-uninstall-narrow", 960, 640)(d); return d.Safe; }, () => { Uninstall(g0); return 0; });
                }
                run(d => { snap("dialog-update", 1180, 780)(d); snap("dialog-update-narrow", 960, 640)(d); return d.Safe; },
                    () => HallowDialog.Confirm(this, "Install Hallow Hub v2.38 now?", "It downloads from GitHub, checks the file, and reopens by itself. Your playtime and settings are kept.", "Install update", "Not now", false) ? 1 : 0);
                run(d => { snap("dialog-import", 1180, 780)(d); return d.Safe; },
                    () => HallowDialog.Confirm(this, "Import the library from 2026-11-20?", "42 games' data (38 of them are on this PC), 5 collections, and the settings.\n\nYour collections, notes, pins and playtime here are kept - the backup is added to them. Hub saves a copy of your current data first.", "Import library", "Cancel", false) ? 1 : 0);
                run(d => { snap("dialog-info", 1180, 780)(d); snap("dialog-info-narrow", 960, 640)(d); return 0; },
                    () => { HallowDialog.Info(this, "Couldn't read that backup", "The zip file is damaged or isn't a Hallow Hub library backup.", "Close"); return 0; });
                var card = HallowDialog.Preview(this, "Install Hallow Hub v2.38 now?", "It downloads from GitHub, checks the file, and reopens by itself. Your playtime and settings are kept.", false, "Install update", "Not now");
                ((Border)card).Margin = new Thickness(0); ((Border)card).BorderBrush = (Brush)FindResource("Line"); ((Border)card).BorderThickness = new Thickness(1);
                var cw = new Window { Background = Brushes.Transparent, Foreground = Foreground, FontFamily = FontFamily, FontSize = FontSize, Content = card };
                Snap.Save(cw, Path.Combine(dir, "dialog-window" + tag + ".png"), 440, 0);
            }
            catch (Exception e) { fail++; lines.Add("FAIL exception: " + e); }
            finally { HallowDialog.Shown = keepShown; HallowDialog.Offscreen = keepOff; if (keepSel != null) Select(keepSel); }
            lines.Add(""); lines.Add(pass + " passed, " + fail + " failed");
            return string.Join("\r\n", lines);
        }
        // a key event needs an input source; the dialog's card only reads the key
        class HwndSourceless : PresentationSource
        {
            Visual root;
            public override Visual RootVisual { get { return root; } set { root = value; } }
            public override bool IsDisposed { get { return false; } }
            protected override CompositionTarget GetCompositionTargetCore() { return null; }
        }
    }
}
