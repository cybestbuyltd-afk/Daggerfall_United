// NPC Minds - the player's council stand-in (L15, truth rules). When the player files to stand for a council or
// proposes at the hall, a record with the key "|player|<region>|<town>" goes into the profile store so the rolls
// have a name to hold. It is a record, not a person: the player lives their own life in the game. Old saves let the
// town's daily step take it for a townsperson - it was housed, given a character, a dream and a trade, and a soak
// run even wrote "mario finished their apprenticeship as an alchemist" into the town journal. The town lists
// (NpcProfileStore.AllInTown / InTown / FindByName) now leave it out, and this file strips what was made up.
using System;
using System.Collections.Generic;

namespace NpcMinds
{
    public static class NpcPlayerStandIn
    {
        // Reason: before the checks ran on a copy of the town, the council checks left their own matters in real saves
        // ("The council agreed: seat-test absent rule", "Test: mend the dirt path by the new houses", and the seat
        // check's proposal "mend the dirt path by the well" put in the player's name) - no player ever put them.
        static readonly string[] TestMarks = { "seat-test", "Test: mend the dirt path by the new houses", "mend the dirt path by the well" };

        static bool Marked(string line)
        {
            if (line == null)
                return false;
            foreach (string mark in TestMarks)
                if (line.IndexOf(mark, StringComparison.Ordinal) >= 0)
                    return true;
            return false;
        }

        // Counts the lines of those checks in a list, and takes them out when asked to.
        static int Strip(List<string> lines, bool remove)
        {
            if (lines == null)
                return 0;
            return remove ? lines.RemoveAll(Marked) : lines.FindAll(Marked).Count;
        }

        // The town journal, news, history, hall notices and council rolls: what only those checks wrote.
        static int TestLines(bool remove)
        {
            int n = 0;
            foreach (TownState t in NpcWorldStore.World.Towns)
            {
                if (t == null)
                    continue;
                if (t.Journal != null)
                    for (int i = t.Journal.Count - 1; i >= 0; i--)
                        if (Marked(t.Journal[i]))
                        {
                            n++;
                            if (!remove)
                                continue;
                            t.Journal.RemoveAt(i);
                            // Reason: keep "already told" pointing at the same entries (as NpcTruthSweep does).
                            if (i < t.JournalSeen)
                                t.JournalSeen--;
                        }
                n += Strip(t.Events, remove);
            }
            if (NpcSimStore.State != null && NpcSimStore.State.Towns != null)
                foreach (TownSim ts in NpcSimStore.State.Towns)
                {
                    if (ts == null)
                        continue;
                    n += Strip(ts.History, remove) + Strip(ts.HallNotices, remove);
                    if (ts.Motions != null)
                        n += remove ? ts.Motions.RemoveAll(m => m != null && Marked(m.Text)) : ts.Motions.FindAll(m => m != null && Marked(m.Text)).Count;
                }
            if (n > 0 && remove)
                NpcWorldStore.MarkDirty();
            return n;
        }

        /// <summary>How many lines of the old council checks are still about, the record's memories included
        /// (0 after a load) - for the checks.</summary>
        public static int TestLines()
        {
            int n = TestLines(false);
            foreach (NpcProfile p in NpcProfileStore.All())
                if (Is(p))
                    n += Strip(p.Memories, false);
            return n;
        }

        public static bool Is(NpcProfile p)
        {
            return p != null && NpcPlayerCouncil.IsPlayerKey(p.Key);
        }

        // Reason: everything the player really did through the record happened at the hall - a candidacy, a proposal,
        // a petition, a vote. Whatever speaks of none of these was lived for them by the simulation.
        static bool Kept(string memory)
        {
            if (Marked(memory))
                return false;
            string m = (memory ?? "").ToLowerInvariant();
            return m.Contains("council") || m.Contains("petition") || m.Contains(" hall") || m.Contains("election") || m.Contains("proposal");
        }

