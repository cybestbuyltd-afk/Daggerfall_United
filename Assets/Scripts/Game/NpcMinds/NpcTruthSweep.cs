// NPC Minds - after a load: drop what people remember that the loaded world does not back.
// Reason: worlds played before saves carried the whole NPC state hold leftovers of timelines that were never saved
// and of test runs that used the live town: 213 people "remembered" marrying someone they are not married to
// (one of them twice), neighbours remembered a hurt brother who is no kin of theirs, and a rats-in-the-house plea
// carried the cause of a kin's injury so it was never spoken. A memory is dropped only when the people it names are
// both there to check and the state says otherwise; anything that cannot be checked is kept.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcTruthSweep
    {
        const string WedStart = "I married ", KinStart = "My kin ", KinEnd = " is hurt and needs help.";
        const string WedLine = " were married and now share a home.";
        // Reason: marker lines written by the test checks (tell_close) are never something that happened.
        const string TestMark = "tell-close-";

        /// <summary>Runs once after every load, on the state that load put in place.</summary>
        public static int AfterLoad()
        {
            int weddings = 0, kin = 0, marks = 0, causes = 0, lines = 0;
            try
            {
                foreach (NpcProfile p in NpcProfileStore.All())
                {
                    if (p == null)
                        continue;
                    NpcProfile who = p;
                    marks += Drop(p, delegate(string m) { return m.IndexOf(TestMark, StringComparison.Ordinal) >= 0; });
                    weddings += Drop(p, delegate(string m) { return FalseWedding(who, m); });
                    kin += Drop(p, delegate(string m) { return FalseKin(who, m); });
                    // Reason: a kin cause belongs to a "care" need only; on any other need it hid the real problem
                    // from talk and quests (NpcNeeds.Describe / Prepare skip kin causes).
                    if (!string.IsNullOrEmpty(p.NeedCause) && p.NeedCause.StartsWith(NpcPersonKin.CausePrefix) && p.NeedKind != "care")
                    {
                        p.NeedCause = "";
                        causes++;
                    }
                }
                foreach (TownState t in NpcWorldStore.World.Towns)
                    if (t != null)
                        lines += DropLines(t);
                // Reason: L15 - the player's council record is a record, not someone the town lived a life for.
                int standIn = NpcPlayerStandIn.AfterLoad();
                if (standIn > 0)
                    Debug.Log("NPC Minds load: the player's council record had a made-up life; " + standIn + " things were put right.");
                int total = weddings + kin + marks + causes + lines;
                if (total > 0)
                {
                    NpcProfileStore.MarkDirty();
                    NpcWorldStore.MarkDirty();
                    Debug.Log("NPC Minds load: dropped what this world does not back - " + weddings + " memories of weddings, " +
                              kin + " of hurt kin who are no kin, " + marks + " test marks, " + lines + " town journal lines, " +
                              causes + " stale need causes.");
                }
                return total;
            }
            catch (Exception e)
            {
                Debug.LogWarning("NPC Minds load: the truth sweep stopped (" + e.Message + "); nothing else is affected.");
                return 0;
            }
        }

        /// <summary>"I married X." while X is here, alive, and neither of the two holds the other as spouse.</summary>
        static bool FalseWedding(NpcProfile p, string m)
        {
            if (!m.StartsWith(WedStart, StringComparison.Ordinal) || !m.EndsWith(".", StringComparison.Ordinal))
                return false;
            string name = m.Substring(WedStart.Length, m.Length - WedStart.Length - 1);
            NpcProfile other = NpcProfileStore.FindByName(p.Region, p.Town, name);
            return other != null && !Wed(p, other);
        }

        static bool Wed(NpcProfile a, NpcProfile b)
        {
            return a.Status == "dead" || b.Status == "dead" || a.Spouse == b.Name || b.Spouse == a.Name ||
                   Tie(a, "spouse", b.Name) || Tie(b, "spouse", a.Name) ||
                   Tie(a, "late spouse", b.Name) || Tie(b, "late spouse", a.Name);
        }

        /// <summary>"My kin X is hurt and needs help." while X is here and no kin of theirs.</summary>
        static bool FalseKin(NpcProfile p, string m)
        {
            if (!m.StartsWith(KinStart, StringComparison.Ordinal) || !m.EndsWith(KinEnd, StringComparison.Ordinal))
                return false;
            string name = m.Substring(KinStart.Length, m.Length - KinStart.Length - KinEnd.Length);
            NpcProfile other = NpcProfileStore.FindByName(p.Region, p.Town, name);
            return other != null && !NpcFamily.IsKin(p, other) && !Tie(p, "late spouse", name) && !Tie(other, "late spouse", p.Name);
        }

        static bool Tie(NpcProfile p, string kind, string name)
        {
            if (p.Relations == null)
                return false;
            string want = kind + ": " + name;
            for (int i = 0; i < p.Relations.Count; i++)
                if (string.Equals(p.Relations[i], want, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        /// <summary>Removes matching memories from the plain list, the records and the packed rows. Returns how many.</summary>
        static int Drop(NpcProfile p, Predicate<string> gone)
        {
            int a = p.Memories != null ? p.Memories.RemoveAll(delegate(string m) { return m != null && gone(m); }) : 0;
            int b = p.MemoryRecords != null
                ? p.MemoryRecords.RemoveAll(delegate(MemoryRecord r) { return r != null && r.Text != null && gone(r.Text); }) : 0;
            // Reason: a packed row is "day|conf|source|place|ledger|text"; left in place it would be unpacked again on save.
            int c = p.MemoryPacks != null
                ? p.MemoryPacks.RemoveAll(delegate(string row) { return row != null && gone(PackText(row)); }) : 0;
            return Math.Max(a, Math.Max(b, c));
        }

        static string PackText(string row)
        {
            // Reason: the memories looked for here hold names only - no '|' or '\' that the packer would have escaped.
            int at = row.LastIndexOf('|');
            return at >= 0 ? row.Substring(at + 1) : row;
        }

        /// <summary>Town journal and event lines of a wedding between two people who are both here and not married.</summary>
        static int DropLines(TownState t)
        {
            int n = 0;
            if (t.Journal != null)
                for (int i = t.Journal.Count - 1; i >= 0; i--)
                    if (FalseWedLine(t, t.Journal[i]))
                    {
                        t.Journal.RemoveAt(i);
                        // Reason: keep "already told" pointing at the same entries.
                        if (i < t.JournalSeen)
                            t.JournalSeen--;
                        n++;
                    }
            if (t.Events != null)
                n += t.Events.RemoveAll(delegate(string e) { return FalseWedLine(t, e); });
            return n;
        }

        static bool FalseWedLine(TownState t, string line)
        {
            if (line == null || !line.EndsWith(WedLine, StringComparison.Ordinal))
                return false;
            // "499|A and B were married..." (journal) or "Day 499: A and B were married..." (events).
            string body = line.Substring(0, line.Length - WedLine.Length);
            int bar = body.IndexOf('|'), colon = body.IndexOf(": ", StringComparison.Ordinal);
            if (bar >= 0 && bar < 8)
                body = body.Substring(bar + 1);
            else if (colon >= 0 && body.StartsWith("Day ", StringComparison.Ordinal))
                body = body.Substring(colon + 2);
            int and = body.IndexOf(" and ", StringComparison.Ordinal);
            if (and <= 0)
                return false;
            NpcProfile a = NpcProfileStore.FindByName(t.Region, t.Town, body.Substring(0, and));
            NpcProfile b = NpcProfileStore.FindByName(t.Region, t.Town, body.Substring(and + 5));
            return a != null && b != null && !Wed(a, b);
        }

        /// <summary>Chord check: an unbacked wedding and a stranger's "kin" go; a real marriage and real kin stay.</summary>
        public static string Test(List<NpcProfile> folk)
        {
            NpcProfile a = null, b = null, c = null;
            foreach (NpcProfile p in folk)
            {
                if (p == null || p.Status == "dead" || p.Occupation == "child" || !string.IsNullOrEmpty(p.Spouse))
                    continue;
                if (a == null) { a = p; continue; }
                if (b == null) { b = p; continue; }
                c = p;
                break;
            }
            if (c == null)
                return "sweep ok=False need three single adults";
            if (a.Relations != null)
                a.Relations.RemoveAll(delegate(string r) { return r != null && (r.EndsWith(": " + b.Name) || r.EndsWith(": " + c.Name)); });
            if (b.Relations != null)
                b.Relations.RemoveAll(delegate(string r) { return r != null && r.EndsWith(": " + a.Name); });
            if (c.Relations != null)
                c.Relations.RemoveAll(delegate(string r) { return r != null && r.EndsWith(": " + a.Name); });
            string wedB = WedStart + b.Name + ".", wedC = WedStart + c.Name + ".";
            string kinB = KinStart + b.Name + KinEnd, kinC = KinStart + c.Name + KinEnd;
            a.Memories.Add(wedB); a.Memories.Add(wedC); a.Memories.Add(kinB); a.Memories.Add(kinC);
            // b is a stranger to a; c is a's spouse - and so kin.
            a.Spouse = c.Name; c.Spouse = a.Name;
            AfterLoad();
            bool gone = !a.Memories.Contains(wedB) && !a.Memories.Contains(kinB);
            bool kept = a.Memories.Contains(wedC) && a.Memories.Contains(kinC);
            a.Spouse = ""; c.Spouse = "";
            a.Memories.Remove(wedC); a.Memories.Remove(kinC);
            return "sweep gone=" + gone + " kept=" + kept + " ok=" + (gone && kept);
        }
    }
}
