// NPC Minds - OT-A4: what a person may truthfully say about a relative's whereabouts (known info only, never
// invent precise street positions they have not observed).
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcWhereabouts
    {
        /// <summary>OT-A4: add grounded kin whereabouts lines to the talk prompt (never invent street coords).</summary>
        public static void AppendKinFacts(StringBuilder sb, NpcProfile speaker)
        {
            if (sb == null || speaker == null)
                return;
            int whereN = 0;
            foreach (NpcProfile o in NpcProfileStore.AllInTown(speaker.Region, speaker.Town))
            {
                if (o == null || o.Key == speaker.Key || !NpcFamily.IsKin(speaker, o))
                    continue;
                string line = About(speaker, o);
                if (string.IsNullOrEmpty(line))
                    continue;
                if (whereN == 0)
                    sb.Append("What you know of your kin's whereabouts (say only this; if unsure say you do not know):\n");
                sb.Append("- ").Append(line).Append('\n');
                if (++whereN >= 4)
                    break;
            }
        }

        /// <summary>Answer about `who` from `speaker`'s knowledge. Empty if speaker has no grounded claim.</summary>
        public static string About(NpcProfile speaker, NpcProfile who)
        {
            if (speaker == null || who == null || speaker.Key == who.Key)
                return "";
            // Reason: F-where-close — RelationTo first friend/sweet missed later close rows.
            if (!NpcFamily.IsKin(speaker, who) && speaker.HomeKey != who.HomeKey &&
                !NpcClose.SoftBond(speaker, who) && !NpcClose.SoftBond(who, speaker) &&
                speaker.Spouse != who.Name && who.Spouse != speaker.Name)
                return "";
            if (who.Status == "dead")
                return who.Name + " is dead.";
            if (who.Status == "jailed")
                return who.Name + " is in jail.";
            if (who.Status == "exiled")
                return who.Name + " was driven out of town.";
            if (who.Status == "away" || who.Status == "travelling")
            {
                if (!string.IsNullOrEmpty(who.AwayPlace))
                    return who.Name + " said they would go to " + who.AwayPlace + ".";
                return "I have not seen " + who.Name + " since they left town.";
            }
            LifeState life = NpcSimStore.Life(who);
            string act = life != null ? (life.Activity ?? "") : "";
            string doing = life != null ? (life.Doing ?? "") : "";
            // Reason: same roof - speaker can say "home" if both share HomeKey and subject is in home activity.
            if (speaker.HomeKey != 0 && speaker.HomeKey == who.HomeKey && (act == "home" || act == "asleep" || act == "eating"))
                return who.Name + " is at home.";
            if (act == "work" || (!string.IsNullOrEmpty(who.WorkName) && doing.IndexOf("work") >= 0))
            {
                if (!string.IsNullOrEmpty(who.WorkName))
                    return who.Name + " should be at " + who.WorkName + ".";
                return who.Name + " went to work.";
            }
            if (act == "tavern")
                return who.Name + " said they would visit the tavern.";
            if (act == "temple")
                return who.Name + " said they would visit the temple.";
            if (act == "market" || doing.IndexOf("market") >= 0)
                return who.Name + " said they would go to the market.";
            if (!string.IsNullOrEmpty(doing))
                return who.Name + " was " + doing + " last I knew.";
            return "I do not know where " + who.Name + " is right now.";
        }

        /// <summary>Chord check: kin line is non-empty and never claims a street stall coordinate.</summary>
        public static string Test(TownSim ts)
        {
            string result = "where ok=False";
            if (ts == null)
                result = "where ok=False";
            else
            {
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ts.Region, ts.Town);
                if (folk == null || folk.Count < 2)
                    result = "where ok=False folk";
                else
                {
                    result = "where ok=False noSpouse";
                    foreach (NpcProfile a in folk)
                    {
                        if (a == null || string.IsNullOrEmpty(a.Spouse))
                            continue;
                        NpcProfile b = folk.Find(x => x != null && x.Name == a.Spouse);
                        if (b == null)
                            continue;
                        string line = About(a, b);
                        bool ok = !string.IsNullOrEmpty(line) && line.IndexOf("stall #") < 0 &&
                                  line.IndexOf("behind the") < 0;
                        result = "where line=" + line + " ok=" + ok;
                        break;
                    }
                }
            }
            // Reason: chord HUD is easy to miss; file lets us verify OT-A4 without asking the player.
            try
            {
                string dir = Application.persistentDataPath + "/NpcMinds";
                if (!System.IO.Directory.Exists(dir))
                    System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(dir + "/where_test.txt", result);
            }
            catch { }
            return result;
        }
    }
}