        /// <summary>What the simulation made up for the record, in words; "" when it is only a record.</summary>
        public static string Lived(NpcProfile p)
        {
            if (!Is(p))
                return "";
            var made = new List<string>();
            LifeState l = NpcSimStore.Life(p);
            if (!string.IsNullOrEmpty(p.Personality)) made.Add("a character (" + p.Personality + ")");
            if (!string.IsNullOrEmpty(p.Goal)) made.Add("a dream (" + p.Goal + ")");
            if (!string.IsNullOrEmpty(p.Secret)) made.Add("a secret");
            if (p.HomeKey != 0 || !string.IsNullOrEmpty(p.HomeName)) made.Add("a home (" + p.HomeName + ")");
            if (p.WorkKey != 0 || !string.IsNullOrEmpty(p.WorkPlace) || !string.IsNullOrEmpty(p.WorkName)) made.Add("a place of work");
            if (!string.IsNullOrEmpty(p.Spouse) || !string.IsNullOrEmpty(p.Bond)) made.Add("a spouse or sweetheart");
            if (!string.IsNullOrEmpty(p.EmployerKey) || p.HasShop) made.Add("a master or a shop");
            if (!string.IsNullOrEmpty(p.Story) || p.Chat.Count > 0 || p.TimesMet > 0) made.Add("talks with the player");
            if (p.Relations.Count > 0) made.Add(p.Relations.Count + " friends or rivals");
            if (p.Gold != 0) made.Add(p.Gold + " gold");
            if (!string.IsNullOrEmpty(l.Mentor)) made.Add("an apprenticeship");
            if (NpcSkills.Of(l).Count > 0) made.Add(NpcSkills.Of(l).Count + " skills");
            if (!string.IsNullOrEmpty(l.Doing) || !string.IsNullOrEmpty(l.Activity)) made.Add("a daily round (" + l.Doing + ")");
            if (!string.IsNullOrEmpty(l.DriveAim) || !string.IsNullOrEmpty(l.DriveValue) || !string.IsNullOrEmpty(l.DriveFear)) made.Add("an aim in life");
            int life = p.Memories.FindAll(m => !Kept(m)).Count;
            if (life > 0) made.Add(life + " memories of a life");
            return string.Join(", ", made.ToArray());
        }

        static int Blank(ref string s)
        {
            if (string.IsNullOrEmpty(s))
                return 0;
            s = "";
            return 1;
        }

        static int Zero(ref int v)
        {
            if (v == 0)
                return 0;
            v = 0;
            return 1;
        }

