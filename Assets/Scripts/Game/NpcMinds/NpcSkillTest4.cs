// NPC Minds - the skill book's checks, fourth part (D21): learning by talking - a conversation is practice at
// speech, a skill passes on in talk as "told", a better hand passes on a tip, a practised talker is believed more
// readily, and the player can teach a person. Run inside NpcChordSandbox; the one real talk with the AI is made
// before it, by the launcher.
using System;
using System.Collections.Generic;
using System.Text;
using FullSerializer;
using UnityEngine;

namespace NpcMinds
{
    public static partial class NpcSkillTest
    {
        public const string TeachLine = "Listen, I will teach you how to keep bees: set a straw hive facing the morning sun, smoke it at dusk " +
                                        "before you open it, and take only the outer combs so the bees keep their winter store.";

        /// <summary>The AI's reply to the player teaching a person (null = the AI is off or gave no answer); set by the launcher.</summary>
        public static NpcReply TaughtReply;
        static string taughtKey = "";

        /// <summary>The launcher's second request: the player explains bee keeping to a real person of the town. The
        /// prompt is built on a copy of the town, the answer is only kept - nothing is applied to the live game.</summary>
        public static bool AskTaught(string region, string town, Action<NpcReply> done)
        {
            bool sent = false;
            NpcChordSandbox.Run(delegate
            {
                NpcMindsSettings s = NpcMindsConfig.Settings;
                NpcProfile p = NpcProfileStore.AllInTown(region, town).Find(x => NpcSkillUrge.Learner(x) && x.Occupation != "farmer");
                if (p == null || !s.AiEnabled || !NpcMindsConfig.HasKey || NpcMindsMod.Instance == null)
                    return "";
                taughtKey = p.Key;
                sent = true;
                NpcBrain.Ask(p, NpcBrain.KindTalk, TeachLine, done);
                return "";
            });
            return sent;
        }

        static void Talks(TownState t, List<NpcProfile> folk, List<NpcProfile> able)
        {
            TownSim ts = NpcSimStore.Town(t.Region, t.Town);
            ChatPractises(ts, Pick(able, 6), Pick(able, 7));
            SkillPassesOn(Pick(able, 6), Pick(able, 7));
            Believed(able);
            PlayerTeaches(Pick(able, 8));
        }

        // 21. A conversation between two townsfolk is practice at speech for both.
        static void ChatPractises(TownSim ts, NpcProfile a, NpcProfile b)
        {
            LifeState al = Calm(a), bl = Calm(b);
            al.Skills.RemoveAll(x => x.Domain == "speak");
            bl.Skills.RemoveAll(x => x.Domain == "speak");
            var chat = new TalkChat
            {
                Id = ts.NextChatId++, Place = NpcConverse.Street, Topic = "the price of bread", AKey = a.Key, BKey = b.Key, Status = NpcConverse.Ended,
                Public = true, Turn = 3, MaxTurns = 3, Listeners = new List<string>(), Joined = new List<string>(), Lines = new List<string>(),
            };
            NpcTalkLearn.OnEnded(ts, chat);
            LearnedSkill sa = NpcSkills.Best(al, "speak"), sb = NpcSkills.Best(bl, "speak");
            Check("a conversation between two people is practice at speech for both", sa != null && sb != null && sa.Uses == 1 && sb.Uses == 1 && sa.From == "talking with " + b.Name,
                  sa == null || sb == null ? "no speech skill" : a.Name + " and " + b.Name + " talked: \"" + sa.Name + "\" level " + sa.Level + " (" + sa.From + ") and level " + sb.Level);
        }

        // 22. In talk a skill passes on as "told"; a better hand passes on a tip and their way of doing it.
        static void SkillPassesOn(NpcProfile teller, NpcProfile hearer)
        {
            LifeState tl = NpcSimStore.Life(teller), hl = NpcSimStore.Life(hearer);
            tl.Skills.RemoveAll(x => x.Id == "rope making" || x.Id == "net mending");
            hl.Skills.RemoveAll(x => x.Id == "rope making" || x.Id == "net mending");
            const string how = "Twist three strands against the lay and wax the ends.";
            // Reason: 90 puts it above the teller's trade, so it is the thing they talk shop about.
            NpcSkills.Learn(teller, tl, "Rope making", "craft", "years at it", how, 90, false, false, "");
            hl.Curiosity = 100;
            int today = NpcWorldStore.Today(), chats = 0;
            LearnedSkill got = null;
            for (; chats < 60 && got == null; chats++)
            {
                NpcWorldStore.SimDay = today + 400 + chats;
                NpcSkillTalk.OnChat(teller, hearer);
                got = NpcSkills.Find(hl, "Rope making");
            }
            bool told = got != null && got.Told && got.How == how && got.From == "a talk with " + teller.Name &&
                        Mem(hearer, teller.Name + " told me how they do Rope making. I have not tried it yet.");
            bool tried = got != null && NpcSkillActs.Try(hearer, hl, got, new System.Random(4)) && !got.Told;

            // A tip: the hearer is a beginner at something the teller is far better at
            LearnedSkill net = NpcSkills.Learn(hearer, hl, "Net mending", "craft", "teaching themself", NpcSkillBook.BasicHow("craft"), 5, false, false, "");
            tl.Skills.RemoveAll(x => x.Id == "rope making");
            NpcSkills.Learn(teller, tl, "Net mending", "craft", "years at it", "Mend from the selvage inward.", 95, false, false, "");
            int xp = net == null ? 0 : net.Xp, tips = 0;
            for (; net != null && tips < 60 && net.Xp == xp; tips++)
            {
                NpcWorldStore.SimDay = today + 500 + tips;
                NpcSkillTalk.OnChat(teller, hearer);
            }
            NpcWorldStore.SimDay = -1;
            bool tip = net != null && net.Xp == xp + 3 && net.How == "Mend from the selvage inward." && Mem(hearer, teller.Name + " gave me a tip about Net mending.");
            Check("in talk a skill passes on as told; a better hand passes on a tip and their way", told && tried && tip,
                  hearer.Name + " was told Rope making after " + chats + " talks with " + teller.Name + " (told=" + told + ", theirs after trying=" + tried +
                  "); a tip about Net mending after " + tips + " more (tip=" + tip + ")");
        }

