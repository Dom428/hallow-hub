// Hallow Hub v2.35 - "Back up saves" on a game's page (next to Links, and in its More menu): hands the game to Hallow Vault through
// the family pipe with the same command the Saves card's Back up now uses ("backup <name>", the name Vault knows the game by). It is
// greyed, with the reason, when Vault isn't installed or running, doesn't know the game, has backups off for it or is busy.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace HallowHub
{
    public partial class HubWindow
    {
        Button savesBtn;
        // tests: (app, line, ok text, fail text) - recorded instead of sent
        public Action<string, string, string, string> sendFamily;

        // why Back up saves can't be used for this game right now (null = it can), and the name Hallow Vault knows the game by
        string SavesBlock(Game g, out string name)
        {
            name = g == null ? null : g.OriginalName ?? g.Name;
            if (g == null) return "Pick a game first.";
            if (!Family.Installed("Vault")) return "Hallow Vault isn't installed - it backs up game saves. Get it from Hallow Setup.";
            if (!Family.Running("Vault")) return "Hallow Vault isn't running - start it, then try again.";
            var vault = Family.Status("Vault");
            if (vault == null) return "Hallow Vault is starting up - try again in a moment.";
            var vg = Match(Family.List(vault, "games"), g);
            if (vg == null) return "Hallow Vault doesn't know " + g.Name + " yet - add it in Hallow Vault first.";
            name = Family.Str(vg, "name") ?? name;
            if (Family.Bool(vg, "off")) return "Backups are off for " + g.Name + " in Hallow Vault.";
            if (Family.Bool(vault, "busy")) return "Hallow Vault is busy backing up - try again in a moment.";
            return null;
        }
        // the reason, short enough for a menu line
        static string SavesShort(string why)
        {
            return why.Contains("isn't installed") ? "Hallow Vault isn't installed" : why.Contains("isn't running") ? "Hallow Vault isn't running" : why.Contains("starting up") ? "Hallow Vault is starting" :
                why.Contains("doesn't know") ? "Vault doesn't know this game" : why.Contains("are off") ? "off in Hallow Vault" : why.Contains("busy") ? "Vault is busy" : "not now";
        }
        void ShowSavesButton(Game g)
        {
            if (savesBtn == null) return;
            savesBtn.Visibility = g == null ? Visibility.Collapsed : Visibility.Visible;
            if (g == null) return;
            string name; var why = SavesBlock(g, out name);
            savesBtn.IsEnabled = why == null;
            savesBtn.ToolTip = why == null ? "Back up saves: Hallow Vault backs up " + name + " now" : "Back up saves - " + why;
        }
        void BackUpSaves(Game g)
        {
            string name; var why = SavesBlock(g, out name);
            if (why != null) { Status(why); ShowSavesButton(sel); return; }
            if (savesBtn != null && g == sel) savesBtn.IsEnabled = false;   // until Vault answers (the page is drawn again then)
            (sendFamily ?? FamilySend)("Vault", "backup " + name, "Hallow Vault is backing up " + name + "'s saves...", "Hallow Vault couldn't back up " + name);
        }
    }
}