        /// <summary>Strips what the simulation made up; what the player did at the hall stays. Returns how many
        /// things were put right.</summary>
        public static int Clean(NpcProfile p)
        {
            if (!Is(p))
                return 0;
            int n = 0;
            n += Blank(ref p.Personality) + Blank(ref p.Goal) + Blank(ref p.Secret) + Blank(ref p.Story) + Blank(ref p.Bio);
            n += Blank(ref p.HomeName) + Blank(ref p.Home) + Blank(ref p.WorkPlace) + Blank(ref p.WorkName) + Blank(ref p.EmployerKey);
            n += Blank(ref p.Spouse) + Blank(ref p.Bond) + Blank(ref p.ShopName) + Blank(ref p.Guild) + Blank(ref p.JealousOf);
            n += Blank(ref p.NeedKind) + Blank(ref p.NeedFoe) + Blank(ref p.NeedText) + Blank(ref p.NeedCause) + Blank(ref p.NeedQuest);
            n += Blank(ref p.OwnNews) + Blank(ref p.OwnNewsKind) + Blank(ref p.OwnNewsPlace);
            n += Blank(ref p.FeelingWhy) + Blank(ref p.FearWhy) + Blank(ref p.AngerWhy) + Blank(ref p.SadWhy);
            n += Zero(ref p.HomeKey) + Zero(ref p.WorkKey) + Zero(ref p.TimesMet) + Zero(ref p.Disposition) + Zero(ref p.Gold) + Zero(ref p.ShopAccount);
            n += Zero(ref p.Joy) + Zero(ref p.Anger) + Zero(ref p.Fear) + Zero(ref p.Sadness) + Zero(ref p.Jealousy) + Zero(ref p.SadDays);
            if (p.HasShop) { p.HasShop = false; n++; }
            n += p.Chat.Count + p.Relations.Count + p.Beliefs.Count + p.Goods.Count + p.Promises.Count + p.Witnessed.Count;
            p.Chat.Clear();
            p.Relations.Clear();
            p.Beliefs.Clear();
            p.Goods.Clear();
            p.Promises.Clear();
            p.Witnessed.Clear();
            if (p.Held != null)
                p.Held.Clear();
            p.LastMetDay = p.LastMetMinute = p.BondSinceDay = -1;
            p.Mood = "calm";
            n += p.Memories.RemoveAll(m => !Kept(m));
            n += p.MemoryRecords.RemoveAll(r => r == null || !Kept(r.Text));
            n += p.MemoryPacks.RemoveAll(m => !Kept(m));
            // Reason: Seeded stays set so a talk can never roll a first opinion for it; Protected keeps every rule
            // that harms, moves or removes people away from it.
            p.Seeded = true;
            p.Protected = true;
            p.Status = "home";
            p.StatusUntilDay = -1;
            p.AwayPlace = "";
            LifeState l = NpcSimStore.Life(p);
            n += Blank(ref l.Mentor) + Blank(ref l.WantSkill) + Blank(ref l.Doing) + Blank(ref l.Why) + Blank(ref l.Activity) + Blank(ref l.Place);
            n += Blank(ref l.DriveValue) + Blank(ref l.DriveFear) + Blank(ref l.DriveAim) + Blank(ref l.Ailment) + Blank(ref l.Home);
            n += Blank(ref l.TripKind) + Blank(ref l.TripTown) + Blank(ref l.TripRegion) + Blank(ref l.AdventureWith) + Blank(ref l.Escort) + Blank(ref l.BulliedBy);
            n += Zero(ref l.Xp) + Zero(ref l.WorkDays) + Zero(ref l.IdleDays) + Zero(ref l.LearnUrge) + Zero(ref l.Thefts) + Zero(ref l.Deeds);
            n += NpcSkills.Of(l).Count + l.Debts.Count + l.Vows.Count + l.SelfImage.Count + l.Know.Count + l.Ties.Count;
            l.Skills.Clear();
            l.Debts.Clear();
            l.Vows.Clear();
            l.SelfImage.Clear();
            l.Know.Clear();
            l.Ties.Clear();
            l.TripBackDay = -1;
            // Reason: the candidacy keeps its platform and standing as "day|office|..." lessons; the rest was a life.
            n += l.Lessons.RemoveAll(x => x == null || x.IndexOf("|office|", StringComparison.Ordinal) < 0);
            return n;
        }

        // Reason: whoever the town's rules tied to the record (a friend, a spouse, a master, a hand) was tied to nobody.
        static int Untie(NpcProfile p)
        {
            int n = 0;
            foreach (NpcProfile o in NpcProfileStore.AllInTown(p.Region, p.Town))
            {
                if (o == null)
                    continue;
                n += o.Relations.RemoveAll(r => r != null && r.EndsWith(": " + p.Name));
                if (o.EmployerKey == p.Key) { o.EmployerKey = ""; n++; }
                LifeState ol = NpcSimStore.Life(o);
                if (!string.IsNullOrEmpty(ol.Mentor) && ol.Mentor.StartsWith(p.Key + "|")) { ol.Mentor = ""; n++; }
                if (ol.AdventureWith == p.Key) { ol.AdventureWith = ""; n++; }
            }
            return n;
        }

        /// <summary>Once after every load (NpcTruthSweep.AfterLoad): every stand-in is a record again.</summary>
        public static int AfterLoad()
        {
            int n = 0;
            foreach (NpcProfile p in NpcProfileStore.All().ToArray())
            {
                if (!Is(p))
                    continue;
                string lived = Lived(p);
                // Reason: a spouse the rules gave it is freed before the name is wiped from the record.
                string spouse = p.Spouse;
                int did = Clean(p) + Untie(p);
                if (!string.IsNullOrEmpty(spouse))
                {
                    NpcProfile other = NpcProfileStore.FindByName(p.Region, p.Town, spouse);
                    if (other != null && other.Spouse == p.Name) { other.Spouse = ""; did++; }
                }
                n += did;
                // #region agent log
                if (did > 0)
                    NpcHandover.Dbg("H278", "stand-in cleaned", "{\"town\":" + NpcHandover.Q(p.Town) + ",\"fixed\":" + did + ",\"lived\":" + NpcHandover.Q(lived) + "}");
                // #endregion
            }
            n += TestLines(true);
            if (n > 0)
            {
                NpcProfileStore.MarkDirty();
                NpcSimStore.MarkDirty();
            }
            return n;
        }
    }
}
