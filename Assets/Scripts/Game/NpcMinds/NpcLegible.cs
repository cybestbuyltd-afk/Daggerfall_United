// NPC Minds - T7.08 journal legibility: what the player journal shows is confirmed, reported or disputed;
// private secrets and distant private memories stay out of the normal journal. City overview is the
// inspection view with full town books.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcLegible
    {
        public const string Confirmed = "confirmed", Reported = "reported", Disputed = "disputed";

        /// <summary>A memory the player journal may show: about the player, a known secret, or a public deed wording.</summary>
        public static bool PlayerFacing(NpcProfile p, string memory)
        {
            if (string.IsNullOrEmpty(memory))
                return false;
            string m = memory.ToLowerInvariant();
            if (m.Contains("stranger") || m.Contains("player") || m.Contains("you "))
                return true;
            if (p != null && p.SecretKnown && !string.IsNullOrEmpty(p.Secret) &&
                m.Contains(p.Secret.ToLowerInvariant()))
                return true;
            // Reason: public town-facing memories (feasts, elections, hire) are fair; private gold counts are not.
            if (m.Contains("council") || m.Contains("feast") || m.Contains("hired") || m.Contains("lease") ||
                m.Contains("petition") || m.Contains("watch") || m.Contains("married") || m.Contains("born"))
                return true;
            return false;
        }

        /// <summary>Drop private NPC memories from a people journal entry.</summary>
        public static void FilterPersonNotes(JEntry e, NpcProfile p)
        {
            if (e == null || p == null || e.Updates == null)
                return;
            e.Updates.RemoveAll(u => u == null || !PlayerFacing(p, u.Text));
        }

        /// <summary>Town books the player was not told: show as reported, not as hard facts with exact counts.</summary>
        public static void SoftenCityBooks(JEntry e, TownSim t, bool metCouncillor)
        {
            if (e == null || t == null)
                return;
            if (metCouncillor)
            {
                e.Confirm = "Confirmed - a councillor told you, or you sit with the books";
                e.Status = JStatus.Confirmed;
                return;
            }
            // Reason: exact purse/tax without meeting the council is inspection data - keep summary, soften certainty.
            e.Facts.RemoveAll(f => f.Key == "Town purse" || f.Key == "Food in the market" || f.Key == "Granary" ||
                                   f.Key == "Extra watch" || f.Key == "Tax");
            e.Fact("Town books", "Not opened to you yet - ask a councillor, or use City overview (inspection)");
            e.Confirm = "Reported - you have not sat with the council books";
            e.Status = JStatus.Reported;
            e.StatusText = "Heard of";
        }

        /// <summary>Mark hearsay that clashes with a confirmed same-town event as disputed.</summary>
        public static void MarkDisputes(List<JEntry> all)
        {
            if (all == null)
                return;
            var confirmed = new List<JEntry>();
            foreach (JEntry e in all)
                if (e != null && e.Cat == JCat.Events && e.Status == JStatus.Confirmed)
                    confirmed.Add(e);
            foreach (JEntry e in all)
            {
                if (e == null || e.Cat != JCat.Events || e.Status != JStatus.Reported)
                    continue;
                string title = (e.Title ?? "").ToLowerInvariant();
                foreach (JEntry c in confirmed)
                {
                    if (c.Location != e.Location)
                        continue;
                    string ct = (c.Title ?? "").ToLowerInvariant();
                    // Reason: "no one drove them off" vs "drove the bandits off" - same topic, opposite claim.
                    bool banditClash = (title.Contains("bandit") && ct.Contains("bandit")) &&
                        ((title.Contains("no one") || title.Contains("nobody")) != (ct.Contains("no one") || ct.Contains("nobody")));
                    bool denyVsDo = title.Contains("nothing happened") && ct.Length > 10;
                    if (banditClash || denyVsDo)
                    {
                        e.Status = JStatus.Disputed;
                        e.StatusText = "Disputed";
                        e.Confirm = "Disputed - other records in " + e.Location + " do not agree";
                        NpcHandover.Dbg("H242", "journal disputed", "{\"title\":" + NpcHandover.Q(e.Title) +
                            ",\"vs\":" + NpcHandover.Q(c.Title) + "}");
                        break;
                    }
                }
            }
        }

        public static bool MetCouncillor(TownSim t)
        {
            if (t == null || t.Council == null)
                return false;
            foreach (string key in t.Council)
            {
                NpcProfile p = NpcProfileStore.FindByKey(key);
                if (p != null && p.TimesMet > 0)
                    return true;
            }
            return false;
        }

        /// <summary>T7.08: private memory filtered; city books softened; disputed tagged; inspection separate.</summary>
        public static string TestLegible(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null || folk.Count < 1)
                return "need town";
            NpcProfile p = folk.Find(x => x != null) ?? folk[0];
            p.Memories.Add("I hid 40 gold under my floorboards.");
            p.Memories.Add("The stranger donated 20 gold to the town.");
            var e = new JEntry { Id = "test:person", Cat = JCat.People, Title = p.Name };
            e.Note(-1, "What " + p.Name + " remembers: I hid 40 gold under my floorboards.");
            e.Note(-1, "What " + p.Name + " remembers: The stranger donated 20 gold to the town.");
            FilterPersonNotes(e, p);
            bool filtered = e.Updates.Count == 1 && e.Updates[0].Text.Contains("stranger");

            var city = new JEntry { Id = "test:city", Cat = JCat.City, Title = "Council of " + t.Town };
            city.Fact("Town purse", ts.Purse + " gold");
            city.Fact("Tax", "5%");
            SoftenCityBooks(city, ts, false);
            bool soft = city.Status == JStatus.Reported && !city.Facts.Exists(f => f.Key == "Town purse");

            var all = new List<JEntry>
            {
                new JEntry { Id = "c1", Cat = JCat.Events, Status = JStatus.Confirmed, Title = "They drove the bandits off the road", Location = t.Town },
                new JEntry { Id = "r1", Cat = JCat.Events, Status = JStatus.Reported, Title = "Nobody drove the bandits off; no one came", Location = t.Town, Confirm = "reported" }
            };
            MarkDisputes(all);
            bool disputed = all[1].Status == JStatus.Disputed;

            List<string> insp = NpcCityOverview.Page(t, 0);
            bool inspection = insp != null && insp.Count > 0 &&
                (insp[0].IndexOf("Inspection", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                 string.Join(" ", insp.ToArray()).IndexOf("purse", System.StringComparison.OrdinalIgnoreCase) >= 0);

            bool ok = filtered && soft && disputed && inspection;
            NpcHandover.Dbg("H242", "legible test", "{\"filtered\":" + NpcHandover.B(filtered) +
                ",\"soft\":" + NpcHandover.B(soft) + ",\"disputed\":" + NpcHandover.B(disputed) +
                ",\"inspection\":" + NpcHandover.B(inspection) + ",\"ok\":" + NpcHandover.B(ok) + "}");
            return "filtered=" + filtered + " soft=" + soft + " disputed=" + disputed +
                   " inspection=" + inspection + " ok=" + ok;
        }
    }
}
