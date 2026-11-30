// NPC Minds - T7.05 governance by setting: what a town council may decide depends on
// whether it is a free town, a vassal under a ruler, or a regional seat with a palace.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcGovernance
    {
        public const string Free = "free", Vassal = "vassal", Seat = "seat";

        /// <summary>Classify this town from palace presence and region size proxy.</summary>
        public static string Setting(TownState t, TownSim ts, List<NpcProfile> folk)
        {
            if (t == null)
                return Free;
            if (!string.IsNullOrEmpty(ts != null ? ts.Govern : null))
                return ts.Govern;
            bool palace = folk != null && folk.Exists(p => p != null &&
                (p.Occupation == "courtier" || (p.WorkPlace != null && p.WorkPlace.IndexOf("palace", System.StringComparison.OrdinalIgnoreCase) >= 0)));
            // Reason: regional capitals and palace towns answer to a ruler - the council advises, it does not tax freely.
            string region = t.Region ?? "";
            bool capitalish = region.Length > 0 && t.Town != null &&
                (t.Town.IndexOf(region, System.StringComparison.OrdinalIgnoreCase) >= 0 || palace);
            string s = capitalish || palace ? Seat : (folk != null && folk.Count < 25 ? Vassal : Free);
            if (ts != null)
            {
                ts.Govern = s;
                NpcSimStore.MarkDirty();
            }
            return s;
        }

        /// <summary>Motion kinds this council may pass under its setting.</summary>
        public static bool Allows(string setting, string motionKind)
        {
            string k = motionKind ?? "";
            if (setting == Seat)
            {
                // Seat: can fund watch, feast, permit, ransom; tax and big works need the ruler - blocked.
                return k == "guards" || k == "festival" || k == "permit" || k == "ransom" || k == "works";
            }
            if (setting == Vassal)
            {
                // Vassal: limited purse - watch and permits only; no new tax, no ransom from thin purse.
                return k == "guards" || k == "permit" || k == "festival";
            }
            // Free town: full local powers.
            return true;
        }

        public static string Describe(string setting)
        {
            if (setting == Seat)
                return "a seat of rule - the council advises and funds local needs, but does not set taxes alone";
            if (setting == Vassal)
                return "a vassal town - the council keeps the watch and permits, within the lord's leave";
            return "a free town - the elected council may tax, build and ransom as the purse allows";
        }

        /// <summary>Daily: stamp Govern and drop illegal open motions.</summary>
        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null)
                return;
            string s = Setting(t, ts, folk);
            if (ts.Motions == null)
                return;
            for (int i = ts.Motions.Count - 1; i >= 0; i--)
            {
                CouncilMotion m = ts.Motions[i];
                if (m == null || m.Status != "open")
                    continue;
                if (!Allows(s, m.Kind))
                {
                    m.Status = "failed";
                    NpcWorldStore.AddEvent(t, "The council of " + t.Town + " could not take up \"" + m.Text +
                                          "\" - " + Describe(s) + ".");
                    NpcHandover.Dbg("H239", "govern block", "{\"town\":" + NpcHandover.Q(t.Town) +
                        ",\"setting\":" + NpcHandover.Q(s) + ",\"kind\":" + NpcHandover.Q(m.Kind) + "}");
                }
            }
        }

        /// <summary>T7.05: free allows tax; seat blocks tax; vassal blocks ransom.</summary>
        public static string TestGovern(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null)
                return "no town";
            ts.Govern = "";
            string detected = Setting(t, ts, folk);
            ts.Govern = Free;
            bool freeTax = Allows(Free, "tax");
            bool seatTax = !Allows(Seat, "tax");
            bool vassalRansom = !Allows(Vassal, "ransom");
            bool seatGuards = Allows(Seat, "guards");
            // Force a blocked motion under seat rules.
            ts.Govern = Seat;
            if (ts.Motions == null)
                ts.Motions = new List<CouncilMotion>();
            var m = new CouncilMotion
            {
                Kind = "tax", Text = "Raise the tax (test)", Status = "open", Day = day, Cost = 0
            };
            ts.Motions.Add(m);
            Day(t, ts, folk, day);
            bool blocked = m.Status == "failed";
            ts.Govern = detected; // restore
            bool ok = freeTax && seatTax && vassalRansom && seatGuards && blocked;
            NpcHandover.Dbg("H239", "govern test", "{\"detected\":" + NpcHandover.Q(detected) +
                ",\"freeTax\":" + NpcHandover.B(freeTax) + ",\"seatBlocksTax\":" + NpcHandover.B(seatTax) +
                ",\"vassalBlocksRansom\":" + NpcHandover.B(vassalRansom) + ",\"blocked\":" + NpcHandover.B(blocked) +
                ",\"ok\":" + NpcHandover.B(ok) + "}");
            return "setting=" + detected + " freeTax=" + freeTax + " seatBlocksTax=" + seatTax +
                   " vassalBlocksRansom=" + vassalRansom + " blocked=" + blocked + " ok=" + ok;
        }
    }
}
