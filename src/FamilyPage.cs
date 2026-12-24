// Hallow Hub v2.17 - the whole family: a Family page (the people button next to Stats) with a card for every Hallow app -
// installed / running / not installed, its version, a live line from its status.json, and a few quick actions over its pipe.
// Privacy: an app's status.json goes through Safe() first - only the counts and states listed there are ever read, so an email
// subject or sender, a torrent name, a place, an amount or an address can't reach a card even if an app put one in its file.
// Nothing here runs by itself: every action is a click. Nothing pops up (results go to the status line), and actions that would
// make Windows ask (UAC - a NordLynx connect or disconnect in Hallow VPN) are never offered. Install hands off to Hallow Setup
// (or the app's GitHub releases page) - Hub never downloads or runs an installer.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace HallowHub
{
    public class CardAction
    {
        public string Label, Kind, Line, Tip, OkText, FailText;   // Kind: pipe (sends Line), start, install, url (opens Line), places-set
        public Func<string, string> OkFrom;   // v2.20: the status line from the app's "ok {...}" answer (e.g. Gear's refresh: started / too soon / during a game)
        public bool Enabled = true, IconOnly;
        // v2.26: after an "ok", Hub asks the app for "status" every 2 s (through the privacy filter) until this returns the line to show -
        // 90 s at most, never in snapshots (Hallow Net's Diagnose: wait until "diagnosing" is false, then say the verdict)
        public Func<Dictionary<string, object>, string> DoneFrom;
    }
    public class AppCard
    {
        public string App, Title, Icon, Version, State, StateText, Line, Sub, Tip;   // State: running, stopped, missing, active, idle, server, off
        public int LineLevel, SubLevel;   // 0 plain, 1 good (green), 2 look at it (amber)
        public bool Installed, Running;
        public List<CardAction> Actions = new List<CardAction>();
        public string AllText()
        {
            return string.Join(" | ", new[] { Title, Version, StateText, Line, Sub, Tip }.Concat(Actions.SelectMany(a => new[] { a.Label, a.Tip, a.OkText, a.FailText })).Where(s => !string.IsNullOrEmpty(s)));
        }
    }
    public class PlacesHealth { public bool Ok; public string Version, Error; public DateTime At; }

    public static partial class FamilyBoard
    {
        public static readonly string[] Groups = { "Play", "Protect", "Everyday" };
        public static readonly string[][] Layout = {
            new[] { "Mixer", "Overlay", "Clips", "Vault", "Remote", "Browser", "Gear", "Net" },   // v2.26: Net (it watches your game's connection)
            new[] { "Guard", "Shield", "VPN", "Keys", "Assist", "Doctor", "Updates", "NAS" },   // v2.42: NAS (its health and the Hallow services on it)   // v2.27: Doctor (crashes and PC health), Updates (every app patched)
            new[] { "Tasks", "Torrents", "Email", "Financials", "Home", "Places", "Capture", "Display", "Find", "Switch", "Files", "Paint", "Notes", "Uninstall", "Clock", "Fonts", "Photos", "Messages", "Printer", "Calculator" } };   // v2.42: Messages, Printer, Calculator   // v2.23: Capture and Display; v2.24: Find; v2.25: Files; v2.26: Paint, Notes, Uninstall; v2.27: Switch (next to Find), Clock, Fonts; v2.30: Photos
        public static IEnumerable<string> AllApps { get { return Layout.SelectMany(x => x); } }
        // Shield is a browser extension (its bridge writes status.json) and Places a server on the NAS: no exe, no pipe
        public static bool WindowsApp(string app) { return app != "Shield" && app != "Places"; }
        static readonly string[] WithSettings = { "Tasks", "VPN", "Torrents", "Financials", "Email", "Home", "Gear", "Display", "Files", "Net", "Uninstall", "Doctor", "Updates", "Switch", "Clock", "Fonts", "Messages", "Printer", "Calculator", "NAS" };   // v2.42: all four take "open settings"   // "open settings" on their pipes (v2.25: Files; v2.26: Net and Uninstall - Paint and Notes take "invoke settings"; v2.27: Doctor, Updates, Switch, Clock, Fonts)
        public static bool HasSettings(string app) { return WithSettings.Contains(app); }
        public static string Icon(string app)
        {
            switch (app)
            {
                case "Mixer": return "sliders"; case "Overlay": return "layer-group"; case "Clips": return "film"; case "Vault": return "floppy-disk";
                case "Remote": return "mobile-screen"; case "Browser": return "globe"; case "Guard": return "shield-halved"; case "Shield": return "eye-slash";
                case "VPN": return "lock"; case "Keys": return "key"; case "Assist": return "hand-holding-heart"; case "Tasks": return "gauge-high";
                case "Torrents": return "magnet"; case "Email": return "envelope"; case "Financials": return "wallet"; case "Home": return "house"; case "Places": return "location-dot";
                case "Gear": return "keyboard"; case "Capture": return "camera"; case "Display": return "display"; case "Find": return "magnifying-glass"; case "Files": return "folder-open";
                case "Net": return "gauge-high"; case "Paint": return "tool-brush"; case "Notes": return "file-lines"; case "Uninstall": return "broom";   // v2.26
                case "Doctor": return "stethoscope"; case "Updates": return "arrows-rotate"; case "Switch": return "window-restore"; case "Clock": return "clock"; case "Fonts": return "font";   // v2.27
                case "Photos": return "images";   // v2.30
                case "Messages": return "comments"; case "Printer": return "print"; case "Calculator": return "calculator"; case "NAS": return "server";   // v2.42
            }
            return "gamepad";
        }
        public static string Blurb(string app)
        {
            switch (app)
            {
                case "Mixer": return "Per-app volume: game, chat, music"; case "Overlay": return "A stats panel over your games"; case "Clips": return "Save the last moments of a game";
                case "Vault": return "Backs up your game saves"; case "Remote": return "Your phone as a remote"; case "Browser": return "A fast browser for gamers, Shield built in";
                case "Guard": return "A safety center with built-in protection"; case "Shield": return "Blocks ads and trackers in your browser"; case "VPN": return "Your VPN, game-aware";
                case "Keys": return "Your passwords, on your PC"; case "Assist": return "Remote help for friends and family"; case "Tasks": return "A better Task Manager";
                case "Torrents": return "Torrents that only run over your VPN"; case "Email": return "A private email client"; case "Financials": return "Private personal finance";
                case "Home": return "Pets and smart home through your smart-home hub"; case "Places": return "Family location sharing on your NAS";
                case "Gear": return "Batteries of your mouse, headset and pads"; case "Capture": return "Screenshots and a private clipboard history";
                case "Display": return "Brightness, game display profiles and window layouts"; case "Find": return "Instant search for files, apps, sums and settings";
                case "Files": return "A faster file manager: tabs, dual pane, folder sizes";
                case "Net": return "Speeds, apps, ping - and whether it's your Wi-Fi, your internet or the game";   // v2.26
                case "Paint": return "A better Paint: layers, adjustments, quick edits"; case "Notes": return "A fast text and code editor: tabs, highlighting, find in files";
                case "Uninstall": return "Removes apps completely, leftovers included";
                case "Doctor": return "A crash and PC-health checkup in plain words"; case "Updates": return "Every app update in one place";   // v2.27
                case "Switch": return "A better Alt+Tab: live thumbnails, type to search"; case "Clock": return "Timers, alarms and reminders that work around your games";
                case "Fonts": return "A better font manager: previews, compare, installs just for you";
                case "Photos": return "Private photo backup from your phone to your PC";   // v2.30
                case "Messages": return "Your phone's texts and notifications on the PC"; case "Printer": return "Printers, ink, the print queue and scanning - no vendor app";   // v2.42
                case "Calculator": return "A calculator for percent, durations, units and game sensitivity"; case "NAS": return "Your NAS's health and the Hallow services on it";
            }
            return "";
        }
        public static string ReleasesUrl(string app) { return "https://github.com/Dom428/hallow-" + app.ToLowerInvariant() + "/releases/latest"; }
        public const string PlacesHowTo = "https://github.com/Dom428/hallow-places/blob/main/NAS-DEPLOY.md";

        // ---- the privacy filter: the only fields of each app's status that Hub reads. b = true/false, n = a number (0 or more),
        // v = a version, t = a time, e:a|b = one of these words, r:<regex> = a short word that matches, c = how many in a list,
        // p = a name turned into true/false (a game being played, VPN home mode), accounts / browsers = counts and browser names only,
        // s = a short display name (v2.23: Display's game - letters, digits and a little punctuation, no path, no address, 40 at most).
        // u = a moment as UTC Unix milliseconds (v2.31: Clock 1.2's next timer / alarm - a plain number from 1973 to 5138, else dropped).
        static readonly Regex ShortName = new Regex(@"^[\p{L}\p{N}][\p{L}\p{N} &'()._:+!,-]{0,39}$");
        static readonly string[] Common = { "version v", "updated t", "lastCrash t" };
        // v2.37: Keys 2.26 / Financials 1.4's "offsite" - on/off, one of three kinds, a time, one of five states (offsiteOn ... offsiteSyncOnly);
        // never a path, share, drive label or file name (a kind or state that isn't one of these words is dropped)
        const string Offsite237 = "offsite o:on b;kind e:nas|usb|folder;last t;state e:ok|due|failed|waiting|off;syncOnly b";
        public static DateTime? OffsiteNow;   // v2.37: a fixed "now" for the checks
        static readonly Dictionary<string, string[]> Allowed = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase) {
            { "VPN", new[] { "running b", "connected b", "connecting b", "server r:^[a-z]{2}(-[a-z]{2})?[0-9]{1,5}$", "country r:^[A-Za-z][A-Za-z .'()-]{1,39}$", "protocol e:IKEv2|NordLynx", "killSwitch b", "paused b", "game p", "home p", "account b",
                "nextProtocol e:IKEv2|NordLynx", "needsUac uac", "target r:^(?i:fastest|gaming|p2p|[a-z]{2}(-[a-z]{2})?([0-9]{1,5})?)$", "windowsLogin b" } },   // v2.20: VPN 1.2.6
            { "Torrents", new[] { "running b", "total n", "active n", "seeding n", "paused n", "queued n", "done n", "flagged n", "downKBps n", "upKBps n", "vpnLocked b", "held e:vpn|game", "game p" } },
            { "Browser", new[] { "running b", "tabs n", "asleep n", "windows n", "gameMode b", "shield e:extension|fallback|missing|starting", "downloadsRunning n" } },
            { "Email", new[] { "running b", "unread n", "outbox n", "accounts accounts" } },
            { "Tasks", new[] { "running b", "cpu n", "ram n", "gpu n", "processes n", "sampling b", "game p", "lowered n", "busyApps n", "busyPercent n", "notResponding n" } },   // v2.20: Tasks 1.2 / 1.4 counts (never names)
            { "Financials", new[] { "running b", "vault b", "locked b", Offsite237 } },   // v2.37: Financials 1.4's off-PC backup
            { "Home", new[] { "running b", "configured b", "connected b", "entities n", "cameras n", "camerasOnline n", "alerts n", "demo b" } },
            { "Shield", new[] { "blockedToday n", "blockedWeek n", "browsers browsers" } },
            { "Mixer", new[] { "spotifyAdMuted b", "adsMutedToday n",   // v2.20: Mixer 3.27 (counts only - never what played)
                "hushed b", "hushedChannels w:game|chat|music|media|other" } },   // v2.44: Mixer 3.31's Hush (Mixer's own channel words only)
            { "Gear", new[] { "running b", "game p", "devices gear" } },   // v2.20: model names and batteries only (never a Bluetooth id)
            { "Capture", new[] { "running b", "capturesToday n", "historyCount n", "paused b" } },   // v2.23: counts only - never clipboard content or a file name
            { "Display", new[] { "running b", "profileActive s", "game s", "profileCount n", "layoutKnown b", "testRunning b" } },   // v2.23: never window titles or programs
            { "Find", new[] { "running b", "indexState e:starting|loading|building|refreshing|ready|paused|off", "entries n", "files n", "folders n", "progress n", "scanned n", "pausedForGame b", "lastRebuild t",
                "hotkey s", "hotkeyFallback b" } },   // v2.24: counts and states only - never a file name, folder, path or search (Find has no command that returns them)
            { "Files", new[] { "running b", "windows n", "tabs n", "dualPane n", "operationsRunning n", "defaultFileManager b", "findIndex b" } },   // v2.25: counts only - never a file name, folder or path (Files' pipe has no command that lists any)
            // v2.26: Hallow Net - numbers and fixed words only: never an IP address, a Wi-Fi name (SSID) or an app / game name. Every text
            // field is one of Net's own words (e:), so even a status.json that carried an address there would be dropped.
            { "Net", new[] { "running b", "pingMs n", "pingP95Ms n", "jitterMs n", "lossPct n", "downKBps n", "upKBps n", "pingTarget e:game|public|router|dns", "gameTarget b", "gaming b",
                "helper b", "helperState e:off|asking|waiting|on|declined|failed", "adapter e:wifi|ethernet|vpn|cellular|other|none", "wifiSignalPct n", "vpn b", "diagnosing b",
                "verdict e:good|wifi|home|isp|internet|game|vpn|offline|unknown", "alertsToday n" } },
            // v2.26: Hallow Paint and Hallow Notes - counts and states only, never a file name, folder, path or any of your text / pictures
            { "Paint", new[] { "running b", "windows n", "images n", "layers n", "unsaved n", "selections n", "undoSteps n", "largestMegapixels n" } },
            { "Notes", new[] { "running b", "windows n", "tabs n", "unsavedTabs n", "untitledTabs n", "compareTabs n", "largeFiles n", "splitView b", "macroRecording b", "findInFilesRunning b", "findIndex b" } },
            // v2.26: Hallow Uninstall - counts and states only, never an app name, a folder, a path or a registry key
            { "Uninstall", new[] { "running b", "installedApps n", "storeApps n", "orphans n", "orphanFolders n", "orphanDriversServices n", "orphanTasksStartup n", "historyEntries n", "scanning b", "busy b" } },
            // v2.27: Hallow Doctor - counts and its own words only (verdict, confidence and the memory test are fixed lists): never a driver,
            // a dump, a stop code, a path or a name
            { "Doctor", new[] { "running b", "blueScreens n", "unexpectedShutdowns n", "daysBack n", "lastBlueScreen t", "dumpsCopied n", "dumpsAnalysed n", "cdbInstalled b", "suspectDrivers n",
                "verdict e:windows-own|same-driver|hardware|power|recent|none", "confidence e:likely|possible|weak-hint|none", "wheaErrors n", "memTest e:pass|fail|unknown|none", "healthWarnings n", "openSteps n", "loading b", "busy b" } },
            // v2.27: Hallow Updates - counts and states only, never an app name, id, version or path
            { "Updates", new[] { "running b", "wingetFound b", "updatesAvailable n", "wingetUpdates n", "storeUpdates n", "hallowUpdates n", "ignored n", "pinned n", "agreementsNeeded b", "checking b",
                "lastCheck t", "updating b", "queued n", "doneThisRun n", "failedThisRun n", "paused b", "waitingForGame b", "gameRunning b", "historyEntries n", "trayMode b",
                "idleUpdate b", "updatingWhileIdle b", "restartNeeded n", "startWithWindows b",   // v2.31: Updates 1.2's idle / restart and 1.3's start with Windows
                "majorUpdates n", "cantUpdateHere n" } },   // v2.45: Updates 1.4 / 1.4.1 (counts only)
            // v2.27: Hallow Switch - counts and states only (window titles and app names never leave it; its pipe has no list command).
            // hotkey is a key name like "Alt+`" - the short-name rule (s) doesn't allow the backtick, so it has its own pattern
            { "Switch", new[] { "running b", "windows n", "monitors n", "switches n", "hotkey r:^[A-Za-z0-9+`]{1,24}$", "hotkeyFallback b", "replaceAltTab b", "altTabHook b", "altTabPausedForGame b",
                "altTabGaveUp b", "altTabFallbacks n", "gameRunning b",
                "preview b", "neverGames n", "alwaysGames n", "batchCloses n", "minimizes n", "pinMoves n" } },   // v2.43: Switch 1.5 (counts only - never which games)
            // v2.27: Hallow Clock - numbers only, never a timer / alarm label, a reminder's words or a game's name (Hub never asks for its "list")
            { "Clock", new[] { "running b", "timers n", "timersRunning n", "nextTimerSeconds n", "alarms n", "alarmsOn n", "nextAlarmMinutes n", "reminders n", "ringing n", "stopwatchRunning b", "laps n",
                "worldClocks n", "gaming b", "overlay b",
                "nextTimerEndsUnixMs u", "nextTimerTotalSeconds n", "timersPaused n", "ringingTimers n", "nextAlarmUnixMs u", "trayHosted b",   // v2.31: Clock 1.2's times (UTC Unix ms) and counts
                "pomodoroOn b", "pomodoroRound n", "pomodoroRounds n", "pomodoroBreak b",   // v2.43: Clock 1.3's pomodoro (round numbers only)
                "focusToday n", "focusMinutesToday n", "sleepTimerOn b", "sleepTimerSeconds n", "sleepCountdown b", "worldClocksPinned n" } },   // v2.43: Clock 1.6 - focus today, the sleep timer, pinned world clocks (counts only)   // v2.31: Clock 1.2's times (UTC Unix ms) and counts
            // v2.27: Hallow Fonts - counts only, never a font name, a file name or a path
            { "Fonts", new[] { "running b", "families n", "styles n", "files n", "systemFiles n", "userFiles n", "variableFamilies n", "recentlyInstalled n", "duplicateGroups n", "favourites n", "collections n",
                "comparing n", "installedThisSession n", "uninstalledThisSession n", "loading b", "busy b",
                "sets n", "setsOn n", "historyEntries n" } },   // v2.43: Fonts 1.4's activation sets and history (counts only - never a set's name)
            // v2.30: Hallow Photos - counts, sizes and states only, never a file name, a folder, a phone's name, a place or the NAS path.
            // backingUp and nas are small objects: o: reads only the listed fields inside them, flattened (backingUpDone, nasState ...)
            { "Photos", new[] { "running b", "photos n", "videos n", "bytes n", "albums n", "phones n", "waiting n", "lastBackup t", "receiving b", "scanning b", "favourites n", "trash n",   // v2.43: Photos 1.2
                "backingUp o:done n;total n", "nas o:on b;state e:off|waiting|ok|offline|error;pending n;lastCopy t" } },
            // v2.42: Messages, Printer, Calculator and NAS - counts and states only (never a name, number, text, document, printer, file or address)
            { "Messages", new[] { "running b", "link e:checking|notinstalled|notrunning|tooold|notpaired|messagesoff|nosmspermission|ready", "remoteInstalled b", "paired b",
                "conversations n", "unread n", "notifications n", "scheduled n", "historyOn b", "sending n", "failed n", "callRinging b", "callOnPc b", "notificationsOn b", "quietNow b", "gameRunning b", "trayMode b" } },
            { "Printer", new[] { "running b", "printers n", "offline n", "problems n", "defaultSet b", "duplicates n", "suppliesLow n", "suppliesEmpty n", "suppliesSuspect n", "paperOut n", "jobs n", "stuckJobs n",
                "scanners n", "checking b", "lastCheck t", "alerts n", "busy b", "gameRunning b", "trayMode b", "startWithWindows b", "buySoon n", "pagesThisWeek n" } },
            { "Calculator", new[] { "running b", "page e:calc|programmer|date|gamer|units|graph|settings", "mini b", "history n", "pinned n", "memorySet b", "angle e:deg|rad", "scientific b",
                "currency e:on|off", "hotkey b", "hotkeyTaken b", "trayMode b", "startWithWindows b" } },
            { "NAS", new[] { "running b", "setUp b", "connection e:ssh|smb|none", "reachable b", "problem e:notsetup|unknown|changed|keyrefused|keymissing|unreachable|noclient|refused|failed",
                "checking b", "lastCheck t", "volumes n", "volumesFull n", "fullestPercent n", "drives n", "driveWarnings n", "cpuPercent n", "memoryPercent n", "temperatureC n", "uptimeHours n",
                "containers n", "containersRunning n", "hallowServices n", "servicesDown n", "serviceUpdates n", "phoneAppUpdates n", "backups n", "backupsStale n", "alerts n", "alertsNew n",
                "storageFullSoon b", "fullSoonDays n", "updating b", "job e:agent|backup|down|drive|full|update", "agent b", "agentKeyOk b", "gameRunning b", "trayMode b" } },
            { "Vault", new[] { "running b", "busy b", "games vault", "lastBackupAt t", "lastBackupOk b" } },   // v2.44: per game (vaultGames) - its name and numbers only, never a path or a note
            { "Clips", new[] { "recording b", "seconds n", "clips ct",   // v2.44: ct = the count and the newest clip's time (clipsNewest) - never a file, title or game
                "library o:clips n;bytes z;favorites n;damaged n;freeBytes z;space e:ok|low|full|unknown" } },   // v2.44: Clips 1.18's library at a glance (libraryClips ...)
            { "Overlay", new[] { "visible b" } },
            { "Remote", new[] { "running b", "listening b", "paused b" } },
            { "Keys", new[] { "running b", "locked b", Offsite237 } },   // v2.37: Keys 2.26's off-PC backup
            { "Guard", new[] { "running b", "score n", "scoreLabel r:^[A-Za-z][A-Za-z ,.'!-]{0,29}$", "threats n" } },
            { "Assist", new[] { "running b", "session e:none|waiting|asking|connected", "helping b" } },
        };
        static readonly string[] ShieldNames = { "Chrome", "Edge", "Brave", "Opera", "Vivaldi", "Chromium", "Firefox" };
        public static IEnumerable<string> AllowedKeys(string app)
        {
            string[] f; if (!Allowed.TryGetValue(app ?? "", out f)) return new string[0];
            var keys = Common.Concat(f).Where(x => !x.Contains(" o:")).Select(x => x.Substring(0, x.IndexOf(' '))).ToList();
            foreach (var x in f.Where(x => x.Contains(" o:")))   // v2.30: an object's fields, flattened (nasState ...)
            {
                var k = x.Substring(0, x.IndexOf(' '));
                foreach (var s in x.Substring(x.IndexOf(" o:") + 3).Split(';')) keys.Add(k + char.ToUpperInvariant(s[0]) + s.Substring(1, s.IndexOf(' ') - 1));
            }
            if (keys.Contains("accounts")) { keys.Add("accountErrors"); keys.Add("accountList"); }
            foreach (var x in f.Where(x => x.EndsWith(" ct"))) keys.Add(x.Substring(0, x.IndexOf(' ')) + "Newest");   // v2.44: Clips' clipsNewest
            if (f.Contains("games vault")) keys.Add("vaultGames");   // v2.44
            if (keys.Contains("needsUac")) { keys.Remove("needsUac"); keys.Add("uacConnect"); keys.Add("uacDisconnect"); }
            return keys;
        }
        public static Dictionary<string, object> Safe(string app, Dictionary<string, object> raw)
        {
            string[] fields; if (raw == null || !Allowed.TryGetValue(app ?? "", out fields)) return null;
            return Filter(Common.Concat(fields), raw);
        }
        // v2.30: the filter itself, so an o: field can run it again on the object inside (only its listed fields, flattened:
        // Hallow Photos' "nas": { "state": "ok" } becomes nasState)
        static Dictionary<string, object> Filter(IEnumerable<string> spec, Dictionary<string, object> raw)
        {
            var d = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in spec)
            {
                var sp = f.IndexOf(' '); var key = f.Substring(0, sp); var kind = f.Substring(sp + 1);
                object v; if (!raw.TryGetValue(key, out v)) continue;
                try
                {
                    var s = v as string;
                    if (kind == "b") { if (v is bool) d[key] = v; }
                    else if (kind == "n")
                    {
                        double x;
                        if (v == null) d[key] = null;
                        else if (!(v is string) && !(v is bool) && double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out x) && x >= 0 && x < 1e12) d[key] = x;
                    }
                    else if (kind == "u") { double x; if (v != null && !(v is string) && !(v is bool) && double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out x) && x >= 1e11 && x < 1e14) d[key] = x; }   // v2.31
                    else if (kind == "v") { if (s != null && Regex.IsMatch(s, @"^\d{1,4}(\.\d{1,5}){0,3}$")) d[key] = s; }
                    else if (kind == "t") { DateTime t; if (s != null && s.Length <= 40 && DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out t)) d[key] = t; }
                    else if (kind.StartsWith("e:")) { if (s != null && kind.Substring(2).Split('|').Contains(s)) d[key] = s; }
                    else if (kind.StartsWith("r:")) { if (s != null && s.Length <= 40 && Regex.IsMatch(s, kind.Substring(2))) d[key] = s; }
                    else if (kind == "s") { if (s != null && ShortName.IsMatch(s.Trim()) && !s.Contains("@") && !s.Contains("://")) d[key] = s.Trim(); }
                    else if (kind == "p") d[key] = v is bool ? (bool)v : v != null && !(s != null && s.Trim().Length == 0);
                    else if (kind == "c") { var a = v as ArrayList; if (a != null) d[key] = (double)a.Count; }
                    else if (kind == "z") { double x; if (v != null && !(v is string) && !(v is bool) && double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out x) && x >= 0 && x < 1e16) d[key] = x; }   // v2.44: a size in bytes (past 1 TB too)
                    else if (kind.StartsWith("w:")) { var a = v as ArrayList; if (a != null) { var ws = kind.Substring(2).Split('|'); d[key] = a.OfType<string>().Where(w => ws.Contains(w)).Distinct().ToList(); } }   // v2.44: a list of the app's own words
                    else if (kind == "ct") { var a = v as ArrayList; if (a != null) { d[key] = (double)a.Count; var nw = NewestOf(a); if (nw != null) d[key + "Newest"] = nw.Value; } }   // v2.44
                    else if (kind == "vault") { var a = v as ArrayList; if (a != null) { d[key] = (double)a.Count; d["vaultGames"] = VaultGames(a); } }   // v2.44
                    else if (kind == "accounts")
                    {
                        var a = v as ArrayList; if (a == null) continue;
                        d["accounts"] = (double)a.Count;
                        d["accountErrors"] = (double)a.Cast<object>().Count(o => { var e = o as Dictionary<string, object>; return e != null && (Family.Str(e, "state") == "error" || Family.Bool(e, "needsAttention") || AttentionCodes.Contains(Family.Str(e, "attention"))); });
                        d["accountList"] = EmailAccounts(a);   // v2.20: Email 1.1 - a label only when you chose it and it isn't an address
                    }
                    else if (kind == "uac") { var u = v as Dictionary<string, object>; if (u != null) { object x; if (u.TryGetValue("connect", out x) && x is bool) d["uacConnect"] = x; if (u.TryGetValue("disconnect", out x) && x is bool) d["uacDisconnect"] = x; } }
                    else if (kind == "gear") { var a = v as ArrayList; if (a != null) d["devices"] = GearDevices(a); }
                    else if (kind.StartsWith("o:"))   // v2.30: a small object - only its listed simple fields (no o: inside an o:), as key + Field
                    {
                        var o = v as Dictionary<string, object>; if (o == null) continue;
                        var sub = kind.Substring(2).Split(';').Where(x => !x.Contains(" o:")).ToList();
                        foreach (var kv in Filter(sub, o)) d[key + char.ToUpperInvariant(kv.Key[0]) + kv.Key.Substring(1)] = kv.Value;
                    }
                    else if (kind == "browsers")
                    {
                        var a = v as ArrayList; if (a == null) continue;
                        var list = new List<Dictionary<string, object>>();
                        foreach (var o in a)
                        {
                            var e = o as Dictionary<string, object>; if (e == null) continue;
                            var n = Family.Str(e, "name"); if (n == null || !ShieldNames.Contains(n)) continue;
                            var b = new Dictionary<string, object> { { "name", n } };
                            var u = Family.Str(e, "updated"); DateTime t;
                            if (u != null && u.Length <= 40 && DateTime.TryParse(u, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out t)) b["updated"] = t;
                            list.Add(b); if (list.Count >= 30) break;
                        }
                        d["browsers"] = list;
                    }
                }
                catch { }
            }
            return d;
        }
        // readers for a Safe() dictionary
        static bool Is(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o is bool && (bool)o; }
        static bool Has(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o != null; }
        static double Num(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o is double ? (double)o : 0; }
        static int Int(Dictionary<string, object> d, string k) { return (int)Math.Round(Num(d, k)); }
        static string Str(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) ? o as string : null; }
        static DateTime? When(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o is DateTime ? (DateTime)o : (DateTime?)null; }
        public static string Count(int n, string one, string many) { return n.ToString("#,0", CultureInfo.InvariantCulture) + " " + (n == 1 ? one : many); }
        public static string Speed(double kbps) { return kbps < 1000 ? Math.Round(kbps).ToString(CultureInfo.InvariantCulture) + " KB/s" : (kbps / 1024).ToString("0.#", CultureInfo.InvariantCulture) + " MB/s"; }

        public static string ExeVersion(string app)
        {
            try
            {
                var f = Family.Exe(app); if (!File.Exists(f)) return null;
                var v = FileVersionInfo.GetVersionInfo(f).FileVersion; if (string.IsNullOrEmpty(v)) return null;
                var p = v.Split('.').ToList(); while (p.Count > 2 && p[p.Count - 1] == "0") p.RemoveAt(p.Count - 1);
                return string.Join(".", p);
            }
            catch { return null; }
        }

        // what else a card needs to know (read by Describe(app), given straight to the pure Describe in tests)
        public class Extra { public bool SetupThere, ShieldThere, BrowserShield; public string PlacesUrl; public PlacesHealth Places; public string SetupVersion; }   // v2.44: SetupVersion (only read for an app that isn't installed)

        // v2.20: Hallow Tasks 1.2+'s "quick" (a cached sample at most 5 s old) on a background thread, used while it's under 10 s old
        static Dictionary<string, object> quick; static DateTime quickAt; static bool quickBusy; static readonly object quickLock = new object();
        static void TasksQuick(Dictionary<string, object> st)
        {
            if (!VerAtLeast(Str(st, "version"), 1, 2, 0)) return;
            lock (quickLock)
            {
                if (quick != null && (DateTime.UtcNow - quickAt).TotalSeconds < 10) foreach (var k in new[] { "cpu", "ram", "gpu", "processes", "busyApps", "busyPercent", "notResponding" }) { object v; if (quick.TryGetValue(k, out v)) st[k] = v; }
                if (quickBusy || (DateTime.UtcNow - quickAt).TotalSeconds < 2) return;
                quickBusy = true;
            }
            new Thread(() =>
            {
                Dictionary<string, object> q = null;
                try { var r = Family.Send("Tasks", "quick", 1000, 2000); if (r != null && r.StartsWith("ok {")) q = Safe("Tasks", new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(r.Substring(3))); } catch { }
                lock (quickLock) { quickBusy = false; quickAt = DateTime.UtcNow; if (q != null) quick = q; }
            }) { IsBackground = true, Name = "tasks quick" }.Start();
        }
        public static AppCard Describe(string app, string placesUrl, PlacesHealth places)
        {
            bool win = WindowsApp(app), inst = win && Family.Installed(app), run = inst && Family.Running(app);
            var st = win || app == "Shield" ? Safe(app, Family.Status(app)) : null;
            if (app == "Tasks" && run && st != null) TasksQuick(st);   // v2.20
            var x = new Extra { SetupThere = Family.Installed("Setup"), PlacesUrl = placesUrl, Places = places };
            if (x.SetupThere && !inst && app != "Places") x.SetupVersion = ExeVersion("Setup");   // v2.44
            if (app == "Shield") { try { x.ShieldThere = HubWindow.ShieldThere(); } catch { } }
            if (app == "Shield" && Family.Installed("Browser") && Family.Running("Browser")) x.BrowserShield = Str(Safe("Browser", Family.Status("Browser")), "shield") == "extension";
            return Describe(app, inst, run, inst ? ExeVersion(app) : null, st, x);
        }

        // the card for one app, from what's known about it (no file or pipe here, so the tests feed it anything)
        public static AppCard Describe(string app, bool installed, bool running, string version, Dictionary<string, object> st, Extra x)
        {
            x = x ?? new Extra();
            var c = new AppCard { App = app, Title = "Hallow " + app, Icon = Icon(app), Installed = installed, Running = running, Version = version ?? Str(st, "version") };
            if (!WindowsApp(app)) { c.Version = app == "Shield" ? Str(st, "version") : null; return app == "Shield" ? ShieldCard(c, st, x) : PlacesCard(c, x); }
            if (!installed)
            {
                c.State = "missing"; c.StateText = "Not installed"; c.Version = null; c.Line = Blurb(app);
                c.Sub = x.SetupThere ? "Install it with Hallow Setup" : "Get it from its GitHub releases page";
                c.Actions.Add(InstallAction(app, x));
                return c;
            }
            var open = new CardAction { Label = "Open", Kind = running ? "pipe" : "start", Line = "open", IconOnly = true, Tip = running ? "Open Hallow " + app : "Start Hallow " + app,
                OkText = "Opened Hallow " + app + ".", FailText = "Hallow " + app + " didn't open" };
            if (!running)
            {
                bool windowed = FamilyTray.IsWindowed(app);   // v2.25: Browser and Files run while a window is open
                c.State = "stopped"; c.StateText = windowed ? "Closed" : "Not running";
                c.Line = windowed ? "Not open" : "Not running";
                c.Sub = windowed ? "It runs while its window is open" : "Start it to see how it's doing";
                c.Actions.Add(open);
                return c;
            }
            c.State = "running"; c.StateText = "Running";
            if (st == null) { c.Line = "Starting up..."; c.Sub = "No status from it yet"; }
            else switch (app)
            {
                case "VPN": VpnCard(c, st); break;
                case "Torrents": TorrentsCard(c, st); break;
                case "Browser": BrowserCard(c, st); break;
                case "Email": EmailCard(c, st); break;
                case "Tasks": TasksCard(c, st); break;
                case "Financials": FinancialsCard(c, st); break;
                case "Home": HomeCard(c, st); break;
                case "Gear": GearCard(c, st); break;
                case "Mixer": MixerCard(c, st); break;
                case "Capture": CaptureCard(c, st); break;
                case "Display": DisplayCard(c, st); break;
                case "Find": FindCard(c, st); break;
                case "Files": FilesCard(c, st); break;
                case "Net": NetCard(c, st); break;
                case "Paint": PaintCard(c, st); break;
                case "Notes": NotesCard(c, st); break;
                case "Uninstall": UninstallCard(c, st); break;
                case "Doctor": DoctorCard(c, st); break;
                case "Updates": UpdatesCard(c, st); break;
                case "Switch": SwitchCard(c, st); break;
                case "Clock": ClockCard(c, st); break;
                case "Fonts": FontsCard(c, st); break;
                case "Photos": PhotosCard(c, st); break;
                case "Messages": MessagesCard(c, st); break; case "Printer": PrinterCard(c, st); break;   // v2.42
                case "Calculator": CalculatorCard(c, st); break; case "NAS": NasCard(c, st); break;
                default: OlderCard(c, st); break;
            }
            if (st != null && (app == "Keys" || app == "Financials")) Offsite.Card(c, st, OffsiteNow ?? DateTime.Now);   // v2.37: the off-PC backup
            if (app == "Find") { open.Line = "open settings"; open.Tip = "Open Hallow Find (its settings and index)"; }   // v2.24: Search already opens the search bar
            if (app == "Uninstall") open.Tip = "Open Hallow Uninstall (your installed apps)";   // v2.26: a bare "open" is its Installed page
            // v2.25: Files' New window already does what Open would (a new window on Home); v2.26: Paint and Notes have their own
            // Open... (their open dialog - a bare "open" means "open this file" to them) and Settings ("invoke settings")
            // (v2.27: Switch's "Switch windows" is its "open" - the switcher; Updates' Open goes to the updates waiting)
            if (app == "Updates") { open.Line = "open updates"; open.Tip = "Open Hallow Updates (the updates waiting)"; }
            if (app == "Photos") { open.Line = "show"; open.Tip = "Open Hallow Photos (your timeline)"; }   // v2.30: its pipe says "show", not "open"
            if (app != "Files" && app != "Paint" && app != "Notes" && app != "Switch") c.Actions.Add(open);
            if (HasSettings(app)) c.Actions.Add(new CardAction { Label = "Settings", Kind = "pipe", Line = "open settings", IconOnly = true, Tip = "Hallow " + app + "'s settings", OkText = "Opened Hallow " + app + "'s settings.", FailText = "Hallow " + app + " didn't open its settings" });
            return c;
        }
        static CardAction InstallAction(string app, Extra x)
        {
            return new CardAction { Label = "Install", Kind = "install", Line = app,
                Tip = x.SetupThere ? (SetupInstallArgs(x.SetupVersion, app) != null ? "Hallow Setup installs Hallow " + app + " (its window opens and shows the progress; it downloads from the family's own GitHub releases)" : "Opens Hallow Setup - tick Hallow " + app + " there and click Install") : "Opens Hallow " + app + "'s releases page on GitHub - Hub downloads nothing itself" };
        }

        // v2.29.1: Hallow's own names for the VPN's protocols on screen (status.json and the pipe keep NordLynx / IKEv2)
        public static string Tunnel(string proto) { return proto == "NordLynx" ? "fast tunnel" : proto == "IKEv2" ? "compatible tunnel" : proto; }
        static void VpnCard(AppCard c, Dictionary<string, object> st)
        {
            var proto = Str(st, "protocol"); bool nl = proto == "NordLynx";
            bool on = Is(st, "connected"), connecting = Is(st, "connecting");
            // v2.20: Hallow VPN 1.2.6+ says itself what the next connect uses and whether a connect / disconnect makes Windows ask (UAC)
            bool v126 = Has(st, "nextProtocol") && VerAtLeast(Str(st, "version"), 1, 2, 6);
            var next = v126 ? Str(st, "nextProtocol") : on || connecting ? null : proto;
            bool uacC = v126 && st.ContainsKey("uacConnect") ? Is(st, "uacConnect") : next != "IKEv2";
            bool uacD = v126 && st.ContainsKey("uacDisconnect") ? Is(st, "uacDisconnect") : nl;
            bool loginNeeded = v126 && Has(st, "windowsLogin") && !Is(st, "windowsLogin");
            if (on)
            {
                var srv = Str(st, "server"); var country = Str(st, "country");
                var num = srv == null ? null : Regex.Match(srv, "[0-9]+$").Value;
                c.Line = "Connected" + (country != null ? " - " + country + (string.IsNullOrEmpty(num) ? "" : " #" + num) : srv != null ? " - " + srv : "") + (proto != null ? " (" + Tunnel(proto) + ")" : "");
                c.LineLevel = 1;
            }
            else if (connecting) c.Line = "Connecting...";
            else if (Is(st, "paused")) c.Line = "Paused for your game - reconnects after";
            else if (Is(st, "home")) c.Line = "Home mode (through your private network)";
            else c.Line = "Not connected";
            c.Sub = "Kill switch " + (Is(st, "killSwitch") ? "on" : "off");
            if (v126 && Has(st, "windowsLogin")) { c.Sub += " \u00B7 Windows login " + (loginNeeded ? "needed" : "saved"); if (loginNeeded && !on && !connecting) c.SubLevel = 2; }
            if (!on && !connecting && Has(st, "account") && !Is(st, "account")) { c.Sub += " - add your VPN account in Hallow VPN"; c.SubLevel = 2; }
            var keep = v126 ? " --keep-target" : "";
            if ((on || connecting) && !uacD)
                c.Actions.Add(new CardAction { Label = "Disconnect", Kind = "pipe", Line = "disconnect", Tip = "Disconnect Hallow VPN", OkText = "Hallow VPN is disconnecting.", FailText = "Hallow VPN didn't disconnect" });
            else if (!on && !connecting && !Is(st, "paused") && !Is(st, "home") && Is(st, "account") && next == "IKEv2" && !uacC && !loginNeeded)
                c.Actions.Add(new CardAction { Label = "Connect fastest", Kind = "pipe", Line = "connect fastest" + keep,
                    Tip = "Connect Hallow VPN to the fastest server (compatible tunnel - Windows doesn't ask)" + (v126 ? ". Just this once: Hallow VPN's own Connect keeps your server" + (Str(st, "target") != null ? " (" + Str(st, "target") + ")" : "") : ""),
                    OkText = "Hallow VPN is connecting to the fastest server...", FailText = "Hallow VPN didn't connect" });
            if ((on || connecting) && uacD) c.Tip = "The " + Tunnel(proto ?? "NordLynx") + " asks Windows (UAC) to disconnect, so Hub leaves that to Hallow VPN - click Open.";
            else if (!on && !connecting && uacC && next != null) c.Tip = "The next connect uses the " + Tunnel(next) + ", which asks Windows (UAC) - so Hub leaves it to Hallow VPN. Click Open.";
            else if (!on && !connecting && loginNeeded) c.Tip = "Windows doesn't have your VPN login saved yet - connect once in Hallow VPN (Windows shows its sign-in box there).";
            else if (nl) c.Tip = "The fast tunnel asks Windows (UAC) to connect and disconnect, so Hub leaves that to Hallow VPN - click Open.";
        }
        static bool VerAtLeast(string v, int a, int b, int c)
        {
            var p = (v ?? "").Split('.'); Func<int, int> n = i => { int x; return p.Length > i && int.TryParse(p[i], out x) ? x : 0; };
            return n(0) != a ? n(0) > a : n(1) != b ? n(1) > b : n(2) >= c;
        }
        static void TorrentsCard(AppCard c, Dictionary<string, object> st)
        {
            int active = Int(st, "active"), seeding = Int(st, "seeding"), paused = Int(st, "paused"), done = Int(st, "done"), total = Int(st, "total"), flagged = Int(st, "flagged");
            if (Is(st, "vpnLocked") || Str(st, "held") == "vpn") { c.Line = "Locked - VPN off"; c.LineLevel = 2; }
            else if (Str(st, "held") == "game") c.Line = "Paused for your game";
            else if (active > 0) { c.Line = active + " downloading · " + Speed(Num(st, "downKBps")); c.LineLevel = 1; }
            else if (total == 0 && Has(st, "total")) c.Line = "No torrents";
            else c.Line = "Nothing downloading";
            var parts = new List<string>();
            if (seeding > 0) parts.Add(seeding + " seeding"); if (paused > 0) parts.Add(paused + " paused"); if (done > 0) parts.Add(done + " done");
            if (flagged > 0) { parts.Add(flagged + " flagged"); c.SubLevel = 2; }
            c.Sub = parts.Count > 0 ? string.Join(" · ", parts) : Has(st, "total") ? Count(total, "torrent", "torrents") : null;
            c.Actions.Add(new CardAction { Label = "Pause all", Kind = "pipe", Line = "pause-all", Tip = "Pause every torrent", OkText = "Hallow Torrents paused everything.", FailText = "Hallow Torrents didn't pause" });
            c.Actions.Add(new CardAction { Label = "Resume all", Kind = "pipe", Line = "resume-all", Tip = "Resume every torrent (they still only run over the VPN)", OkText = "Hallow Torrents resumed everything.", FailText = "Hallow Torrents didn't resume" });
        }
        static void BrowserCard(AppCard c, Dictionary<string, object> st)
        {
            int tabs = Int(st, "tabs"), asleep = Int(st, "asleep"), win = Int(st, "windows");
            c.Line = Has(st, "tabs") ? Count(tabs, "tab", "tabs") + (asleep > 0 ? " (" + asleep + " asleep)" : "") + (win > 1 ? " in " + win + " windows" : "") : "Open";
            var parts = new List<string>(); var sh = Str(st, "shield");
            if (sh == "extension") parts.Add("Shield built in"); else if (sh == "fallback") parts.Add("Shield: basic blocking"); else if (sh == "missing") { parts.Add("Shield missing"); c.SubLevel = 2; } else if (sh == "starting") parts.Add("Shield starting");
            if (Is(st, "gameMode")) parts.Add("Gaming-light mode");
            int dl = Int(st, "downloadsRunning"); if (dl > 0) parts.Add(Count(dl, "download", "downloads"));
            c.Sub = parts.Count > 0 ? string.Join(" · ", parts) : null;
        }
        static void EmailCard(AppCard c, Dictionary<string, object> st)
        {
            int unread = Int(st, "unread"), acc = Int(st, "accounts"), err = Int(st, "accountErrors"), outbox = Int(st, "outbox");
            c.Line = unread > 0 ? unread.ToString("#,0", CultureInfo.InvariantCulture) + " unread" : "No unread mail";
            var parts = new List<string>();
            object lo; var list = st.TryGetValue("accountList", out lo) ? lo as List<Dictionary<string, object>> : null;
            var needs = list == null ? new List<Dictionary<string, object>>() : list.Where(a => Str(a, "attention") != null).ToList();
            bool v11 = list != null && list.Any(a => Is(a, "v11"));
            if (Has(st, "accounts")) parts.Add(acc == 0 ? "No accounts yet" : Count(acc, "account", "accounts"));
            // v2.20: Email 1.1 says why - "Account 2: Sign-in failed" (your own label only when it isn't an address)
            if (v11 && needs.Count == 1) { parts.Add(Str(needs[0], "label") + ": " + Str(needs[0], "attention")); c.SubLevel = 2; }
            else if (err > 0) { parts.Add(err + (err == 1 ? " needs attention" : " need attention")); c.SubLevel = 2; }
            if (outbox > 0) parts.Add(outbox + " waiting to send");
            c.Sub = parts.Count > 0 ? string.Join(" \u00B7 ", parts) : null;
            if (v11 && list.Count > 0)
                c.Tip = string.Join("\n", list.Select(a => Str(a, "label") + ": " + Int(a, "unread").ToString("#,0", CultureInfo.InvariantCulture) + " unread" + (Str(a, "attention") != null ? " - " + Str(a, "attention") : "")));
        }
        public static readonly string[] AttentionCodes = { "sign-in-failed", "app-password-needed", "server-unreachable", "quota", "error" };
        static readonly Regex LabelRx = new Regex(@"^[\p{L}\p{N}][\p{L}\p{N} &'()._+-]{0,23}$"), PlainText = new Regex(@"^[A-Za-z0-9][A-Za-z0-9 ,.;'()/-]{0,119}$");
        public static string AttentionText(string code, string text)
        {
            if (text != null && PlainText.IsMatch(text) && !text.Contains("://") && !Regex.IsMatch(text, @"\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3}")) return text;
            switch (code)
            {
                case "sign-in-failed": return "Sign-in failed";
                case "app-password-needed": return "Needs an app password";
                case "server-unreachable": return "Can't reach the mail server";
                case "quota": return "Mailbox full or too many connections";
                default: return "Isn't syncing";
            }
        }
        // Email 1.1's per-account list: a label only when you chose it and it isn't (or doesn't look like) an address, else "Account 2"
        static List<Dictionary<string, object>> EmailAccounts(ArrayList a)
        {
            var r = new List<Dictionary<string, object>>(); int i = 0;
            foreach (var o in a)
            {
                var e = o as Dictionary<string, object>; i++; if (e == null) continue; if (r.Count >= 12) break;
                var l = Family.Str(e, "label");
                bool own = Family.Bool(e, "labelUserChosen") && e.ContainsKey("labelHasAddress") && e["labelHasAddress"] is bool && !Family.Bool(e, "labelHasAddress") && l != null && !l.Contains("@") && LabelRx.IsMatch(l.Trim());
                var code = Family.Str(e, "attention"); if (code != null && !AttentionCodes.Contains(code)) code = "error";
                bool need = code != null || Family.Bool(e, "needsAttention") || Family.Str(e, "state") == "error";
                double un = Family.Num(e, "unread"); if (un < 0 || un > 1e9) un = 0;
                r.Add(new Dictionary<string, object> { { "label", own ? l.Trim() : "Account " + i }, { "unread", un }, { "attention", need ? AttentionText(code, Family.Str(e, "attentionText")) : null }, { "v11", e.ContainsKey("labelUserChosen") } });
            }
            return r;
        }
        static void TasksCard(AppCard c, Dictionary<string, object> st)
        {
            if (Has(st, "cpu"))
            {
                c.Line = "CPU " + Int(st, "cpu") + "% \u00B7 RAM " + Int(st, "ram") + "%" + (Has(st, "gpu") ? " \u00B7 GPU " + Int(st, "gpu") + "%" : "");
                var at = When(st, "updated"); if (at != null && (DateTime.Now - at.Value).TotalMinutes > 3) c.Tip = "As of " + at.Value.ToString("HH:mm") + " - Hallow Tasks samples while its window is open";
            }
            else c.Line = "In the tray - not sampling";
            var parts = new List<string>();
            int hung = Int(st, "notResponding"); if (hung > 0) { parts.Add(hung + " not responding"); c.SubLevel = 2; }   // v2.20: Tasks 1.4
            int pr = Int(st, "processes"); if (pr > 0) parts.Add(Count(pr, "process", "processes"));
            int busy = Int(st, "busyApps"); if (busy > 0 && Has(st, "cpu")) parts.Add(Count(busy, "busy app", "busy apps"));   // v2.20: Tasks 1.2 (at least busyPercent of the CPU or GPU)
            int lo = Int(st, "lowered"); if (lo > 0 && Is(st, "game")) parts.Add(lo + " lowered for your game");
            c.Sub = parts.Count > 0 ? string.Join(" \u00B7 ", parts) : null;
            if (busy > 0 && Has(st, "busyPercent")) c.Tip = (c.Tip != null ? c.Tip + "\n" : "") + "Busy = using " + Int(st, "busyPercent") + "% or more of the CPU or GPU";
            if (hung > 0) c.Actions.Add(new CardAction { Label = "Not responding...", Kind = "pipe", Line = "open processes", Tip = "Open Hallow Tasks' Processes - the app that isn't responding has a Close button there", OkText = "Hallow Tasks is open on Processes.", FailText = "Hallow Tasks didn't open" });
        }
        static void FinancialsCard(AppCard c, Dictionary<string, object> st)
        {
            if (Has(st, "vault") && !Is(st, "vault")) { c.Line = "No vault yet"; return; }
            bool locked = Is(st, "locked");
            c.Line = locked ? "Vault locked" : Has(st, "locked") ? "Vault unlocked" : "Running";
            c.Sub = "Hub only sees whether it's locked";
            if (Has(st, "locked") && !locked) c.Actions.Add(new CardAction { Label = "Lock now", Kind = "pipe", Line = "lock", Tip = "Lock the Hallow Financials vault now", OkText = "Hallow Financials is locked.", FailText = "Hallow Financials didn't lock" });
        }
        static void HomeCard(AppCard c, Dictionary<string, object> st)
        {
            if (Is(st, "demo")) c.StateText = "Demo";   // v2.20: Home 1.2's Demo mode (made-up devices)
            if (!Is(st, "configured") && !Is(st, "demo")) { c.Line = "Smart-home hub not set up"; c.Sub = "Add its address in Hallow Home's settings"; return; }
            if (Is(st, "demo")) c.Line = "Demo mode - made-up devices";
            else if (Is(st, "connected")) { c.Line = "Smart-home hub connected"; c.LineLevel = 1; } else { c.Line = "Smart-home hub not reachable"; c.LineLevel = 2; }
            var parts = new List<string>();
            if (Has(st, "entities")) parts.Add(Count(Int(st, "entities"), "device", "devices"));
            if (Int(st, "cameras") > 0) parts.Add(Int(st, "camerasOnline") + "/" + Int(st, "cameras") + " cameras online");
            int al = Int(st, "alerts"); if (al > 0) { parts.Add(Count(al, "alert", "alerts")); c.SubLevel = 2; }
            c.Sub = parts.Count > 0 ? string.Join(" \u00B7 ", parts) : null;
        }
        // v2.20: Hallow Mixer 3.27 - "Spotify ad muted", "3 ads muted today"
        static void MixerCard(AppCard c, Dictionary<string, object> st)
        {
            if (Is(st, "spotifyAdMuted")) { c.Line = "Spotify ad muted"; c.LineLevel = 1; } else c.Line = "Running";
            int n = Int(st, "adsMutedToday"); if (n > 0) c.Sub = Count(n, "ad muted today", "ads muted today");
            MixerHush(c, st);   // v2.44: Mixer 3.31's Hush
        }
        // v2.20: Hallow Gear - its devices' batteries, "last known - 12 min ago" / "waiting for its battery report", and Refresh
        static readonly string[] GearKinds = { "mouse", "keyboard", "headset", "earbuds", "controller", "other" };
        static readonly Regex GearName = new Regex(@"^[\p{L}\p{N}][\p{L}\p{N} &'()._+/-]{0,39}$");
        static List<Dictionary<string, object>> GearDevices(ArrayList a)
        {
            var r = new List<Dictionary<string, object>>();
            foreach (var o in a)
            {
                var e = o as Dictionary<string, object>; if (e == null) continue; if (r.Count >= 16) break;
                var kind = Family.Str(e, "kind"); if (!GearKinds.Contains(kind)) kind = "other";
                var name = Family.Str(e, "name"); if (name == null || !GearName.IsMatch(name.Trim())) name = null; else name = name.Trim();
                object b; double? bat = e.TryGetValue("battery", out b) && b != null && !(b is string) && !(b is bool) ? (double?)Math.Max(0, Math.Min(100, Family.Num(e, "battery"))) : null;
                DateTime? at = Family.Time(e, "updated") ?? Family.Time(e, "lastSeen");
                r.Add(new Dictionary<string, object> { { "kind", kind }, { "name", name }, { "battery", bat }, { "charging", Family.Bool(e, "charging") }, { "connected", Family.Bool(e, "connected") },
                    { "asleep", Family.Bool(e, "asleep") }, { "lastKnown", Family.Bool(e, "lastKnown") }, { "waiting", Family.Bool(e, "waiting") }, { "at", at },
                    { "g16", e.ContainsKey("timeLeftMinutes") }, { "lowAt", GearNum(e, "lowAt", 100) }, { "leftMin", GearNum(e, "timeLeftMinutes", 60 * 1440) }, { "fullMin", GearNum(e, "fullInMinutes", 48 * 60) } });   // v2.43: Gear 1.6
            }
            return r;
        }
        public static string Ago(DateTime at, DateTime now)
        {
            var m = (int)Math.Max(0, Math.Floor((now - at).TotalMinutes));
            return m < 1 ? "just now" : m < 60 ? m + " min ago" : m < 1440 ? (m / 60) + " h ago" : (m / 1440) + (m < 2880 ? " day ago" : " days ago");
        }
        static void GearCard(AppCard c, Dictionary<string, object> st)
        {
            object o; var devs = st.TryGetValue("devices", out o) ? o as List<Dictionary<string, object>> : null; bool game = Is(st, "game");
            if (devs == null || devs.Count == 0) { c.Line = "No devices found"; }
            else
            {
                Func<Dictionary<string, object>, string> nm = d => Str(d, "name") ?? char.ToUpper(Str(d, "kind")[0]) + Str(d, "kind").Substring(1);
                var withBat = devs.Where(d => d["battery"] != null).OrderBy(d => (double)d["battery"]).ToList();
                // v2.43: Gear 1.6's estimate for the lowest one ("Mouse 64% - about 3 days left"); older Gears (or no estimate yet) as before
                var est0 = withBat.Count > 0 ? GearEst(withBat[0]) : null;
                c.Line = withBat.Count == 0 ? Count(devs.Count, "device", "devices") : est0 != null ? GearPct(withBat[0], nm) + " - " + est0 : string.Join(" \u00B7 ", withBat.Take(2).Select(d => nm(d) + " " + Math.Round((double)d["battery"]) + "%"));
                if (withBat.Count > 0 && (double)withBat[0]["battery"] <= GearLowAt(withBat[0]) && !Is(withBat[0], "charging")) c.LineLevel = 2;
                var waiting = devs.FirstOrDefault(d => Is(d, "waiting")); var known = withBat.FirstOrDefault(d => Is(d, "lastKnown"));
                if (waiting != null) c.Sub = nm(waiting) + ": waiting for its battery report" + (game ? " (game running)" : "");
                else if (known != null) { var at = When(known, "at"); c.Sub = nm(known) + ": last known" + (at != null ? " \u00B7 " + Ago(at.Value, DateTime.Now) : ""); }
                else if (est0 != null && withBat.Count > 1) { var e1 = GearEst(withBat[1]); c.Sub = GearPct(withBat[1], nm) + (e1 != null ? " - " + e1 : "") + (withBat.Count > 2 ? " \u00B7 " + (withBat.Count - 2) + " more" : ""); }   // v2.43: the next one on the second line
                else if (devs.Count > 2) c.Sub = Count(devs.Count, "device", "devices");
                c.Tip = string.Join("\n", devs.Select(d => nm(d) + ": " + (d["battery"] != null ? Math.Round((double)d["battery"]) + "%" : "battery not known") + (Is(d, "charging") ? ", charging" : "") + (Is(d, "waiting") ? ", waiting for its battery report" : Is(d, "lastKnown") ? ", last known" : "")
                    + (GearEst(d) != null ? ", " + GearEst(d) : "") + (Is(d, "g16") && Has(d, "lowAt") ? " (alerts at " + Int(d, "lowAt") + "%)" : "")));   // v2.43: Gear 1.6
            }
            c.Actions.Add(new CardAction { Label = "Refresh", Kind = "pipe", Line = "refresh", Enabled = !game, Tip = game ? "Hallow Gear doesn't read batteries during a game - it does after" : "Read the batteries now (at most once every 30 s)",
                OkText = "Hallow Gear is reading the batteries.", FailText = "Hallow Gear didn't refresh", OkFrom = GearRefreshText });
        }
        public static string GearRefreshText(string reply)
        {
            try
            {
                var j = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(reply.Substring(3));
                if (Family.Bool(j, "refreshing")) return "Hallow Gear is reading the batteries.";
                var why = Family.Str(j, "reason"); var wait = (int)Family.Num(j, "retryIn");
                if (why == "too-soon") return "Hallow Gear read them just now - try again" + (wait > 0 && wait <= 60 ? " in " + wait + " s." : " in a moment.");
                if (why == "game") return "Hallow Gear doesn't read batteries during a game - it does after.";
            }
            catch { }
            return "Hallow Gear is reading the batteries.";
        }
        // v2.23: Hallow Capture - "3 captures today", the clipboard history's size and whether it's paused (counts only, never what was copied)
        static void CaptureCard(AppCard c, Dictionary<string, object> st)
        {
            int today = Int(st, "capturesToday"), hist = Int(st, "historyCount"); bool paused = Is(st, "paused");
            c.Line = Has(st, "capturesToday") ? (today == 0 ? "No captures today" : Count(today, "capture", "captures") + " today") : "Running";
            c.Sub = paused ? "Clipboard history paused" : Has(st, "historyCount") ? "Clipboard history: " + Count(hist, "item", "items") : null;
            if (paused) c.SubLevel = 2;
            c.Actions.Add(new CardAction { Label = "Capture a region", Kind = "pipe", Line = "capture region", Tip = "Freeze the screen and drag over what you want (Hallow Capture's region overlay)",
                OkText = "Hallow Capture: drag over the part you want.", FailText = "Hallow Capture didn't start a capture" });
            c.Actions.Add(new CardAction { Label = "Clipboard history", Kind = "pipe", Line = "open history", IconOnly = true, Tip = "Clipboard history - open it in Hallow Capture (it stays on this PC; Hub never sees what's in it)",
                OkText = "Opened the clipboard history.", FailText = "Hallow Capture didn't open the clipboard history" });
            c.Actions.Add(new CardAction { Label = paused ? "Resume history" : "Pause history", Kind = "pipe", Line = paused ? "pause off" : "pause on", IconOnly = true,
                Tip = paused ? "Resume history - keep a clipboard history again" : "Pause history - stop keeping what you copy until you resume",
                OkText = paused ? "Hallow Capture keeps a clipboard history again." : "Hallow Capture's clipboard history is paused.", FailText = "Hallow Capture didn't answer", OkFrom = CapturePauseText });
        }
        public static string CapturePauseText(string reply)
        {
            try { var j = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(reply.Substring(3)); if (j.ContainsKey("paused")) return Family.Bool(j, "paused") ? "Hallow Capture's clipboard history is paused." : "Hallow Capture keeps a clipboard history again."; }
            catch { }
            return null;
        }
        // v2.23: Hallow Display - the game profile in use (or how many it has), a test running, and window layouts for this monitor setup
        static void DisplayCard(AppCard c, Dictionary<string, object> st)
        {
            var active = Str(st, "profileActive"); var game = Str(st, "game"); int profiles = Int(st, "profileCount");
            if (Is(st, "testRunning")) { c.Line = "Trying a display setting..."; c.LineLevel = 2; }
            else if (active != null) { c.Line = "Game profile: " + active; c.LineLevel = 1; }
            else if (game != null) c.Line = "Playing " + game + " - no profile";
            else c.Line = Has(st, "profileCount") ? (profiles == 0 ? "No game profiles yet" : Count(profiles, "game profile", "game profiles")) : "Running";
            c.Sub = Has(st, "layoutKnown") ? (Is(st, "layoutKnown") ? "Window layout saved for these monitors" : "No window layout for these monitors yet") : null;
            c.Actions.Add(new CardAction { Label = "Put windows back", Kind = "pipe", Line = "layout restore", Enabled = !Has(st, "layoutKnown") || Is(st, "layoutKnown"),
                Tip = Has(st, "layoutKnown") && !Is(st, "layoutKnown") ? "Save a layout for this monitor setup in Hallow Display first" : "Move your windows back to where they were for this monitor setup",
                OkText = "Hallow Display put your windows back.", FailText = "Hallow Display couldn't put the windows back", OkFrom = DisplayLayoutText });
            c.Actions.Add(new CardAction { Label = "Night mode", Kind = "pipe", Line = "night", IconOnly = true, Tip = "Night mode - turn Hallow Display's warmer colours on or off",
                OkText = "Hallow Display switched night mode.", FailText = "Hallow Display didn't switch night mode", OkFrom = DisplayNightText });
            if (active != null || Is(st, "testRunning"))
                c.Actions.Add(new CardAction { Label = "Stop game profile", Kind = "pipe", Line = "profile restore", IconOnly = true, Tip = "Stop game profile - put your normal resolution, refresh rate, HDR and brightness back now",
                    OkText = "Hallow Display put your normal display settings back.", FailText = "Hallow Display didn't stop the profile" });
        }
        public static string DisplayNightText(string reply)
        {
            try { var j = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(reply.Substring(3)); if (j.ContainsKey("night")) return "Hallow Display: night mode " + (Family.Bool(j, "night") ? "on." : "off."); }
            catch { }
            return null;
        }
        public static string DisplayLayoutText(string reply)
        {
            try
            {
                var j = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(reply.Substring(3)); int moved = (int)Family.Num(j, "moved");
                return "Hallow Display put " + (moved == 0 ? "nothing to move - your windows were already in place." : Count(moved, "window", "windows") + " back.");
            }
            catch { }
            return null;
        }
        // v2.24: Hallow Find - how many files and folders it has indexed, a walk's progress and a pause for a game (counts and states only:
        // there's no pipe command that returns a file name or a search, so Hub never asks for or shows results)
        static void FindCard(AppCard c, Dictionary<string, object> st)
        {
            var state = Str(st, "indexState"); int entries = Int(st, "entries"), pct = Has(st, "progress") ? Int(st, "progress") : -1; long scanned = (long)Num(st, "scanned");
            bool walking = state == "building" || state == "refreshing" || state == "paused", paused = Is(st, "pausedForGame") || state == "paused";
            var pctText = pct >= 0 && pct <= 100 ? " - " + pct + "%" : "";
            var indexed = Count(entries, "file or folder", "files and folders") + " indexed";
            if (paused && walking)
            {
                var soFar = scanned > 0 ? Count((int)Math.Min(int.MaxValue, scanned), "found", "found") + " so far" : null;
                if (entries > 0) { c.Line = indexed; c.Sub = "Indexing paused for a game" + (soFar != null ? " - " + soFar : ""); }
                else { c.Line = "Indexing paused for a game"; c.Sub = (soFar != null ? soFar + " - it" : "It") + " carries on when the game closes"; }
            }
            else if (state == "building")
            {
                c.Line = "Indexing your drives" + pctText;
                c.Sub = (scanned > 0 ? Count((int)Math.Min(int.MaxValue, scanned), "found", "found") + " so far" : "Just started") + " - search works meanwhile";
            }
            else if (state == "refreshing") { c.Line = indexed; c.Sub = "Catching up with changes" + pctText; }
            else if (state == "loading" || state == "starting") { c.Line = "Loading the index..."; c.Sub = entries > 0 ? indexed : null; }
            else if (state == "off") { c.Line = entries > 0 ? indexed : "File index off"; c.Sub = "File search is switched off in Hallow Find"; }
            else
            {
                c.Line = Has(st, "entries") ? (entries == 0 ? "Nothing indexed yet" : indexed) : "Running"; if (entries > 0) c.LineLevel = 1;
                var hk = Str(st, "hotkey"); var last = When(st, "lastRebuild");
                c.Sub = string.Join(" · ", new[] { hk != null ? hk + " to search" : null, last != null ? "rebuilt " + Ago(last.Value, DateTime.Now) : null }.Where(s => s != null));
                if (c.Sub.Length == 0) c.Sub = null;
                if (hk != null) c.Tip = hk + " opens Hallow Find's search bar" + (Is(st, "hotkeyFallback") ? " - Alt+Space was already taken by another app" : "");
            }
            c.Actions.Add(new CardAction { Label = "Search", Kind = "pipe", Line = "open", Tip = "Open Hallow Find's search bar on this PC (results stay in Hallow Find - Hub never sees them)",
                OkText = "Hallow Find: type to search.", FailText = "Hallow Find didn't open its search bar" });
            c.Actions.Add(new CardAction { Label = "Rebuild index", Kind = "pipe", Line = "rebuild", IconOnly = true, Enabled = !walking && state != "loading" && state != "starting",
                Tip = walking ? "Rebuild index - Hallow Find is indexing right now" : "Rebuild index - walk every drive again from scratch (search keeps working meanwhile)",
                OkText = "Hallow Find is rebuilding its index.", FailText = "Hallow Find didn't start a rebuild", OkFrom = FindRebuildText });
        }
        public static string FindRebuildText(string reply)
        {
            try { var j = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(reply.Substring(3)); if (j.ContainsKey("started")) return Family.Bool(j, "started") ? "Hallow Find is rebuilding its index - search keeps working meanwhile." : "Hallow Find is already indexing."; }
            catch { }
            return null;
        }
        // v2.25: Hallow Files - windows and tabs open, a copy / move running and whether it opens your folders (counts only: Files' pipe
        // has no command that returns a file name or a folder, so Hub never asks for or shows one)
        static void FilesCard(AppCard c, Dictionary<string, object> st)
        {
            int win = Int(st, "windows"), tabs = Int(st, "tabs"), dual = Int(st, "dualPane"), ops = Int(st, "operationsRunning");
            if (!Has(st, "windows")) c.Line = "Running";
            else if (win == 0) c.Line = ops > 0 ? "Finishing a file operation" : "No window open";
            else c.Line = Count(tabs, "tab", "tabs") + " in " + Count(win, "window", "windows");
            var parts = new List<string>();
            if (ops > 0) parts.Add(Count(ops, "file operation", "file operations") + " running");
            if (Is(st, "defaultFileManager")) parts.Add("Opens your folders");
            if (dual > 0 && parts.Count < 2) parts.Add("Dual pane");   // two at most, so the line fits the card
            c.Sub = parts.Count > 0 ? string.Join(" · ", parts) : null;
            var tip = new List<string>();
            if (ops > 0) tip.Add("A copy, move or delete is running in Windows' own copy engine - quitting Hallow Files waits for it");
            if (Is(st, "defaultFileManager")) tip.Add("Folders you open in Windows open in Hallow Files (undo it in Hallow Files' settings)");
            if (Is(st, "findIndex")) tip.Add("Search below a folder uses Hallow Find's index");
            if (tip.Count > 0) c.Tip = string.Join("\n", tip);
            c.Actions.Add(new CardAction { Label = "New window", Kind = "pipe", Line = "open", Tip = "Open a new Hallow Files window (Home)",
                OkText = "Opened a new Hallow Files window.", FailText = "Hallow Files didn't open a window" });
            c.Actions.Add(new CardAction { Label = "Downloads", Kind = "pipe", Line = "open downloads", IconOnly = true, Tip = "Downloads - a new Hallow Files window on your Downloads folder",
                OkText = "Opened your Downloads in Hallow Files.", FailText = "Hallow Files didn't open Downloads" });
        }

        // v2.26: Hallow Net - ping, loss and download now, and the last Diagnose verdict as a word. Numbers and Net's own words only:
        // its status.json and pipe never hold an IP address, a Wi-Fi name or an app / game name, and the filter above drops any that did.
        static string Num1(double v) { return v.ToString("0.#", CultureInfo.InvariantCulture); }
        public static string NetVerdictText(string v)
        {
            switch (v)
            {
                case "good": return "all good"; case "wifi": return "it's your Wi-Fi"; case "home": return "it's your home network (router)";
                case "isp": return "it's your internet provider"; case "internet": return "it's the internet past your provider"; case "game": return "it's the game's server";
                case "vpn": return "it's the VPN"; case "offline": return "you're offline"; case "unknown": return "no clear answer";
            }
            return null;
        }
        static void NetCard(AppCard c, Dictionary<string, object> st)
        {
            bool diag = Is(st, "diagnosing"); var verdict = Str(st, "verdict"); var adapter = Str(st, "adapter");
            double ping = Num(st, "pingMs"), loss = Num(st, "lossPct");
            if (adapter == "none") { c.Line = "Offline - no network connection"; c.LineLevel = 2; }
            else if (Has(st, "pingMs"))
            {
                var parts = new List<string> { "ping " + Math.Round(ping).ToString(CultureInfo.InvariantCulture) + " ms" };
                if (Has(st, "lossPct")) parts.Add(Num1(loss) + "% loss");
                if (Has(st, "downKBps")) parts.Add(Speed(Num(st, "downKBps")) + " down");
                c.Line = string.Join(" · ", parts);
                if (loss >= 2 || ping >= 150) c.LineLevel = 2;
            }
            else c.Line = Has(st, "lossPct") && loss >= 100 ? "No answer to its pings" : "Measuring...";
            var target = Str(st, "pingTarget");
            var to = target == "game" ? "the game's server" : target == "router" ? "your router" : target == "dns" ? "your DNS server" : target == "public" ? "the internet" : null;
            if (diag) c.Sub = "Diagnosing - about 20 s...";
            else if (NetVerdictText(verdict) != null) { c.Sub = "Last check: " + NetVerdictText(verdict); c.SubLevel = verdict == "good" ? 1 : verdict == "unknown" ? 0 : 2; }
            else if (to != null) c.Sub = "Ping to " + to + (Is(st, "gaming") ? " - game running" : "");
            var tip = new List<string>();
            if (to != null) tip.Add("Ping to " + to + (Is(st, "gaming") ? " (a game is running)" : ""));
            if (Has(st, "pingP95Ms") || Has(st, "jitterMs")) tip.Add("Worst 5%: " + Math.Round(Num(st, "pingP95Ms")) + " ms, jitter " + Num1(Num(st, "jitterMs")) + " ms");
            if (Has(st, "upKBps")) tip.Add("Upload: " + Speed(Num(st, "upKBps")));
            var conn = adapter == "wifi" ? "Wi-Fi" + (Has(st, "wifiSignalPct") ? " - signal " + Math.Round(Num(st, "wifiSignalPct")) + "%" : "") : adapter == "ethernet" ? "Ethernet" : adapter == "vpn" ? "VPN adapter" : adapter == "cellular" ? "Mobile network" : null;
            if (conn != null) tip.Add("Connection: " + conn + (Is(st, "vpn") && adapter != "vpn" ? ", Hallow VPN on" : ""));
            if (Is(st, "helper")) tip.Add("Per-app bandwidth is on (Hallow Net's helper)");
            int alerts = Int(st, "alertsToday"); if (alerts > 0) tip.Add(Count(alerts, "alert", "alerts") + " today (spikes, loss, slow downloads) - see its Timeline");
            if (tip.Count > 0) c.Tip = string.Join("\n", tip);
            c.Actions.Add(new CardAction { Label = "Diagnose", Kind = "pipe", Line = "diagnose", Enabled = !diag,
                Tip = diag ? "Diagnose - Hallow Net is checking right now" : "Diagnose - is it your Wi-Fi, your home network, your internet or the game? (about 20 s; the details show in Hallow Net)",
                OkText = "Hallow Net is checking your connection...", FailText = "Hallow Net didn't start a check", OkFrom = NetDiagnoseText, DoneFrom = NetDiagnoseDone });
        }
        public static string NetDiagnoseText(string reply)
        {
            try
            {
                var j = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(reply.Substring(3));
                if (j.ContainsKey("started") && !Family.Bool(j, "started")) return "Hallow Net is already checking - the answer comes in a moment.";
                var s = (int)Family.Num(j, "seconds");
                return "Hallow Net is checking your Wi-Fi, home network, internet and the game" + (s > 0 && s <= 120 ? " (about " + s + " s)..." : "...");
            }
            catch { }
            return null;
        }
        // polled after Diagnose: null while it's still checking, then the verdict in words
        public static string NetDiagnoseDone(Dictionary<string, object> st)
        {
            if (st == null || !st.ContainsKey("diagnosing") || Is(st, "diagnosing")) return null;
            var v = NetVerdictText(Str(st, "verdict"));
            return v == null ? "Hallow Net's check is done - the details are in Hallow Net." : "Hallow Net's check: " + v + (Str(st, "verdict") == "good" ? "." : " - the details are in Hallow Net.");
        }

        // v2.26: Hallow Paint - pictures and windows open and how many aren't saved (counts only - never a file name, folder or path)
        static void PaintCard(AppCard c, Dictionary<string, object> st)
        {
            int win = Int(st, "windows"), imgs = Int(st, "images"), uns = Int(st, "unsaved"), layers = Int(st, "layers");
            if (!Has(st, "images")) c.Line = "Running";
            else if (imgs == 0) c.Line = "No picture open";
            else c.Line = Count(imgs, "picture", "pictures") + " open" + (win > 1 ? " in " + Count(win, "window", "windows") : "");
            if (uns > 0) { c.Sub = Count(uns, "picture", "pictures") + " not saved yet"; c.SubLevel = 2; }
            else if (imgs > 0 && layers > imgs) c.Sub = Count(layers, "layer", "layers");
            var tip = new List<string>();
            if (uns > 0) tip.Add("Unsaved pictures are kept in Hallow Paint's recovery folder when it's asked to quit, and reopen next time - launch checklists never close it");
            if (Num(st, "largestMegapixels") > 0) tip.Add("Largest picture: " + Num1(Num(st, "largestMegapixels")) + " megapixels");
            if (tip.Count > 0) c.Tip = string.Join("\n", tip);
            c.Actions.Add(new CardAction { Label = "New image", Kind = "pipe", Line = "new", Tip = "A new blank picture in a new Hallow Paint window",
                OkText = "Hallow Paint opened a new picture.", FailText = "Hallow Paint didn't open a new picture" });
            c.Actions.Add(new CardAction { Label = "Open a picture...", Kind = "pipe", Line = "invoke open", IconOnly = true, Tip = "Open a picture - Hallow Paint's Open dialog (Hub never sees which one)",
                OkText = "Hallow Paint: pick a picture to open.", FailText = "Hallow Paint didn't show its Open dialog" });
            c.Actions.Add(new CardAction { Label = "Settings", Kind = "pipe", Line = "invoke settings", IconOnly = true, Tip = "Hallow Paint's settings",
                OkText = "Opened Hallow Paint's settings.", FailText = "Hallow Paint didn't open its settings" });
        }

        // v2.26: Hallow Notes - tabs open, how many aren't saved (backed up) and what it's busy with (counts only - never a file name,
        // a path or any of your text)
        static void NotesCard(AppCard c, Dictionary<string, object> st)
        {
            int tabs = Int(st, "tabs"), uns = Int(st, "unsavedTabs"), cmp = Int(st, "compareTabs"), big = Int(st, "largeFiles");
            if (!Has(st, "tabs")) c.Line = "Running";
            else if (tabs == 0) c.Line = "No tab open";
            else c.Line = Count(tabs, "tab", "tabs") + " open" + (Is(st, "splitView") ? " - split view" : "");
            var parts = new List<string>();
            if (uns > 0) parts.Add(Count(uns, "unsaved tab", "unsaved tabs") + " (backed up)");
            if (Is(st, "findInFilesRunning")) parts.Add("Finding in files");
            if (Is(st, "macroRecording") && parts.Count < 2) parts.Add("Recording a macro");
            if (cmp > 0 && parts.Count < 2) parts.Add(Count(cmp, "compare", "compares"));
            c.Sub = parts.Count > 0 ? string.Join(" · ", parts) : null;
            var tip = new List<string>();
            if (uns > 0) tip.Add("Unsaved text is backed up every few seconds and kept when Hallow Notes closes - launch checklists never close it");
            if (big > 0) tip.Add(Count(big, "large file", "large files") + " open (read in pieces)");
            if (Is(st, "findIndex")) tip.Add("Find in files can use Hallow Find's index");
            if (tip.Count > 0) c.Tip = string.Join("\n", tip);
            c.Actions.Add(new CardAction { Label = "New tab", Kind = "pipe", Line = "invoke new-tab", Tip = "A new empty tab in Hallow Notes",
                OkText = "Hallow Notes opened a new tab.", FailText = "Hallow Notes didn't open a new tab" });
            c.Actions.Add(new CardAction { Label = "Open a file...", Kind = "pipe", Line = "invoke open", IconOnly = true, Tip = "Open a file - Hallow Notes' Open dialog (Hub never sees which one)",
                OkText = "Hallow Notes: pick a file to open.", FailText = "Hallow Notes didn't show its Open dialog" });
            c.Actions.Add(new CardAction { Label = "Settings", Kind = "pipe", Line = "invoke settings", IconOnly = true, Tip = "Hallow Notes' settings",
                OkText = "Opened Hallow Notes' settings.", FailText = "Hallow Notes didn't open its settings" });
        }

        // v2.26: Hallow Uninstall - how many apps are installed and how many orphans (leftovers no installed app owns) it found, and
        // whether a removal is running. Counts only - never an app name, a folder, a path or a registry key.
        static void UninstallCard(AppCard c, Dictionary<string, object> st)
        {
            int apps = Int(st, "installedApps"), store = Int(st, "storeApps"), orph = Int(st, "orphans");
            bool busy = Is(st, "busy"), scanning = Is(st, "scanning");
            if (!Has(st, "installedApps")) c.Line = "Running";
            else c.Line = Count(apps, "app", "apps") + " installed" + (store > 0 ? " + " + Count(store, "Store app", "Store apps") : "");
            if (busy) { c.Sub = "Removing an app - let it finish"; c.SubLevel = 2; }
            else if (scanning) c.Sub = "Looking for leftovers...";
            else if (Has(st, "orphans")) { c.Sub = orph == 0 ? "No orphans found" : Count(orph, "orphan", "orphans") + " found (leftovers of removed apps)"; c.SubLevel = orph == 0 ? 1 : 2; }
            var tip = new List<string>();
            if (orph > 0)
            {
                var kinds = new List<string>();
                int fo = Int(st, "orphanFolders"), ds = Int(st, "orphanDriversServices"), ts = Int(st, "orphanTasksStartup");
                if (fo > 0) kinds.Add(Count(fo, "folder", "folders")); if (ds > 0) kinds.Add(Count(ds, "driver or service", "drivers and services")); if (ts > 0) kinds.Add(Count(ts, "task or startup entry", "tasks and startup entries"));
                if (kinds.Count > 0) tip.Add("Orphans: " + string.Join(", ", kinds));
                tip.Add("Nothing is removed until you tick it in Hallow Uninstall (registry keys are backed up first)");
            }
            int hist = Int(st, "historyEntries"); if (hist > 0) tip.Add(Count(hist, "removal", "removals") + " in its History");
            if (busy) tip.Add("Launch checklists never close it, and Hallow Setup waits while a removal runs");
            if (tip.Count > 0) c.Tip = string.Join("\n", tip);
            c.Actions.Add(new CardAction { Label = "Orphans", Kind = "pipe", Line = "open orphans",
                Tip = "Orphans - folders, drivers, services, tasks and startup entries no installed app owns (opens Hallow Uninstall's Orphans page)",
                OkText = "Opened the orphans in Hallow Uninstall.", FailText = "Hallow Uninstall didn't open its Orphans page" });
        }

        // v2.27: Hallow Doctor - the blue screens and unexpected shutdowns it found and what they have in common, in its own words.
        // Counts and fixed words only: never a driver, a dump, a stop code or a path (they stay in Hallow Doctor).
        public static string DoctorVerdictText(string v)
        {
            switch (v)
            {
                case "windows-own": return "RAM or a driver"; case "same-driver": return "the same driver in the crashes"; case "hardware": return "the hardware reported errors";
                case "power": return "power or a hard freeze"; case "recent": return "a driver installed just before";
            }
            return null;
        }
        static void DoctorCard(AppCard c, Dictionary<string, object> st)
        {
            int bs = Int(st, "blueScreens"), hard = Int(st, "unexpectedShutdowns"), days = Int(st, "daysBack"), steps = Int(st, "openSteps"), warn = Int(st, "healthWarnings");
            int copied = Int(st, "dumpsCopied"), analysed = Int(st, "dumpsAnalysed"), whea = Int(st, "wheaErrors");
            bool busy = Is(st, "busy"), loading = Is(st, "loading");
            var period = days > 0 ? " in " + Count(days, "day", "days") : "";
            if (!Has(st, "blueScreens")) c.Line = loading ? "Reading the event logs..." : "Running";
            else if (bs > 0) { c.Line = Count(bs, "blue screen", "blue screens") + period; c.LineLevel = 2; }
            else if (hard > 0) { c.Line = Count(hard, "unexpected shutdown", "unexpected shutdowns") + period; c.LineLevel = 2; }
            else { c.Line = "No crashes" + period; c.LineLevel = 1; }
            var verdict = DoctorVerdictText(Str(st, "verdict")); var conf = Str(st, "confidence");
            if (busy) c.Sub = "Copying or analysing crash dumps...";
            else if (verdict != null) { c.Sub = (conf == "likely" ? "Likely: " : conf == "possible" ? "Possibly: " : "A hint: ") + verdict; c.SubLevel = conf == "likely" ? 2 : 0; }
            else if (bs > 0 && analysed == 0) c.Sub = "Crash dumps not analysed yet";
            else if (steps > 0) c.Sub = Count(steps, "next step", "next steps") + " to try";
            else if (warn > 0) { c.Sub = Count(warn, "PC health warning", "PC health warnings"); c.SubLevel = 2; }
            var tip = new List<string>();
            if (Has(st, "blueScreens")) tip.Add("Blue screens: " + bs + ", unexpected shutdowns: " + hard + (days > 0 ? " (the last " + Count(days, "day", "days") + ")" : ""));
            var last = When(st, "lastBlueScreen"); if (last != null) tip.Add("Last blue screen: " + Ago(last.Value, DateTime.Now));
            if (copied > 0 || analysed > 0) tip.Add("Crash dumps: " + copied + " copied, " + analysed + " analysed" + (Has(st, "cdbInstalled") && !Is(st, "cdbInstalled") ? " (cdb isn't installed)" : ""));
            if (whea > 0) tip.Add(Count(whea, "hardware error", "hardware errors") + " (WHEA) in the event log");
            var mem = Str(st, "memTest"); if (mem == "pass") tip.Add("Windows Memory Diagnostic: passed"); else if (mem == "fail") tip.Add("Windows Memory Diagnostic: found errors");
            if (warn > 0) tip.Add(Count(warn, "PC health warning", "PC health warnings") + " (disks, temperatures, BIOS, RAM speed)");
            if (steps > 0) tip.Add(Count(steps, "next step", "next steps") + " open in Hallow Doctor");
            tip.Add("Driver names and dumps stay in Hallow Doctor - Hub only sees counts");
            c.Tip = string.Join("\n", tip);
            c.Actions.Add(new CardAction { Label = "Crashes", Kind = "pipe", Line = "open crashes", Tip = "Crashes - every blue screen and unexpected shutdown, and what they have in common (opens Hallow Doctor)",
                OkText = "Opened the crashes in Hallow Doctor.", FailText = "Hallow Doctor didn't open its Crashes page" });
            c.Actions.Add(new CardAction { Label = "PC health", Kind = "pipe", Line = "open health", IconOnly = true, Tip = "PC health - disks, temperatures, BIOS and RAM (opens Hallow Doctor)",
                OkText = "Opened PC health in Hallow Doctor.", FailText = "Hallow Doctor didn't open its PC health page" });
        }

        // v2.27: Hallow Updates - how many app updates are waiting and what it's doing (counts and states only - never an app name, id or version)
        static void UpdatesCard(AppCard c, Dictionary<string, object> st)
        {
            int n = Int(st, "updatesAvailable"), q = Int(st, "queued"), done = Int(st, "doneThisRun"), bad = Int(st, "failedThisRun");
            bool updating = Is(st, "updating"), checking = Is(st, "checking"), noWinget = Has(st, "wingetFound") && !Is(st, "wingetFound");
            if (noWinget) { c.Line = "Windows' App Installer is missing"; c.LineLevel = 2; }
            else if (!Has(st, "updatesAvailable")) c.Line = checking ? "Looking for updates..." : "Running";
            else if (n == 0) { c.Line = "Everything is up to date"; c.LineLevel = 1; }
            else { c.Line = Count(n, "update", "updates") + " available" + (Math.Min(n, Int(st, "majorUpdates")) > 0 ? " - " + Math.Min(n, Int(st, "majorUpdates")) + " big" : ""); c.LineLevel = 2; }
            int restart = Int(st, "restartNeeded");   // v2.31: Updates 1.2+
            if (updating && Is(st, "waitingForGame")) c.Sub = "Updating after your game closes";
            else if (updating && Is(st, "paused")) c.Sub = "Updates paused" + (q > 0 ? " - " + q + " left" : "");
            else if (updating && Is(st, "updatingWhileIdle")) c.Sub = "Updating while you're away" + (q > 0 ? " - " + q + " left" : "...");   // v2.31
            else if (updating) c.Sub = "Updating" + (q > 0 ? " - " + q + " left" : "...");
            else if (Is(st, "agreementsNeeded")) { c.Sub = "A source agreement needs your OK"; c.SubLevel = 2; }
            else if (restart > 0) { c.Sub = "Restart Windows to finish " + Count(restart, "update", "updates"); c.SubLevel = 2; }   // v2.31: Hub never restarts Windows either
            else if (checking) c.Sub = "Checking...";
            else if (bad > 0) { c.Sub = Count(bad, "update", "updates") + " failed this time"; c.SubLevel = 2; }
            else { var last = When(st, "lastCheck"); if (last != null) c.Sub = "Checked " + Ago(last.Value, DateTime.Now); }
            var tip = new List<string>();
            if (n > 0) tip.Add("Other apps: " + Int(st, "wingetUpdates") + ", Microsoft Store: " + Int(st, "storeUpdates") + ", Hallow apps: " + Int(st, "hallowUpdates"));
            int big = Math.Min(n, Int(st, "majorUpdates")), stuck = Int(st, "cantUpdateHere");   // v2.45: Updates 1.4 / 1.4.1
            if (big > 0) tip.Add(Count(big, "is a big new version", "are big new versions") + " - worth a look before updating");
            if (stuck > 0) tip.Add(Count(stuck, "app", "apps") + " can't be updated from there - open the app itself, its own launcher updates it");
            if (done > 0) tip.Add(Count(done, "update", "updates") + " installed this time");
            int ign = Int(st, "ignored"), pin = Int(st, "pinned"); if (ign > 0 || pin > 0) tip.Add("Hidden: " + ign + " ignored, " + pin + " pinned");
            int hist = Int(st, "historyEntries"); if (hist > 0) tip.Add(Count(hist, "update", "updates") + " in its History");
            tip.Add("Never during a game - it waits until the game closes" + (Is(st, "trayMode") ? "; in the tray it checks once a day" : ""));
            if (restart > 0) tip.Add("Some updates finish when Windows restarts - Hallow Updates and Hub never restart it for you");   // v2.31
            if (Is(st, "idleUpdate")) tip.Add("Update while idle is on: apps that updated fine before update when nobody uses the PC (never during a game)");
            if (Has(st, "startWithWindows")) tip.Add(Is(st, "startWithWindows") ? "Starts in the tray with Windows" : "Doesn't start with Windows (its Settings > Tray, or Hallow Setup)");
            tip.Add("App names stay in Hallow Updates - Hub only sees counts");
            c.Tip = string.Join("\n", tip);
            c.Actions.Add(new CardAction { Label = "Check now", Kind = "pipe", Line = "check", Enabled = !checking && !updating && !noWinget,
                Tip = checking || updating ? "Check now - Hallow Updates is busy right now" : "Check now - look for app updates (read only; nothing is installed until you pick it in Hallow Updates)",
                OkText = "Hallow Updates is looking for updates...", FailText = "Hallow Updates didn't check" });
        }

        // v2.27: Hallow Switch - its hotkey and who has Alt+Tab. Hub never turns the Alt+Tab hook on (Switch's pipe refuses it anyway).
        static void SwitchCard(AppCard c, Dictionary<string, object> st)
        {
            var hk = Str(st, "hotkey");
            c.Line = hk != null ? hk + " to switch windows" : "Running";
            if (Is(st, "replaceAltTab") && Is(st, "altTabGaveUp")) { c.Sub = "Alt+Tab: switched itself off"; c.SubLevel = 2; }
            else if (Is(st, "replaceAltTab") && Is(st, "altTabPausedForGame")) c.Sub = "Alt+Tab: paused - game with anti-cheat";
            else if (Is(st, "replaceAltTab") && Is(st, "altTabHook")) { c.Sub = "Alt+Tab: Hallow Switch"; c.SubLevel = 1; }
            else if (Has(st, "replaceAltTab")) c.Sub = "Alt+Tab: Windows' own";
            var tip = new List<string>();
            if (hk != null) tip.Add(hk + " opens the switcher" + (Is(st, "hotkeyFallback") ? " (its first choice was taken by another app)" : ""));
            int win = Int(st, "windows"), mon = Int(st, "monitors"), sw = Int(st, "switches");
            if (win > 0) tip.Add(Count(win, "window", "windows") + (mon > 1 ? " on " + Count(mon, "monitor", "monitors") : "") + " the last time it opened");
            if (sw > 0) tip.Add(Count(sw, "switch", "switches") + " so far");
            int fb = Int(st, "altTabFallbacks"); if (fb > 0) tip.Add("Alt+Tab went to Windows' own " + Count(fb, "time", "times") + " (a game or a stuck hook)");
            Switch243(tip, st);   // v2.43: Switch 1.5's preview, game exceptions and several-at-once
            tip.Add("Replace Alt+Tab is off unless you turn it on in Hallow Switch's Settings - never from Hub");
            tip.Add("Window titles and app names stay in Hallow Switch - Hub only sees counts");
            c.Tip = string.Join("\n", tip);
            c.Actions.Add(new CardAction { Label = "Switch windows", Kind = "pipe", Line = "open", Tip = "Switch windows - Hallow Switch's live thumbnails (the window list stays in Hallow Switch)",
                OkText = "Hallow Switch: pick a window.", FailText = "Hallow Switch didn't open" });
        }

        // v2.27: Hallow Clock - running timers, the next alarm and anything ringing (numbers only - never a label or a reminder's words)
        public static string ClockLeft(int secs)
        {
            if (secs < 0) secs = 0;
            var t = TimeSpan.FromSeconds(secs);
            return t.TotalHours >= 1 ? ((int)t.TotalHours).ToString(CultureInfo.InvariantCulture) + ":" + t.Minutes.ToString("00") + ":" + t.Seconds.ToString("00") : t.Minutes.ToString(CultureInfo.InvariantCulture) + ":" + t.Seconds.ToString("00");
        }
        public static string ClockIn(int minutes)
        {
            if (minutes < 60) return Math.Max(1, minutes) + " min";
            if (minutes < 1440) return (minutes / 60) + " h" + (minutes % 60 > 0 ? " " + (minutes % 60) + " min" : "");
            return (minutes / 1440) + " d" + (minutes % 1440 / 60 > 0 ? " " + (minutes % 1440 / 60) + " h" : "");
        }
        // v2.31: tests set the clock Hub reads Clock 1.2's Unix times against (null = now)
        public static DateTime? ClockNowUtc;
        static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        static void ClockCard(AppCard c, Dictionary<string, object> st)
        {
            int ringing = Int(st, "ringing"), tr = Int(st, "timersRunning"), alarmsOn = Int(st, "alarmsOn"), rem = Int(st, "reminders"), laps = Int(st, "laps");
            int paused = Int(st, "timersPaused"), ringingTimers = Int(st, "ringingTimers");   // v2.31: Clock 1.2
            bool v12 = Has(st, "timersPaused");
            var now = ClockNowUtc ?? DateTime.UtcNow;
            // v2.31: Clock 1.2 writes when the next timer ends and when the next alarm rings (UTC Unix ms) - counted from now, so the card
            // doesn't lag behind by the age of the file; older Clocks give seconds / minutes at the moment they wrote
            int? left = Has(st, "nextTimerEndsUnixMs") ? (int?)Math.Max(0, (int)Math.Ceiling((Epoch.AddMilliseconds(Num(st, "nextTimerEndsUnixMs")) - now).TotalSeconds)) : Has(st, "nextTimerSeconds") ? (int?)Int(st, "nextTimerSeconds") : null;
            DateTime? alarmAt = Has(st, "nextAlarmUnixMs") ? (DateTime?)Epoch.AddMilliseconds(Num(st, "nextAlarmUnixMs")) : null;
            int? alarmIn = alarmAt != null ? (int?)Math.Max(0, (int)Math.Ceiling((alarmAt.Value - now).TotalMinutes)) : Has(st, "nextAlarmMinutes") ? (int?)Int(st, "nextAlarmMinutes") : null;
            if (ringing > 0) { c.Line = ringingTimers > 0 && ringingTimers == ringing ? "Time's up" + (ringing > 1 ? " - " + ringing + " timers" : "") : ringing == 1 ? "Ringing now" : ringing + " ringing now"; c.LineLevel = 2; }
            else if (Is(st, "pomodoroOn") && tr == 1) c.Line = ClockPomodoro(st) + (left != null ? " - " + ClockLeft(left.Value) + " left" : "");   // v2.43: Clock 1.3's pomodoro (the only timer running)
            else if (tr > 0) c.Line = Count(tr, "timer", "timers") + " running" + (left != null ? " - " + ClockLeft(left.Value) + " left" : "");
            else if (paused > 0) c.Line = Count(paused, "timer", "timers") + " paused";
            else if (Is(st, "stopwatchRunning")) c.Line = "Stopwatch running" + (laps > 0 ? " - " + Count(laps, "lap", "laps") : "");
            else c.Line = Has(st, "timers") ? "No timer running" : "Running";
            var parts = new List<string>();
            var sleep = ClockSleep(st, now); if (sleep != null) parts.Add(sleep);   // v2.43: Clock 1.6's sleep timer first
            // v2.31: the alarm's time when Clock gives it ("Next alarm tomorrow 07:00"; today's also says how long until it) - the paused timers
            // and the countdown go in the tooltip, so the line fits a card
            string at = alarmAt != null ? ClockAt(alarmAt.Value.ToLocalTime(), now.ToLocalTime()) : null;
            if (alarmsOn > 0) parts.Add(alarmIn != null ? "Next alarm " + (at != null ? at + (at.Length <= 5 ? " (in " + ClockIn(alarmIn.Value) + ")" : "") : "in " + ClockIn(alarmIn.Value)) : Count(alarmsOn, "alarm on", "alarms on"));
            if (rem > 0) parts.Add(Count(rem, "reminder", "reminders"));
            if (parts.Count == 0 && Int(st, "focusToday") > 0) parts.Add(ClockFocus(st));   // v2.43: Clock 1.6's focus sessions today
            if (parts.Count > 0) c.Sub = string.Join(" · ", parts);
            var tip = new List<string>();
            if (Has(st, "timers")) tip.Add("Timers: " + Int(st, "timers") + " (" + tr + " running" + (paused > 0 ? ", " + paused + " paused" : "") + "), alarms: " + Int(st, "alarms") + " (" + alarmsOn + " on), reminders: " + rem);
            if (alarmsOn > 0 && alarmIn != null && at != null) tip.Add("Next alarm in " + ClockIn(alarmIn.Value));
            if (tr > 0 && left != null && Has(st, "nextTimerTotalSeconds") && Int(st, "nextTimerTotalSeconds") > 0) tip.Add("The next timer is a " + ClockLength(Int(st, "nextTimerTotalSeconds")) + " one");
            if (Is(st, "stopwatchRunning") && (ringing > 0 || tr > 0)) tip.Add("The stopwatch is running too");
            if (Is(st, "gaming")) tip.Add("A game is running: alerts never pop up over it" + (Is(st, "overlay") ? " - they show in the mini timer overlay" : ""));
            else if (Is(st, "overlay")) tip.Add("Mini timer overlay on");
            Clock243Tip(tip, st);   // v2.43: focus today, pinned world clocks
            tip.Add("Labels and reminder words stay in Hallow Clock - Hub only sees numbers");
            c.Tip = string.Join("\n", tip);
            if (ringing > 0)
            {
                c.Actions.Add(new CardAction { Label = "Dismiss", Kind = "pipe", Line = "dismiss", Tip = "Dismiss - stop everything that's ringing", OkText = "Hallow Clock: dismissed.", FailText = "Hallow Clock didn't dismiss" });
                c.Actions.Add(new CardAction { Label = "Snooze", Kind = "pipe", Line = "snooze", IconOnly = true, Tip = "Snooze everything that's ringing", OkText = "Hallow Clock: snoozed.", FailText = "Hallow Clock didn't snooze", OkFrom = ClockSnoozeText });
            }
            else if (v12 && tr > 0)   // v2.31: Clock 1.2's "quick 5" - five more minutes on the timer that ends next
                c.Actions.Add(new CardAction { Label = "+5 min", Kind = "pipe", Line = "quick 5", Tip = "Five more minutes on the timer that ends next (Hallow Clock's quick +5)",
                    OkText = "Hallow Clock: 5 more minutes.", FailText = "Hallow Clock didn't add the time", OkFrom = ClockQuickText });
            else c.Actions.Add(new CardAction { Label = "5-min timer", Kind = "pipe", Line = "timer 5", Tip = "Start a 5-minute timer in Hallow Clock (it rings even while you play - never over the game)",
                OkText = "Hallow Clock started a 5-minute timer.", FailText = "Hallow Clock didn't start a timer" });
            if (ringing == 0) ClockSleepAction(c, st);   // v2.43: Clock 1.6's sleep timer - start one, or cancel it
        }
        // v2.31: "07:00" today, "tomorrow 07:00", "Fri 07:00" within a week, else "12 Dec 07:00" (local time)
        public static string ClockAt(DateTime at, DateTime now)
        {
            var hm = at.ToString("HH:mm", CultureInfo.InvariantCulture); var days = (at.Date - now.Date).TotalDays;
            if (days <= 0) return hm;
            if (days == 1) return "tomorrow " + hm;
            if (days < 7) return at.ToString("ddd", CultureInfo.InvariantCulture) + " " + hm;
            return at.ToString("d MMM", CultureInfo.InvariantCulture) + " " + hm;
        }
        // v2.31: a timer's full length in words ("25-minute", "1 h 30 min")
        public static string ClockLength(int secs)
        {
            if (secs < 60) return secs + "-second";
            if (secs < 3600) return (secs / 60) + (secs % 60 > 0 ? " min " + (secs % 60) + " s" : "-minute");
            return (secs / 3600) + " h" + (secs % 3600 / 60 > 0 ? " " + (secs % 3600 / 60) + " min" : "");
        }
        // v2.31: Clock's "ok {"id":"t3","extended":true,"seconds":540}" for quick 5
        public static string ClockQuickText(string reply)
        {
            try
            {
                var j = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(reply.Substring(3)); var s = (int)Family.Num(j, "seconds");
                if (s > 0 && s < 360000) return Family.Bool(j, "extended") ? "Hallow Clock: 5 more minutes - " + ClockLeft(s) + " left." : "Hallow Clock started a 5-minute timer.";
            }
            catch { }
            return null;
        }
        public static string ClockSnoozeText(string reply)
        {
            try { var j = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(reply.Substring(3)); var m = (int)Family.Num(j, "minutes"); if (m > 0 && m <= 60) return "Hallow Clock: snoozed for " + m + " min."; }
            catch { }
            return null;
        }

        // v2.27: Hallow Fonts - families and styles installed and duplicates to clean up (counts only - never a font name or a file)
        static void FontsCard(AppCard c, Dictionary<string, object> st)
        {
            int fam = Int(st, "families"), sty = Int(st, "styles"), dup = Int(st, "duplicateGroups"), user = Int(st, "userFiles");
            if (!Has(st, "families") || (Is(st, "loading") && fam == 0)) c.Line = Is(st, "loading") ? "Reading your fonts..." : "Running";
            else c.Line = Count(fam, "font family", "font families") + (sty > 0 ? " · " + Count(sty, "style", "styles") : "");
            if (Is(st, "busy")) { c.Sub = "Installing or removing fonts - let it finish"; c.SubLevel = 2; }
            else if (dup > 0) { c.Sub = Count(dup, "duplicate", "duplicates") + " to clean up"; c.SubLevel = 2; }
            else if (Int(st, "setsOn") > 0) c.Sub = FontsSetsOn(st);   // v2.43: Fonts 1.4's activation sets
            else if (user > 0) c.Sub = Count(user, "font", "fonts") + " installed just for you";
            var tip = new List<string>();
            if (Has(st, "files")) tip.Add("Font files: " + Int(st, "files") + " (Windows: " + Int(st, "systemFiles") + ", just for you: " + user + ")");
            int vf = Int(st, "variableFamilies"), rec = Int(st, "recentlyInstalled"); if (vf > 0) tip.Add(Count(vf, "variable family", "variable families")); if (rec > 0) tip.Add(Count(rec, "family", "families") + " installed in the last 30 days");
            int fav = Int(st, "favourites"), col = Int(st, "collections"); if (fav > 0 || col > 0) tip.Add(Count(fav, "favourite", "favourites") + ", " + Count(col, "collection", "collections"));
            Fonts243Tip(tip, st);   // v2.43: sets and history
            tip.Add("Windows' own fonts are never removed; font names stay in Hallow Fonts - Hub only sees counts");
            c.Tip = string.Join("\n", tip);
            c.Actions.Add(new CardAction { Label = "Duplicates", Kind = "pipe", Line = "open duplicates", Tip = "Duplicates - the same font in more than one file; Hallow Fonts keeps the newest (opens it - nothing is removed until you click there)",
                OkText = "Opened the duplicates in Hallow Fonts.", FailText = "Hallow Fonts didn't open its Duplicates page" });
            if (Has(st, "sets")) c.Actions.Add(new CardAction { Label = "Sets", Kind = "pipe", Line = "open sets", IconOnly = true, Tip = "Activation sets - fonts you turn on together for a project (opens Hallow Fonts' Sets page)",
                OkText = "Opened the activation sets in Hallow Fonts.", FailText = "Hallow Fonts didn't open its Sets page" });   // v2.43: Fonts 1.4
        }
        // v2.30: Hallow Photos - how many photos and videos are backed up, a phone sending right now, the last backup and the NAS copy
        // (counts and states only - never a file name, a folder, a phone's name, a place or the NAS path)
        public static string Bytes(double b)
        {
            if (b >= 1e12) return (b / 1e12).ToString("0.#", CultureInfo.InvariantCulture) + " TB";
            if (b >= 1e9) return (b / 1e9).ToString("0.#", CultureInfo.InvariantCulture) + " GB";
            if (b >= 1e6) return Math.Round(b / 1e6).ToString(CultureInfo.InvariantCulture) + " MB";
            return Math.Round(b / 1e3).ToString(CultureInfo.InvariantCulture) + " KB";
        }
        static void PhotosCard(AppCard c, Dictionary<string, object> st)
        {
            int ph = Int(st, "photos"), vid = Int(st, "videos"), done = Int(st, "backingUpDone"), total = Int(st, "backingUpTotal"), phones = Int(st, "phones");
            string nas = Str(st, "nasState"); bool nasOn = Is(st, "nasOn");
            if (!Has(st, "photos")) c.Line = "Running";
            else if (ph == 0 && vid == 0) c.Line = "No photos yet";
            else c.Line = Count(ph, "photo", "photos") + (vid > 0 ? " · " + Count(vid, "video", "videos") : "") + (Num(st, "bytes") > 0 ? " · " + Bytes(Num(st, "bytes")) : "");
            var last = When(st, "lastBackup");
            if (total > 0 && done < total) { c.Sub = "Backing up " + Math.Min(total, done + 1).ToString("#,0", CultureInfo.InvariantCulture) + " of " + total.ToString("#,0", CultureInfo.InvariantCulture); c.SubLevel = 1; }
            else if (Has(st, "receiving") && !Is(st, "receiving")) { c.Sub = "Not taking photos from phones (its settings)"; c.SubLevel = 2; }
            else if (nasOn && nas == "offline") { c.Sub = "NAS not reachable - it tries again"; c.SubLevel = 2; }
            else if (nasOn && nas == "error") { c.Sub = "A NAS copy needs a look"; c.SubLevel = 2; }
            else if (Is(st, "scanning")) c.Sub = "Looking through your library";
            else if (last != null) c.Sub = "Last backup " + Ago(last.Value, DateTime.Now) + (Int(st, "trash") > 0 ? " \u00B7 " + Int(st, "trash").ToString("#,0", CultureInfo.InvariantCulture) + " in Trash" : "");   // v2.43: Photos 1.2's 30-day Trash
            else if (Has(st, "phones") && phones == 0) c.Sub = "No phone set up yet";
            var tip = new List<string>();
            if (Has(st, "phones")) tip.Add(phones == 0 ? "No phone backs up here yet - pair Hallow Photos for Android with Hallow Remote's QR code" : Count(phones, "phone backs", "phones back") + " up here");
            int albums = Int(st, "albums"), waiting = Int(st, "waiting"); if (albums > 0 || Int(st, "favourites") > 0) tip.Add(Photos243Albums(st));   // v2.43: + Photos 1.2's favourites
            if (Int(st, "trash") > 0) tip.Add(Count(Int(st, "trash"), "item", "items") + " in Trash - Hallow Photos empties it after 30 days");
            if (waiting > 0) tip.Add(Count(waiting, "file", "files") + " waiting to be put in your library");
            if (nasOn)
            {
                var lc = When(st, "nasLastCopy"); int pend = Int(st, "nasPending");
                tip.Add("Copy to NAS: " + (nas == "ok" ? (pend > 0 ? "copying the newest" : "up to date") : nas == "offline" ? "the NAS can't be reached right now" : nas == "error" ? "a copy didn't work - it tries again" : "waiting") + (pend > 0 ? ", " + Count(pend, "item", "items") + " to copy" : "") + (lc != null ? " (last copy " + Ago(lc.Value, DateTime.Now) + ")" : ""));
            }
            tip.Add("Your photos stay on this PC - Hub only sees counts");
            c.Tip = string.Join("\n", tip);
            c.Actions.Add(new CardAction { Label = "Scan library", Kind = "pipe", Line = "scan", Enabled = !Is(st, "scanning"), Tip = Is(st, "scanning") ? "Hallow Photos is looking through your library now" : "Scan library - Hallow Photos looks through your library again (photos you put there yourself too)",
                OkText = "Hallow Photos is looking for new photos.", FailText = "Hallow Photos didn't start looking" });
            if (nasOn) c.Actions.Add(new CardAction { Label = "Copy to NAS", Kind = "pipe", Line = "nas-copy", IconOnly = true, Tip = "Copy to NAS now - only copies, each one checked; nothing on the NAS is replaced or deleted",
                OkText = "Hallow Photos is copying to your NAS.", FailText = "Hallow Photos didn't start the NAS copy" });
        }
        static void OlderCard(AppCard c, Dictionary<string, object> st)
        {
            switch (c.App)
            {
                case "Overlay": c.Line = Has(st, "visible") ? (Is(st, "visible") ? "Panel showing" : "Panel hidden") : "Running"; break;
                case "Clips":
                    c.Line = Is(st, "recording") ? "Recording" + (Int(st, "seconds") > 0 ? " - keeps the last " + Int(st, "seconds") + " s" : "") : "Not recording";
                    if (Is(st, "recording")) c.LineLevel = 1;
                    if (Has(st, "clips")) c.Sub = Count(Int(st, "clips"), "clip", "clips") + " saved";
                    ClipsLibrary(c, st); break;   // v2.44: Clips 1.18's library
                case "Vault": c.Line = Is(st, "busy") ? "Backing up..." : Has(st, "games") ? Count(Int(st, "games"), "game", "games") + " backed up" : "Running";
                    VaultVersions(c, st); break;   // v2.44: versions, size and the last backup per game; Versions... (read only)
                case "Remote": c.Line = Is(st, "paused") ? "Paused" : Has(st, "listening") ? (Is(st, "listening") ? "Your phone can connect" : "Not listening") : "Running"; break;
                case "Keys": c.Line = Has(st, "locked") ? (Is(st, "locked") ? "Locked" : "Unlocked") : "Running"; break;
                case "Guard":
                    if (Has(st, "score")) { var sc = Int(st, "score"); c.Line = "Safety score " + sc + (Str(st, "scoreLabel") != null ? " - " + Str(st, "scoreLabel") : ""); c.LineLevel = sc >= 75 ? 1 : 2; } else c.Line = "No safety score yet";
                    if (Int(st, "threats") > 0) { c.Sub = Count(Int(st, "threats"), "threat", "threats") + " in the protection history"; c.SubLevel = 2; } break;
                case "Assist":
                    var s = Str(st, "session");
                    c.Line = Is(st, "helping") ? "You're helping someone" : s == "connected" ? "A helper is connected" : s == "asking" ? "Someone is asking to connect" : s == "waiting" ? "Waiting for a helper" : "No session"; break;
                default: c.Line = "Running"; break;
            }
        }
        static AppCard ShieldCard(AppCard c, Dictionary<string, object> st, Extra x)
        {
            c.Installed = x.ShieldThere || st != null;
            if (!c.Installed)
            {
                c.State = "missing"; c.StateText = "Not set up"; c.Line = Blurb("Shield"); c.Sub = "A browser extension - Hallow Setup puts it in place";
                c.Actions.Add(InstallAction("Shield", x)); return c;
            }
            if (st == null)
            {
                c.State = "idle"; c.StateText = "In your browser"; c.Line = "Not sharing counts with Hub"; c.Sub = "Turn it on in Shield: Stats > Share counts";
                c.Tip = HubWindow.ShieldHowTo; return c;
            }
            var recent = new List<string>();
            object bo; var list = st.TryGetValue("browsers", out bo) ? bo as List<Dictionary<string, object>> : null;
            if (list != null) foreach (var b in list) { var u = When(b, "updated"); var n = Str(b, "name"); if (n != null && u != null && (DateTime.Now - u.Value).TotalHours < 24 && !recent.Contains(n)) recent.Add(n); }
            if (x.BrowserShield) recent.Add("Hallow Browser");
            c.State = recent.Count > 0 ? "active" : "idle"; c.StateText = recent.Count > 0 ? "Active" : "Idle";
            c.Line = recent.Count > 0 ? "Active in " + string.Join(", ", recent) : "No browser with Shield today";
            if (recent.Count > 0) c.LineLevel = 1;
            c.Sub = Has(st, "blockedToday") ? Num(st, "blockedToday").ToString("#,0", CultureInfo.InvariantCulture) + " blocked today" + (Has(st, "blockedWeek") ? " · " + Num(st, "blockedWeek").ToString("#,0", CultureInfo.InvariantCulture) + " this week" : "") : "Blocked counts are off in Shield";
            return c;
        }
        static AppCard PlacesCard(AppCard c, Extra x)
        {
            if (string.IsNullOrEmpty(x.PlacesUrl))
            {
                c.State = "off"; c.StateText = "Not set up"; c.Line = "Not set up"; c.Sub = "A server on your NAS - add its address";
                c.Actions.Add(new CardAction { Label = "Set address...", Kind = "places-set", Tip = "Type the address of your Hallow Places server (for example https://places.example.com)" });
                c.Actions.Add(new CardAction { Label = "How to set up", Kind = "url", Line = PlacesHowTo, IconOnly = true, Tip = "How to put Hallow Places on your NAS (opens GitHub)" });
                return c;
            }
            c.Installed = true; c.State = "server"; c.StateText = "Server";
            if (x.Places == null) { c.Line = "Checking the server..."; }
            else if (x.Places.Ok) { c.Line = "Server reachable"; c.LineLevel = 1; c.Version = x.Places.Version; c.State = "active"; c.StateText = "Online"; }
            else { c.Line = "Server not reachable"; c.LineLevel = 2; c.Tip = x.Places.Error; c.StateText = "Offline"; }
            c.Sub = "The map opens in your browser";
            c.Actions.Add(new CardAction { Label = "Open", Kind = "url", Line = x.PlacesUrl, IconOnly = true, Tip = "Open the Hallow Places map in your browser (sign in there)" });
            c.Actions.Add(new CardAction { Label = "Change address...", Kind = "places-set", IconOnly = true, Tip = "Change the address of your Hallow Places server" });
            return c;
        }

        // ---- Hallow Places: only an address you typed, and only its read-only /healthz (no people, no positions)
        public static string PlacesAddress(string typed)
        {
            Uri u; var t = (typed ?? "").Trim();
            if (t.Length == 0 || t.Length > 200 || !Uri.TryCreate(t, UriKind.Absolute, out u)) return null;
            if ((u.Scheme != Uri.UriSchemeHttps && u.Scheme != Uri.UriSchemeHttp) || !string.IsNullOrEmpty(u.UserInfo) || string.IsNullOrEmpty(u.Host) || !string.IsNullOrEmpty(u.Query) || !string.IsNullOrEmpty(u.Fragment)) return null;
            return u.GetLeftPart(UriPartial.Path).TrimEnd('/');
        }
        public static PlacesHealth CheckPlaces(string address)
        {
            var h = new PlacesHealth { At = DateTime.Now };
            var a = PlacesAddress(address); if (a == null) { h.Error = "That isn't a web address"; return h; }
            try
            {
                var rq = (HttpWebRequest)WebRequest.Create(a + "/healthz");
                rq.Method = "GET"; rq.Timeout = 4000; rq.ReadWriteTimeout = 4000; rq.AllowAutoRedirect = false; rq.UserAgent = "HallowHub/" + Program.Version;
                rq.Accept = "application/json";
                using (var rs = (HttpWebResponse)rq.GetResponse())
                using (var s = rs.GetResponseStream())
                {
                    var buf = new byte[4096]; int n = 0, r;
                    while (n < buf.Length && (r = s.Read(buf, n, buf.Length - n)) > 0) n += r;
                    var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(buf, 0, n));
                    var app = Family.Str(d, "app") ?? "";
                    if (Family.Bool(d, "ok") && app.IndexOf("Places", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        h.Ok = true; var v = Family.Str(d, "version"); if (v != null && Regex.IsMatch(v, @"^\d{1,4}(\.\d{1,5}){0,3}$")) h.Version = v;
                    }
                    else h.Error = "It answered, but not as Hallow Places";
                }
            }
            catch (WebException e) { h.Error = e.Response is HttpWebResponse ? "It answered " + (int)((HttpWebResponse)e.Response).StatusCode : "No answer (" + e.Status + ")"; }
            catch (Exception) { h.Error = "It answered, but not as Hallow Places"; }
            return h;
        }
    }

    public partial class HubWindow
    {
        Border familyPanel; ToggleButton familyBtn; StackPanel familyBody; ScrollViewer familyScroll; DispatcherTimer familyTimer; string familyPageSig;
        PlacesHealth placesHealth; bool placesChecking, placesEditing;

        ToggleButton BuildFamilyButton()
        {
            var b = new ToggleButton { Content = "Family", Tag = "icon", Width = 36, Height = 34, Padding = new Thickness(0), Style = (Style)FindResource("Btn"), Margin = new Thickness(0, 0, 8, 0), ToolTip = "The Hallow family: every app, how it's doing, quick actions" };
            b.Checked += (s, e) =>
            {
                newsPanel.Visibility = Visibility.Collapsed; aboutPanel.Visibility = Visibility.Collapsed; wishPanel.Visibility = Visibility.Collapsed; if (friendsPanel != null) friendsPanel.Visibility = Visibility.Collapsed;
                gearBtn.IsChecked = false; statsBtn.IsChecked = false; storageBtn.IsChecked = false;
                placesEditing = false; FillFamily(true); familyPanel.Visibility = Visibility.Visible;
                if (!Snap.On)
                {
                    CheckPlacesSoon(false);
                    if (familyTimer == null) { familyTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) }; familyTimer.Tick += (o, a) => { if (familyPanel != null && familyPanel.Visibility == Visibility.Visible) FillFamily(false); else familyTimer.Stop(); }; }
                    familyTimer.Start();
                }
            };
            b.Unchecked += (s, e) => { familyPanel.Visibility = Visibility.Collapsed; placesEditing = false; if (familyTimer != null) familyTimer.Stop(); };
            return b;
        }
        Border BuildFamilyPage()
        {
            var b = new Border { Background = B("#211B2A"), BorderBrush = B("#3A3248"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16),
                Padding = new Thickness(20, 16, 20, 18), MaxWidth = 1010, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(20, 62, 20, 0), Visibility = Visibility.Collapsed };
            b.Effect = HallowLook.Shadow(30, 0.6, 4);
            var sp = new StackPanel();
            var sh = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var close = new Button { Content = "x", Tag = "icon", Style = (Style)FindResource("Btn"), Width = 30, Height = 28, Padding = new Thickness(0), ToolTip = "Close" };
            close.Click += (s, e) => familyBtn.IsChecked = false;
            DockPanel.SetDock(close, Dock.Right); sh.Children.Add(close);
            var ub = BuildUsualButton(); DockPanel.SetDock(ub, Dock.Right); sh.Children.Add(ub);   // v2.19
            var cb = BuildCheckupButton(); DockPanel.SetDock(cb, Dock.Right); sh.Children.Add(cb);   // v2.21
            var rb = BuildRealChecksButton(); DockPanel.SetDock(rb, Dock.Right); sh.Children.Add(rb);   // v2.22
            var ci = Icons.Make("people-group", 17, B("#F07820")); ci.Margin = new Thickness(0, 0, 10, 0); DockPanel.SetDock(ci, Dock.Left); sh.Children.Add(ci);
            sh.Children.Add(new TextBlock { Text = "The Hallow family", FontWeight = FontWeights.Bold, FontSize = 17, VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(sh);
            sp.Children.Add(new TextBlock { Text = "Every Hallow app at a glance - live from their status files, counts and states only. Buttons act only when you click them.", Foreground = (Brush)FindResource("Muted"), FontSize = 11.5, Margin = new Thickness(0, 0, 0, 6), TextWrapping = TextWrapping.Wrap });
            familyBody = new StackPanel();
            checkupHost = new StackPanel();   // v2.21: the Family checkup, above the cards
            realHost = new StackPanel();   // v2.22: real-world checks
            backupsHost = new StackPanel();   // v2.37: the Backups summary (Keys, Financials, Vault's family backup)
            var both = new StackPanel(); both.Children.Add(checkupHost); both.Children.Add(realHost); both.Children.Add(backupsHost); both.Children.Add(familyBody);
            familyScroll = new ScrollViewer { Content = both, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Margin = new Thickness(0, 0, -12, 0), Padding = new Thickness(0, 0, 12, 0) };
            SizeChanged += (s, e) => { if (familyScroll != null) familyScroll.MaxHeight = Math.Max(240, ActualHeight - 170); };
            familyScroll.MaxHeight = Math.Max(240, Height - 170);
            sp.Children.Add(familyScroll);
            b.Child = sp; return b;
        }

        List<AppCard> FamilyCards()
        {
            var list = new List<AppCard>();
            foreach (var a in FamilyBoard.AllApps)
            {
                try { var c = FamilyBoard.Describe(a, S.PlacesUrl, placesHealth); c.Line = Family.Pct(c.Line); c.Sub = Family.Pct(c.Sub); c.Tip = Family.Pct(c.Tip); c.StateText = Family.Pct(c.StateText); list.Add(c); }
                catch { list.Add(new AppCard { App = a, Title = "Hallow " + a, Icon = FamilyBoard.Icon(a), State = "stopped", StateText = "-", Line = "Couldn't read its status" }); }
            }
            return list;
        }
        // the page again, only when something on it changed (it checks every 3 s while it's open)
        void FillFamily(bool force)
        {
            if (familyBody == null || (placesEditing && !force)) return;
            UpdateUsualButton();   // v2.19
            var cards = FamilyCards();
            var backups = BackupRows();   // v2.37
            var sig = string.Join("\n", cards.Select(c => c.State + "|" + c.AllText()).Concat(backups.Select(b => b.App + "|" + b.Level + "|" + b.Text)));
            if (!force && sig == familyPageSig) return;
            familyPageSig = sig;
            var keep = familyScroll.VerticalOffset;
            ShowBackups(backups);
            familyBody.Children.Clear();
            for (int g = 0; g < FamilyBoard.Groups.Length; g++)
            {
                var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, g == 0 ? 6 : 14, 0, 4) };
                var gi = Icons.Make(g == 0 ? "gamepad" : g == 1 ? "shield-halved" : "house", 11, B("#A98BE0")); gi.Margin = new Thickness(0, 0, 8, 0); head.Children.Add(gi);
                head.Children.Add(new TextBlock { Text = FamilyBoard.Groups[g].ToUpperInvariant(), FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = B("#A98BE0"), VerticalAlignment = VerticalAlignment.Center });
                familyBody.Children.Add(head);
                var ug = new UniformGrid { Columns = 3, Margin = new Thickness(-5, 0, -5, 0) };
                foreach (var a in FamilyBoard.Layout[g]) { var c = cards.FirstOrDefault(x => x.App == a); if (c != null) ug.Children.Add(CardView(c)); }
                familyBody.Children.Add(ug);
            }
            familyScroll.ScrollToVerticalOffset(keep);
        }

        FrameworkElement CardView(AppCard c)
        {
            bool missing = c.State == "missing" || c.State == "off";
            var b = new Border { Background = (Brush)FindResource("Panel"), CornerRadius = new CornerRadius(12), BorderBrush = B("#2E2639"), BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 11, 12, 10), Margin = new Thickness(5), Height = 128, ToolTip = c.Tip, Tag = c.App };
            var gr = new Grid();
            foreach (var h in new[] { GridLength.Auto, GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) gr.RowDefinitions.Add(new RowDefinition { Height = h });
            // header: icon, name, version - and the state on the right
            var head = new DockPanel();
            var state = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (c.State == "running" || c.State == "active" || c.State == "stopped" || c.State == "idle" || c.State == "server")
            {
                var on = c.State == "running" || c.State == "active";
                var dot = new System.Windows.Shapes.Ellipse { Width = 7, Height = 7, Margin = new Thickness(0, 1, 6, 0), VerticalAlignment = VerticalAlignment.Center };
                if (on) dot.Fill = BI("#6ED28C"); else { dot.Stroke = B("#8F88A0"); dot.StrokeThickness = 1.2; }
                state.Children.Add(dot);
            }
            state.Children.Add(new TextBlock { Text = c.StateText ?? "", FontSize = 11, Foreground = (Brush)FindResource("Muted"), VerticalAlignment = VerticalAlignment.Center });
            DockPanel.SetDock(state, Dock.Right); head.Children.Add(state);
            var ic = Icons.Make(c.Icon, 15, B(missing ? "#8F88A0" : "#F07820")); ic.Margin = new Thickness(0, 0, 9, 0); ic.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(ic, Dock.Left); head.Children.Add(ic);
            var tt = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            tt.Inlines.Add(new System.Windows.Documents.Run(c.Title) { FontWeight = FontWeights.SemiBold, FontSize = 13.5 });
            if (!string.IsNullOrEmpty(c.Version)) tt.Inlines.Add(new System.Windows.Documents.Run("  " + c.Version) { FontSize = 11, Foreground = (Brush)FindResource("Muted") });
            head.Children.Add(tt);
            Grid.SetRow(head, 0); gr.Children.Add(head);
            Func<int, Brush> col = lv => lv == 1 ? (Brush)B("#6ED28C") : lv == 2 ? (Brush)B("#F0BE5A") : null;
            var line = new TextBlock { Text = c.Line ?? "", FontSize = 12.5, Margin = new Thickness(0, 9, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = c.Line };
            line.Foreground = col(c.LineLevel) ?? (missing ? (Brush)FindResource("Muted") : (Brush)FindResource("Text"));
            Grid.SetRow(line, 1); gr.Children.Add(line);
            if (!string.IsNullOrEmpty(c.Sub))
            {
                var sub = new TextBlock { Text = c.Sub, FontSize = 11.5, Margin = new Thickness(0, 3, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = c.Sub, Foreground = col(c.SubLevel) ?? (Brush)FindResource("Muted") };
                Grid.SetRow(sub, 2); gr.Children.Add(sub);
            }
            var btns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            if (c.App == "Places" && placesEditing) btns.Children.Add(PlacesEditor());
            else foreach (var a in c.Actions)
            {
                var act = a; var card = c;
                var bt = act.IconOnly
                    ? new Button { Content = act.Label, Tag = "icon", Width = 32, Height = 28, Padding = new Thickness(0), Style = (Style)FindResource("Btn"), Margin = new Thickness(0, 0, 6, 0), ToolTip = act.Tip, IsEnabled = act.Enabled }
                    : new Button { Content = act.Label, Style = (Style)FindResource(act.Kind == "install" ? "Accent" : "Btn"), Padding = new Thickness(9, 4, 10, 4), FontSize = 11.5, Margin = new Thickness(0, 0, 6, 0), ToolTip = act.Tip, IsEnabled = act.Enabled };
                bt.Click += (s, e) => RunCardAction(card, act, bt);
                btns.Children.Add(bt);
            }
            Grid.SetRow(btns, 4); gr.Children.Add(btns);
            b.Child = gr;
            return b;
        }

        // a click on a card's button: the pipe command off the window's thread, then the result on the status line (never a pop-up)
        void RunCardAction(AppCard c, CardAction a, Button bt)
        {
            var name = "Hallow " + c.App;
            switch (a.Kind)
            {
                case "pipe":
                    bt.IsEnabled = false;
                    new Thread(() =>
                    {
                        var r = Family.Send(c.App, a.Line);
                        if (a.Line == "open backup" && Offsite.Unknown(r)) r = Family.Send(c.App, "open");   // v2.37: an app that doesn't know it yet
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            Status(Family.Ok(r) ? (a.OkFrom != null ? a.OkFrom(r) ?? a.OkText : a.OkText) : (a.FailText ?? name + " didn't take that") + (r == null ? " (it isn't answering)" : r.StartsWith("error ") ? " (" + r.Substring(6) + ")" : ""));
                            bt.IsEnabled = true; FillFamily(false);
                            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) }; t.Tick += (s, e) => { t.Stop(); FillFamily(false); }; t.Start();
                            if (Family.Ok(r) && a.DoneFrom != null) FollowUp(c.App, a.DoneFrom);   // v2.26
                        }));
                    }) { IsBackground = true }.Start();
                    break;
                case "start":
                    StartApp(c.App); Status("Starting " + name + "...");
                    break;
                case "install": InstallApp(c.App); break;
                case "url":
                    if (a.Line != null && (a.Line.StartsWith("https://") || a.Line.StartsWith("http://"))) OpenUrl(a.Line);
                    break;
                case "places-set": placesEditing = true; FillFamily(true); break;
                case "vault-versions": ShowVaultVersions(a.Line); break;   // v2.44: Hallow Vault's versions, read only (Line = a game, or null for the list of games)
            }
        }
        // v2.26: after an action that takes a while (Hallow Net's Diagnose), ask the app for "status" every 2 s - one background thread
        // per app, 90 s at most, ending early when the app stops answering - and put the result on the status line
        readonly HashSet<string> followUps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void FollowUp(string app, Func<Dictionary<string, object>, string> done)
        {
            if (Snap.On) return;
            lock (followUps) { if (followUps.Contains(app)) return; followUps.Add(app); }
            new Thread(() =>
            {
                string msg = null; int silent = 0;
                try
                {
                    var until = DateTime.UtcNow.AddSeconds(90);
                    while (DateTime.UtcNow < until && silent < 3)
                    {
                        Thread.Sleep(2000);
                        var r = Family.Send(app, "status", 1000, 3000);
                        if (r == null || !r.StartsWith("ok {")) { silent++; continue; }
                        silent = 0;
                        Dictionary<string, object> st = null; try { st = FamilyBoard.Safe(app, new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(r.Substring(3))); } catch { }
                        msg = done(st); if (msg != null) break;
                    }
                }
                catch { }
                finally { lock (followUps) followUps.Remove(app); }
                if (msg != null) try { Dispatcher.BeginInvoke(new Action(() => { Status(Family.Pct(msg)); FillFamily(false); })); } catch { }
            }) { IsBackground = true, Name = "follow-up " + app }.Start();
        }
        // Install: Hallow Setup when it's on this PC (tick the app there), else the app's releases page - nothing is downloaded or run by Hub
        void InstallApp(string app)
        {
            if (Family.Installed("Setup"))
            {
                // v2.44: Hallow Setup 1.18+ takes "--install <App>" - its window opens and installs that one app (you watch it there)
                var sa = FamilyBoard.SetupInstallArgs(FamilyBoard.ExeVersion("Setup"), app);
                if (sa != null) try { Process.Start(new ProcessStartInfo(Family.Exe("Setup"), sa) { UseShellExecute = true }); Status("Hallow Setup is installing Hallow " + app + " - you can watch it there."); return; }
                catch { }
                try { Process.Start(new ProcessStartInfo(Family.Exe("Setup")) { UseShellExecute = true }); Status("Hallow Setup is open - tick Hallow " + app + " and click Install."); return; }
                catch { }
            }
            OpenUrl(FamilyBoard.ReleasesUrl(app));
            Status("Opened Hallow " + app + "'s releases page - download the zip there and run INSTALL.bat (or use Hallow Setup).");
        }

        FrameworkElement PlacesEditor()
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            var tb = new TextBox { Style = (Style)FindResource("Field"), Width = 170, Text = S.PlacesUrl ?? "", VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "Your Hallow Places address, e.g. https://places.example.com" };
            var save = new Button { Content = "Save", Style = (Style)FindResource("Btn"), Padding = new Thickness(8, 3, 9, 3), FontSize = 11.5, Margin = new Thickness(6, 0, 0, 0) };
            var cancel = new Button { Content = "x", Tag = "icon", Style = (Style)FindResource("Btn"), Width = 28, Height = 26, Padding = new Thickness(0), Margin = new Thickness(4, 0, 0, 0), ToolTip = "Cancel" };
            save.Click += (s, e) =>
            {
                var t = tb.Text.Trim();
                if (t.Length == 0) { S.PlacesUrl = ""; S.Save(); placesHealth = null; placesEditing = false; FillFamily(true); Status("Hallow Places address removed."); return; }
                var a = FamilyBoard.PlacesAddress(t);
                if (a == null) { Status("That isn't a web address - it starts with https:// (for example https://places.example.com)."); return; }
                S.PlacesUrl = a; S.Save(); placesHealth = null; placesEditing = false; FillFamily(true); CheckPlacesSoon(true);
                Status("Saved - checking Hallow Places at " + a + "...");
            };
            cancel.Click += (s, e) => { placesEditing = false; FillFamily(true); };
            tb.KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Enter) save.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); else if (e.Key == System.Windows.Input.Key.Escape) { e.Handled = true; cancel.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); } };
            sp.Children.Add(tb); sp.Children.Add(save); sp.Children.Add(cancel);
            Dispatcher.BeginInvoke(new Action(() => { tb.Focus(); tb.SelectAll(); }), DispatcherPriority.Input);
            return sp;
        }
        // the read-only health check of your Places server: when the page opens (at most once a minute) and after you save an address
        void CheckPlacesSoon(bool now)
        {
            var url = S.PlacesUrl;
            if (Snap.On || string.IsNullOrEmpty(url) || placesChecking) return;
            if (!now && placesHealth != null && (DateTime.Now - placesHealth.At).TotalSeconds < 60) return;
            placesChecking = true;
            new Thread(() =>
            {
                var h = FamilyBoard.CheckPlaces(url);
                Dispatcher.BeginInvoke(new Action(() => { placesChecking = false; if (S.PlacesUrl == url) { placesHealth = h; FillFamily(false); } }));
            }) { IsBackground = true }.Start();
        }

        // snapshots / tests: the page as text
        string FamilyCardsText()
        {
            return string.Join("\r\n", FamilyCards().Select(c => c.App + " [" + c.State + "] " + c.AllText() + "  {" + string.Join(", ", c.Actions.Select(a => a.Label + (a.Kind == "pipe" ? "=" + a.Line : ""))) + "}"));
        }
    }
}
