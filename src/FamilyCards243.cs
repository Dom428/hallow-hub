// Hallow Hub v2.43 - catching up with this round's family apps, on their Hub cards and in Hub's tray menu:
//   Gear 1.6   - each device's own "low at" and the time left / time to full ("Mouse 64% - about 3 days left")
//   Fonts 1.4  - activation sets on, history entries, and "open sets"
//   Clock 1.6  - focus sessions today, the sleep timer (start / cancel), pinned world clocks; Clock 1.3's pomodoro round
//   Switch 1.5 - the larger preview and the per-game exceptions (counts only)
//   Photos 1.2 - favourites and the 30-day Trash
// Numbers and yes / no only (FamilyBoard.Allowed filters first): never a device id, a set's name, a game, a label or a file. An older
// app that doesn't write these fields gets exactly the card and menu it had before.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HallowHub
{
    // v2.43: a line Hub adds at the top of an app's submenu in its tray menu (Label; a click sends Line over the app's pipe).
    // Hide = the app's own menu item it stands in for (same command), left out so the submenu doesn't say it twice.
    public class TrayExtra { public string Label, Line, Hide; }

    public static partial class FamilyBoard
    {
        // ---- Gear 1.6
        static double? GearNum(Dictionary<string, object> e, string k, double max)
        {
            object v; if (e == null || !e.TryGetValue(k, out v) || v == null || v is string || v is bool) return null;
            double x; if (!double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out x)) return null;
            return x >= 0 && x <= max ? (double?)x : null;
        }
        // Gear's own rounding ("25 min", "2 h 30 min", "6 h", "3 days") - an estimate, so it's rounded
        public static string GearSpan(int minutes)
        {
            if (minutes < 55) return Math.Max(5, (int)Math.Round(minutes / 5.0) * 5) + " min";
            if (minutes < 36 * 60)
            {
                if (minutes < 150) { int h = minutes / 60, m = (int)Math.Round((minutes % 60) / 10.0) * 10; if (m == 60) { h++; m = 0; } return m == 0 ? h + " h" : h + " h " + m + " min"; }
                return (int)Math.Round(minutes / 60.0) + " h";
            }
            int d = (int)Math.Round(minutes / 1440.0); return d + (d == 1 ? " day" : " days");
        }
        static string GearEst(Dictionary<string, object> d)
        {
            if (!Is(d, "g16")) return null;
            if (Has(d, "fullMin")) return "full in ~" + GearSpan(Int(d, "fullMin"));
            if (Has(d, "leftMin")) return "about " + GearSpan(Int(d, "leftMin")) + " left";
            return null;
        }
        static double GearLowAt(Dictionary<string, object> d) { return Is(d, "g16") && Has(d, "lowAt") ? Num(d, "lowAt") : 20; }
        static string GearPct(Dictionary<string, object> d, Func<Dictionary<string, object>, string> nm) { return nm(d) + " " + Math.Round((double)d["battery"]) + "%"; }

        // ---- Switch 1.5 (the tooltip)
        static void Switch243(List<string> tip, Dictionary<string, object> st)
        {
            if (Has(st, "preview")) tip.Add("Larger preview " + (Is(st, "preview") ? "on" : "off") + " (Ctrl+E in the switcher)");
            int always = Int(st, "alwaysGames"), never = Int(st, "neverGames");
            if (always > 0 || never > 0) tip.Add("Game exceptions: " + Count(always, "app", "apps") + " always a game, " + never + " never");
            int batch = Int(st, "batchCloses"), mins = Int(st, "minimizes");
            if (batch > 0 || mins > 0) tip.Add("Several windows at once: closed " + Count(batch, "time", "times") + ", minimized " + Count(mins, "time", "times"));
        }

        // ---- Clock 1.6 (and 1.3's pomodoro)
        static string ClockPomodoro(Dictionary<string, object> st)
        {
            if (Is(st, "pomodoroBreak")) return "Pomodoro break";
            return "Pomodoro" + (Has(st, "pomodoroRound") && Int(st, "pomodoroRounds") > 0 ? " " + Int(st, "pomodoroRound") + " of " + Int(st, "pomodoroRounds") : "");
        }
        // the sleep timer's seconds left, counted from when Clock wrote it (status.json can be a little old)
        static int? ClockSleepLeft(Dictionary<string, object> st, DateTime nowUtc)
        {
            if (!Has(st, "sleepTimerSeconds")) return null;
            double secs = Num(st, "sleepTimerSeconds"); var upd = When(st, "updated");
            if (upd != null) { var age = (nowUtc - upd.Value.ToUniversalTime()).TotalSeconds; if (age > 0 && age < 6 * 3600) secs = Math.Max(0, secs - age); }
            return (int)Math.Ceiling(secs);
        }
        static string ClockSleep(Dictionary<string, object> st, DateTime nowUtc)
        {
            if (!Is(st, "sleepTimerOn")) return null;
            if (Is(st, "sleepCountdown")) return "Sleep timer ending now";
            var left = ClockSleepLeft(st, nowUtc);
            return left != null ? "Sleep timer " + ClockIn((int)Math.Ceiling(left.Value / 60.0)) + " left" : "Sleep timer on";
        }
        static string ClockFocus(Dictionary<string, object> st)
        {
            int n = Int(st, "focusToday"), m = Int(st, "focusMinutesToday");
            return "Focus: " + n + " today" + (m > 0 ? " \u00B7 " + ClockIn(m) : "");
        }
        static void Clock243Tip(List<string> tip, Dictionary<string, object> st)
        {
            if (Has(st, "focusToday")) tip.Add(Int(st, "focusToday") > 0 ? "Focus today: " + Count(Int(st, "focusToday"), "session", "sessions") + (Int(st, "focusMinutesToday") > 0 ? ", " + ClockIn(Int(st, "focusMinutesToday")) : "") : "No focus sessions yet today");
            int pinned = Int(st, "worldClocksPinned"); if (pinned > 0) tip.Add(Count(pinned, "world clock", "world clocks") + " pinned");
        }
        public const int SleepMinutes = 30;   // the card's sleep timer (Clock's own default too); what happens then is what you picked in Clock
        static void ClockSleepAction(AppCard c, Dictionary<string, object> st)
        {
            if (!Has(st, "sleepTimerOn")) return;   // Clock 1.5 and older: no sleep timer
            if (Is(st, "sleepTimerOn"))
            {
                var s = ClockSleep(st, ClockNowUtc ?? DateTime.UtcNow);
                c.Actions.Add(new CardAction { Label = "Cancel sleep timer", Kind = "pipe", Line = "sleep cancel", IconOnly = true, Tip = "Cancel the sleep timer (" + s.Replace("Sleep timer ", "") + ")",
                    OkText = "Hallow Clock: sleep timer cancelled.", FailText = "Hallow Clock didn't cancel the sleep timer" });
            }
            else
                c.Actions.Add(new CardAction { Label = "Sleep timer", Kind = "pipe", Line = "invoke sleep" + SleepMinutes, IconOnly = true,
                    Tip = "Sleep timer - in " + SleepMinutes + " min Hallow Clock does what you picked in its sleep timer (pause what's playing, unless you changed it)",
                    OkText = "Hallow Clock: sleep timer " + SleepMinutes + " min.", FailText = "Hallow Clock didn't start the sleep timer" });
        }

        // ---- Fonts 1.4
        static string FontsSetsOn(Dictionary<string, object> st) { return Count(Int(st, "setsOn"), "activation set", "activation sets") + " on"; }
        static void Fonts243Tip(List<string> tip, Dictionary<string, object> st)
        {
            if (Has(st, "sets")) tip.Add(Int(st, "sets") > 0 ? "Activation sets: " + Int(st, "sets") + " (" + Int(st, "setsOn") + " on)" : "No activation sets yet");
            int h = Int(st, "historyEntries"); if (h > 0) tip.Add("History: " + Count(h, "change", "changes") + " - undo them in Hallow Fonts");
        }

        // ---- Photos 1.2
        static string Photos243Albums(Dictionary<string, object> st)
        {
            var p = new List<string>();
            if (Int(st, "albums") > 0) p.Add(Count(Int(st, "albums"), "album", "albums"));
            if (Int(st, "favourites") > 0) p.Add(Count(Int(st, "favourites"), "favourite", "favourites"));
            return string.Join(" \u00B7 ", p);
        }

        // ---- the tray menu: a line or two at the top of the app's submenu (Gear, Clock, Fonts - only with the new fields)
        static readonly string[] TrayLineApps = { "Gear", "Clock", "Fonts" };
        public static bool HasTrayLine(string app) { return TrayLineApps.Contains(app, StringComparer.OrdinalIgnoreCase); }
        // st = the app's Safe() status; ids = the ids of the app's own menu items
        public static List<TrayExtra> TrayExtras(string app, Dictionary<string, object> st, IEnumerable<string> ids)
        {
            var r = new List<TrayExtra>();
            if (st == null || !HasTrayLine(app)) return r;
            var own = (ids ?? new string[0]).Where(x => x != null).ToList();
            if (app == "Gear")
            {
                object o; var devs = st.TryGetValue("devices", out o) ? o as List<Dictionary<string, object>> : null;
                if (devs != null && devs.Any(d => Is(d, "g16")) && devs.Any(d => d["battery"] != null))
                {
                    var c = new AppCard(); GearCard(c, st);
                    r.Add(new TrayExtra { Label = c.Line, Line = "open" });
                }
            }
            else if (app == "Clock" && Has(st, "sleepTimerOn"))
            {
                var now = ClockNowUtc ?? DateTime.UtcNow;
                if (Is(st, "sleepTimerOn")) r.Add(new TrayExtra { Label = ClockSleep(st, now) + " - Cancel", Line = "sleep cancel", Hide = "sleep-cancel" });
                else if (!own.Any(x => x.StartsWith("sleep"))) r.Add(new TrayExtra { Label = "Sleep timer " + SleepMinutes + " min", Line = "invoke sleep" + SleepMinutes });
                if (Int(st, "focusToday") > 0) r.Add(new TrayExtra { Label = ClockFocus(st), Line = "invoke focus" });
            }
            else if (app == "Fonts" && Has(st, "setsOn"))
            {
                if (Int(st, "setsOn") > 0) r.Add(new TrayExtra { Label = "Fonts: " + Count(Int(st, "setsOn"), "set", "sets") + " on", Line = "open sets", Hide = "sets" });
                else if (!own.Contains("sets")) r.Add(new TrayExtra { Label = "Activation sets", Line = "open sets" });
            }
            return r;
        }
    }
}
