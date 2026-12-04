// NPC Minds - nerve (Living World: Actor AI).
// The pack gives a brain to the actors other packs place; nobody is placed here, so that brain has nobody to
// drive. What is taken from it is its rule for standing or running: it is not a fixed "brave or not", it is a
// sum of how timid and careful the person is, how unwell, how frightened they already are, and whether they
// remember being in danger. Above the pack's own mark (58) even a brave person runs.
using System.Collections.Generic;
using System.Text;

namespace NpcMinds
{
    public static class NpcNerve
    {
        public const int Breaks = 58;

        static readonly string[] Danger = { "threatened to kill me", "threatened my life", "attacked me", "robbed me", "ran and hid" };

        /// <summary>The pack's sum. Every part is 0..100 except the two yes/no parts.</summary>
        public static int Pressure(int courage, int caution, int fear, bool ill, bool remembers)
        {
            float sum = (100 - courage) * 0.85f + caution * 0.35f + fear * 0.25f;
            // Reason: the pack counts lost health up to 70; a sick person here is about a third down.
            if (ill)
                sum += 25f;
            if (remembers)
                sum += caution * 0.10f;
            return (int)(sum + 0.5f);
        }

        /// <summary>How hard this person is pressed to run, as things stand with them now.</summary>
        public static int Pressure(NpcProfile p)
        {
            if (p == null)
                return 100;
            LifeState l = NpcSimStore.Life(p);
            int courage = l != null && l.Courage >= 0 ? l.Courage : 50;
            // Reason: a guard or a smith is brave by trade even where their courage was never counted.
            if (NpcThreats.IsBrave(p) && courage < 60)
                courage = 60;
            return Pressure(courage, l != null ? l.Caution : 50, p.Fear, NpcContagion.IsIll(p), Remembers(p));
        }

        /// <summary>True when this person would stand and fight now, not run.</summary>
        public static bool Holds(NpcProfile p)
        {
            return Pressure(p) <= Breaks;
        }

        static bool Remembers(NpcProfile p)
        {
            if (p.Memories == null)
                return false;
            foreach (string m in p.Memories)
            {
                if (m == null)
                    continue;
                foreach (string word in Danger)
                    if (m.IndexOf(word, System.StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
            }
            return false;
        }

        /// <summary>Prompt: a brave person who is shaken knows it, so their words match what they would do.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            if (p == null || NpcLifeStage.IsChild(p) || !NpcThreats.IsBrave(p) || Holds(p))
                return;
            sb.Append("Your nerve is not what it usually is right now (").Append(Why(p))
              .Append("). If someone threatened your life at this moment you would get away and call for help, not fight.\n");
        }

        static string Why(NpcProfile p)
        {
            string why = "";
            if (p.Fear >= 30)
                why = "you are frightened";
            if (NpcContagion.IsIll(p))
                why += (why.Length > 0 ? ", " : "") + "you are unwell";
            if (Remembers(p))
                why += (why.Length > 0 ? ", " : "") + "you remember being in danger";
            return why.Length > 0 ? why : "you are a careful person";
        }

        /// <summary>Test: how the town's brave stand now, and one of them asked again as if badly frightened. Nothing is kept.</summary>
        public static string Test(string region, string town)
        {
            List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
            if (folk == null || folk.Count == 0)
                return "ok=False no people";
            int brave = 0, hold = 0;
            string sample = "";
            bool turned = false;
            foreach (NpcProfile p in folk)
            {
                if (p == null || NpcPlayerCouncil.IsPlayerKey(p.Key) || NpcLifeStage.IsChild(p) || !NpcThreats.IsBrave(p))
                    continue;
                brave++;
                if (!Holds(p))
                    continue;
                hold++;
                if (turned || p.Protected)
                    continue;
                // The same person, asked what they would do, calm and then badly frightened. The fear is put back at once.
                int was = p.Fear, calm = Pressure(p);
                string first = NpcThreats.ForcedReaction(p, "");
                p.Fear = 100;
                int shaken = Pressure(p);
                string second = NpcThreats.ForcedReaction(p, "");
                StringBuilder sb = new StringBuilder();
                Describe(sb, p);
                p.Fear = was;
                if (first != second)
                {
                    turned = true;
                    sample = p.Name + " (" + p.Occupation + "): calm pressure " + calm + " -> " + first + "; frightened pressure " + shaken + " -> " + second + "; told: " + sb.ToString().Trim();
                }
            }
            return "ok=" + (brave > 0 && turned) + " brave=" + brave + " would stand now=" + hold + " would run now=" + (brave - hold) + " | " + sample;
        }
    }
}