        // 23. A practised talker is believed more readily.
        static void Believed(List<NpcProfile> able)
        {
            NpcProfile source = null, listener = null;
            foreach (NpcProfile s in able)
            {
                LifeState sl = NpcSimStore.Life(s);
                sl.Skills.RemoveAll(x => x.Domain == "speak");
                sl.Honesty = 0;
                foreach (NpcProfile L in able)
                {
                    if (L == s)
                        continue;
                    NpcSimStore.Life(L).Loyalty = 50;
                    if (!NpcTalkLearn.Accept(L, s, 35))
                    {
                        source = s;
                        listener = L;
                        break;
                    }
                }
                if (source != null)
                    break;
            }
            if (source == null)
            {
                Check("a practised talker is believed more readily", false, "everyone believes everyone here");
                return;
            }
            NpcSkills.Learn(source, NpcSimStore.Life(source), "Plain speaking", "speak", "years of it", NpcSkillBook.BasicHow("speak"), 100, false, false, "");
            bool after = NpcTalkLearn.Accept(listener, source, 35);
            Check("a practised talker is believed more readily", after,
                  listener.Name + " doubted what " + source.Name + " said in passing; with " + source.Name + " a master of Plain speaking: believed=" + after);
        }

        // 24. The player teaches a person: what was explained is written down as told, and is theirs once tried.
        static void PlayerTeaches(NpcProfile p)
        {
            LifeState l = Calm(p);
            string player = NpcProfileStore.PlayerName();
            fsData data;
            fsJsonParser.Parse("{\"say\":\"I see.\",\"learned\":{\"skill\":\"bee keeping\",\"domain\":\"grow\",\"how\":\"Smoke the hive at dusk and take only the outer combs.\"}}", out data);
            NpcReply r = new NpcReply { Say = "I see.", FromAi = true };
            NpcSkillTalk.Read(data.AsDictionary, r);
            int before = l.Skills.Count;
            LearnedSkill none = NpcSkillTalk.OnReply(p, r, "Bees. Honey.");
            NpcReply bad = new NpcReply { Say = "I see.", FromAi = true, LearnSkill = "Dragon riding", LearnDomain = "magic", LearnHow = "Sit behind the wings and hold on." };
            LearnedSkill refused = NpcSkillTalk.OnReply(p, bad, TeachLine);
            LearnedSkill s = NpcSkillTalk.OnReply(p, r, TeachLine);
            var sb = new StringBuilder();
            NpcSkillShow.Describe(sb, p);
            var rules = new StringBuilder();
            NpcSkillTalk.Rules(rules, p);
            bool told = s != null && s.Told && s.Name == "Bee keeping" && s.From == "a talk with " + player && l.Skills.Count > before;
            bool tried = s != null && NpcSkillActs.Try(p, l, s, new System.Random(8)) && !s.Told && NpcSkills.Best(l, "grow") != null;
            Check("the player teaches a person: it is written down as told, and is theirs once tried", none == null && refused == null && told && tried &&
                  Mem(p, player + " told me how Bee keeping is done") && sb.ToString().Contains("You were told how Bee keeping is done") && rules.ToString().Contains("learned: fill it") &&
                  NpcSkillTalk.Truth(p, TeachLine).Length > 0 && NpcSkillTalk.Truth(p, "Good day to you, how is the weather out by the mill today?").Length == 0,
                  "a few words teach nothing=" + (none == null) + ", an impossible skill is refused=" + (refused == null) + ", " + p.Name + " told=" + told + " (" +
                  (s == null ? "" : s.From) + "), theirs after trying=" + tried + ", talking with the player practised \"" + (NpcSkills.Best(l, "speak") == null ? "" : NpcSkills.Best(l, "speak").Name) + "\"");

            // The real thing: what the AI answered when the player explained bee keeping to a person of this town
            if (TaughtReply == null || !TaughtReply.FromAi)
            {
                Say("check 'the AI marks what the player really taught': NOT RUN - " + (TaughtReply == null ? "the AI is off or has no key" : "no AI answer: " + TaughtReply.Error));
                return;
            }
            NpcProfile who = NpcProfileStore.FindByKey(taughtKey);
            LearnedSkill real = NpcSkillTalk.OnReply(who, TaughtReply, TeachLine);
            Check("the AI marks what the player really taught", real != null && real.Told && NpcSkillBook.IsDomain(real.Domain),
                  real == null ? who.Name + " answered \"" + NpcProfileStore.Clip(TaughtReply.Say, 160) + "\" but marked nothing learned (skill \"" + TaughtReply.LearnSkill + "\", domain \"" + TaughtReply.LearnDomain + "\")"
                               : who.Name + " (" + who.Occupation + ") answered \"" + NpcProfileStore.Clip(TaughtReply.Say, 160) + "\" and was told \"" + real.Name + "\" (" + real.Domain + "): " + real.How);
        }
    }
}
