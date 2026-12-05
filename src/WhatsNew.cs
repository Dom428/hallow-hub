// Hallow Hub - "What's new": shown once after an update, with the versions you skipped.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace HallowHub
{
    public static class WhatsNew
    {
        // Newest first. One or two short lines per version.
        public static readonly Tuple<string, string[]>[] Notes = {
            Tuple.Create("2.38.1", new[] { "Player counts for your phone: Hallow Hub for Android's widget shows your favourite or most-played game's players over the last 24 hours (with Hallow Remote 1.31.2). Hub keeps a day of its own checks for that, and still sends only app ids to Steam" }),
            Tuple.Create("2.37.1", new[] { "Questions and notes (uninstall a game, install an update, import a library, bring settings back, update after you close a game) now open in Hub's own dialog instead of a plain Windows box - with buttons that say what they do, the safe choice ready for Enter and Esc to step back" }),
            Tuple.Create("2.37", new[] { "The family checkup watches off-PC backups of Hallow Keys 2.26 and Hallow Financials 1.4: when your only copy outside this PC is OneDrive, when a backup is overdue or has failed for a week - with Open to go straight to its backup settings",
                "The Keys and Financials cards show their off-PC backup, and the Hallow apps page has a small Backups summary (Keys, Financials and Hallow Vault's family backup)" }),
            Tuple.Create("2.36", new[] { "Captures on each game's page (its Steam screenshots and Hallow Clips clips); Up next - a queue you drag to reorder, offered when you beat a game; your month and year in games on Stats, with a picture to share",
                "Healthy play reminders (off unless you turn them on); Library cleanup on Storage finds broken installs and big games you haven't played in 6 months; Big Picture shows achievements, Up next and your week" }),
            Tuple.Create("2.35", new[] { "itch.io, Amazon Games and Rockstar games show up by themselves; a game's logo over its banner, and Background and logo... to pick its page's background (or your own picture)",
                "Ctrl / Shift click (or Ctrl+A) to change many games at once, with Undo; Back up saves hands a game to Hallow Vault; Share my library makes a picture of your covers; Compact rows in Settings > Look" }),
            Tuple.Create("2.34", new[] { "Steam achievements on each game's page (read from Steam's own files on this PC), a Close to 100% filter, and how long to beat next to your playtime - your own times, or howlongtobeat.com lookups if you turn them on in Settings",
                "Playtime by day on each game's page, Your week in games on Stats, and Xbox / Store games with their real names, playtime, size and Uninstall through Windows Settings" }),
            Tuple.Create("2.33", new[] { "Steam updates say what's really happening - \"Update waiting - Steam hasn't started it\", \"Update stopped at 51%\", \"Needs update - nothing to download; open it in Steam\" - and why Steam may be holding them, with the Steam setting to change. Steam still decides when it downloads",
                "Microsoft Store and Xbox app games get covers from their own tiles; Settings has a calmer layout with sections - every setting is still there" }),
            Tuple.Create("2.32.1", new[] { "More > Steam account opens again: your Steam accounts, with a check mark on the one signed in. Pick one from... and a game's Links open their lists too", "The Overlay card's switch on a game's page reads on one line instead of a thin column of words" }),
            Tuple.Create("2.32", new[] { "Update games from Hub: a game with an update waiting has Update on its page, its cover's UPDATE badge and its right-click menu, and the Needs update filter has Update all. Hub hands it to the game's own launcher and says what will happen - for Steam it opens Steam's Downloads, where Steam updates it (Steam has no link that starts an update itself). Never while you play: it offers \"after you close <game>\" instead, and it never starts a game or touches its files", "While Steam updates, the game's page shows the progress and how much is downloaded (\"Updating 42% · 1.3 of 3.0 GB\"); a paused update says so, and the badge goes by itself when it's done. Games from other stores get Check for updates in Epic Games / Battle.net / EA app / Ubisoft Connect / GOG Galaxy / Microsoft Store in their menu - Hub can only see Steam's updates waiting" }),
            Tuple.Create("2.31", new[] { "The Hallow apps page reads more from Hallow Updates: \"Restart Windows to finish 2 updates\", \"Updating while you're away\" and, in the tooltip, whether it starts with Windows and updates while idle - next to the update count, Updating after your game closes, agreements needed and Check now", "Hallow Clock's card counts the next timer down from when it really ends and names the next alarm's time (\"Next alarm tomorrow 07:00\"), shows paused timers and \"Time's up\", and offers +5 min on a running timer (Clock 1.2) - numbers only, never a label", "The family checkup knows Hallow Updates 1.3 has its own Start with Windows switch (Settings > Tray) and points there" }),
            Tuple.Create("2.30", new[] { "Hallow Photos joins the Hallow apps page (Everyday): how many photos and videos are backed up and how much space they take, \"Backing up 12 of 340\" while a phone sends, the last backup and whether the NAS copy is up to date - with Scan library and Copy to NAS", "Counts and states only - never a file name, a folder, a phone's name, a place or the NAS path. It has a fixed place in the Hallow icon, starts in the tray, and launch checklists never close it" }),
            Tuple.Create("2.29.2", new[] { "Update prompts show the full version number (e.g. v1.4.1)" }),
            Tuple.Create("2.29.1", new[] { "Cleaner wording: Hallow's own names on everyday screens; the parts that power it are listed under Settings > About" }),
            Tuple.Create("2.29", new[] { "The quick launcher (click the tray icon) matches the new look: your last game big with one Play button, your other recent games as quiet rows with their last-played time and playtime, and it follows light and dark mode" }),
            Tuple.Create("2.28", new[] { "A cleaner, calmer look: page tabs along the top (Library, Hallow apps, Stats, Storage, Sales) with search, Add game, More and Settings on the right - Big Picture, Surprise me, Storage, emulators, your Steam account and Refresh are in the More menu", "A game list on the left - Favorites, Recently played, your collections and All games, with a filter box; playing and updating games show a dot. It folds away on small windows (the list button brings it back)", "The selected game's art fades into the page with one big Play, its playtime and a few quiet buttons (the rest under More); When this game starts and Your PC right now open below it. Cleaner covers, a Continue playing shelf, slim scroll bars, and a bottom bar for updates and today's playtime" }),
            Tuple.Create("2.27", new[] { "Five new family members on the Family page: Hallow Doctor and Hallow Updates (Protect) - blue screens and what they have in common, app updates waiting - with Crashes and Check now; Hallow Switch, Hallow Clock and Hallow Fonts (Everyday) - its hotkey and who has Alt+Tab, running timers and the next alarm, font families and duplicates - with Switch windows, 5-min timer / Dismiss and Duplicates", "Counts and states only - never a driver, an app name, a window title, a timer label or a font name. Launch checklists never close Doctor, Updates, Clock or Fonts; Doctor and Fonts are windowed (no Start with Windows nags), Updates, Switch and Clock start in the tray" }),
            Tuple.Create("2.26", new[] { "Four new family members on the Family page: Hallow Net (Play) - ping, packet loss, download speed and the last check's answer (your Wi-Fi, your internet or the game), with Diagnose; Hallow Paint, Hallow Notes and Hallow Uninstall (Everyday) - pictures / tabs open and how many aren't saved, apps installed and orphans found, with New image / New tab / Orphans, Open and Settings", "Numbers and counts only - never an IP address, a Wi-Fi name, an app name, a file name or your text. Launch checklists never close any of the four; Paint, Notes and Uninstall are windowed (no Start with Windows nags), Net starts in the tray" }),
            Tuple.Create("2.25", new[] { "Hallow Files joins the Family page (Everyday): tabs and windows open, a copy or move running and whether it opens your folders - with New window, Downloads and Settings", "Counts only - never a file name or a folder. It has a fixed place in the Hallow icon; Hub reopens its window (with your tabs) after an update, never asks you to start it with Windows, and launch checklists never close it mid-copy" }),
            Tuple.Create("2.24", new[] { "Hallow Find joins the Family page (Everyday): how many files and folders it has indexed, how far an indexing run has got, and \"paused for a game\" - with Search (opens its search bar) and Rebuild index", "Counts and states only - never a file name, a folder or what you searched for. It has a fixed place in the Hallow icon, and Start a Hallow app starts it in the tray" }),
            Tuple.Create("2.23", new[] { "Two new family members on the Family page (Everyday): Hallow Capture - captures today, the clipboard history's size and whether it's paused, with Capture a region, Clipboard history and Pause / Resume history - and Hallow Display - the game profile in use and whether these monitors have a saved window layout, with Put windows back, Night mode and Stop game profile", "Counts and states only - never what you copied, a file name or a window title. Both have a fixed place in the Hallow icon, and Start a Hallow app starts them in the tray" }),
            Tuple.Create("2.21", new[] { "Family checkup: Family page > Run checkup looks at the whole family - updates (handed to Hallow Setup), the apps you usually run, settings stuck in Claude's sandbox (Bring settings back: backed up first, newer files only), Hallow VPN's credentials, Keys' vault, Gear, notifications, backups, Ransomware protection blocks and Start with Windows", "Each line is OK, look at this or a problem, with a one-click fix where it's safe or the steps; a quiet weekly checkup (never during a game) leaves one note when something needs a look" }),
            Tuple.Create("2.20", new[] { "The Family page catches up: Hallow VPN offers Connect / Disconnect only when Windows won't ask and says why otherwise (the fast tunnel, or \"Windows login needed\"), and Connect fastest no longer changes the server you picked in Hallow VPN", "Hallow Tasks' live numbers, busy apps and \"Not responding\" (with a button to its Processes); Hallow Email says which account needs attention and why; Hallow Home shows Demo mode", "A Hallow Gear card: the lowest batteries, \"last known - 12 min ago\", \"waiting for its battery report\" and Refresh; Hallow Mixer's \"Spotify ad muted\" and ads muted today" }),
            Tuple.Create("2.19", new[] { "Keep the family running after updates: when a Hallow app that was running is updated, Hub starts it again in the tray and tells you once (\"Updated and restarted: Hallow Gear 1.3.1\") - held while you play. An app you closed yourself stays closed; Hallow Browser only gets a note", "Settings > Restart family apps after updates (on), with a chip per app to leave one out; the Family page has Start the apps I usually run", "Percentages are written without a space everywhere Hub shows them (45%, with no space before the % sign) - also in the menus and notes other Hallow apps hand to the Hallow icon" }),
            Tuple.Create("2.18", new[] { "Switch Steam accounts: the new Steam button (next to Wishlist) and the Hallow icon list the accounts Steam remembers on this PC - pick one and Hub closes Steam, signs you in as that account and opens Steam again", "Your Steam hours and last played follow the account you switch to, and so do sale alerts if they were set to the old account", "Sign in with another account opens Steam's own sign-in. Hub never sees or types a password, and won't switch while a game is running" }),
            Tuple.Create("2.17", new[] { "The whole family: the new Family button (next to Stats) shows every Hallow app - installed, running or not installed, its version and a live line (VPN connected, torrents downloading, unread mail, Shield blocked today...), counts and states only", "Quick actions on the cards - Connect fastest / Disconnect (Hallow VPN, IKEv2), Pause all / Resume all (Hallow Torrents), Open and Settings - and Install hands off to Hallow Setup", "The newer apps sit in the Hallow icon in a fixed order, and the ones you have but aren't running are under Start a Hallow app" }),
            Tuple.Create("2.16", new[] { "Light mode readability fixes: green and amber text, the accent as text and lilac labels are darker so they read on every light panel; a filled accent that would be hard to read (like violet) gets a deeper shade with white text", "Windows that are already open (game settings, emulators, What's new) switch light / dark and accent straight away" }),
            Tuple.Create("2.15", new[] { "Light and dark mode: Hub follows the Hallow family's Light / Dark / Same as Windows choice in Hallow Toolkit, live - or pick your own in Settings > Look (Follow Hallow, Light, Dark)" }),
            Tuple.Create("2.14", new[] { "A power plan while you play: Game settings > Power plan while it runs - for one game or all games, back to your own plan when the game closes", "More of the family under each game: Hallow Guard's score and weekly change, Hallow Shield's blocked count, and your PCs in Hallow Assist with Connect" }),
            Tuple.Create("2.13", new[] { "Hallow Guard and Hallow Assist get their own submenus in the Hallow icon (and hide their own tray icons) - every app shows its icon there now", "Hallow Guard's safety score sits next to CPU / RAM / GPU (click it to open Guard); Settings shows Guard's last scan and whether Assist is in a session" }),
            Tuple.Create("2.12", new[] { "Surprise me, your way: right-click the dice for From my backlog (Ctrl+Shift+R), a favorite, or one you haven't played in a month", "Links on every game: Steam pages, PCGamingWiki, HowLongToBeat and your own", "Close apps when a game starts (opened again after) - the When this game starts card lists everything that happens", "Stats: Your library - play status split, backlog, finished games and your ratings" }),
            Tuple.Create("2.11", new[] { "Hallow Keys (the new password manager) gets its own submenu in the Hallow icon - Lock now, Generate password, Open, Exit" }),
            Tuple.Create("2.10", new[] { "Play status (Playing, Beaten, Completed, On hold, Abandoned, Plan to play) and your own stars under Play - as filters and sorts", "Search finds genres, developers, notes and collections too - and genre:, dev:, status:, col:, note:, store: narrow it down" }),
            Tuple.Create("2.9", new[] { "Emulators and ROMs: Settings > Emulators... - add an emulator, its ROM folder and file types, and every ROM becomes a game", "ROMs get playtime, collections, notes, favourites and Big Picture like any other game (covers from a covers / boxart folder)" }),
            Tuple.Create("2.8", new[] { "About (the i button next to Play): description, genres, features, developer, release date and screenshots for Steam games", "Filters: by genre and feature (co-op, controller support...) - click a genre in About to see the others" }),
            Tuple.Create("2.7", new[] { "Settings > Back up library / Import library: your collections, notes, pins, names and pictures, settings and playtime in one zip for another PC", "Opt-in sale alerts for your public Steam wishlist - on sale, or below a price you set (the cart button)" }),
            Tuple.Create("2.6", new[] { "News and patch notes for Steam games: the newspaper button next to Play (Read more opens your browser)", "Stats: hours per week and per month, with your top games for each" }),
            Tuple.Create("2.5", new[] { "Uses the Hallow accent colour you pick in Hallow Toolkit (Settings > Use the Hallow accent); game glows keep their own colours", "If Hub ever closes unexpectedly, it keeps a crash report on this PC and tells you once - nothing is sent anywhere" }),
            Tuple.Create("2.4", new[] { "One Hallow icon: Hub's tray icon hosts the whole Hallow family - right-click it for each app's menu (Open, its actions, Exit), or Start the ones that aren't running", "The other Hallow apps hide their own tray icons while it's on (Settings > One Hallow icon)" }),
            Tuple.Create("2.3", new[] { "Filters (next to the sort): store, size, last played and playtime, all together; hide games with the eye button - the Hidden filter brings them back", "Big Picture: your collections as filters (LB / RB), and Storage with the controller (Menu)" }),
            Tuple.Create("2.2", new[] { "Hallow family on every game page: Saves (Hallow Vault), Clips (Hallow Clips) and Overlay on/off (Hallow Overlay) - only for the apps you have", "Break reminders and the daily limit show on Hallow Overlay when it's running" }),
            Tuple.Create("2.1", new[] { "Games in two stores (like Overwatch) start the copy you actually play, using Steam's and Battle.net's own last-played", "A copy you haven't used for a month is offered as a clean-up (uninstall through its launcher, which asks first)" }),
            Tuple.Create("2.0", new[] { "Big Picture (TV button, F11, or View on a controller): full screen, made for the couch", "Click the tray icon for a quick launcher with your recent games (double-click opens Hub)" }),
            Tuple.Create("1.9", new[] { "Your PC right now: CPU, free RAM, GPU temperature and free space, next to Play", "Start your recent games from your phone (Hallow Toolkit 5.3 dashboard)" }),
            Tuple.Create("1.8", new[] { "Weekly recap on Mondays and play streaks; Stats > Export to a spreadsheet", "Opt-in: post to Discord when you start a game (Settings, uses Hallow Toolkit's Discord link)" }),
            Tuple.Create("1.7", new[] { "Cover size (Small / Medium / Large) and a list view", "Notes per game, pin games to the top, and a slowly moving banner" }),
            Tuple.Create("1.6", new[] { "Game settings: apps that open with a game (Discord, OBS...) and close after, and a daily limit", "Settings: break reminder; Stats: your recent sessions" }),
            Tuple.Create("1.5", new[] { "Finds EA app, Ubisoft Connect, GOG, Riot and Xbox games too", "Game settings > Look: your own name, cover and banner for any game" }),
            Tuple.Create("1.4", new[] { "Storage page (drive icon): what each drive holds and what you could free up", "Uninstall through the game's own launcher; Biggest first; Needs update and Not played lately filters" }),
            Tuple.Create("1.3", new[] { "Updates itself from GitHub (asks first) - and this window", "New installs, uninstalls and finished Steam updates show up by themselves", "Steam download progress on the card (Updating 42%)", "Right-click a game > Create desktop shortcut - starts it through Hub with your preset and session" }),
            Tuple.Create("1.2", new[] { "Game settings: launch options, run as admin, collections", "Surprise me (dice), keyboard shortcuts and Xbox controller" }),
            Tuple.Create("1.1", new[] { "Overwatch is one card (Play on Steam / Battle.net)", "Your Steam hours, update badges, Continue playing, Stats" }),
        };

        static int Cmp(string a, string b) { Version x, y; return Version.TryParse(a, out x) && Version.TryParse(b, out y) ? x.CompareTo(y) : string.CompareOrdinal(a, b); }

        // The versions newer than `seen` (at most 6). Empty for a fresh install or no update.
        public static List<Tuple<string, string[]>> Since(string seen)
        {
            if (string.IsNullOrEmpty(seen)) return new List<Tuple<string, string[]>>();
            return Notes.Where(n => Cmp(n.Item1, seen) > 0 && Cmp(n.Item1, Program.Version) <= 0).Take(6).ToList();
        }
    }

    public class WhatsNewWindow : Window
    {
        static SolidColorBrush B(string hex) { return HallowLook.Brush(hex); }   // v2.16: remembers its palette colour (live restyle)
        public WhatsNewWindow(List<Tuple<string, string[]>> items)
        {
            Title = "What's new in Hallow Hub"; Width = 560; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize; HallowLook.Dress(this);
            Background = (Brush)FindResource("Bg"); Foreground = (Brush)FindResource("Text");
            FontFamily = new FontFamily("Segoe UI"); FontSize = 12.5; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            var sp = new StackPanel { Margin = new Thickness(26, 20, 26, 20) };
            sp.Children.Add(new TextBlock { Text = "What's new in Hallow Hub " + Program.Version, FontSize = 20, FontWeight = FontWeights.Bold, Foreground = B("#F07820"), Margin = new Thickness(0, 0, 0, 12) });
            foreach (var v in items)
            {
                sp.Children.Add(new TextBlock { Text = v.Item1, FontWeight = FontWeights.Bold, Foreground = B("#A98BE0"), Margin = new Thickness(0, 6, 0, 3) });
                foreach (var line in v.Item2)
                {
                    var d = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
                    var dot = new TextBlock { Text = "\u2022", Foreground = B("#F07820"), Width = 16, FontWeight = FontWeights.Bold }; DockPanel.SetDock(dot, Dock.Left);
                    d.Children.Add(dot); d.Children.Add(new TextBlock { Text = line, TextWrapping = TextWrapping.Wrap });
                    sp.Children.Add(d);
                }
            }
            var foot = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
            var all = new Button { Content = "All release notes", Style = (Style)FindResource("Btn"), Margin = new Thickness(0, 0, 8, 0) };
            all.Click += (s, e) => { try { Process.Start(new ProcessStartInfo("https://github.com/Dom428/hallow-hub/releases") { UseShellExecute = true }); } catch { } };
            var ok = new Button { Content = "Got it", Style = (Style)FindResource("Accent"), MinWidth = 90 };
            ok.Click += (s, e) => Close();
            foot.Children.Add(all); foot.Children.Add(ok); sp.Children.Add(foot);
            Content = sp;
        }
    }
}
