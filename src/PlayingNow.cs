// Hallow Hub v2.47 - what's drawn as "Playing" always follows what's really running. A rescan in the middle of a game swaps every Game
// object, so a game that starts or stops is looked up in the library by its id again, and the whole library view (covers, continue
// playing, the game list, the game's page, Big Picture, the tray) is drawn again. After every look at the running processes the drawn
// state is compared with the real one, so nothing can stay "Playing" once the game is closed.
using System;
using System.Linq;

namespace HallowHub
{
    public partial class HubWindow
    {
        string drawnPlaying = "";
        Action bigRefresh;   // Big Picture, while it's open

        bool IsSel(Game g) { return g != null && sel != null && g.Id == sel.Id; }
        // the game as the library has it now (the tracker may still hold the one from before a rescan)
        Game Current(Game g) { return Main(AllCopies().FirstOrDefault(c => c.Id == g.Id) ?? g); }
        string PlayingKey() { return string.Join("|", tracker.Now.Keys.OrderBy(x => x, StringComparer.Ordinal)); }

        void DrawPlaying()
        {
            drawnPlaying = PlayingKey();
            RebuildGrid(); ShowHero(); UpdateTrayMenu();
            if (big != null && bigRefresh != null) bigRefresh();
        }

        void PollGames()
        {
            try { tracker.Poll(AllCopies().ToList()); } catch { }
            // whatever went wrong while a game started or stopped: the view still catches up here
            if (PlayingKey() != drawnPlaying) try { DrawPlaying(); UpdateStatus(); } catch { }
        }
    }
}
