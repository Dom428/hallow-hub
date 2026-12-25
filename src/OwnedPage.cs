// v2.40: the games you own on Steam but haven't installed, in the library: the Not installed chip, greyed covers, a search that finds
// them too, and Install on their page (Steam downloads it). They're kept apart from the installed games (games), so playtime
// tracking, storage, updates, stats and the phone never see them.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace HallowHub
{
    public partial class HubWindow
    {
        List<Game> owned = new List<Game>();
        bool ownedWorking; DateTime ownedAskedAt = DateTime.MinValue;
        public List<string> installAsked = new List<string>();   // tests: what Install would have opened

        static string AppIdOf(Game g) { return g != null && g.Id.StartsWith("steam:") ? g.Id.Substring(6) : null; }

        // the owned-but-not-installed games, from Hub's copy of Steam's answer (nothing is asked here)
        void RebuildOwned()
        {
            owned = new List<Game>();
            if (!S.OwnedOn || !SteamKey.Have) return;
            var me = MySteamId(); if (me == null) return;
            var have = new HashSet<string>(AllCopies().Where(x => x.Source == "steam").Select(x => x.Id));
            foreach (var o in Owned.Of(me))
            {
                var id = "steam:" + o.AppId;
                if (have.Contains(id) || Library.NotAGameFor(o.AppId, o.Name)) continue;
                var g = new Game { Id = id, Name = o.Name, Source = "steam", InstallDir = "", Launch = "steam://install/" + o.AppId, NotInstalled = true,
                    SteamMinutes = o.Minutes, Steam2Weeks = o.TwoWeeks, LauncherLast = o.Last > 0 ? DateTimeOffset.FromUnixTimeSeconds(o.Last).LocalDateTime : (DateTime?)null };
                Owned.FillArt(g, o.AppId);
                g.OriginalName = g.Name; g.LauncherHero = g.Hero;
                var d = S.Games.ContainsKey(id) ? S.Games[id] : null;   // only read: S.For would add an entry for every game you own
                if (d != null)
                {
                    if (!string.IsNullOrEmpty(d.CustomName)) g.Name = d.CustomName;
                    if (!string.IsNullOrEmpty(d.CustomCover) && System.IO.File.Exists(d.CustomCover)) g.Cover = d.CustomCover;
                }
                owned.Add(g);
            }
            HubSettings.Transient = new HashSet<string>(owned.Select(x => x.Id));
        }
        Game OwnedById(string id) { return id == null ? null : owned.FirstOrDefault(x => x.Id == id); }

        // asks Steam for your games (when the key is saved, then every 12 hours) and fetches missing pictures a few at a time
        void OwnedWork(bool now)
        {
            if (ownedWorking || !S.OwnedOn) return;
            var key = SteamKey.Get(); if (key == null) return;
            if (!LiveCanAsk && !friendsSync) return;
            var me = MySteamId(); var t = DateTime.Now;
            bool doList = now || (Owned.Due(LiveNet.Now()) && (t - ownedAskedAt).TotalMinutes >= 10);
            var arts = new List<Tuple<string, string>>();
            if (!doList && !Gaming())
            {
                Action<Game, bool> want = (g, page) => { if (arts.Count >= 6) return; var a = Owned.NextArt(g, page); if (a != null && !arts.Any(x => x.Item1 == a.Item1 && x.Item2 == a.Item2)) arts.Add(a); };
                if (sel != null && sel.NotInstalled) want(sel, true);
                foreach (var g in (grid != null ? Visible() : new List<Game>()).Where(x => x.NotInstalled).Concat(owned).Take(owned.Count + 400)) { want(g, false); if (arts.Count >= 6) break; }
            }
            if (!doList && arts.Count == 0) return;
            ownedWorking = true; if (doList) ownedAskedAt = t;
            var got = new List<string>();
            Action work = () =>
            {
                if (doList) { Owned.Refresh(key, me); Owned.SaveNow(); return; }
                foreach (var a in arts) { if (Owned.FetchArt(a.Item1, a.Item2)) got.Add(a.Item1); if (!friendsSync) Thread.Sleep(200); }
            };
            Action done = () =>
            {
                ownedWorking = false;
                if (doList)
                {
                    RebuildOwned(); RebuildChips(); RebuildGrid();
                    if (sel != null && sel.NotInstalled) { sel = OwnedById(sel.Id) ?? games.FirstOrDefault(x => x.Id == sel.Id) ?? sel; ShowHero(); }
                    RebuildFriendsSettings();
                    Owned.TidyArt(new HashSet<string>(owned.Select(AppIdOf)));
                    return;
                }
                foreach (var id in got.Distinct())
                {
                    var g = OwnedById("steam:" + id); if (g == null) continue;
                    Owned.FillArt(g, id); g.LauncherHero = g.Hero; RefreshCard(g); if (IsSel(g)) ShowHero();
                }
            };
            if (friendsSync) { try { work(); } catch { } done(); return; }
            new Thread(() => { try { work(); } catch { } Dispatcher.BeginInvoke(done); }) { IsBackground = true }.Start();
        }

        // Install: Steam's own install dialog (it asks which drive); Hub finds the game once it's there
        void InstallOwned(Game g)
        {
            var id = AppIdOf(g); if (id == null || !LiveNet.IsAppId(id)) return;
            if (Snap.On) { installAsked.Add("steam://install/" + id); Status("Steam is opening the install for " + g.Name + "..."); return; }
            try { Process.Start(new ProcessStartInfo("steam://install/" + id) { UseShellExecute = true }); Status("Steam is opening the install for " + g.Name + " - it shows up with your other games once it's installed."); }
            catch { Status("Couldn't open Steam - is it installed?"); }
        }

        ContextMenu OwnedMenu(Game g)
        {
            var m = new ContextMenu();
            Func<string, string, Action, MenuItem> item = (text, icon, act) =>
            {
                var mi = new MenuItem { Header = text, Icon = Icons.Make(icon, 13, B("#ECE8F4")) }; mi.Click += (s, e) => act(); m.Items.Add(mi); return mi;
            };
            item("Install...", "download", () => InstallOwned(g));
            item(S.For(g.Id).Favorite ? "Remove from favorites" : "Add to favorites", "star", () => { var d = S.For(g.Id); d.Favorite = !d.Favorite; S.Save(); RefreshCard(g); if (g == sel) ShowHero(); });
            item("Steam store page", "arrow-up-right-from-square", () => OpenUrl("steam://store/" + AppIdOf(g)));
            m.Items.Add(LinksMenu(g));
            item(S.For(g.Id).Hidden ? "Unhide" : "Hide from the library", S.For(g.Id).Hidden ? "eye" : "eye-slash", () => ToggleHide(g));
            return m;
        }

        // a game you don't have installed: its cover greyed, a small download mark
        void MarkNotInstalled(Border card)
        {
            var inner = card.Child as Grid;
            if (inner != null)
            {
                if (inner.Children.Count > 0) inner.Children[0].Opacity = 0.42;
                inner.Children.Add(new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Background = new SolidColorBrush(Color.FromArgb(210, 0x16, 0x12, 0x1C)),
                    HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8, 8, 0, 0), Child = Icons.Make("download", 11, BD("#ECE8F4")),
                    ToolTip = "Not installed - Install hands it to Steam" });
            }
            else card.Opacity = 0.62;
            card.ToolTip = g0(card) + " - not installed";
        }
        static string g0(Border card) { var g = card.Tag as Game; return g == null ? "" : g.Name; }

        // the game page of a game you don't have installed: Install in place of Play, and nothing that needs it on the PC
        void ShowOwnedHero(Game g)
        {
            playBtn.Content = "Install"; playBtn.ToolTip = "Steam downloads and installs " + g.Name + " (it asks which drive)";
            var sp2 = new StackPanel { Orientation = Orientation.Horizontal };
            var ic = Icons.Make("download", 11, B("#CFC8DC")); ic.Margin = new Thickness(0, 0, 6, 0); sp2.Children.Add(ic);
            sp2.Children.Add(new TextBlock { Text = "Not installed", FontSize = 11.5, Foreground = B("#CFC8DC"), FontWeight = FontWeights.SemiBold });
            heroPills.Children.Insert(Math.Min(1, heroPills.Children.Count), new Border { Child = sp2, CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 3, 9, 4), Margin = new Thickness(0, 0, 6, 6),
                Background = new SolidColorBrush(HallowLook.Light ? Color.FromArgb(200, 0xFF, 0xFF, 0xFF) : Color.FromArgb(140, 0x16, 0x12, 0x1C)) });
            if (savesBtn != null) savesBtn.Visibility = Visibility.Collapsed;
        }
        void HideStartForOwned()
        {
            bool show = sel == null || !sel.NotInstalled;
            if (!show && startCard != null) startCard.Visibility = Visibility.Collapsed;
            var head = startChevron == null ? null : (startChevron.Parent as FrameworkElement) == null ? null : ((FrameworkElement)startChevron.Parent).Parent as FrameworkElement;
            if (head != null) head.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
