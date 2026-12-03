// NPC Minds - check for fixes.md item 4: the loss of a relative weighs on a person afterwards, and only on those
// it belongs to. Part of the "-npcnature" run, on the copy of the town (NpcChordSandbox): somebody with kin on
// record loses one of them through the death the game itself uses (NpcFamily.PassAway - the town hears of it, the
// family is told and mourns). The sorrow must then stand on the bereaved person's record with its own cause, be
// among what weighs on them in their prompt, change what they do with a harmless question when they are not of a
// talkative kind - and must not be given to a neighbour who was nothing to the dead.
using System.Collections.Generic;

namespace NpcMinds
{
    public static class NpcNatureLoss
    {
        const string What = "the loss of a relative";

        public static void Run(string region, string town)
        {
            List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
            TownState t = NpcWorldStore.Town(region, town);
            NpcProfile left = null, lost = null;
            bool telling = false;
            // Reason: first choice is somebody whose answer to a harmless question can show the loss (not talkative,
            // no grudge, nothing else already on their mind); otherwise anybody with living kin in town.
            for (int pass = 0; pass < 2 && left == null; pass++)
                foreach (NpcProfile p in folk)
                {
                    if (p == null || p.Status == "dead" || NpcLifeStage.IsChild(p) || NpcCompanion.Current == p)
                        continue;
                    if (pass == 0 && !Shows(p))
                        continue;
                    foreach (NpcProfile kin in NpcKinFacts.Kin(p, false))
                        if (kin != null && kin.Status != "dead" && NpcCompanion.Current != kin && (kin.Name == p.Spouse || NpcFamily.IsKin(p, kin)))
                        {
                            left = p;
                            lost = kin;
                            telling = pass == 0;
                            break;
                        }
                    if (left != null)
                        break;
                }
            if (left == null || t == null)
            {
                NpcTalkCheck.NotRun(What, t == null ? "the town has no record" : "nobody in this town has living kin on record");
                return;
            }
            // A neighbour who was nothing to the one who dies.
            NpcProfile other = folk.Find(o => o != null && o != left && o != lost && o.Status != "dead" && !NpcLifeStage.IsChild(o) && o.Name != lost.Spouse &&
                                              !NpcFamily.IsKin(o, lost) && !NpcClose.Sweet(o, lost) && !NpcClose.Friend(o, lost));
            string otherWas = other != null ? other.SadWhy ?? "" : "";
            int sadWas = left.Sadness;
            NpcStance.Stand before = NpcStance.Decide(left, NpcNatureCheck.AskPlain);

            NpcFamily.PassAway(lost, t, folk, "of a sickness nobody treated");

            string cause = lost.Name + " died";
            List<string> concerns = NpcStance.Concerns(left);
            string weighs = concerns.Find(c => c.Contains(cause)) ?? "";
            string prompt = NpcPrompt.Build(left, -1);
            NpcStance.Stand after = NpcStance.Decide(left, NpcNatureCheck.AskPlain);
            NpcTalkCheck.Say("--- a loss: " + lost.Name + " dies (of a sickness nobody treated); " + left.Name + " is their kin (sociability " + NpcSimStore.Life(left).Sociability +
                             "). Sadness " + sadWas + " -> " + left.Sadness + "; a harmless question before: " + before.Mode + ", after: " + after.Mode +
                             (after.Why.Length > 0 ? " because " + after.Why : ""));
            NpcTalkCheck.Check("the death of " + lost.Name + " is a sorrow on " + left.Name + "'s own record and stands among what weighs on them",
                               lost.Status == "dead" && left.SadWhy == cause && left.Sadness >= 50 && weighs.Length > 0 && prompt.Contains(weighs),
                               "cause on record: '" + left.SadWhy + "'; sadness " + left.Sadness + "; weighs on them: '" + weighs + "'; their prompt holds it: " + (weighs.Length > 0 && prompt.Contains(weighs)));
            if (telling)
                NpcTalkCheck.Check("after the loss " + left.Name + " takes a harmless question differently", after.Mode == NpcStance.Deflect && before.Mode != NpcStance.Deflect && after.Why.Contains(cause),
                                   before.Mode + " -> " + after.Mode + " (" + after.Why + ")");
            else
                NpcTalkCheck.NotRun("a harmless question after the loss", "everybody with kin here is talkative, holds a grudge or already has something on their mind (" +
                                    left.Name + ": " + before.Mode + " -> " + after.Mode + ")");
            if (other == null)
                NpcTalkCheck.NotRun("a neighbour who was nothing to the dead is not given the sorrow", "everybody here was kin or close to " + lost.Name);
            else
                NpcTalkCheck.Check(other.Name + ", who was nothing to " + lost.Name + ", is not given the sorrow", (other.SadWhy ?? "") == otherWas && !NpcStance.Concerns(other).Exists(c => c.Contains(cause)),
                                   "cause of sorrow on record before '" + otherWas + "', after '" + (other.SadWhy ?? "") + "'");
        }

        /// <summary>A harmless question is met plainly by this person today, and a weight on their mind would change that.
        /// Work and a grudge are judged first, so they would hide the sorrow.</summary>
        static bool Shows(NpcProfile p)
        {
            LifeState l = NpcSimStore.Life(p);
            NpcStance.Stand s = NpcStance.Decide(p, NpcNatureCheck.AskPlain);
            bool atWork = l.Activity == NpcRoutine.Work && !string.IsNullOrEmpty(l.Doing) && l.Patience < 50 && l.Sociability < 60;
            return l.Sociability < 55 && l.Energy > 20 && !atWork && s.Regard > NpcStance.Cold &&
                   (s.Mode == NpcStance.Plain || s.Mode == NpcStance.Curious || s.Mode == NpcStance.Help ||
                    (s.Mode == NpcStance.Curt && l.Sociability <= 35));
        }
    }
}
