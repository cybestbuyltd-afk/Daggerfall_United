// NPC Minds - town mysteries. An unsolved theft or a murder becomes a case: the real culprit is one of the
// townsfolk, three witnesses each saw something (one of them may lie to protect a friend), and the player asks
// around, reads the clues and accuses someone from the journal (J). Justice, or an innocent behind bars.
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public class Mystery
    {
        public string Region = "", Town = "", Kind = "", Victim = "", CulpritKey = "", LiarKey = "";
        public List<string> Suspects = new List<string>();   // profile keys, the culprit among them
        public List<string> Clues = new List<string>();      // "holderKey|what they saw"
        public List<string> Found = new List<string>();      // "Name: what they said"
        public int StartDay;
        public bool Closed;
    }

    public static class NpcMystery
    {
        public const string Theft = "theft", Murder = "murder";
        const int ColdDays = 20, MinFolk = 6;
        static readonly Regex Asks = new Regex(@"\b(saw|see|seen|who|murder|kill|rob|robbed|thief|stole|steal|clue|happened|know anything|witness|" +
                                               @"investigat|suspect|night|culprit|did it)\b", RegexOptions.IgnoreCase);

        public static Mystery Case { get { Mystery m = NpcWorldStore.World.Case; return m != null && !m.Closed ? m : null; } }

        /// <summary>Somebody robbed a neighbour and got away: the town has a case.</summary>
        public static void FromTheft(TownState t, NpcProfile thief, NpcProfile victim, List<NpcProfile> folk, System.Random rng)
        {
            Open(t, Theft, thief, victim, folk, rng);
        }

        /// <summary>A killing in the night nobody saw clearly (NpcNightCrime): the town has a case.</summary>
        public static void FromMurder(TownState t, NpcProfile killer, NpcProfile victim, List<NpcProfile> folk, System.Random rng)
        {
            Open(t, Murder, killer, victim, folk, rng);
        }

        /// <summary>True when a new case could open now for these two - a hired killing waits until it can.</summary>
        public static bool CanOpen(NpcProfile culprit, NpcProfile victim, List<NpcProfile> folk)
        {
            return Case == null && NpcMindsConfig.Settings.AllowStories && folk.Count >= MinFolk && culprit != null && !culprit.Protected &&
                   folk.FindAll(o => o != culprit && o != victim && o.Status != "dead" && o.Occupation != "child" && !o.Protected).Count >= 4;
        }

        /// <summary>Rarely, a feud ends in a killing nobody saw clearly.</summary>
        public static void MaybeMurder(TownState t, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (Case != null || !NpcMindsConfig.Settings.AllowDeaths || folk.Count < MinFolk || rng.NextDouble() > 0.01)
                return;
            foreach (NpcProfile killer in folk)
            {
                // Reason: F-foe-pick — murder the coldest labeled foe, not RelationTo first enemy.
                NpcProfile victim = NpcFoePick.Among(killer, folk, rng);
                if (victim == null || !SocietySim.CanAct(killer) || killer.Protected)
                    continue;
                // Reason: a killing must become a case the player can solve; if the case cannot open, nobody dies.
                if (!NpcMindsConfig.Settings.AllowStories ||
                    folk.FindAll(o => o != killer && o != victim && o.Status != "dead" && o.Occupation != "child").Count < 4)
                    return;
                victim.Status = "dead";
                victim.StatusUntilDay = -1;
                NpcFeelings.Mourn(victim, folk);
                Open(t, Murder, killer, victim, folk, rng);
                return;
            }
        }

        static void Open(TownState t, string kind, NpcProfile culprit, NpcProfile victim, List<NpcProfile> folk, System.Random rng)
        {
            if (Case != null || !NpcMindsConfig.Settings.AllowStories || folk.Count < MinFolk)
                return;
            // Reason: quest, service and child NPCs are never accused or jailed - nor made the culprit.
            if (culprit != null && culprit.Protected)
                return;
            var others = folk.FindAll(o => o != culprit && o != victim && o.Status != "dead" && o.Occupation != "child" && !o.Protected);
            if (others.Count < 4)
                return;
            Shuffle(others, rng);
            var m = new Mystery { Region = t.Region, Town = t.Town, Kind = kind, Victim = victim.Name, CulpritKey = culprit.Key, StartDay = NpcProfileStore.CurrentDay() };
            // Reason: F-suspect-pick — lookalikes the victim already distrusts look guiltier.
            var sameSex = others.FindAll(o => o.Gender == culprit.Gender);
            NpcProfile alike = NpcSuspectPick.Decoy(victim, sameSex.Count > 0 ? sameSex : others, rng) ?? others[0];
            var sameRace = others.FindAll(o => o != alike && o.Race == culprit.Race);
            var rest = others.FindAll(o => o != alike);
            NpcProfile other = NpcSuspectPick.Decoy(victim, sameRace.Count > 0 ? sameRace : rest, rng) ??
                               others.Find(o => o != alike);
            m.Suspects.Add(culprit.Key);
            m.Suspects.Add(alike.Key);
            m.Suspects.Add(other.Key);
            Shuffle(m.Suspects, rng);
            var witnesses = others.FindAll(o => o != alike && o != other);
            string he = culprit.Gender == "Male" ? "a man" : "a woman";
            var truths = new List<string>
            {
                "I saw " + he + " slip away from " + victim.Name + "'s house that night.",
                "Whoever it was, they looked " + culprit.Race + " to me.",
                "They smelled of " + SocietySim.GoodsWord(culprit) + " - like someone who works as " + NpcWords.A(culprit.Occupation) + ".",
            };
            if (kind == Murder)
                truths.Add("Both " + culprit.Name + " and " + alike.Name + " had bitter words with " + victim.Name + " lately.");
            // Reason: F-witness-pick — warm TiesRich to the victim notice first, not shuffle order.
            List<NpcProfile> cared = NpcWitnessPick.Caring(victim, witnesses, 4, rng);
            for (int i = 0; i < 3 && i < cared.Count && i < truths.Count; i++)
                m.Clues.Add(cared[i].Key + "|" + truths[i]);
            // Reason: F-liar-pick — warmest TiesRich to the culprit covers for them.
            NpcProfile liar = NpcLiarPick.Protector(culprit, witnesses, rng);
            if (liar != null && (NpcTiesRich.BallotLean(liar, culprit) >= 15 || rng.NextDouble() < 0.5))
            {
                m.LiarKey = liar.Key;
                m.Clues.RemoveAll(c => c.StartsWith(liar.Key + "|"));
                m.Clues.Add(liar.Key + "|I am sure it was " + (alike.Gender == "Male" ? "a man" : "a woman") + ", a " + alike.Race + " - " + alike.Occupation + " by the look.");
            }
            else if (truths.Count > 3 && cared.Count > 3)
                m.Clues.Add(cared[3].Key + "|" + truths[3]);
            NpcWorldStore.World.Case = m;
            string what = kind == Murder ? victim.Name + " was found murdered" : victim.Name + " was robbed";
            NpcWorldStore.Record(t, "Mystery: " + what + ". Nobody knows who did it - the watch is at a loss.");
            NpcWorldStore.AddNews(t.Region, t.Town, what + " in " + t.Town + " and the culprit walks free.");
            NpcProfile first = NpcProfileStore.FindByKey(m.Clues[0].Split('|')[0]);
            Note("Mystery in " + t.Town + ": " + what + ". " + (first != null ? first.Name + " may have seen something." : "Ask around.") +
                 " Read the clues and accuse someone in the journal (" + NpcMindsConfig.Settings.JournalKey + ").");
        }

        /// <summary>Prompt lines for anyone in the town of the case: what they know, saw, hide - or lie about.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            Mystery m = Case;
            if (m == null || m.Town != p.Town || m.Region != p.Region)
                return;
            string what = m.Kind == Murder ? "the murder of " + m.Victim : "the robbery of " + m.Victim;
            sb.Append("The whole town talks about ").Append(what).Append(" - nobody knows who did it.\n");
            if (p.Key == m.CulpritKey)
                sb.Append("YOUR DARK SECRET: you did it. Never admit it unless the player corners you with clear proof; deflect, act shocked, blame others.\n");
            string clue = ClueOf(p);
            if (clue == null)
                return;
            if (p.Key == m.LiarKey)
                sb.Append("If asked what you saw, you claim: \"").Append(clue).Append("\" This is a LIE to protect a friend; hold to it, get nervous if pressed.\n");
            else
                sb.Append("You saw something: \"").Append(clue).Append("\" Tell the player if they ask about it, in your own words.\n");
            int at = m.Clues.FindIndex(c => c.StartsWith(p.Key + "|"));
            NpcProfile next = at >= 0 && at + 1 < m.Clues.Count ? NpcProfileStore.FindByKey(m.Clues[at + 1].Split('|')[0]) : null;
            if (next != null)
                sb.Append("You think ").Append(next.Name).Append(" saw something too.\n");
        }

        /// <summary>After a reply: a witness asked about the case gives their clue. Returns the line for the talk window.</summary>
        public static string OnTalk(NpcProfile p, string playerLine)
        {
            Mystery m = Case;
            string clue = m != null && m.Town == p.Town ? ClueOf(p) : null;
            if (clue == null || string.IsNullOrEmpty(playerLine) || m.Found.Exists(f => f.StartsWith(p.Name + ":")))
                return "";
            // Reason: Asks only checks the case is the topic; whether the player really asks (or presses) the witness is judged.
            string meant = NpcMeaning.Now.Player;
            bool asking = !NpcMeaning.Judged || meant == NpcMeaning.Info || meant == NpcMeaning.Persuade ||
                          meant == NpcMeaning.Intimidate || meant == NpcMeaning.Bribe;
            bool asks = asking && Asks.IsMatch(playerLine);
            // #region agent log
            NpcHandover.Dbg("H49", "mystery asked", "{\"judged\":" + NpcHandover.B(NpcMeaning.Judged) + ",\"meant\":" + NpcHandover.Q(meant) +
                ",\"asks\":" + NpcHandover.B(asks) + "}");
            // #endregion
            if (!asks)
                return "";
            m.Found.Add(p.Name + ": " + clue);
            Note("Clue from " + p.Name + ": " + clue);
            NpcWorldStore.MarkDirty();
            return "(Clue noted: " + NpcProfileStore.Clip(clue, 90) + " - see the journal.)";
        }

        /// <summary>The player names the culprit. Right: justice and thanks. Wrong: an innocent pays and the town turns.</summary>
        public static void Accuse(string key)
        {
            Mystery m = Case;
            NpcProfile p = m != null ? NpcProfileStore.FindByKey(key) : null;
            if (p == null)
                return;
            m.Closed = true;
            // Reason: the dead and the exiled cannot be jailed; setting "jailed" would bring them back to town later.
            string was = p.Status;
            bool gone = was == "dead" || was == "exiled";
            TownState t = NpcWorldStore.Town(m.Region, m.Town);
            List<NpcProfile> folk = NpcProfileStore.AllInTown(m.Region, m.Town);
            NpcProfile victim = folk.Find(o => o.Name == m.Victim);
            if (key == m.CulpritKey)
            {
                p.Status = "jailed";
                p.StatusUntilDay = NpcProfileStore.CurrentDay() + (m.Kind == Murder ? 60 : 15);
                NpcProfileStore.AddMemory(p, "The stranger exposed what I did. Now I rot in a cell.");
                int reward = 40 + 15 * GameManager.Instance.PlayerEntity.Level;
                GameManager.Instance.PlayerEntity.GoldPieces += reward;
                t.Standing += 6;
                if (victim != null)
                {
                    victim.Disposition = UnityEngine.Mathf.Clamp(victim.Disposition + 25, -100, 100);
                    NpcProfileStore.AddMemory(victim, "The stranger found out it was " + p.Name + ". I owe them.");
                }
                SocietySim.TellFamily(victim ?? p, folk, "The stranger solved it: " + p.Name + " was the one.");
                NpcWorldStore.Record(t, "Solved: the stranger proved " + p.Name + " was behind the " + m.Kind + " of " + m.Victim + ".");
                NpcWorldStore.AddDeed("solved the " + m.Kind + " of " + m.Victim + " in " + m.Town);
                NpcWorldStore.AddGossip(t, "The stranger caught " + p.Name + " - clever as a fox!", 5);
                NpcHud.Say("Justice! " + p.Name + " is taken away. The town pays you " + reward + " gold.", 7f);
            }
            else
            {
                NpcProfile culprit = NpcProfileStore.FindByKey(m.CulpritKey);
                p.Status = "jailed";
                p.StatusUntilDay = NpcProfileStore.CurrentDay() + 5;
                p.Disposition = -100;
                NpcProfileStore.AddMemory(p, "The stranger accused me of something I never did. I was thrown in a cell.");
                SocietySim.TellFamily(p, folk, "The stranger had " + p.Name + " jailed for nothing. I will not forget it.");
                t.Standing -= 6;
                NpcWorldStore.Record(t, p.Name + " was jailed on the stranger's word - many say " + NpcRomance.Them(p) + " is innocent.");
                NpcWorldStore.AddGossip(t, "The stranger got innocent " + p.Name + " thrown in jail.", -5);
                if (culprit != null)
                    NpcProfileStore.AddMemory(culprit, "The stranger blamed " + p.Name + ". I got away with it.");
                NpcHud.Say(p.Name + " is taken away, protesting innocence... Whispers say you got the wrong one.", 7f);
            }
            if (gone)
            {
                p.Status = was;
                p.StatusUntilDay = -1;
                NpcHud.Say(p.Name + " is beyond the watch's reach (" + was + "); the town remembers your word all the same.", 7f);
            }
            NpcProfileStore.MarkDirty();
            NpcWorldStore.MarkDirty();
        }

        /// <summary>A case nobody solves goes cold.</summary>
        public static void Daily(int today)
        {
            Mystery m = Case;
            if (m == null || today - m.StartDay < ColdDays)
                return;
            m.Closed = true;
            NpcWorldStore.Record(NpcWorldStore.Town(m.Region, m.Town), "The " + m.Kind + " of " + m.Victim + " was never solved. The case went cold.");
            NpcWorldStore.MarkDirty();
        }

        public static string Title(Mystery m)
        {
            return (m.Kind == Murder ? "Who killed " : "Who robbed ") + m.Victim + "?";
        }

        static string ClueOf(NpcProfile p)
        {
            Mystery m = Case;
            string c = m != null ? m.Clues.Find(x => x.StartsWith(p.Key + "|")) : null;
            return c != null ? c.Substring(p.Key.Length + 1) : null;
        }

        static void Shuffle<T>(List<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }

        static void Note(string text)
        {
            if (GameManager.Instance.PlayerEntity != null)
                NpcNotes.Add("Mystery", "", text);
        }
    }
}
