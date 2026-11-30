// NPC Minds - offline / busy fallback replies (kept out of NpcBrain so that file stays under 500 lines).
using System;
using System.Collections.Generic;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcOffline
    {
        static readonly string[] Greetings = { "Well met.", "Aye? What do you want?", "Good day to you.", "Hm." };

        /// <summary>A real recent town happening, or empty (never invent a canned rumour).</summary>
        public static string RealRumor(NpcProfile p, System.Random rng)
        {
            TownState t = NpcWorldStore.Town(p.Region, p.Town);
            return t == null ? "" : NpcTownJournal.Rumour(t, rng);
        }

        public static NpcReply Reply(NpcProfile p, string kind, string error)
        {
            var rng = new System.Random(Environment.TickCount);
            var r = new NpcReply { Error = error ?? "" };
            switch (kind)
            {
                case NpcBrain.KindSelf:
                    r.Say = p.Bio;
                    break;
                case NpcBrain.KindWork:
                    // Reason: an offline reply is a fallback, not a decision - it never starts a quest, trade or joining.
                    r.Say = p.Disposition >= -10 ? "Perhaps I have work. Ask me again in a moment." : "I have nothing for the likes of you.";
                    break;
                case NpcBrain.KindRumor:
                    r.Rumor = RealRumor(p, rng);
                    r.Action = NpcMindsConfig.Settings.AllowRumors && r.Rumor.Length > 0 ? "rumor" : "none";
                    r.Say = r.Rumor.Length > 0 ? "Have you heard? " + NpcTownJournal.ToYou(r.Rumor) : "I have heard nothing worth repeating lately.";
                    break;
                case NpcBrain.KindReputation:
                    TownState t = NpcWorldStore.Town(p.Region, p.Town);
                    r.Say = "Folk here say you are " + NpcWorldStore.StandingWord(t.Standing) + ".";
                    break;
                case NpcBrain.KindTrade:
                    r.Say = p.Disposition >= -30 ? "My wares can wait a moment - ask me again shortly." : "I do not trade with your sort.";
                    break;
                case NpcBrain.KindJoin:
                    r.Say = "I cannot decide that right now. Ask me again in a moment.";
                    break;
                case NpcBrain.KindNews:
                    TownState nt = NpcWorldStore.Town(p.Region, p.Town);
                    List<string> ev = NpcWorldStore.Last(nt.Events, 1);
                    r.Say = ev.Count > 0 ? "Have you heard? " + ev[0] : "Nothing much happens here.";
                    break;
                case NpcBrain.KindGreet:
                    // Reason: offline greet must not call a known face a stranger (T4.14).
                    r.Say = NpcClever.KnowsPlayer(p)
                        ? "Ah, " + (GameManager.Instance.PlayerEntity != null ? GameManager.Instance.PlayerEntity.Name : "friend") + ". Good to see you."
                        : Greetings[rng.Next(Greetings.Length)];
                    break;
                case NpcBrain.KindVanilla:
                    r.Say = "";   // the caller keeps the vanilla answer
                    break;
                default:
                    r.Say = p.Disposition > 30 ? "You always have interesting things to say." : "I see. Is there something you need?";
                    break;
            }
            return r;
        }
    }
}
