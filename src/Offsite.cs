// Hallow Hub v2.37 - off-PC backups of Hallow Keys (2.26+) and Hallow Financials (1.4+): their status.json "offsite"
// (on, kind, last, state, syncOnly - numbers, times and fixed words only, read through the privacy filter as offsiteOn,
// offsiteKind, offsiteLast, offsiteState, offsiteSyncOnly) in the family checkup (Backups), on their cards and in the
// "Backups" summary on the Hallow apps page (with Hallow Vault's family backup). Never a path, share, drive label or file name.
// Open sends the app's "open backup"; an older app that doesn't know it gets a plain "open".
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace HallowHub
{
    public class OffsiteInfo
    {
        public bool On, SyncOnly; public string Kind, State; public DateTime? Last;
    }
    // one line of the Backups summary: Level as the checkup's (0 OK, 1 look at this, 2 problem, -1 just so you know)
    public class BackupRow
    {
        public string App, Text, Tip, Arg; public int Level;
    }

    public static class Offsite
    {
        public static readonly string[] Apps = { "Keys", "Financials" };
        // the first version that writes "offsite"
        public static string NewVersion(string app) { return app == "Keys" ? "2.26" : app == "Financials" ? "1.4" : null; }
        // known to be older than that (an unknown or unreadable version is never "older")
        public static bool Older(string app, string version)
        {
            var nv = NewVersion(app); if (nv == null || string.IsNullOrWhiteSpace(version)) return false;
            var v = System.Text.RegularExpressions.Regex.Match(version.Trim(), @"^\d+(\.\d+){0,3}$");
            return v.Success && Checkup.CompareVersions(v.Value, nv) < 0;
        }
        // from a privacy-filtered status (FamilyBoard.Safe): null when the app doesn't report "offsite" at all
        public static OffsiteInfo Read(Dictionary<string, object> safe)
        {
            if (safe == null || !safe.Keys.Any(k => k.StartsWith("offsite", StringComparison.OrdinalIgnoreCase))) return null;
            object o;
            return new OffsiteInfo {
                On = safe.TryGetValue("offsiteOn", out o) && o is bool && (bool)o,
                SyncOnly = safe.TryGetValue("offsiteSyncOnly", out o) && o is bool && (bool)o,
                Kind = safe.TryGetValue("offsiteKind", out o) ? o as string : null,
                State = safe.TryGetValue("offsiteState", out o) ? o as string : null,
                Last = safe.TryGetValue("offsiteLast", out o) && o is DateTime ? (DateTime)o : (DateTime?)null };
        }
        public static string Where(string kind) { return kind == "nas" ? "your NAS" : kind == "usb" ? "the USB drive" : kind == "folder" ? "its backup folder" : "the USB drive / NAS"; }
        public static string Day(DateTime t, DateTime now) { return t.ToString(t.Year == now.Year ? "d MMM" : "d MMM yyyy", CultureInfo.InvariantCulture); }
        static string LastText(OffsiteInfo i, DateTime now) { return i.Last == null ? "never" : Day(i.Last.Value, now); }
        public static bool FailedLong(OffsiteInfo i, DateTime now) { return i.Last == null || (now - i.Last.Value).TotalDays >= 7; }
        // an older app answers "error ..." to "open backup" (Keys before 2.26 just opens) - then a plain "open"
        public static bool Unknown(string reply) { return reply != null && reply.StartsWith("error", StringComparison.OrdinalIgnoreCase); }

        // which one thing to say, most urgent first: failed 7+ days, overdue, only the sync folder, failed lately, waiting, OK, off
        public static string Pick(OffsiteInfo i, DateTime now)
        {
            if (i == null) return null;
            if (i.State == "failed" && FailedLong(i, now)) return "failed-long";
            if (i.State == "due") return "due";
            if (i.SyncOnly) return "sync-only";
            if (i.State == "failed") return "failed";
            if (i.State == "waiting") return "waiting";
            if (i.State == "ok" && i.Last != null) return "ok";
            if (i.State == "off" || (i.State == null && !i.On)) return "off";
            return null;
        }

        // ---- the family checkup (Backups): one line per app, or none
        public static List<CheckItem> CheckItems(string app, Dictionary<string, object> safe, string version, DateTime now)
        {
            var r = new List<CheckItem>(); var name = "Hallow " + app; var id = "offsite-" + app.ToLowerInvariant();
            var i = Read(safe);
            if (i == null)
            {
                if (Older(app, version)) r.Add(new CheckItem(id, "Backups", -1, "Update " + name + " to set up an off-PC backup", name + " " + NewVersion(app) + " or newer backs up to a USB drive or your NAS by itself."));
                return r;
            }
            CheckItem it = null;
            switch (Pick(i, now))
            {
                case "failed-long": it = new CheckItem(id, "Backups", 2, "Off-PC backup of " + name + " has failed for 7+ days", i.Last == null ? "It hasn't worked yet - open its backup settings to see why." : "The last good one was " + Day(i.Last.Value, now) + " - open its backup settings to see why."); break;
                case "due": it = new CheckItem(id, "Backups", 1, "Off-PC backup of " + name + " is overdue (last: " + LastText(i, now) + ")", "None in 30 days - plug in the USB drive or check your NAS."); break;
                case "sync-only": it = new CheckItem(id, "Backups", 1, "Your only copy of " + name + " outside this PC is OneDrive (or your sync folder)", "Set up an off-PC backup to a USB drive or your NAS, so one lost account isn't the end of it."); break;
                case "failed": it = new CheckItem(id, "Backups", -1, "The last off-PC backup of " + name + " didn't work", "It tries again by itself" + (i.Last != null ? " - the last good one was " + Day(i.Last.Value, now) : "") + "."); break;
                case "waiting": it = new CheckItem(id, "Backups", -1, "Off-PC backup of " + name + " is waiting for " + Where(i.Kind), "It backs up as soon as it can reach it."); break;
                case "ok": it = new CheckItem(id, "Backups", 0, "Off-PC backup of " + name + ": last one " + Checkup.Ago(i.Last.Value, now), i.Kind != null ? "To " + Where(i.Kind) + "." : null); break;
                case "off": it = new CheckItem(id, "Backups", -1, "Off-PC backup of " + name + " is off", "It can back up to a USB drive or your NAS by itself."); break;
            }
            if (it != null) r.Add(it.Fix("Open", "open", app, "open backup", "Opens " + name + "'s backup settings"));
            return r;
        }

        // ---- the app's card: a short second line, the full sentence in the tooltip, and Backup when it needs a look
        public static void Card(AppCard c, Dictionary<string, object> safe, DateTime now)
        {
            var i = Read(safe); var k = Pick(i, now); if (k == null) return;
            var row = AppRow(c.App, safe, null, now);
            switch (k)
            {
                case "failed-long": c.Sub = "Off-PC backup isn't working"; c.SubLevel = 2; break;
                case "due": c.Sub = "Off-PC backup overdue"; c.SubLevel = 2; break;
                case "sync-only": c.Sub = "Only copy off this PC: OneDrive"; c.SubLevel = 2; break;
                case "failed": c.Sub = "Off-PC backup: trying again"; break;
                case "waiting": c.Sub = "Off-PC backup: waiting for " + (i.Kind == "nas" ? "the NAS" : i.Kind == "usb" ? "the USB drive" : i.Kind == "folder" ? "its folder" : "the drive"); break;
                case "ok": c.Sub = "Off-PC backup " + Checkup.Ago(i.Last.Value, now); break;
                case "off": c.Sub = "Off-PC backup off"; break;
            }
            c.Tip = (c.Tip != null ? c.Tip + "\n" : "") + row.Text + (row.Tip != null ? "\n" + row.Tip : "");
            if (c.SubLevel == 2) c.Actions.Add(new CardAction { Label = "Backup", Kind = "pipe", Line = "open backup", Tip = "Open Hallow " + c.App + "'s backup settings", OkText = "Opened Hallow " + c.App + "'s backup settings.", FailText = "Hallow " + c.App + " didn't open its backup settings" });
        }

        // ---- the Backups summary: one line for Keys / Financials (installed ones) ...
        public static BackupRow AppRow(string app, Dictionary<string, object> safe, string version, DateTime now)
        {
            var row = new BackupRow { App = app, Arg = "open backup", Level = -1 };
            var i = Read(safe);
            if (i == null)
            {
                object vo; var sv = safe != null && safe.TryGetValue("version", out vo) ? vo as string : null;
                if (Older(app, sv ?? version)) { row.Text = "Update to " + NewVersion(app) + " to set up an off-PC backup"; row.Arg = "open"; }
                else if (safe == null) { row.Text = "No status yet - open it once"; row.Arg = "open"; }
                else { row.Text = "Doesn't report an off-PC backup"; row.Arg = "open"; }
                return row;
            }
            switch (Pick(i, now))
            {
                case "failed-long": row.Level = 2; row.Text = "Off-PC backup isn't working" + (i.Last != null ? " (last: " + Day(i.Last.Value, now) + ")" : " - no copy yet"); row.Tip = "It has failed for 7 days or more."; break;
                case "due": row.Level = 1; row.Text = "Off-PC backup is overdue (last: " + LastText(i, now) + ")"; row.Tip = "None in 30 days - plug in the USB drive or check your NAS."; break;
                case "sync-only": row.Level = 1; row.Text = "Only copy outside this PC: OneDrive (or your sync folder)"; row.Tip = "Set up an off-PC backup to a USB drive or your NAS."; break;
                case "failed": row.Text = "The last off-PC backup didn't work - it tries again"; break;
                case "waiting": row.Text = "Off-PC backup waiting for " + Where(i.Kind); row.Tip = "It backs up as soon as it can reach it."; break;
                case "ok": row.Level = 0; row.Text = "Off-PC backup to " + Where(i.Kind == null ? "folder" : i.Kind).Replace("its backup folder", "a folder") + " - last one " + Checkup.Ago(i.Last.Value, now); break;
                case "off": row.Text = "Off-PC backup is off"; break;
                default: row.Text = "Off-PC backup: no news yet"; break;
            }
            return row;
        }
        // ... and Hallow Vault's family backup (counts, on/off and a time only - never a destination's path or an error's words)
        public static BackupRow VaultRow(Dictionary<string, object> raw, DateTime now)
        {
            var row = new BackupRow { App = "Vault", Arg = "open family", Level = -1 };
            object fo = null; var fam = raw != null && raw.TryGetValue("family", out fo) ? fo as Dictionary<string, object> : null;
            if (fam == null) { row.Text = raw == null ? "No status yet - open it once" : "Update to 1.16 to back up the Hallow apps' settings"; row.Arg = "open"; return row; }
            var dests = Family.List(fam, "destinations"); var last = Family.Time(fam, "lastBackup");
            int errs = dests.Count(d => Family.Str(d, "lastError") != null && !Family.Bool(d, "blocked")), blocked = dests.Count(d => Family.Bool(d, "blocked"));
            if (dests.Count == 0 && fam.ContainsKey("errors") && fam["errors"] is System.Collections.ArrayList) errs = ((System.Collections.ArrayList)fam["errors"]).Count;
            if (!Family.Bool(fam, "on")) { row.Level = 1; row.Text = "Family backup has no destination"; row.Tip = "Pick a folder (your NAS or another drive) in Hallow Vault > Hallow family backup."; }
            else if (blocked > 0) { row.Level = 2; row.Text = "Family backup blocked by Ransomware protection"; }
            else if (errs > 0) { row.Level = 2; row.Text = "Family backup failed" + (errs > 1 ? " for " + errs + " destinations" : ""); }
            else if (last == null) { row.Level = 1; row.Text = "Family backup hasn't run yet"; }
            else if ((now - last.Value).TotalDays > 8 || Family.Bool(fam, "stale")) { row.Level = 1; row.Text = "Family backup: last one " + Checkup.Ago(last.Value, now); }
            else { row.Level = 0; row.Text = "Family backup: last one " + Checkup.Ago(last.Value, now); }
            return row;
        }
        // the installed ones, in this order (an app that isn't installed has no line)
        public static List<BackupRow> Rows(Func<string, bool> installed, Func<string, Dictionary<string, object>> raw, Func<string, string> version, DateTime now)
        {
            var r = new List<BackupRow>();
            foreach (var a in Apps) if (installed(a)) r.Add(AppRow(a, FamilyBoard.Safe(a, raw(a)), version(a), now));
            if (installed("Vault")) r.Add(VaultRow(raw("Vault"), now));
            return r;
        }

        // ---- --snap checks (family-237-checks.txt): made-up status files in a temp folder for every state; nothing of this PC is read
        public static string Run237()
        {
            var lines = new List<string>(); int pass = 0, fail = 0;
            Action<bool, string> ok = (cond, name) => { if (cond) pass++; else fail++; lines.Add((cond ? "ok   " : "FAIL ") + name); };
            var tmp = Path.Combine(Path.GetTempPath(), "HallowHub237-checks-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            var made = new List<string>();
            try
            {
                Directory.CreateDirectory(tmp);
                var now = new DateTime(2026, 12, 1, 12, 0, 0);
                Func<DateTime, string> iso = t => t.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
                string ver = null;
                var env = new CheckEnv { Roaming = tmp, Local = tmp, Now = () => now, Exe = a => Path.Combine(tmp, "Hallow" + a + ".exe"), VersionOf = e => ver ?? "",
                    Installed = () => new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("Keys", "k"), new KeyValuePair<string, string>("Financials", "f") } };
                Action<string, string> write = (app, json) =>
                {
                    var d = Path.Combine(tmp, "Hallow" + app); Directory.CreateDirectory(d); var sf = Path.Combine(d, "status.json");
                    File.WriteAllText(sf, json, new UTF8Encoding(false)); if (!made.Contains(sf)) made.Add(sf);
                };
                Func<string, string, string> st = (state, extra) => "{\"app\":\"Keys\",\"version\":\"2.26\",\"running\":true,\"locked\":true,\"offsite\":{" + extra + (extra.Length > 0 ? "," : "") + "\"state\":" + (state == null ? "null" : "\"" + state + "\"") + "}}";
                Func<CheckItem> keys = () => Checkup.BackupsCheck(env, env.Installed()).FirstOrDefault(x => x.Id == "offsite-keys");
                Func<CheckItem, bool> open = x => x != null && x.Fixes.Count == 1 && x.Fixes[0].Label == "Open" && x.Fixes[0].Kind == "open" && x.Fixes[0].Arg == "open backup";

                write("Keys", st("ok", "\"on\":true,\"kind\":\"nas\",\"last\":\"" + iso(now.AddDays(-2)) + "\",\"syncOnly\":false"));
                var k = keys(); ok(k != null && k.Level == 0 && k.Title == "Off-PC backup of Hallow Keys: last one 2 days ago" && k.Detail == "To your NAS." && open(k), "ok: OK line (" + (k == null ? "none" : k.Title) + ")");
                write("Keys", st("due", "\"on\":true,\"kind\":\"usb\",\"last\":\"" + iso(new DateTime(2026, 10, 17, 9, 30, 0)) + "\",\"syncOnly\":false"));
                k = keys(); ok(k != null && k.Level == 1 && k.Title == "Off-PC backup of Hallow Keys is overdue (last: 17 Oct)" && open(k), "due: a warning with the date (" + (k == null ? "none" : k.Title) + ")");
                write("Keys", st("due", "\"on\":true,\"kind\":\"usb\",\"last\":\"2025-11-20T09:30:00\",\"syncOnly\":false"));
                k = keys(); ok(k != null && k.Title.EndsWith("(last: 20 Nov 2025)"), "due: a date from another year has its year (" + (k == null ? "none" : k.Title) + ")");
                write("Keys", st("due", "\"on\":true,\"kind\":\"usb\",\"last\":null,\"syncOnly\":false"));
                k = keys(); ok(k != null && k.Title.EndsWith("(last: never)"), "due: never backed up says never");
                write("Keys", st("failed", "\"on\":true,\"kind\":\"nas\",\"last\":\"" + iso(now.AddDays(-10)) + "\",\"syncOnly\":false"));
                k = keys(); ok(k != null && k.Level == 2 && k.Title == "Off-PC backup of Hallow Keys has failed for 7+ days" && k.Detail.Contains("21 Nov") && open(k), "failed 10 days: a problem (" + (k == null ? "none" : k.Detail) + ")");
                write("Keys", st("failed", "\"on\":true,\"kind\":\"nas\",\"last\":\"" + iso(now.AddDays(-7)) + "\",\"syncOnly\":false"));
                k = keys(); ok(k != null && k.Level == 2, "failed exactly 7 days: a problem");
                write("Keys", st("failed", "\"on\":true,\"kind\":\"nas\",\"last\":null,\"syncOnly\":false"));
                k = keys(); ok(k != null && k.Level == 2 && k.Detail.StartsWith("It hasn't worked yet"), "failed and never worked: a problem");
                write("Keys", st("failed", "\"on\":true,\"kind\":\"nas\",\"last\":\"" + iso(now.AddDays(-3)) + "\",\"syncOnly\":false"));
                k = keys(); ok(k != null && k.Level == -1 && k.Title == "The last off-PC backup of Hallow Keys didn't work" && open(k), "failed 3 days ago: only an info line");
                write("Keys", st("waiting", "\"on\":true,\"kind\":\"usb\",\"last\":\"" + iso(now.AddDays(-4)) + "\",\"syncOnly\":false"));
                k = keys(); ok(k != null && k.Level == -1 && k.Title == "Off-PC backup of Hallow Keys is waiting for the USB drive" && open(k), "waiting (usb): info line (" + (k == null ? "none" : k.Title) + ")");
                write("Keys", st("waiting", "\"on\":true,\"kind\":\"nas\",\"last\":\"" + iso(now.AddDays(-4)) + "\",\"syncOnly\":false"));
                k = keys(); ok(k != null && k.Level == -1 && k.Title.EndsWith("waiting for your NAS"), "waiting (nas): info line (" + (k == null ? "none" : k.Title) + ")");
                write("Keys", st("off", "\"on\":false,\"kind\":null,\"last\":null,\"syncOnly\":true"));
                k = keys(); ok(k != null && k.Level == 1 && k.Title == "Your only copy of Hallow Keys outside this PC is OneDrive (or your sync folder)" && open(k), "syncOnly: a warning (" + (k == null ? "none" : k.Title) + ")");
                write("Keys", st("waiting", "\"on\":true,\"kind\":\"usb\",\"last\":null,\"syncOnly\":true"));
                k = keys(); ok(k != null && k.Level == 1 && k.Title.StartsWith("Your only copy"), "syncOnly while waiting for a first backup: still the warning");
                write("Keys", st("off", "\"on\":false,\"kind\":null,\"last\":null,\"syncOnly\":false"));
                k = keys(); ok(k != null && k.Level == -1 && k.Title == "Off-PC backup of Hallow Keys is off", "off (no sync folder either): info line");
                // older apps: a gentle line only when the version is known to be older
                write("Keys", "{\"app\":\"Keys\",\"version\":\"2.25\",\"running\":true,\"locked\":true}");
                k = keys(); ok(k != null && k.Level == -1 && k.Title == "Update Hallow Keys to set up an off-PC backup" && k.Fixes.Count == 0, "Keys 2.25 (status version): the gentle update line");
                write("Keys", "{\"app\":\"Keys\",\"running\":true,\"locked\":true}");
                ver = "2.24.0.0"; k = keys(); ok(k != null && k.Title.StartsWith("Update Hallow Keys"), "Keys 2.24 (exe version only): the gentle update line");
                ver = "2.26.0.0"; k = keys(); ok(k == null, "Keys 2.26 without offsite: nothing");
                ver = ""; k = keys(); ok(k == null, "Keys version unknown: nothing");
                ver = "garbage"; k = keys(); ok(k == null, "Keys version unreadable: nothing"); ver = null;
                // Hallow Financials 1.4
                Func<CheckItem> fin = () => Checkup.BackupsCheck(env, env.Installed()).FirstOrDefault(x => x.Id == "offsite-financials");
                write("Financials", "{\"app\":\"Financials\",\"version\":\"1.4\",\"running\":true,\"vault\":true,\"locked\":false,\"offsite\":{\"on\":false,\"kind\":null,\"last\":null,\"state\":\"off\",\"syncOnly\":true}}");
                var f = fin(); ok(f != null && f.Level == 1 && f.Title == "Your only copy of Hallow Financials outside this PC is OneDrive (or your sync folder)" && f.Fixes[0].App == "Financials" && f.Fixes[0].Arg == "open backup", "Financials syncOnly: a warning with Open");
                write("Financials", "{\"app\":\"Financials\",\"version\":\"1.4\",\"offsite\":{\"on\":true,\"kind\":\"usb\",\"last\":\"" + iso(now.AddDays(-40)) + "\",\"state\":\"due\",\"syncOnly\":false}}");
                f = fin(); ok(f != null && f.Level == 1 && f.Title == "Off-PC backup of Hallow Financials is overdue (last: 22 Oct)", "Financials due (" + (f == null ? "none" : f.Title) + ")");
                write("Financials", "{\"app\":\"Financials\",\"version\":\"1.3\",\"running\":true,\"vault\":true}");
                f = fin(); ok(f != null && f.Title == "Update Hallow Financials to set up an off-PC backup", "Financials 1.3: the gentle update line");
                write("Financials", "{\"app\":\"Financials\",\"version\":\"1.4\",\"running\":true,\"vault\":true}");
                f = fin(); ok(f == null, "Financials 1.4 without offsite: nothing");
                ok(Older("Financials", "1.3.2") && !Older("Financials", "1.4.0.0") && Older("Keys", "2.25.9") && !Older("Keys", "2.26") && !Older("Keys", null) && !Older("Gear", "1.0"), "versions: older than 2.26 / 1.4");
                // privacy: only the five fields and fixed words - a path, label or share in any field is dropped
                var leak = FamilyBoard.Safe("Keys", new JavaScriptSerializer().Deserialize<Dictionary<string, object>>("{\"version\":\"2.26\",\"offsite\":{\"on\":true,\"kind\":\"E:\\\\Backups\",\"last\":\"\\\\\\\\nas\\\\keys\",\"state\":\"ok\",\"syncOnly\":\"yes\",\"path\":\"E:\\\\Backups\",\"share\":\"\\\\\\\\nas\\\\keys\",\"label\":\"MY USB\"},\"offsitePath\":\"E:\\\\x\"}"));
                ok(leak.Keys.Where(x => x.StartsWith("offsite")).OrderBy(x => x).SequenceEqual(new[] { "offsiteOn", "offsiteState" }) && !leak.Values.OfType<string>().Any(v => v.Contains("\\") || v.Contains("USB")), "privacy: a path or label in kind / last / syncOnly and extra fields are dropped (" + string.Join(",", leak.Keys) + ")");
                ok(new[] { "offsiteOn", "offsiteKind", "offsiteLast", "offsiteState", "offsiteSyncOnly" }.All(x => FamilyBoard.AllowedKeys("Keys").Contains(x) && FamilyBoard.AllowedKeys("Financials").Contains(x)), "privacy: the five offsite fields are on Keys' and Financials' allowed lists");
                var weird = FamilyBoard.Safe("Keys", new JavaScriptSerializer().Deserialize<Dictionary<string, object>>("{\"offsite\":{\"on\":true,\"state\":\"exploded\",\"kind\":\"cloud\"}}"));
                ok(Pick(Read(weird), now) == null && CheckItems("Keys", weird, "2.26", now).Count == 0, "an unknown state or kind word: nothing said");
                write("Keys", "{\"version\":\"2.26\",\"offsite\":{\"on\":true,\"kind\":\"usb\",\"last\":\"" + iso(now.AddDays(-40)) + "\",\"state\":\"due\",\"syncOnly\":false,\"path\":\"E:\\\\Secret Backups\",\"label\":\"MY-USB\"}}");
                k = keys(); ok(k != null && !(k.Title + k.Detail).Contains("Secret") && !(k.Title + k.Detail).Contains("MY-USB"), "the checkup reads Keys through the privacy filter");
                // the cards
                Func<string, string, AppCard> card = (app, json) => FamilyBoard.Describe(app, true, true, null, FamilyBoard.Safe(app, new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json)), null);
                FamilyBoard.OffsiteNow = now;
                var kc = card("Keys", st("due", "\"on\":true,\"kind\":\"usb\",\"last\":\"" + iso(new DateTime(2026, 10, 17)) + "\",\"syncOnly\":false"));
                ok(kc.Line == "Locked" && kc.Sub == "Off-PC backup overdue" && kc.SubLevel == 2 && kc.Actions.Any(a => a.Label == "Backup" && a.Line == "open backup") && kc.Tip.Contains("17 Oct"), "Keys card: overdue on the second line, Backup, the date in the tooltip");
                kc = card("Keys", st("ok", "\"on\":true,\"kind\":\"nas\",\"last\":\"" + iso(now.AddHours(-5)) + "\",\"syncOnly\":false"));
                ok(kc.Sub == "Off-PC backup 5 hours ago" && kc.SubLevel == 0 && !kc.Actions.Any(a => a.Label == "Backup"), "Keys card: OK - when, no Backup button (" + kc.Sub + ")");
                kc = card("Keys", st("waiting", "\"on\":true,\"kind\":\"usb\",\"last\":\"" + iso(now.AddDays(-3)) + "\",\"syncOnly\":false"));
                ok(kc.Sub == "Off-PC backup: waiting for the USB drive" && kc.SubLevel == 0, "Keys card: waiting");
                kc = card("Keys", st("failed", "\"on\":true,\"kind\":\"nas\",\"last\":\"" + iso(now.AddDays(-9)) + "\",\"syncOnly\":false"));
                ok(kc.Sub == "Off-PC backup isn't working" && kc.SubLevel == 2 && kc.Actions.Any(a => a.Line == "open backup"), "Keys card: failed 7+ days");
                kc = card("Keys", "{\"version\":\"2.25\",\"running\":true,\"locked\":false}");
                ok(kc.Line == "Unlocked" && kc.Sub == null && !kc.Actions.Any(a => a.Line == "open backup"), "Keys 2.25 card: as before");
                var fc = card("Financials", "{\"version\":\"1.4\",\"vault\":true,\"locked\":false,\"offsite\":{\"on\":false,\"state\":\"off\",\"syncOnly\":true}}");
                ok(fc.Line == "Vault unlocked" && fc.Sub == "Only copy off this PC: OneDrive" && fc.SubLevel == 2 && fc.Actions.Any(a => a.Label == "Lock now") && fc.Actions.Any(a => a.Label == "Backup"), "Financials card: sync folder only, Lock now and Backup");
                fc = card("Financials", "{\"version\":\"1.3\",\"vault\":true,\"locked\":true}");
                ok(fc.Sub == "Hub only sees whether it's locked" && !fc.Actions.Any(a => a.Label == "Backup"), "Financials 1.3 card: as before");
                FamilyBoard.OffsiteNow = null;
                // the Backups summary
                var rows = Rows(a => true, a => a == "Vault" ? new JavaScriptSerializer().Deserialize<Dictionary<string, object>>("{\"running\":true,\"family\":{\"on\":true,\"lastBackup\":\"" + iso(now.AddDays(-1)) + "\",\"destinations\":[{\"path\":\"\\\\\\\\nas\\\\family\"}]}}") : env.Status(a), a => null, now);
                ok(rows.Select(x => x.App).SequenceEqual(new[] { "Keys", "Financials", "Vault" }), "summary: Keys, Financials, Vault - one line each");
                ok(rows[0].Level == 1 && rows[0].Text == "Off-PC backup is overdue (last: 22 Oct)" && rows[0].Arg == "open backup", "summary: Keys overdue (" + rows[0].Text + ")");
                ok(rows[1].Level == -1 && rows[1].Text == "Doesn't report an off-PC backup" && rows[1].Arg == "open", "summary: Financials 1.4 without offsite (" + rows[1].Text + ")");
                ok(rows[2].Level == 0 && rows[2].Text == "Family backup: last one 24 hours ago" && !rows[2].Text.Contains("nas"), "summary: Vault's family backup, no destination path (" + rows[2].Text + ")");
                var sr = AppRow("Keys", FamilyBoard.Safe("Keys", new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(st("ok", "\"on\":true,\"kind\":\"usb\",\"last\":\"" + iso(now.AddDays(-3)) + "\",\"syncOnly\":false"))), null, now);
                ok(sr.Level == 0 && sr.Text == "Off-PC backup to the USB drive - last one 3 days ago", "summary: Keys OK (" + sr.Text + ")");
                sr = AppRow("Keys", FamilyBoard.Safe("Keys", new JavaScriptSerializer().Deserialize<Dictionary<string, object>>("{\"version\":\"2.25\"}")), null, now);
                ok(sr.Text == "Update to 2.26 to set up an off-PC backup" && sr.Level == -1, "summary: Keys 2.25 - update to 2.26");
                ok(Rows(a => a == "Vault", a => null, a => null, now).Select(x => x.App).SequenceEqual(new[] { "Vault" }), "summary: apps that aren't installed have no line");
                ok(VaultRow(new JavaScriptSerializer().Deserialize<Dictionary<string, object>>("{\"family\":{\"on\":false}}"), now).Text == "Family backup has no destination"
                    && VaultRow(new JavaScriptSerializer().Deserialize<Dictionary<string, object>>("{\"family\":{\"on\":true,\"lastBackup\":\"" + iso(now.AddDays(-1)) + "\",\"destinations\":[{\"lastError\":\"Access to E:\\\\x denied\"}]}}"), now).Text == "Family backup failed"
                    && VaultRow(new JavaScriptSerializer().Deserialize<Dictionary<string, object>>("{\"running\":true}"), now).Text.StartsWith("Update to 1.16"), "summary: Vault without a destination / failed (no error words) / older");
                // the whole checkup - and so the quiet weekly one, which runs the same Checkup.Run
                write("Keys", st("failed", "\"on\":true,\"kind\":\"nas\",\"last\":\"" + iso(now.AddDays(-12)) + "\",\"syncOnly\":false"));
                env.Usual = () => new List<string>(); env.Running = a => false; env.RunningExes = () => new HashSet<string>(); env.StartsWithWindows = a => true; env.NotificationsOff = () => new List<string>(); env.ReleaseJson = () => null; env.Packages = Path.Combine(tmp, "Packages");
                var all = Checkup.Run(env);
                ok(all.Items.Any(x => x.Id == "offsite-keys" && x.Area == "Backups" && x.Level == 2) && all.Items.Any(x => x.Id == "offsite-financials") == false && all.Problems >= 1, "Checkup.Run (the weekly quiet run too): Keys' failed off-PC backup counts as a problem");
                ok(Unknown("error unknown command") && Unknown("error no page called backup") && !Unknown("ok") && !Unknown(null), "Open: an older app's error reply falls back to a plain open");
                ok(typeof(Program).Assembly.GetName().Version.ToString().StartsWith("2.38.") && Program.Version.StartsWith("2.38"), "version 2.38 or a 2.38 patch (" + typeof(Program).Assembly.GetName().Version + ")");
            }
            catch (Exception e) { fail++; lines.Add("FAIL exception: " + e); }
            finally
            {
                FamilyBoard.OffsiteNow = null;
                foreach (var mf in made) try { if (File.Exists(mf)) File.Delete(mf); } catch { }
                foreach (var a in new[] { "Keys", "Financials" }) try { var d = Path.Combine(tmp, "Hallow" + a); if (Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); } catch { }
                try { if (Directory.Exists(tmp) && !Directory.EnumerateFileSystemEntries(tmp).Any()) Directory.Delete(tmp); } catch { }
            }
            lines.Add(""); lines.Add(pass + " passed, " + fail + " failed");
            return string.Join("\r\n", lines);
        }
    }

    public partial class HubWindow
    {
        StackPanel backupsHost;

        // the Backups summary on the Hallow apps page: one quiet line each for Keys, Financials and Vault's family backup
        List<BackupRow> BackupRows()
        {
            try { return Offsite.Rows(Family.Installed, Family.Status, a => FamilyBoard.ExeVersion(a), DateTime.Now); } catch { return new List<BackupRow>(); }
        }
        void ShowBackups(List<BackupRow> rows)
        {
            if (backupsHost == null) return;
            backupsHost.Children.Clear();
            if (rows == null || rows.Count == 0) return;
            backupsHost.Children.Add(BackupsBox(rows));
        }
        FrameworkElement BackupsBox(List<BackupRow> rows)
        {
            var box = new Border { Background = (Brush)FindResource("Panel"), CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 10, 10, 8), Margin = new Thickness(0, 4, 0, 6) };
            var sp = new StackPanel();
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
            var hi = Icons.Make("floppy-disk", 11, B("#A98BE0")); hi.Margin = new Thickness(0, 0, 8, 0); head.Children.Add(hi);
            head.Children.Add(new TextBlock { Text = "BACKUPS", FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = B("#A98BE0"), VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(head);
            foreach (var r in rows) sp.Children.Add(BackupRowView(r));
            box.Child = sp; return box;
        }
        FrameworkElement BackupRowView(BackupRow r)
        {
            var g = new Grid { Margin = new Thickness(0, 1, 0, 1), MinHeight = 28 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(124) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var ic = Icons.Make(LevelIcon(r.Level), 12, LevelBrush(r.Level)); ic.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(ic);
            var name = new TextBlock { Text = "Hallow " + r.App, FontSize = 12.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            Grid.SetColumn(name, 1); g.Children.Add(name);
            var txt = new TextBlock { Text = r.Text, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = r.Text + (r.Tip != null ? "\n" + r.Tip : ""),
                Foreground = r.Level == 2 ? (Brush)B("#F05A5A") : r.Level == 1 ? (Brush)B("#F0BE5A") : r.Level < 0 ? (Brush)FindResource("Muted") : (Brush)FindResource("Text") };
            Grid.SetColumn(txt, 2); g.Children.Add(txt);
            var open = new Button { Content = "Open", Style = (Style)FindResource("Ghost"), Padding = new Thickness(10, 3, 10, 3), FontSize = 11.5, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
                ToolTip = r.Arg == "open backup" ? "Open Hallow " + r.App + "'s backup settings" : r.Arg == "open family" ? "Open Hallow Vault's family backup" : "Open Hallow " + r.App };
            var row = r; open.Click += (s, e) => OpenBackup(row.App, row.Arg, open);
            Grid.SetColumn(open, 3); g.Children.Add(open);
            return g;
        }
        // Open from the summary: start the app when it's closed, else its pipe (an older app that doesn't know the command: plain "open")
        void OpenBackup(string app, string arg, Button bt)
        {
            if (Snap.On) return;
            if (CheckEnv.InAppPackage()) { Status("Hub is running inside Claude's sandbox - quit it and open it from the Start menu first, so the apps start on your PC."); return; }
            var name = "Hallow " + app;
            if (!Family.Running(app)) { StartApp(app); Status("Opening " + name + "..."); return; }
            bt.IsEnabled = false;
            new Thread(() =>
            {
                var r = Family.Send(app, arg);
                if (arg != "open" && Offsite.Unknown(r)) r = Family.Send(app, "open");
                Dispatcher.BeginInvoke(new Action(() => { bt.IsEnabled = true; Status(Family.Ok(r) ? "Opened " + name + "." : name + (r == null ? " isn't answering." : " didn't take that.")); }));
            }) { IsBackground = true }.Start();
        }

        // --snap (test family only): made-up Keys / Financials / Vault status files in the test folder for the page, the checkup's
        // Backups lines, every card state and every summary state - in this window's look (dark or light), normal and narrow.
        // Only the files made here are removed again.
        void SnapOffsite(string dir)
        {
            var t = Environment.GetEnvironmentVariable("HALLOW_FAMILY_TEST"); if (string.IsNullOrEmpty(t)) return;
            var made = new List<string>(); var dirs = new List<string>();
            var now = DateTime.Now; Func<DateTime, string> iso = x => x.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
            Action<string, string> put = (f, text) =>
            {
                var d = Path.GetDirectoryName(f);
                for (var p = d; p != null && p.Length > t.Length && !Directory.Exists(p); p = Path.GetDirectoryName(p)) dirs.Insert(0, p);
                Directory.CreateDirectory(d);
                if (File.Exists(f)) return;   // never overwrite what the test folder already has
                File.WriteAllText(f, text, new UTF8Encoding(false)); made.Add(f);
            };
            try
            {
                foreach (var a in new[] { "Keys", "Financials", "Vault" }) put(Path.Combine(t, "Programs", "Hallow " + a, "Hallow" + a + ".exe"), "");
                put(Path.Combine(t, "HallowKeys", "status.json"), "{\"app\":\"Keys\",\"version\":\"2.26\",\"running\":true,\"locked\":true,\"offsite\":{\"on\":true,\"kind\":\"usb\",\"last\":\"" + iso(now.AddDays(-41)) + "\",\"state\":\"due\",\"syncOnly\":false}}");
                put(Path.Combine(t, "HallowFinancials", "status.json"), "{\"app\":\"Financials\",\"version\":\"1.4\",\"running\":true,\"vault\":true,\"locked\":true,\"offsite\":{\"on\":false,\"kind\":null,\"last\":null,\"state\":\"off\",\"syncOnly\":true}}");
                put(Path.Combine(t, "HallowVault", "status.json"), "{\"app\":\"Vault\",\"running\":true,\"family\":{\"on\":true,\"lastBackup\":\"" + iso(now.AddHours(-20)) + "\",\"destinations\":[{\"lastError\":null}]}}");
                familyBtn.IsChecked = true; FillFamily(true);
                Snap.Save(this, Path.Combine(dir, "backups.png"), 1180, 900);
                Snap.Save(this, Path.Combine(dir, "backups-narrow.png"), 960, 640);
                // the checkup with its Backups lines
                checkup = Checkup.Run(CheckupEnv()); checkupHidden = false; checkupDone = null; ShowCheckup();
                var keepMax = familyScroll.MaxHeight; familyScroll.MaxHeight = 3000;
                Snap.Save(this, Path.Combine(dir, "offsite-checkup.png"), 1180, 1500); Snap.Save(this, Path.Combine(dir, "offsite-checkup-narrow.png"), 960, 1500);
                familyScroll.MaxHeight = keepMax;
                File.WriteAllText(Path.Combine(dir, "offsite-checkup.txt"), string.Join("\r\n", checkup.Items.Where(i => i.Area == "Backups").Select(i => i.Id + " [" + i.Level + "] " + i.Title + " | " + i.Detail + " | " + string.Join(", ", i.Fixes.Select(x => x.Label + "=" + x.Kind + ":" + x.Arg)))));
                checkup = null; ShowCheckup(); familyBtn.IsChecked = false;
                // every state: cards and summary lines (made up in memory)
                var js = new JavaScriptSerializer();
                Func<string, string, string, Dictionary<string, object>> S0 = (app, ver, off) => FamilyBoard.Safe(app, js.Deserialize<Dictionary<string, object>>("{\"version\":\"" + ver + "\",\"vault\":true,\"locked\":true" + (off != null ? ",\"offsite\":{" + off + "}" : "") + "}"));
                var states = new List<Tuple<string, string, string, string>> {
                    Tuple.Create("Keys", "2.26", "\"on\":true,\"kind\":\"nas\",\"last\":\"" + iso(now.AddHours(-6)) + "\",\"state\":\"ok\",\"syncOnly\":false", "ok"),
                    Tuple.Create("Keys", "2.26", "\"on\":true,\"kind\":\"usb\",\"last\":\"" + iso(now.AddDays(-41)) + "\",\"state\":\"due\",\"syncOnly\":false", "due"),
                    Tuple.Create("Keys", "2.26", "\"on\":true,\"kind\":\"nas\",\"last\":\"" + iso(now.AddDays(-9)) + "\",\"state\":\"failed\",\"syncOnly\":false", "failed 9 days"),
                    Tuple.Create("Keys", "2.26", "\"on\":true,\"kind\":\"nas\",\"last\":\"" + iso(now.AddDays(-2)) + "\",\"state\":\"failed\",\"syncOnly\":false", "failed 2 days"),
                    Tuple.Create("Keys", "2.26", "\"on\":true,\"kind\":\"usb\",\"last\":\"" + iso(now.AddDays(-3)) + "\",\"state\":\"waiting\",\"syncOnly\":false", "waiting"),
                    Tuple.Create("Keys", "2.26", "\"on\":false,\"kind\":null,\"last\":null,\"state\":\"off\",\"syncOnly\":true", "sync only"),
                    Tuple.Create("Keys", "2.26", "\"on\":false,\"kind\":null,\"last\":null,\"state\":\"off\",\"syncOnly\":false", "off"),
                    Tuple.Create("Keys", "2.25", (string)null, "older"),
                    Tuple.Create("Financials", "1.4", "\"on\":false,\"kind\":null,\"last\":null,\"state\":\"off\",\"syncOnly\":true", "sync only"),
                    Tuple.Create("Financials", "1.4", "\"on\":true,\"kind\":\"folder\",\"last\":\"" + iso(now.AddDays(-1)) + "\",\"state\":\"ok\",\"syncOnly\":false", "ok") };
                var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(15) };
                var rowsAll = new List<BackupRow>();
                foreach (var s in states)
                {
                    var c = FamilyBoard.Describe(s.Item1, true, true, s.Item2, S0(s.Item1, s.Item2, s.Item3), null);
                    c.StateText = s.Item4; grid.Children.Add(CardView(c));
                    rowsAll.Add(Offsite.AppRow(s.Item1, S0(s.Item1, s.Item2, s.Item3), s.Item2, now));
                }
                var lines = new StackPanel { Margin = new Thickness(20) };
                lines.Children.Add(BackupsBox(rowsAll.Take(4).ToList()));
                lines.Children.Add(BackupsBox(rowsAll.Skip(4).Concat(new[] {
                    Offsite.VaultRow(js.Deserialize<Dictionary<string, object>>("{\"family\":{\"on\":true,\"lastBackup\":\"" + iso(now.AddHours(-20)) + "\"}}"), now),
                    Offsite.VaultRow(js.Deserialize<Dictionary<string, object>>("{\"family\":{\"on\":false}}"), now),
                    Offsite.VaultRow(js.Deserialize<Dictionary<string, object>>("{\"family\":{\"on\":true,\"destinations\":[{\"lastError\":\"x\"}]}}"), now),
                    Offsite.VaultRow(js.Deserialize<Dictionary<string, object>>("{\"running\":true}"), now) }).ToList()));
                foreach (var w in new[] { Tuple.Create((UIElement)grid, "offsite-cards"), Tuple.Create((UIElement)lines, "backups-states") })
                    foreach (var width in new[] { 1180, 760 })
                    {
                        var win = new Window { Background = (Brush)FindResource("Bg"), Foreground = Foreground, FontFamily = FontFamily, FontSize = FontSize, Content = w.Item1 };
                        foreach (var k in Resources.Keys) win.Resources[k] = Resources[k];
                        Snap.Save(win, Path.Combine(dir, w.Item2 + (width < 1000 ? "-narrow" : "") + ".png"), width, 0);
                        win.Content = null;
                    }
            }
            finally
            {
                foreach (var mf in made) try { if (File.Exists(mf)) File.Delete(mf); } catch { }
                foreach (var dd in dirs.OrderByDescending(x => x.Length)) try { if (Directory.Exists(dd) && !Directory.EnumerateFileSystemEntries(dd).Any()) Directory.Delete(dd); } catch { }   // deepest first
                try { FillFamily(true); } catch { }
            }
        }
    }
}
