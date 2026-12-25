// Hallow Hub v2.47 - Remove: how each store's games are uninstalled. Hub never deletes a game's files: it starts the store's own
// uninstaller, or opens the place where the uninstall is, and the button says which of the two it is. Then Hub looks every 10 seconds
// (for 15 minutes) whether the game is gone and takes it off the list - EA, itch.io and the others had to wait for F5 before.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace HallowHub
{
    public class RemovePlan
    {
        public string Target, Args = "";   // what Hub opens; null = nothing to open
        public string Button;              // "Uninstall", or "Open the itch app"...
        public string How;                 // what happens, in the question
        public string Next;                // what's left for you to do, once it's open
        public bool FromHub;               // a game you added: only taken off Hub's list
    }

    public static class Removal
    {
        public static Func<string, bool> Exists = p => TestLibrary.On || File.Exists(p);   // tests swap this

        public static Func<bool> ItchApp = () => TestLibrary.On || LinkWorks("itch");   // tests swap this
        // a launcher link (itch:) whose program is still on this PC
        static bool LinkWorks(string scheme)
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.ClassesRoot.OpenSubKey(scheme + @"\shell\open\command"))
                {
                    string exe, args; HubWindow.SplitCommand(k == null ? null : k.GetValue("") as string, out exe, out args); return exe.Length > 0 && File.Exists(exe);
                }
            }
            catch { return false; }
        }

        public static RemovePlan Plan(Game c)
        {
            var id = c.Id ?? ""; int colon = id.IndexOf(':'); var key = Uri.EscapeDataString(colon >= 0 ? id.Substring(colon + 1) : id);
            switch (c.Source)
            {
                case "steam": return Own("steam://uninstall/" + key, "", "Steam opens its own uninstall box - confirm there to remove it.", "Confirm it in Steam's box");
                case "ubisoft": return Own("uplay://uninstall/" + key, "", "Ubisoft Connect opens its own uninstall box - confirm there to remove it.", "Confirm it in Ubisoft Connect");
                case "battlenet": return Command(c, "Battle.net's uninstaller opens - follow it to remove this copy.", null, "Battle.net", "gear next to Play > Uninstall");
                case "ea": return Command(c, "The EA app's uninstaller opens (Windows may ask for permission) - follow it to remove the game.", "origin2://library/open", "the EA app", "the game's three dots > Uninstall");
                case "gog": return Command(c, "GOG's uninstaller opens - follow it to remove the game.", "goggalaxy://openGameView/" + key, "GOG Galaxy", "More > Manage installation > Uninstall");
                case "riot": return Command(c, "The Riot Client opens its own uninstaller - follow it to remove the game.", null, "Windows Settings > Installed apps", "the game's three dots > Uninstall");
                case "amazon": return Command(c, "Amazon Games' own remover opens - follow it to remove the game.", null, "the Amazon Games app", "the game's menu > Uninstall");
                case "rockstar": return Command(c, "The Rockstar Games Launcher's uninstaller opens - follow it to remove the game.", null, "the Rockstar Games Launcher", "Settings > My installed games > Uninstall");
                case "epic": return Place("com.epicgames.launcher://library", "Epic Games", "the game's three dots > Uninstall", "Epic Games doesn't let other apps uninstall. ");
                case "itch": if (!ItchApp() && !string.IsNullOrEmpty(c.InstallDir)) return new RemovePlan { Target = "explorer.exe", Args = "/select,\"" + c.InstallDir + "\"", Button = "Show its folder",
                        How = "The itch app isn't on this PC any more, so there's nothing left to uninstall this game with. itch.io games are plain folders: Hub shows it - delete the highlighted folder to remove the game.", Next = "Delete the highlighted folder" };
                    return Place("itch://games/" + key, "the itch app", "the gear next to Launch > Uninstall", "itch.io doesn't let other apps uninstall. ");
                case "xbox": return new RemovePlan { Target = HubWindow.StoreUninstallLink(c), Button = "Open Windows Settings", How = "Windows Settings opens this game's page - press Uninstall there. Hub doesn't remove packages itself.", Next = "Press Uninstall in Windows Settings" };
                default: return new RemovePlan { FromHub = true, Button = c.Source == "rom" ? "Open its folder" : "Remove from Hub",
                    How = c.Source == "rom" ? "Hub doesn't delete ROMs. It opens the folder - delete the file yourself." : "Hub only takes it off your library and opens its folder - delete the folder yourself if you want the space back." };
            }
        }
        static RemovePlan Own(string target, string args, string how, string next) { return new RemovePlan { Target = target, Args = args, Button = "Uninstall", How = how, Next = next }; }
        static RemovePlan Place(string link, string app, string where, string first)
        {
            return new RemovePlan { Target = link, Button = "Open " + app, How = first + "Hub opens " + app + ": use " + where + " there.", Next = "Uninstall it in " + app + " (" + where + ")" };
        }
        // the uninstall command the store wrote down; when its program is gone, the store's app (or words, when there's no link to it)
        static RemovePlan Command(Game c, string how, string fallback, string app, string where)
        {
            string exe, args; HubWindow.SplitCommand(c.Uninstall, out exe, out args);
            if (exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && Path.IsPathRooted(exe) && Exists(exe)) return Own(exe, args, how, "Follow the uninstaller");
            if (fallback != null) return Place(fallback, app, where, "Hub couldn't find this game's uninstaller. ");
            return new RemovePlan { Button = "OK", How = "Hub couldn't find this game's uninstaller. Uninstall it in " + app + ": " + where + ".", Next = null };
        }
    }

    public partial class HubWindow
    {
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);

        class Going { public string Name, Next, Drive; public DateTime Until; }
        readonly Dictionary<string, Going> going = new Dictionary<string, Going>();   // copies whose uninstall was handed over
        DispatcherTimer goingTimer; bool goingLook;

        static string UninstallHow(Game c) { return Removal.Plan(c).How; }

        void Uninstall(Game c)
        {
            if (tracker.Now.ContainsKey(c.Id)) { HallowDialog.Info(this, Main(c).Name + " is running", "Close the game first, then remove it."); return; }
            var p = Removal.Plan(c);
            if (p.Target == null && !p.FromHub) { HallowDialog.Info(this, "Uninstall " + UninstallTitle(c), p.How); return; }
            if (!HallowDialog.Confirm(this, (p.FromHub && c.Source != "rom" ? "Remove " : "Uninstall ") + UninstallTitle(c) + "?", p.How + "\n\nYour playtime in Hub is kept.", p.Button, "Keep it", true)) return;
            var err = StartUninstall(c);
            if (err != null) HallowDialog.Info(this, "Couldn't start the uninstall", err);
        }

        // after you said yes (here, or in Big Picture): hand it over. Null when it opened, else what went wrong.
        string StartUninstall(Game c)
        {
            var main = Main(c); var p = Removal.Plan(c);
            if (p.FromHub)
            {
                bool mine = S.Custom.RemoveAll(x => x.Id == c.Id) > 0; if (mine) S.Save();
                if (!Snap.On) OpenFolder(c);
                if (mine && !Snap.On) Rescan();
                Status(mine ? main.Name + " is off your library - delete its folder yourself if you want the space back." : "Opened " + main.Name + "'s folder.");
                return null;
            }
            if (p.Target == null) { Status(p.How); return p.How; }
            try { AllowSetForegroundWindow(-1); } catch { }   // so the launcher's box can come in front of Hub
            var err = GameUpdates.Open(p.Target, p.Args);
            if (err != null) { var say = "Couldn't open " + c.SourceName + ": " + err; Status(say); return say; }
            going[c.Id] = new Going { Name = main.Name, Next = p.Next, Drive = c.Drive, Until = DateTime.Now.AddMinutes(15) };
            Status(main.Name + ": " + p.Next + " - it leaves this list by itself when it's gone.");
            RefreshStorage(); WatchGoing();
            return null;
        }

        string GoingNote(Game c) { Going w; return going.TryGetValue(c.Id, out w) && DateTime.Now < w.Until ? w.Next + " - Hub is watching for it" : null; }
        void RefreshStorage() { if (storagePanel != null && storagePanel.Visibility == Visibility.Visible) FillStorage(); }

        void WatchGoing()
        {
            if (Snap.On) return;
            if (goingTimer == null) { goingTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) }; goingTimer.Tick += (s, e) => LookGoing(); }
            goingTimer.Start();
        }
        void LookGoing()
        {
            bool late = false; foreach (var k in going.Where(x => DateTime.Now >= x.Value.Until).Select(x => x.Key).ToList()) { going.Remove(k); late = true; }
            if (late) RefreshStorage();
            if (going.Count == 0) { goingTimer.Stop(); return; }
            if (goingLook || rescanning) return; goingLook = true;
            var custom = S.Custom.ToList(); var emus = S.Emulators.ToList();
            new Thread(() =>
            {
                List<Game> found = null; try { found = Library.Scan(custom, emus); } catch { }
                Dispatcher.BeginInvoke(new Action(() => { goingLook = false; if (found != null && GoneFrom(found).Count > 0) Apply(found); }));
            }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start();
        }
        List<string> GoneFrom(List<Game> found)
        {
            var ids = new HashSet<string>(found.Concat(found.SelectMany(g => g.Alts)).Select(x => x.Id));
            return going.Keys.Where(k => !ids.Contains(k)).ToList();
        }
        // after every rescan, whatever started it: the games that are gone, and the Storage page when it's open
        void SettleStorage()
        {
            foreach (var id in GoneFrom(games))
            {
                var w = going[id]; going.Remove(id); string free = "";
                try { if (w.Drive != null) free = " - " + Size(new DriveInfo(w.Drive).AvailableFreeSpace) + " free on " + w.Drive; } catch { }
                Status(w.Name + " is uninstalled" + free + ".");
            }
            // a game found since the sizes were measured gets measured too
            lock (dirSizes) if (AllCopies().Any(c => c.SizeBytes <= 0 && !string.IsNullOrEmpty(c.InstallDir) && !dirSizes.ContainsKey(c.InstallDir.ToLowerInvariant()))) sized = false;
            RefreshStorage();
        }
    }
}
