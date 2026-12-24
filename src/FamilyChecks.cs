// Hallow Hub v2.31 - checks for the Hallow apps page's Updates and Clock cards, run by --snap into family-231-checks.txt
// ("ok" / "FAIL" per line, the count at the end). Everything here is made up: status dictionaries in memory and a fixed clock -
// no file, pipe, registry or app of this PC is read, and no action is sent.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web.Script.Serialization;

namespace HallowHub
{
    public static class FamilyChecks
    {
        static Dictionary<string, object> Raw(string json) { return new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json); }
        static AppCard Card(string app, string json) { return FamilyBoard.Describe(app, true, true, null, FamilyBoard.Safe(app, Raw(json)), null); }
        static string Labels(AppCard c) { return string.Join(",", c.Actions.Select(a => a.Label + "=" + a.Line)); }

        public static string Run231()
        {
            var lines = new List<string>(); int pass = 0, fail = 0;
            Action<bool, string> ok = (cond, name) => { if (cond) pass++; else fail++; lines.Add((cond ? "ok   " : "FAIL ") + name); };
            try
            {
                // ---- Hallow Updates
                var up = Card("Updates", "{\"app\":\"Updates\",\"version\":\"1.3\",\"running\":true,\"wingetFound\":true,\"updatesAvailable\":7,\"wingetUpdates\":5,\"storeUpdates\":1,\"hallowUpdates\":1,\"checking\":false,\"updating\":false,\"agreementsNeeded\":false,\"lastCheck\":\"2026-11-30T09:00:00\",\"trayMode\":true,\"restartNeeded\":0,\"idleUpdate\":true,\"startWithWindows\":true}");
                ok(up.Line == "7 updates available" && up.LineLevel == 2, "Updates: updatesAvailable on the card (" + up.Line + ")");
                ok(up.Actions.Any(a => a.Label == "Check now" && a.Line == "check" && a.Enabled), "Updates: Check now over its pipe (check)");
                ok(up.Tip.Contains("Starts in the tray with Windows") && up.Tip.Contains("Update while idle is on"), "Updates 1.3: start with Windows and update while idle in the tooltip");
                var game = Card("Updates", "{\"running\":true,\"wingetFound\":true,\"updatesAvailable\":3,\"updating\":true,\"waitingForGame\":true,\"queued\":3}");
                ok(game.Sub == "Updating after your game closes", "Updates: waiting for a game (" + game.Sub + ")");
                var busy = Card("Updates", "{\"running\":true,\"wingetFound\":true,\"updatesAvailable\":3,\"updating\":true,\"queued\":2}");
                ok(busy.Sub == "Updating - 2 left" && !busy.Actions.First(a => a.Label == "Check now").Enabled, "Updates: updating - Check now greyed (" + busy.Sub + ")");
                var idle = Card("Updates", "{\"running\":true,\"wingetFound\":true,\"updatesAvailable\":3,\"updating\":true,\"updatingWhileIdle\":true,\"queued\":2}");
                ok(idle.Sub == "Updating while you're away - 2 left", "Updates 1.2: updating while idle (" + idle.Sub + ")");
                var agree = Card("Updates", "{\"running\":true,\"wingetFound\":true,\"updatesAvailable\":2,\"agreementsNeeded\":true,\"restartNeeded\":1}");
                ok(agree.Sub == "A source agreement needs your OK" && agree.SubLevel == 2, "Updates: agreements needed (before a restart note)");
                var rs = Card("Updates", "{\"running\":true,\"wingetFound\":true,\"updatesAvailable\":0,\"restartNeeded\":2}");
                ok(rs.Line == "Everything is up to date" && rs.Sub == "Restart Windows to finish 2 updates" && rs.Tip.Contains("never restart"), "Updates 1.2: restart needed (" + rs.Sub + ")");
                var old = Card("Updates", "{\"running\":true,\"wingetFound\":true,\"updatesAvailable\":1,\"lastCheck\":\"2026-11-30T09:00:00\"}");
                ok(old.Line == "1 update available" && !old.Tip.Contains("Starts in the tray") && !old.Tip.Contains("Doesn't start"), "Updates 1.1 status (no new fields): as before");
                var off = Card("Updates", "{\"running\":true,\"wingetFound\":true,\"updatesAvailable\":0,\"startWithWindows\":false}");
                ok(off.Tip.Contains("Doesn't start with Windows"), "Updates 1.3: not starting with Windows says where to turn it on");
                var nw = Card("Updates", "{\"running\":true,\"wingetFound\":false}");
                ok(nw.Line.Contains("App Installer is missing") && !nw.Actions.First(a => a.Label == "Check now").Enabled, "Updates: no winget - Check now greyed");
                // v2.45: Updates 1.4 / 1.4.1
                var bigs = Card("Updates", "{\"running\":true,\"wingetFound\":true,\"updatesAvailable\":3,\"majorUpdates\":1,\"cantUpdateHere\":2}");
                ok(bigs.Line == "3 updates available - 1 big" && bigs.Tip.Contains("1 is a big new version") && bigs.Tip.Contains("2 apps can't be updated from there"), "Updates 1.4: big and stuck updates (" + bigs.Line + ")");
                var settled = Card("Updates", "{\"running\":true,\"wingetFound\":true,\"updatesAvailable\":0,\"majorUpdates\":0,\"cantUpdateHere\":1}");
                ok(settled.Line == "Everything is up to date" && settled.LineLevel == 1 && settled.Tip.Contains("1 app can't be updated from there"), "Updates 1.4.1: a stuck app is only in the tooltip, never an alarm");
                ok(old.Line.IndexOf("big") < 0 && !old.Tip.Contains("big new") && !old.Tip.Contains("from there"), "Updates 1.1 to 1.3: no mention of either");
                ok(!FamilyBoard.Safe("Updates", Raw("{\"majorUpdates\":\"Contoso Secret\",\"cantUpdateHere\":[\"Contoso Secret\"]}")).Keys.Any(k => k == "majorUpdates" || k == "cantUpdateHere"), "Updates: names in the new fields are dropped");
                var leak = FamilyBoard.Safe("Updates", Raw("{\"updatesAvailable\":1,\"apps\":[\"Contoso Secret\"],\"lastApp\":\"Contoso Secret\",\"startWithWindows\":\"C:\\\\x\\\\HallowUpdates.exe\",\"restartNeeded\":\"two\"}"));
                ok(!leak.ContainsKey("apps") && !leak.ContainsKey("lastApp") && !leak.ContainsKey("startWithWindows") && !leak.ContainsKey("restartNeeded"), "Updates: the privacy filter drops names, paths and wrong types");
                ok(new[] { "restartNeeded", "idleUpdate", "updatingWhileIdle", "startWithWindows" }.All(k => FamilyBoard.AllowedKeys("Updates").Contains(k)), "Updates: the new fields are on the allowed list");
                // ---- Hallow Clock (a fixed "now": 30 Nov 2026 12:00 UTC)
                var now = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
                Func<DateTime, long> ms = t => (long)(t - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
                FamilyBoard.ClockNowUtc = now;
                var t1 = Card("Clock", "{\"app\":\"Clock\",\"version\":\"1.2\",\"running\":true,\"timers\":3,\"timersRunning\":1,\"nextTimerSeconds\":300,\"nextTimerEndsUnixMs\":" + ms(now.AddSeconds(252)) + ",\"nextTimerTotalSeconds\":1500,\"timersPaused\":1,\"ringingTimers\":0,\"alarms\":2,\"alarmsOn\":1,\"nextAlarmMinutes\":500,\"nextAlarmUnixMs\":" + ms(now.AddMinutes(440)) + ",\"reminders\":2,\"ringing\":0}");
                ok(t1.Line == "1 timer running - 4:12 left", "Clock 1.2: the next timer counted from its end time, not the file's age (" + t1.Line + ")");
                ok(t1.Sub != null && t1.Sub.StartsWith("Next alarm ") && t1.Sub.EndsWith(" · 2 reminders") && t1.Sub.Length <= 48, "Clock 1.2: the next alarm's time on a line that fits (" + t1.Sub + ")");
                ok(t1.Tip.Contains("25-minute") && t1.Tip.Contains("1 paused") && t1.Tip.Contains("Next alarm in 7 h 20 min"), "Clock 1.2: the timer's length, the paused count and the alarm countdown in the tooltip");
                ok(t1.Actions.Any(a => a.Label == "+5 min" && a.Line == "quick 5") && !t1.Actions.Any(a => a.Line == "timer 5"), "Clock 1.2: +5 min (quick 5) while a timer runs");
                var up12 = Card("Clock", "{\"running\":true,\"timers\":1,\"timersRunning\":0,\"timersPaused\":0,\"alarms\":1,\"alarmsOn\":1,\"nextAlarmUnixMs\":" + ms(now.AddDays(1).Date.AddHours(31).AddMinutes(-0)) + ",\"ringing\":0}");
                ok(up12.Line == "No timer running" && up12.Actions.Any(a => a.Line == "timer 5"), "Clock 1.2: no timer running - 5-min timer");
                var due = Card("Clock", "{\"running\":true,\"timers\":1,\"timersRunning\":1,\"timersPaused\":0,\"nextTimerEndsUnixMs\":" + ms(now.AddSeconds(-5)) + ",\"ringing\":0}");
                ok(due.Line == "1 timer running - 0:00 left", "Clock 1.2: an end time just passed shows 0:00, never a negative");
                var up2 = Card("Clock", "{\"running\":true,\"timers\":2,\"timersRunning\":1,\"timersPaused\":0,\"ringing\":1,\"ringingTimers\":1}");
                ok(up2.Line == "Time's up" && up2.LineLevel == 2 && up2.Actions.Any(a => a.Line == "dismiss") && up2.Actions.Any(a => a.Line == "snooze"), "Clock 1.2: a timer ringing - Time's up, Dismiss and Snooze");
                var al = Card("Clock", "{\"running\":true,\"timers\":0,\"timersRunning\":0,\"ringing\":1,\"ringingTimers\":0,\"alarmsOn\":1}");
                ok(al.Line == "Ringing now", "Clock: an alarm ringing - Ringing now");
                var pz = Card("Clock", "{\"running\":true,\"timers\":2,\"timersRunning\":0,\"timersPaused\":2,\"ringing\":0}");
                ok(pz.Line == "2 timers paused", "Clock 1.2: only paused timers (" + pz.Line + ")");
                var c11 = Card("Clock", "{\"running\":true,\"timers\":1,\"timersRunning\":1,\"nextTimerSeconds\":95,\"alarms\":1,\"alarmsOn\":1,\"nextAlarmMinutes\":30,\"ringing\":0}");
                ok(c11.Line == "1 timer running - 1:35 left" && c11.Sub == "Next alarm in 30 min" && c11.Actions.Any(a => a.Line == "timer 5") && !c11.Actions.Any(a => a.Line == "quick 5"), "Clock 1.1 status: as before (no quick 5 for an older Clock)");
                var cl = FamilyBoard.Safe("Clock", Raw("{\"nextTimerEndsUnixMs\":\"soon\",\"nextAlarmUnixMs\":12,\"timersPaused\":1,\"label\":\"Pizza\",\"labels\":[\"Pizza\"],\"trayHosted\":true}"));
                ok(!cl.ContainsKey("nextTimerEndsUnixMs") && !cl.ContainsKey("nextAlarmUnixMs") && !cl.ContainsKey("label") && !cl.ContainsKey("labels") && cl.ContainsKey("timersPaused") && cl.ContainsKey("trayHosted"), "Clock: the privacy filter keeps numbers only (no label; a time must be a real Unix ms)");
                ok(!t1.AllText().Contains("Pizza"), "Clock: no label on the card");
                ok(FamilyBoard.ClockAt(new DateTime(2026, 11, 30, 19, 20, 0), new DateTime(2026, 11, 30, 12, 0, 0)) == "19:20" && FamilyBoard.ClockAt(new DateTime(2026, 12, 1, 7, 0, 0), new DateTime(2026, 11, 30, 23, 0, 0)) == "tomorrow 07:00"
                    && FamilyBoard.ClockAt(new DateTime(2026, 12, 4, 7, 0, 0), new DateTime(2026, 11, 30, 12, 0, 0)) == "Fri 07:00" && FamilyBoard.ClockAt(new DateTime(2026, 12, 12, 7, 0, 0), new DateTime(2026, 11, 30, 12, 0, 0)) == "12 Dec 07:00", "Clock: alarm times in words");
                ok(FamilyBoard.ClockQuickText("ok {\"id\":\"t3\",\"extended\":true,\"seconds\":540}") == "Hallow Clock: 5 more minutes - 9:00 left." && FamilyBoard.ClockQuickText("ok {\"id\":\"t4\",\"extended\":false,\"seconds\":300}") == "Hallow Clock started a 5-minute timer." && FamilyBoard.ClockQuickText("ok") == null, "Clock: quick 5's answer in words");
                // ---- the checkup's Start with Windows for Hallow Updates
                ok(Checkup.SetupOnlyStartup("Updates", "1.2.2.0") && !Checkup.SetupOnlyStartup("Updates", "1.3.0.0") && Checkup.SetupOnlyStartup("Updates", null) && Checkup.SetupOnlyStartup("Clock", "1.2.0.0") && !Checkup.SetupOnlyStartup("Gear", "1.0"), "checkup: Hallow Updates 1.3+ has its own Start with Windows switch");
                var env = new CheckEnv { Installed = () => new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("Updates", @"C:\Demo\HallowUpdates.exe") }, Exe = a => @"C:\Demo\Hallow" + a + ".exe",
                    VersionOf = e => "1.3.0.0", Usual = () => new List<string> { "Updates" }, StartsWithWindows = a => a == "Hub" };
                var items = Checkup.StartupCheck(env, env.Installed());
                var u = items.FirstOrDefault(i => i.Id == "startup-updates");
                ok(u != null && u.Detail.Contains("Settings > Tray") && u.Fixes.Any(f => f.Label == "Open its settings"), "checkup: Updates 1.3 not starting with Windows - Open its settings");
                env.VersionOf = e => "1.2.2.0"; u = Checkup.StartupCheck(env, env.Installed()).FirstOrDefault(i => i.Id == "startup-updates");
                ok(u != null && u.Detail.StartsWith("Hallow Setup >") && u.Fixes.Count == 0, "checkup: an older Updates - Hallow Setup's switch");
                var four = string.Join(".", (Program.Version + ".0.0.0").Split('.').Take(4));   // v2.32.1: 2.32.1 -> 2.32.1.0 (2.32 -> 2.32.0.0)
                ok(typeof(Program).Assembly.GetName().Version.ToString() == four, "version " + Program.Version + " (" + four + ")");   // v2.32: follows the version (2.32 checks its own)
            }
            catch (Exception e) { fail++; lines.Add("FAIL exception: " + e); }
            finally { FamilyBoard.ClockNowUtc = null; }
            lines.Add(""); lines.Add(pass + " passed, " + fail + " failed");
            return string.Join("\r\n", lines);
        }
    }
}
