// Hallow Hub v2.39 - checks for Steam friends, run by --snap into games-239-checks.txt ("ok" / "FAIL" per line, the count at the end),
// and the 2.39 pictures. Every Steam answer here is canned (LiveNet.Get and FriendsNet.GetBytes are stubs - nothing goes online), the key
// is a made-up one, the friends are made-up people with made-up SteamIDs, and the pictures are drawn here. Nothing real is read or used.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HallowHub
{
    public partial class HubWindow
    {
        const string FakeKey = "0123456789ABCDEF0123456789ABCDEF";
        const string Me = "76561197960265731";   // the test account (SteamAccounts.TestAccounts[0])
        static readonly string[] FakeNames = { "Pinecone", "Ember", "Juniper", "Moss", "Wren", "Sable", "Fern", "Quill", "Briar", "Cinder", "Hazel", "Rook" };
        static string FakeId(int i) { return (76561197960270000L + i).ToString(); }
        static string FakeAvatar(int i) { return "https://avatars.steamstatic.com/" + (i.ToString("x2") + new string('a', 38)) + "_medium.jpg"; }

        // a made-up friend, as Steam's GetPlayerSummaries shows them
        static string Player(int i, int state, string gameid, string game, string lobby, long lastoff, int vis)
        {
            var sb = new StringBuilder("{\"steamid\":\"" + FakeId(i) + "\",\"communityvisibilitystate\":" + vis + ",\"profilestate\":1,\"personaname\":\"" + FakeNames[i % FakeNames.Length] + "\",\"profileurl\":\"https://steamcommunity.com/profiles/" + FakeId(i) + "/\"");
            sb.Append(",\"avatarmedium\":\"" + FakeAvatar(i) + "\",\"personastate\":" + state + ",\"lastlogoff\":" + lastoff);
            if (gameid != null) sb.Append(",\"gameid\":\"" + gameid + "\",\"gameextrainfo\":\"" + game + "\"");
            if (lobby != null) sb.Append(",\"lobbysteamid\":\"" + lobby + "\"");
            return sb.Append("}").ToString();
        }
        static string Players(IEnumerable<string> p) { return "{\"response\":{\"players\":[" + string.Join(",", p) + "]}}"; }
        static string FriendList(int n) { return "{\"friendslist\":{\"friends\":[" + string.Join(",", Enumerable.Range(0, n).Select(i => "{\"steamid\":\"" + FakeId(i) + "\",\"relationship\":\"friend\",\"friend_since\":" + (1600000000 + i * 86400) + "}")) + "]}}"; }
        static string Recent(params object[] g)   // appid, name, 2 weeks, total ...
        {
            var l = new List<string>(); for (int i = 0; i + 3 < g.Length + 1; i += 4) l.Add("{\"appid\":" + g[i] + ",\"name\":\"" + g[i + 1] + "\",\"playtime_2weeks\":" + g[i + 2] + ",\"playtime_forever\":" + g[i + 3] + ",\"img_icon_url\":\"x\"}");
            return "{\"response\":{\"total_count\":" + l.Count + ",\"games\":[" + string.Join(",", l) + "]}}";
        }
        // a small JPEG: a soft colour with a lighter circle (made here, not anyone's picture)
        static byte[] MakeJpeg(string hex)
        {
            var dv = new DrawingVisual(); var c = (Color)ColorConverter.ConvertFromString(hex);
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(c), null, new Rect(0, 0, 64, 64));
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)), null, new Point(32, 26), 12, 12);
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)), null, new Point(32, 62), 22, 18);
            }
            var rtb = new RenderTargetBitmap(64, 64, 96, 96, PixelFormats.Pbgra32); rtb.Render(dv);
            var enc = new JpegBitmapEncoder { QualityLevel = 90 }; enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var m = new MemoryStream()) { enc.Save(m); return m.ToArray(); }
        }

        public string Checks239(string dir)
        {
            var lines = new List<string>(); int pass = 0, fail = 0;
            Action<bool, string> ok = (cond, name) => { if (cond) pass++; else fail++; lines.Add((cond ? "ok   " : "FAIL ") + name); };
            var keepGet = LiveNet.Get; var keepNow = LiveNet.Now; var keepBytes = FriendsNet.GetBytes; var keepFrozen = HubSettings.Frozen; var keepSel = sel;
            bool kOn = S.FriendsOn, kOpen = S.FriendsOfflineOpen; string kAl = S.FriendAlerts, kSort = S.Sort; var kStar = S.StarredFriends.ToList();
            var calls = new List<string>(); var clock = DateTime.Now; Func<string, HttpAnswer> answer = null;
            try
            {
                LiveNet.ResetForTests(); Friends.ResetForTests(); SteamKey.ResetForTests(); friendNotes.Clear();
                LiveNet.Now = () => clock;
                LiveNet.Get = url => { calls.Add(url); return answer == null ? new HttpAnswer() : answer(url); };
                FriendsNet.GetBytes = url => { calls.Add(url); return null; };
                friendsSync = true; mySteamIdForTests = () => Me; gamingOverride = () => false;
                Func<string, Game> G = n => games.First(x => x.Name == n);
                string ds = SteamAppId(G("Delta Shift")), sf = SteamAppId(G("Starfall Rangers")), lo = SteamAppId(G("Lethal Orbit"));

                // ---------------------------------------------------------------- 1. the key
                ok(SteamKey.Clean(FakeKey) == FakeKey && SteamKey.Clean(" " + FakeKey.ToLowerInvariant() + "\r\n") == FakeKey, "a key is 32 hex characters; spaces and line breaks around it go, lower case becomes upper");
                ok(SteamKey.Clean(FakeKey.Substring(1)) == null && SteamKey.Clean(FakeKey + "0") == null && SteamKey.Clean(FakeKey.Substring(1) + "G") == null && SteamKey.Clean("") == null && SteamKey.Clean(FakeKey.Substring(2) + "&x") == null,
                    "31 or 33 characters, a letter past F, nothing, or '&' in it: not a key (refused before anything is sent)");
                ok(SteamKey.Masked(FakeKey) == "•••• CDEF", "Hub only ever shows the last 4 characters: " + SteamKey.Masked(FakeKey));
                var listUrl = Friends.ListUrl(FakeKey, Me);
                ok(SteamKey.Redact(listUrl).Contains("key=hidden&") && !SteamKey.Redact(listUrl).Contains(FakeKey), "an address with the key is written down as key=hidden");
                // saved encrypted (in the test folder), read back, removed
                HubSettings.Frozen = false;
                var kf = Path.Combine(LiveNet.Dir, SteamKey.File); try { File.Delete(kf); } catch { }
                ok(SteamKey.Save(FakeKey) && File.Exists(kf), "Save key writes steam-key.bin in Hub's folder");
                var raw = File.ReadAllBytes(kf);
                ok(!Encoding.UTF8.GetString(raw).Contains("0123456789") && !Encoding.Unicode.GetString(raw).Contains("0123456789") && raw.Length > 100, "...encrypted for this Windows account (the key isn't in the file as text; " + raw.Length + " bytes)");
                SteamKey.ResetForTests();
                ok(SteamKey.Get() == FakeKey && SteamKey.Have, "...and read back after a restart");
                File.WriteAllBytes(kf, new byte[] { 1, 2, 3, 4 }); SteamKey.ResetForTests();
                ok(SteamKey.Get() == null, "a damaged file (or one from another PC / Windows account): no key, no crash");
                SteamKey.Save(FakeKey); SteamKey.Remove();
                ok(!File.Exists(kf) && !SteamKey.Have, "Remove deletes it from this PC");
                HubSettings.Frozen = keepFrozen;
                SteamKey.SetForTests(FakeKey); S.FriendsOn = true;
                var hubJson = new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(HubSettings)); string sj;
                using (var m = new MemoryStream()) { hubJson.WriteObject(m, S); sj = Encoding.UTF8.GetString(m.ToArray()); }
                ok(!sj.Contains(FakeKey) && sj.Contains("\"FriendsOn\":true"), "the key is never in hub.json (Hub's settings) - only the Friends switch is");

                // ---------------------------------------------------------------- 2. what's asked
                var urls = new[] { listUrl, Friends.SummariesUrl(FakeKey, new[] { FakeId(1), FakeId(2) }), Friends.RecentUrl(FakeKey, FakeId(1)) };
                ok(urls.All(u => u.StartsWith("https://api.steampowered.com/")), "every request goes to Steam's own API over HTTPS (" + urls.Length + " kinds)");
                ok(urls.All(u => u.IndexOf(Environment.UserName, StringComparison.OrdinalIgnoreCase) < 0 && u.IndexOf(Environment.MachineName, StringComparison.OrdinalIgnoreCase) < 0), "no Windows user or PC name in any - only the key and SteamIDs");
                ok(Friends.AvatarOk(FakeAvatar(1)) && !Friends.AvatarOk("http://avatars.steamstatic.com/" + new string('a', 40) + "_medium.jpg") && !Friends.AvatarOk("https://evil.example/" + new string('a', 40) + "_medium.jpg") && !Friends.AvatarOk("https://avatars.steamstatic.com/../x_medium.jpg"),
                    "pictures only from https://avatars.steamstatic.com/<hash>_medium.jpg - anything else in an answer is ignored");

                // ---------------------------------------------------------------- 3. reading Steam's answers
                var pl = Friends.ParseList("{\"friendslist\":{\"friends\":[{\"steamid\":\"" + FakeId(1) + "\",\"relationship\":\"friend\",\"friend_since\":1600000000},{\"steamid\":\"" + FakeId(1) + "\"},{\"steamid\":\"123\"},{\"steamid\":\"" + FakeId(2) + "\",\"friend_since\":0}]}}");
                ok(pl != null && pl.Count == 2 && pl[FakeId(1)] == 1600000000, "the friends list: SteamIDs and since when; a repeat and a bad id are dropped");
                ok(Friends.ParseList("<html>") == null && Friends.ParseList("{}") == null && Friends.ParseList("") == null, "an error page or an empty answer: no list (never an empty one by mistake)");
                var ps = Friends.ParseSummaries(Players(new[] { Player(1, 1, ds, "Delta Shift", "109775241234567890", 0, 3), Player(2, 0, null, null, null, 1700000000, 3), Player(3, 3, null, null, null, 0, 1),
                    "{\"steamid\":\"" + FakeId(4) + "\",\"personaname\":\"Odd\\u0007name\",\"personastate\":9,\"gameid\":\"12;x\",\"gameextrainfo\":\"X\",\"avatarmedium\":\"https://evil.example/a.jpg\",\"lobbysteamid\":\"abc\"}" }));
                Func<string, Friend> P = id => ps.First(x => x.Id == id);
                ok(ps.Count == 4 && P(FakeId(1)).Playing && P(FakeId(1)).GameId == ds && P(FakeId(1)).GameName == "Delta Shift" && P(FakeId(1)).Lobby == "109775241234567890", "playing: the game's app id, its name and the lobby (for Join)");
                ok(!P(FakeId(2)).Online && P(FakeId(2)).LastOff == 1700000000 && P(FakeId(3)).Away && !P(FakeId(3)).Public, "offline with when they were last on; away; a private profile");
                var odd = P(FakeId(4));
                ok(odd.Name == "Odd name" && odd.State == 0 && odd.GameId == "" && odd.Avatar == "" && odd.Lobby == "", "odd values are cleaned: control characters, an unknown state, a bad app id, a picture from elsewhere and a bad lobby id");
                bool hid; var pr = Friends.ParseRecent(Recent(lo, "Lethal Orbit", 30, 900, ds, "Delta Shift", 610, 7000), out hid);
                ok(pr != null && !hid && pr.Count == 2 && pr[0].AppId == ds && pr[0].Min2W == 610 && pr[1].MinTotal == 900, "the last two weeks: most played first, minutes in 2 weeks and in total");
                ok(Friends.ParseRecent("{\"response\":{}}", out hid).Count == 0 && hid, "{\"response\":{}} = their game details are private (said so, not 'nothing played')");
                ok(Friends.ParseRecent("{\"response\":{\"total_count\":0}}", out hid).Count == 0 && !hid, "total_count 0 = nothing in the last two weeks");

                // ---------------------------------------------------------------- 4. the friends list, and problems in words
                ok(Friends.RefreshList(FakeKey, "123") != null && calls.Count == 0, "no Steam account known: a message, and nothing is asked");
                answer = u => new HttpAnswer { Code = 401 };
                var p401 = Friends.RefreshList(FakeKey, Me);
                ok(p401 != null && p401.Contains("Friends List to Public") && calls.Count == 1 && Friends.Data.Problem == p401, "401 from Steam: says the key may be wrong or the friends list private, and where to change it");
                answer = u => new HttpAnswer();
                ok(Friends.RefreshList(FakeKey, Me).Contains("Couldn't reach Steam"), "offline: 'Couldn't reach Steam' - nothing invented");
                answer = u => u.Contains("GetFriendList") ? new HttpAnswer { Code = 200, Body = FriendList(250) } : new HttpAnswer();
                ok(Friends.RefreshList(FakeKey, Me) == null && Friends.All().Count == 250 && Friends.Data.Problem == "" && Friends.Data.SteamId == Me, "200: 250 friends kept, the problem cleared");
                ok(LiveNet.Asked.All(u => !u.Contains(FakeKey)) && LiveNet.Asked.Any(u => u.Contains("key=hidden")), "Hub's own list of requests never holds the key (" + LiveNet.Asked.Count + " requests, key=hidden)");

                // ---------------------------------------------------------------- 5. everyone's status, and who started a game
                Func<string, int, string, string, HttpAnswer> sumAns = null; var playing = new Dictionary<int, string[]>();
                answer = u =>
                {
                    if (!u.Contains("GetPlayerSummaries")) return new HttpAnswer();
                    var ids = u.Substring(u.IndexOf("steamids=") + 9).Split(',');
                    return new HttpAnswer { Code = 200, Body = Players(ids.Select(id => { int i = (int)(long.Parse(id) - 76561197960270000L); string[] g; return playing.TryGetValue(i, out g) ? Player(i, 1, g[0], g[1], g.Length > 2 ? g[2] : null, 0, 3) : Player(i, i % 5 == 0 ? 1 : 0, null, null, null, 1700000000 + i, 3); })) };
                };
                calls.Clear(); List<FriendStarted> st;
                playing[1] = new[] { ds, "Delta Shift" };
                ok(Friends.RefreshStatus(FakeKey, out st) == null && calls.Count == 3 && calls.All(u => u.Split(',').Length <= 100), "250 friends: 3 requests of at most 100 (" + calls.Count + ")");
                ok(st.Count == 0 && Friends.Of(FakeId(1)).Playing && Friends.Of(FakeId(1)).PlayingSince == "", "the first look is the starting point: nobody 'started' (Pinecone was already playing - for how long isn't known)");
                clock = clock.AddMinutes(1); playing[2] = new[] { sf, "Starfall Rangers", "109775241234567890" }; playing[1] = new[] { lo, "Lethal Orbit" };
                Friends.RefreshStatus(FakeKey, out st);
                ok(st.Count == 2 && st.Any(x => x.Id == FakeId(2) && x.GameName == "Starfall Rangers") && st.Any(x => x.Id == FakeId(1) && x.GameName == "Lethal Orbit"), "a minute later: Ember started Starfall Rangers, Pinecone switched to Lethal Orbit");
                ok(Friends.Of(FakeId(2)).PlayingSince == clock.ToString("o") && Friends.PlayingCount() == 2, "...and from now on Hub knows for how long");
                clock = clock.AddMinutes(1); Friends.RefreshStatus(FakeKey, out st);
                ok(st.Count == 0, "nothing new: no new note");
                answer = u => new HttpAnswer { Code = 429 }; clock = clock.AddMinutes(1);
                var p429 = Friends.RefreshStatus(FakeKey, out st);
                ok(p429 != null && Friends.PlayingCount() == 2 && Friends.Of(FakeId(2)).GameName == "Starfall Rangers", "429 Too Many Requests: the last known status stays");
                ok(Friends.RefreshStatus(FakeKey, out st).Contains("slow down") && LiveNet.BackedOffUntil("api.steampowered.com") != null, "...and Hub backs off Steam before asking again");
                LiveNet.ResetForTests();

                // ---------------------------------------------------------------- 6. the notes (held while you play, only what's still true)
                var notes = Friends.TakeStarted(x => true);
                ok(notes.Count == 2, "two notes waiting from before");
                // a fresh baseline with new starts
                Friends.ResetForTests(); answer = u => u.Contains("GetFriendList") ? new HttpAnswer { Code = 200, Body = FriendList(12) } : new HttpAnswer();
                Friends.RefreshList(FakeKey, Me); playing.Clear();
                answer = u =>
                {
                    if (!u.Contains("GetPlayerSummaries")) return u.Contains("GetFriendList") ? new HttpAnswer { Code = 200, Body = FriendList(12) } : new HttpAnswer();
                    var ids = u.Substring(u.IndexOf("steamids=") + 9).Split(',');
                    return new HttpAnswer { Code = 200, Body = Players(ids.Select(id => { int i = (int)(long.Parse(id) - 76561197960270000L); string[] g; return playing.TryGetValue(i, out g) ? Player(i, 1, g[0], g[1], g.Length > 2 ? g[2] : null, 0, 3) : Player(i, i % 3 == 0 ? 1 : i % 4 == 0 ? 3 : 0, null, null, null, 1700000000 + i * 3600, i == 7 ? 1 : 3); })) };
                };
                Friends.RefreshStatus(FakeKey, out st);
                clock = clock.AddMinutes(1); playing[1] = new[] { ds, "Delta Shift" }; playing[2] = new[] { ds, "Delta Shift", "109775241234567890" }; playing[5] = new[] { sf, "Starfall Rangers" };
                Friends.RefreshStatus(FakeKey, out st);
                S.FriendAlerts = "off"; friendNotes.Clear(); TellFriends();
                ok(friendNotes.Count == 0 && Friends.Waiting() == 0, "alerts off: no note, and nothing is kept for later");
                Friends.ResetForTests(); Friends.RefreshList(FakeKey, Me); playing.Clear(); Friends.RefreshStatus(FakeKey, out st);
                clock = clock.AddMinutes(1); playing[1] = new[] { ds, "Delta Shift" }; playing[2] = new[] { ds, "Delta Shift", "109775241234567890" }; playing[5] = new[] { sf, "Starfall Rangers" };
                Friends.RefreshStatus(FakeKey, out st);
                S.FriendAlerts = "all"; gamingOverride = () => true; TellFriends();
                ok(friendNotes.Count == 0 && Friends.Waiting() == 3, "while you play: no note - three wait");
                clock = clock.AddMinutes(5); playing.Remove(5); Friends.RefreshStatus(FakeKey, out st);
                gamingOverride = () => false; TellFriends();
                ok(friendNotes.Count == 1 && friendNotes[0] == "2 friends started playing | Ember: Delta Shift, Juniper: Delta Shift", "after your game: one note for those still playing (Sable stopped - dropped): " + (friendNotes.Count > 0 ? friendNotes[0] : "none"));
                friendNotes.Clear(); clock = clock.AddMinutes(1); playing[6] = new[] { lo, "Lethal Orbit" }; playing[8] = new[] { sf, "Starfall Rangers" };
                Friends.RefreshStatus(FakeKey, out st); S.FriendAlerts = "starred"; S.StarredFriends = new List<string> { FakeId(8) }; TellFriends();
                ok(friendNotes.Count == 1 && friendNotes[0] == "Briar is playing | Starfall Rangers", "Starred friends: only the starred one (" + (friendNotes.Count > 0 ? friendNotes[0] : "none") + ")");
                friendNotes.Clear(); clock = clock.AddMinutes(1); playing[9] = new[] { ds, "Delta Shift" }; S.FriendAlerts = "all"; Friends.RefreshStatus(FakeKey, out st);
                clock = clock.AddMinutes(31); Friends.RefreshStatus(FakeKey, out st); TellFriends();
                ok(friendNotes.Count == 0, "a note more than 30 minutes old (held through a long game) is dropped");

                // ---------------------------------------------------------------- 7. the last two weeks
                var next = Friends.NextRecent();
                ok(next != null && Friends.Of(next).Playing, "who's asked first: someone playing right now");
                answer = u => u.Contains("GetRecentlyPlayedGames") && u.Contains(FakeId(1)) ? new HttpAnswer { Code = 200, Body = Recent(ds, "Delta Shift", 610, 7000, lo, "Lethal Orbit", 30, 900) }
                    : u.Contains("GetRecentlyPlayedGames") && u.Contains(FakeId(2)) ? new HttpAnswer { Code = 200, Body = Recent(ds, "Delta Shift", 95, 400) }
                    : u.Contains("GetRecentlyPlayedGames") && u.Contains(FakeId(3)) ? new HttpAnswer { Code = 200, Body = "{\"response\":{}}" }
                    : u.Contains("GetRecentlyPlayedGames") ? new HttpAnswer { Code = 200, Body = Recent(sf, "Starfall Rangers", 45, 45) } : new HttpAnswer();
                Friends.RefreshRecent(FakeKey, FakeId(1)); Friends.RefreshRecent(FakeKey, FakeId(2)); Friends.RefreshRecent(FakeKey, FakeId(3));
                ok(Friends.Of(FakeId(1)).Recent.Count == 2 && Friends.Of(FakeId(3)).RecentPrivate, "kept per friend (and 'private' for one who hides game details)");
                var pr2 = Friends.PlayedRecently(ds);
                ok(pr2.Count == 2 && pr2[0].Item1.Id == FakeId(1) && pr2[0].Item2.Min2W == 610, "Delta Shift's page: 2 friends played it lately, most first");
                ok(Friends.PlayingNow(ds).Count == 3 && Friends.PlayingNow("0").Count == 0, "...and 3 play it right now");
                ok(!Friends.All().Where(f => f.Id == FakeId(1) || f.Id == FakeId(2) || f.Id == FakeId(3)).Select(f => f.Id).Contains(Friends.NextRecent()), "a friend asked in the last 6 hours isn't asked again");
                ok(Friends.NextRecent() != FakeId(7), "a private profile is never asked about");

                // ---------------------------------------------------------------- 8. pictures
                calls.Clear(); var png = new byte[] { 0x89, 0x50, 0x4E, 0x47, 1, 2, 3, 4 };
                FriendsNet.GetBytes = u => { calls.Add(u); return png; };
                HubSettings.Frozen = false;
                ok(!Friends.FetchAvatar(Friends.Of(FakeId(1))) && !File.Exists(Friends.AvatarFile(Friends.Of(FakeId(1)))), "a picture that isn't a JPEG isn't kept");
                FriendsNet.GetBytes = u => { calls.Add(u); return MakeJpeg("#7A5AF0"); };
                ok(Friends.FetchAvatar(Friends.Of(FakeId(1))) && File.Exists(Friends.AvatarFile(Friends.Of(FakeId(1)))) && calls.All(Friends.AvatarOk), "a JPEG from Steam's picture server is kept in Hub's folder");
                calls.Clear(); Friends.FetchAvatar(Friends.Of(FakeId(1)));
                ok(calls.Count == 0, "...and isn't downloaded again");
                HubSettings.Frozen = keepFrozen;

                // ---------------------------------------------------------------- 9. the page, the tab, the card, the sort
                S.FriendsOn = false; UpdateFriendsButton();
                ok(friendsBtn.Visibility == Visibility.Collapsed, "Friends off (the default): no Friends tab");
                S.FriendsOn = true; UpdateFriendsButton();
                ok(friendsBtn.Visibility == Visibility.Visible && (string)friendsBtn.Content == "FRIENDS · " + Friends.PlayingCount(), "on: the tab shows how many are playing - \"" + friendsBtn.Content + "\"");
                S.FriendsOfflineOpen = true; OpenFriends(); var texts = Texts(friendsBody);
                ok(friendsPanel.Visibility == Visibility.Visible && texts.Contains("PLAYING  " + Friends.PlayingCount()) && texts.Any(t => t.StartsWith("ONLINE  ")) && texts.Any(t => t.StartsWith("OFFLINE  ")), "the page: Playing, Online and Offline groups");
                ok(texts.Any(t => t.StartsWith("Playing Delta Shift")) && texts.Any(t => t.StartsWith("Last online ")), "a friend's line: what they play, or when they were last online");
                friendsSearch.Text = "briar"; texts = Texts(friendsBody);
                ok(texts.Contains("Briar") && !texts.Contains("Pinecone"), "Find a friend filters by name");
                friendsSearch.Text = "Starfall"; texts = Texts(friendsBody);
                ok(texts.Contains("Briar") && !texts.Contains("Wren"), "...or by the game they're playing");
                friendsSearch.Text = "";
                friendOpen = FakeId(1); FillFriends(); texts = Texts(friendsBody);
                ok(texts.Contains("LAST 2 WEEKS") && texts.Contains("10 h in 2 weeks · 117 h total") && texts.Contains("In your library"), "a friend opened: their last two weeks, with 'In your library'");
                friendOpen = FakeId(3); FillFriends(); texts = Texts(friendsBody);
                ok(texts.Contains("Their game details are private on Steam."), "...and 'private' said plainly");
                friendOpen = null; FillFriends();
                Back(); ok(friendsPanel.Visibility == Visibility.Collapsed, "Esc / Back closes the page");
                OpenFriends(); statsBtn.IsChecked = true;
                ok(friendsPanel.Visibility == Visibility.Collapsed, "opening another tab closes it"); statsBtn.IsChecked = false;
                Select(G("Delta Shift")); texts = Texts(friendsCard);
                ok(friendsCard.Visibility == Visibility.Visible && texts.Contains("FRIENDS") && texts.Contains("3") && texts.Contains("  friends playing now") && texts.Contains("PLAYED IN THE LAST 2 WEEKS") == false, "Delta Shift's page: 3 friends playing now (the 2 who played lately are playing now, so they're listed once)");
                Select(G("Moonlit Market"));
                ok(friendsCard.Visibility == Visibility.Collapsed, "a game not on Steam: no Friends card");
                Select(G("Lethal Orbit")); texts = Texts(friendsCard);
                ok(texts.Contains("PLAYED IN THE LAST 2 WEEKS") && texts.Contains("Ember") && texts.Contains("Fern"), "Lethal Orbit: Ember played it lately, and Fern is playing it now");
                S.Sort = "friends"; RebuildGrid(); var order = Visible().Where(x => !S.For(x.Id).Pinned).Select(x => x.Name).ToList();
                ok(order.IndexOf("Delta Shift") == 0, "sort Friends playing: Delta Shift first after pinned games (3 friends playing it) - " + string.Join(", ", order.Take(3)));
                ok(sortBox.Items.Cast<ComboBoxItem>().Any(i => (string)i.Tag == "friends" && (string)i.Content == "Friends playing"), "the sort list has Friends playing");
                SteamKey.SetForTests(null); UpdateFriendsButton(); OpenFriends(); texts = Texts(friendsBody);
                ok(texts.Contains("See what your Steam friends are playing") && texts.Contains("Open Steam's key page"), "no key yet: the page shows the three steps and the key box");
                Select(G("Delta Shift")); ok(friendsCard.Visibility == Visibility.Collapsed, "...and game pages show no Friends card");
                SteamKey.SetForTests(FakeKey); friendsPanel.Visibility = Visibility.Collapsed;
                // the work loop: nothing asked while Friends is off; the right step when on
                calls.Clear(); S.FriendsOn = false; friendsStatusAt = DateTime.MinValue; FriendsWork(true);
                ok(calls.Count == 0, "Friends off: Hub never asks Steam");
                S.FriendsOn = true; friendsListAt = DateTime.Now; friendsStatusAt = DateTime.MinValue; friendsRecentAt = DateTime.Now; FriendsWork(false);
                ok(calls.Count(u => u.Contains("GetPlayerSummaries")) == 1 && calls.All(u => !u.Contains("GetFriendList")), "every minute: one status request for 12 friends (the list only every 30 minutes)");
                calls.Clear(); gamingOverride = () => true; friendsStatusAt = DateTime.Now.AddSeconds(-90); friendsRecentAt = DateTime.MinValue; FriendsWork(false);
                ok(calls.Count == 0, "while you play: every 3 minutes, and no last-two-weeks lookups");
                gamingOverride = () => false;
            }
            catch (Exception ex) { ok(false, "crashed: " + ex); }
            finally
            {
                LiveNet.Get = keepGet; LiveNet.Now = keepNow; FriendsNet.GetBytes = keepBytes; HubSettings.Frozen = keepFrozen;
                friendsSync = false; mySteamIdForTests = null; gamingOverride = null;
                S.FriendsOn = kOn; S.FriendAlerts = kAl; S.StarredFriends = kStar; S.FriendsOfflineOpen = kOpen; S.Sort = kSort;
                if (friendsPanel != null) friendsPanel.Visibility = Visibility.Collapsed; friendOpen = null;
                UpdateFriendsButton(); RebuildGrid(); if (keepSel != null) Select(games.FirstOrDefault(x => x.Id == keepSel.Id) ?? keepSel);
            }
            lines.Add(""); lines.Add(pass + " passed, " + fail + " failed");
            return string.Join("\r\n", lines);
        }
        static List<string> Texts(DependencyObject root)
        {
            var r = new List<string>(); if (root == null) return r;
            if (root is FrameworkElement) ((FrameworkElement)root).UpdateLayout();
            Action<object> walk = null;
            walk = o =>
            {
                var tb = o as TextBlock; if (tb != null && !string.IsNullOrEmpty(tb.Text)) r.Add(tb.Text);
                var cc = o as ContentControl; if (cc != null && cc.Content is string) r.Add((string)cc.Content);
                var d = o as DependencyObject; if (d == null) return;
                foreach (var c in LogicalTreeHelper.GetChildren(d)) walk(c);
            };
            walk(root); return r;
        }

        // ---- the 2.39 pictures: the Friends tab (one opened), its first-time setup, a game's page with its Friends card, Settings > Friends
        void SnapAll239(string dir)
        {
            var tag = HallowLook.Light ? "light" : "dark";
            var keepGet = LiveNet.Get; var keepNow = LiveNet.Now; var keepBytes = FriendsNet.GetBytes; var keepFrozen = HubSettings.Frozen; var keepSel = sel;
            bool kOn = S.FriendsOn, kOpen = S.FriendsOfflineOpen; string kAl = S.FriendAlerts; var kStar = S.StarredFriends.ToList();
            try
            {
                ShowLibrary(); statusUntil = DateTime.MinValue; statusNote = null; UpdateStatus();
                LiveNet.ResetForTests(); Friends.ResetForTests(); var now = DateTime.Now; LiveNet.Now = () => now;
                friendsSync = true; mySteamIdForTests = () => Me; gamingOverride = () => false; SteamKey.SetForTests(FakeKey); S.FriendsOn = true;
                Func<string, Game> G = n => games.First(x => x.Name == n);
                string ds = SteamAppId(G("Delta Shift")), sf = SteamAppId(G("Starfall Rangers")), lo = SteamAppId(G("Lethal Orbit"));
                var play = new Dictionary<int, string[]> { { 1, new[] { ds, "Delta Shift" } }, { 2, new[] { ds, "Delta Shift", "109775241234567890" } }, { 4, new[] { sf, "Starfall Rangers" } }, { 9, new[] { "570", "Dota 2" } } };
                Func<int, int> state = i => i == 3 || i == 6 ? 1 : i == 8 ? 3 : i == 5 ? 6 : 0;
                LiveNet.Get = u =>
                {
                    if (u.Contains("GetFriendList")) return new HttpAnswer { Code = 200, Body = FriendList(12) };
                    if (u.Contains("GetPlayerSummaries"))
                    {
                        var ids = u.Substring(u.IndexOf("steamids=") + 9).Split(',');
                        return new HttpAnswer { Code = 200, Body = Players(ids.Select(id => { int i = (int)(long.Parse(id) - 76561197960270000L); string[] g; return play.TryGetValue(i, out g) ? Player(i, 1, g[0], g[1], g.Length > 2 ? g[2] : null, 0, 3) : Player(i, state(i), null, null, null, (long)(DateTime.UtcNow.AddHours(-(i * 7)) - new DateTime(1970, 1, 1)).TotalSeconds, i == 11 ? 1 : 3); })) };
                    }
                    if (u.Contains("GetRecentlyPlayedGames") && u.Contains(FakeId(1))) return new HttpAnswer { Code = 200, Body = Recent(ds, "Delta Shift", 610, 7000, lo, "Lethal Orbit", 135, 900, "570", "Dota 2", 60, 12000) };
                    if (u.Contains("GetRecentlyPlayedGames") && u.Contains(FakeId(3))) return new HttpAnswer { Code = 200, Body = Recent(lo, "Lethal Orbit", 240, 2400) };
                    if (u.Contains("GetRecentlyPlayedGames") && u.Contains(FakeId(6))) return new HttpAnswer { Code = 200, Body = Recent(ds, "Delta Shift", 95, 400) };
                    if (u.Contains("GetRecentlyPlayedGames")) return new HttpAnswer { Code = 200, Body = Recent(sf, "Starfall Rangers", 45, 45) };
                    return new HttpAnswer();
                };
                var hues = new[] { "#7A5AF0", "#F07820", "#3FA7D6", "#6ED28C", "#E0607E", "#C9A227", "#4BB3A6", "#A06CD5" };
                FriendsNet.GetBytes = u => { int i = Convert.ToInt32(u.Substring(u.LastIndexOf('/') + 1, 2), 16); return MakeJpeg(hues[i % hues.Length]); };
                HubSettings.Frozen = false;
                List<FriendStarted> st; Friends.RefreshList(FakeKey, Me); Friends.RefreshStatus(FakeKey, out st);
                now = now.AddMinutes(1); play[3] = new[] { lo, "Lethal Orbit" }; Friends.RefreshStatus(FakeKey, out st);   // Juniper starts: "for 42 min" below
                foreach (var i in new[] { 1, 3, 6, 2, 4 }) Friends.RefreshRecent(FakeKey, FakeId(i));
                foreach (var f in Friends.All()) Friends.FetchAvatar(f);
                now = now.AddMinutes(42);
                S.StarredFriends = new List<string> { FakeId(2) };
                UpdateFriendsButton(); S.FriendsOfflineOpen = true;
                OpenFriends(); Snap.Save(this, Path.Combine(dir, "friends-239-" + tag + ".png"), 1180, 1250);
                Snap.Save(this, Path.Combine(dir, "friends-239-narrow-" + tag + ".png"), 960, 1250);
                friendOpen = FakeId(1); FillFriends(); Snap.Save(this, Path.Combine(dir, "friends-open-239-" + tag + ".png"), 1180, 900);
                friendOpen = null; S.FriendsOfflineOpen = false;
                SteamKey.SetForTests(null); UpdateFriendsButton(); FillFriends(); Snap.Save(this, Path.Combine(dir, "friends-setup-239-" + tag + ".png"), 1180, 780);
                SteamKey.SetForTests(FakeKey); UpdateFriendsButton(); friendsPanel.Visibility = Visibility.Collapsed;
                Select(G("Delta Shift")); Snap.Save(this, Path.Combine(dir, "game-friends-239-" + tag + ".png"), 1180, 1900); Snap.Save(this, Path.Combine(dir, "game-friends-239-narrow-" + tag + ".png"), 960, 2300);
                Select(G("Lethal Orbit")); Snap.Save(this, Path.Combine(dir, "game-friends-lethal-239-" + tag + ".png"), 1180, 1900);
                var outer = (Grid)Content; outer.Children.Remove(settingsPanel); settingsPanel = BuildSettings(); outer.Children.Add(settingsPanel);
                gearBtn.IsChecked = true; Snap.Save(this, Path.Combine(dir, "settings-239-measure.png"), 1180, 780); GoToSection("Friends");
                Snap.Save(this, Path.Combine(dir, "settings-friends-239-" + tag + ".png"), 1180, 780);
                SteamKey.SetForTests(null); RebuildFriendsSettings(); GoToSection("Friends"); Snap.Save(this, Path.Combine(dir, "settings-friends-nokey-239-" + tag + ".png"), 1180, 900);
                try { File.Delete(Path.Combine(dir, "settings-239-measure.png")); } catch { }
                gearBtn.IsChecked = false;
            }
            catch (Exception ex) { File.WriteAllText(Path.Combine(dir, "snap239.err.txt"), ex.ToString()); }
            finally
            {
                LiveNet.Get = keepGet; LiveNet.Now = keepNow; FriendsNet.GetBytes = keepBytes; HubSettings.Frozen = keepFrozen;
                friendsSync = false; mySteamIdForTests = null; gamingOverride = null; SteamKey.ResetForTests();
                S.FriendsOn = kOn; S.FriendAlerts = kAl; S.StarredFriends = kStar; S.FriendsOfflineOpen = kOpen; friendOpen = null;
                Friends.ResetForTests(); LiveNet.ResetForTests();
                if (friendsPanel != null) friendsPanel.Visibility = Visibility.Collapsed;
                UpdateFriendsButton(); RebuildGrid(); if (keepSel != null) Select(games.FirstOrDefault(x => x.Id == keepSel.Id) ?? keepSel);
            }
        }
    }
}
