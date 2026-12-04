// NPC Minds - the watch's book of evidence (Living World: Investigations).
// Every report and every witness in our own court is written into the region's book of evidence. The book keeps
// what it has on a person for two months, so someone the watch already has a file on starts the next case with
// more against them. When the court finds them guilty the case is closed in the book as exposed, and the
// sentence follows how the courts of that region look on the deed.
using System.Collections.Generic;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcEvidence
    {
        const int KeepDays = 60, ReportWeight = 30, WitnessWeight = 60;

        /// <summary>A case was opened in our court: write it and its witnesses into the book. Returns what the book adds to the case.</summary>
        public static int Reported(TownState t, CourtCase c, List<NpcProfile> witnesses)
        {
            if (t == null || c == null)
                return 0;
            // Reason: what the book already held on this person, before this case, is what counts as a past.
            int before = LivingInvestigations.Confidence(c.AccusedName);
            string what = c.Charge + " by " + c.AccusedName + " in " + t.Town;
            LivingInvestigations.Record(c.AccusedName, t.Region, t.Town, "report", what, ReportWeight, c.AccuserName + "|case" + c.Id, KeepDays);
            if (witnesses != null)
                foreach (NpcProfile w in witnesses)
                    if (w != null && w.Name != c.AccusedName)
                        LivingInvestigations.Record(c.AccusedName, t.Region, t.Town, "witness", what + ", seen by " + w.Name, WitnessWeight, w.Key + "|case" + c.Id, KeepDays);
            int add = before / 4;
            if (add > 0)
                NpcWorldStore.Record(t, "The watch already had a file on " + c.AccusedName + "; it was laid beside the new charge of " + c.Charge + ".");
            // #region agent log
            NpcHandover.Dbg("H310", "evidence booked", "{\"who\":" + NpcHandover.Q(c.AccusedName) + ",\"before\":" + before + ",\"now\":" + LivingInvestigations.Confidence(c.AccusedName) + "}");
            // #endregion
            return add;
        }

        /// <summary>Which of the region's ethics a charge falls under: 0 assault, 1 killing, 4 theft, 7 treason; -1 none.</summary>
        public static int EthicOf(string charge)
        {
            string c = (charge ?? "").ToLowerInvariant();
            if (c.Contains("murder") || c.Contains("kill")) return 1;
            if (c.Contains("treason")) return 7;
            if (c.Contains("assault") || c.Contains("brawl")) return 0;
            if (c.Contains("theft") || c.Contains("housebreaking") || c.Contains("burgl") || c.Contains("fraud")) return 4;
            return -1;
        }

        /// <summary>The court found them guilty: the sentence in percent of the usual one, by the region's view of the deed; the book is closed as exposed.</summary>
        public static int Guilty(TownState t, CourtCase c)
        {
            if (t == null || c == null)
                return 100;
            LivingInvestigations.Expose(c.AccusedName);
            string word;
            int response = LivingInvestigations.Ethic(t.Region, EthicOf(c.Charge), out word);
            // Reason: 5 and below is a reprimand or less; 6 the ordinary serious matter; 7 and above exile or death.
            int percent = response < 0 || response == 6 ? 100 : (response <= 5 ? 50 : 200);
            if (percent != 100)
                NpcWorldStore.Record(t, "The court of " + t.Region + " holds " + c.Charge + " to be " + (percent > 100 ? "among the gravest wrongs" : "a lesser wrong") + "; " + c.AccusedName + "'s sentence was " + (percent > 100 ? "doubled" : "halved") + ".");
            // #region agent log
            NpcHandover.Dbg("H310", "sentence weight", "{\"who\":" + NpcHandover.Q(c.AccusedName) + ",\"response\":" + response + ",\"word\":" + NpcHandover.Q(word) + ",\"percent\":" + percent + "}");
            // #endregion
            return percent;
        }

        /// <summary>The picture test. Nothing is changed.</summary>
        public static string Test(string region, string town)
        {
            TownSim ts = NpcSimStore.Town(region, town);
            string theft, kill, assault;
            int t = LivingInvestigations.Ethic(region, 4, out theft), k = LivingInvestigations.Ethic(region, 1, out kill), a = LivingInvestigations.Ethic(region, 0, out assault);
            string files = "";
            if (ts != null && ts.Cases != null)
                foreach (CourtCase c in ts.Cases)
                    if (c != null && LivingInvestigations.Confidence(c.AccusedName) > 0)
                        files += (files.Length > 0 ? "; " : "") + c.AccusedName + " " + LivingInvestigations.Knowledge(c.AccusedName) + " " + LivingInvestigations.Confidence(c.AccusedName);
            return "ok=" + (t >= 0 && k >= 0) + " book " + LivingInvestigations.Status() + " | courts of " + region + ": theft " + theft + " (" + t + "), killing " + kill + " (" + k + "), assault " + assault + " (" + a + ")" +
                   " | court cases here: " + (ts != null && ts.Cases != null ? ts.Cases.Count : 0) + " | in the book: " + (files.Length > 0 ? files : "nobody of this town");
        }
    }
}