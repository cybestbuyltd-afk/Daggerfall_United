// NPC Minds - F-cycle-vow / CONNECT §23: open vows kept by real PersonCycle deeds; overdue break.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcVow
    {
        const int MaxOpen = 4, DefaultDays = 3;
        // Reason: row state — 0 open, 1 kept, 2 broken (overdue without a matching deed).
        const int StateOpen = 0, StateKept = 1, StateBroken = 2;

        /// <summary>Open a vow about someone (kin care). No-op if same open text exists.</summary>
        public static void Make(NpcProfile p, string text, NpcProfile about, int days)
        {
            if (p == null || string.IsNullOrEmpty(text))
                return;
            LifeState l = NpcSimStore.Life(p);
            if (l.Vows == null)
                l.Vows = new List<string>();
            string clipped = NpcProfileStore.Clip(text, 100);
            string aboutKey = about != null ? (about.Key ?? "") : "";
            for (int i = 0; i < l.Vows.Count; i++)
            {
                string row = l.Vows[i];
                if (row == null) continue;
                string t; int d, st; string ab;
                if (Parse(row, out t, out d, out st, out ab) && st == StateOpen &&
                    string.Equals(t, clipped, System.StringComparison.OrdinalIgnoreCase))
                    return;
            }
            int today = NpcWorldStore.Today();
            int due = today + Mathf.Clamp(days <= 0 ? DefaultDays : days, 1, 14);
            l.Vows.Add(clipped + "|" + due + "|" + StateOpen + "|" + aboutKey);
            while (l.Vows.Count > MaxOpen)
                l.Vows.RemoveAt(0);
            NpcMemory.Note(p, "I vowed: " + clipped + ".", "vow", 90, "", p.Town);
        }

        /// <summary>Mark matching open vow done when a care deed lands.</summary>
        public static bool Keep(NpcProfile p, NpcProfile aboutWho, string hint)
        {
            if (p == null)
                return false;
            LifeState l = NpcSimStore.Life(p);
            if (l.Vows == null || l.Vows.Count == 0)
                return false;
            string aboutKey = aboutWho != null ? (aboutWho.Key ?? "") : "";
            for (int i = 0; i < l.Vows.Count; i++)
            {
                string row = l.Vows[i];
                if (row == null) continue;
                string text; int due, st; string aboutRow;
                if (!Parse(row, out text, out due, out st, out aboutRow) || st != StateOpen)
                    continue;
                // Reason: profile keys may contain '|'; never Split the about suffix.
                // Empty aboutKey/aboutRow = wildcard; both set must match.
                bool aboutOk = string.IsNullOrEmpty(aboutKey) || string.IsNullOrEmpty(aboutRow) ||
                               aboutRow == aboutKey;
                bool hintOk = string.IsNullOrEmpty(hint) ||
                              text.IndexOf(hint, System.StringComparison.OrdinalIgnoreCase) >= 0;
                if (!hintOk)
                    continue;
                if (!aboutOk && string.IsNullOrEmpty(hint))
                    continue;
                l.Vows[i] = text + "|" + due + "|" + StateKept + "|" + aboutRow;
                string keptText = text;
                NpcMemory.Note(p, "I kept my vow: " + keptText + ".", "vow", 90, "", p.Town);
                if (l.Lessons == null) l.Lessons = new List<string>();
                string lesson = NpcWorldStore.Today() + "|Kept vow: " + keptText;
                if (!l.Lessons.Exists(x => x != null && x.IndexOf("|Kept vow:") >= 0 && x.IndexOf(keptText) >= 0))
                    l.Lessons.Add(lesson);
                return true;
            }
            return false;
        }

        /// <summary>Once a day: open vows past due become broken — Feel, lesson, trust hit if about known.</summary>
        public static int Daily(int today)
        {
            int n = 0;
            List<NpcProfile> all = NpcProfileStore.All();
            if (all == null) return 0;
            for (int i = 0; i < all.Count; i++)
            {
                NpcProfile p = all[i];
                if (p == null || p.Status == "dead") continue;
                n += BreakOverdue(p, today);
            }
            return n;
        }

        /// <summary>Break every open vow on p whose due day has passed. Returns how many broke.</summary>
        public static int BreakOverdue(NpcProfile p, int today)
        {
            if (p == null) return 0;
            LifeState l = NpcSimStore.Life(p);
            if (l.Vows == null || l.Vows.Count == 0) return 0;
            int broke = 0;
            for (int i = 0; i < l.Vows.Count; i++)
            {
                string row = l.Vows[i];
                if (row == null) continue;
                string text; int due, st; string aboutRow;
                if (!Parse(row, out text, out due, out st, out aboutRow) || st != StateOpen)
                    continue;
                if (today <= due)
                    continue;
                l.Vows[i] = text + "|" + due + "|" + StateBroken + "|" + aboutRow;
                broke++;
                NpcFeelings.Feel(p, -8, 6, 4, 10, -4, "broke my vow");
                NpcMemory.Note(p, "I broke my vow: " + text + ".", "vow", 90, "", p.Town);
                if (l.Lessons == null) l.Lessons = new List<string>();
                string lesson = today + "|Broke vow: " + text;
                if (!l.Lessons.Exists(x => x != null && x.IndexOf("|Broke vow:") >= 0 && x.IndexOf(text) >= 0))
                    l.Lessons.Add(lesson);
                NpcSelfImage.FromDeed(p, "broke_vow");
                if (!string.IsNullOrEmpty(aboutRow))
                {
                    NpcProfile about = NpcProfileStore.FindByKey(aboutRow);
                    if (about != null)
                        NpcTiesRich.Shift(p, about, -4, -8, -2, 0, -2, -4, "broke vow");
                }
            }
            if (broke > 0)
            {
                NpcProfileStore.MarkDirty();
                NpcSimStore.MarkDirty();
            }
            return broke;
        }

        /// <summary>text|due|state|aboutKey — aboutKey may contain '|' so only split first three fields.</summary>
        static bool Parse(string row, out string text, out int due, out int state, out string about)
        {
            text = ""; due = 0; state = StateOpen; about = "";
            if (string.IsNullOrEmpty(row))
                return false;
            int p1 = row.IndexOf('|');
            if (p1 < 0) return false;
            int p2 = row.IndexOf('|', p1 + 1);
            if (p2 < 0) return false;
            int p3 = row.IndexOf('|', p2 + 1);
            text = row.Substring(0, p1);
            if (!int.TryParse(row.Substring(p1 + 1, p2 - p1 - 1), out due))
                return false;
            string statePart = p3 < 0 ? row.Substring(p2 + 1) : row.Substring(p2 + 1, p3 - p2 - 1);
            if (!int.TryParse(statePart, out state))
            {
                // Reason: older rows used 0/1 only as bool strings; map unknown to open.
                state = statePart == "1" ? StateKept : StateOpen;
            }
            if (p3 >= 0 && p3 + 1 < row.Length)
                about = row.Substring(p3 + 1);
            return true;
        }

        public static int OpenCount(NpcProfile p)
        {
            if (p == null) return 0;
            LifeState l = NpcSimStore.Life(p);
            if (l.Vows == null) return 0;
            int n = 0;
            for (int i = 0; i < l.Vows.Count; i++)
            {
                string row = l.Vows[i];
                if (row == null) continue;
                string t; int d, st; string ab;
                if (Parse(row, out t, out d, out st, out ab) && st == StateOpen)
                    n++;
            }
            return n;
        }

        public static bool HasKept(NpcProfile p, string hint)
        {
            return HasState(p, hint, StateKept);
        }

        public static bool HasBroken(NpcProfile p, string hint)
        {
            return HasState(p, hint, StateBroken);
        }

        /// <summary>True when an open vow mentions hint and (optional) aboutWho.</summary>
        public static bool HasOpenAbout(NpcProfile p, NpcProfile aboutWho, string hint)
        {
            if (p == null) return false;
            LifeState l = NpcSimStore.Life(p);
            if (l.Vows == null) return false;
            string aboutKey = aboutWho != null ? (aboutWho.Key ?? "") : "";
            for (int i = 0; i < l.Vows.Count; i++)
            {
                string row = l.Vows[i];
                if (row == null) continue;
                string text; int due, st; string aboutRow;
                if (!Parse(row, out text, out due, out st, out aboutRow) || st != StateOpen)
                    continue;
                bool hintOk = string.IsNullOrEmpty(hint) ||
                              text.IndexOf(hint, System.StringComparison.OrdinalIgnoreCase) >= 0;
                bool aboutOk = string.IsNullOrEmpty(aboutKey) || string.IsNullOrEmpty(aboutRow) ||
                               aboutRow == aboutKey;
                if (hintOk && aboutOk)
                    return true;
            }
            return false;
        }

        static bool HasState(NpcProfile p, string hint, int want)
        {
            if (p == null || string.IsNullOrEmpty(hint)) return false;
            LifeState l = NpcSimStore.Life(p);
            if (l.Vows == null) return false;
            for (int i = 0; i < l.Vows.Count; i++)
            {
                string row = l.Vows[i];
                if (row == null) continue;
                string text; int due, st; string about;
                if (!Parse(row, out text, out due, out st, out about) || st != want)
                    continue;
                if (text.IndexOf(hint, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }
    }
}
