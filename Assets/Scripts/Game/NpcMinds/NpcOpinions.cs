// NPC Minds - OT-E2: eligible voters form stored political opinions from known conduct, policy fit,
// public service and ties; ballots follow those opinions (not wealth or "player always wins").
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcOpinions
    {
        // Reason: cand keys may contain '|' — same separator style as NpcCandidacy.
        const string Tag = "|pol|op|";
        const string KeySep = "|>|";

        /// <summary>Adult townsfolk who can act cast one vote; children and the dead are out.</summary>
        public static bool EligibleVoter(NpcProfile p)
        {
            if (p == null || !SocietySim.CanAct(p) || p.Occupation == "child")
                return false;
            return p.Age < 0 || p.Age >= 18;
        }

        /// <summary>Personal policy lean from the voter's life, falling back to the town's top need.</summary>
        public static string PolicyPref(NpcProfile voter, TownSim ts)
        {
            if (voter == null)
                return NpcPolitics.TopNeed(ts);
            LifeState l = NpcSimStore.Life(voter);
            if (l != null && l.Hunger >= 60)
                return NpcPublicWorks.Granary;
            string job = voter.Occupation != null ? voter.Occupation.ToLowerInvariant() : "";
            if (job.IndexOf("merchant") >= 0 || job.IndexOf("trader") >= 0 || job.IndexOf("shop") >= 0)
                return NpcPublicWorks.Market;
            if (job.IndexOf("guard") >= 0 || job.IndexOf("watch") >= 0 || job.IndexOf("soldier") >= 0)
                return NpcPublicWorks.Watchhouse;
            if (job.IndexOf("farmer") >= 0 || job.IndexOf("miller") >= 0)
                return NpcPublicWorks.Farm;
            return NpcPolitics.TopNeed(ts);
        }

        /// <summary>Compute and store this voter's score for a candidate (real known facts only).</summary>
        public static int Form(NpcProfile voter, NpcProfile cand, TownSim ts)
        {
            if (voter == null || cand == null || ts == null)
                return 0;
            LifeState cl = NpcSimStore.Life(cand);
            LifeState vl = NpcSimStore.Life(voter);
            int s = cl.Honesty / 3 + cl.Empathy / 6 + cl.Deeds * 4 + NpcOfficial.OfficeRep(cand) / 2;
            // Reason: small trait tilt so two voters with the same facts still differ.
            if (vl != null)
                s += (vl.Loyalty - 50) / 10 + (vl.Caution - 50) / 12;
            if (voter.Key == cand.Key)
                s += 40;
            if (Close(voter, cand.Name)) s += 35;
            if (Foe(voter, cand.Name)) s -= 50;
            // Reason: F-council-respect — TiesRich respect/trust tip ballots beyond Relations alone.
            s += NpcTiesRich.BallotLean(voter, cand);
            if (voter.Occupation == cand.Occupation) s += 8;
            // Reason: wealth alone must not buy the seat — capped and secondary.
            s += Mathf.Min(8, cand.Gold / 80);
            string pref = PolicyPref(voter, ts);
            string plat = NpcPolitics.PlatformOf(cand);
            if (!string.IsNullOrEmpty(plat) && plat == pref)
                s += 18;
            else if (!string.IsNullOrEmpty(plat) && plat == NpcPolitics.TopNeed(ts))
                s += 10;
            string conduct = NpcOfficial.Conduct(cand);
            if (conduct == NpcOfficial.Corrupt) s -= 20;
            else if (conduct == NpcOfficial.Honest) s += 12;
            if (ts.History != null)
                foreach (string h in ts.History)
                {
                    if (h == null || !h.Contains(cand.Name))
                        continue;
                    if (h.Contains("|defence|") || h.Contains("|built|"))
                        s += 10;
                    if (h.Contains("|crime|") && h.Contains("purse"))
                        s -= 35;
                }
            Store(voter, cand.Key, s, ReasonLine(cand, pref, plat, conduct));
            return s;
        }

        /// <summary>Stored opinion if present, else Form. Ballots call this.</summary>
        public static int Score(NpcProfile voter, NpcProfile cand, TownSim ts)
        {
            if (voter == null || cand == null)
                return int.MinValue / 4;
            int stored;
            if (TryGet(voter, cand.Key, out stored))
                return stored;
            return Form(voter, cand, ts);
        }

        /// <summary>New evidence shifts a stored opinion (discussion, crime, finished works).</summary>
        public static void Hear(NpcProfile voter, NpcProfile cand, int delta, string why)
        {
            if (voter == null || cand == null || delta == 0)
                return;
            int cur;
            if (!TryGet(voter, cand.Key, out cur))
                cur = 50;
            int next = Mathf.Clamp(cur + delta, -80, 120);
            string reason = string.IsNullOrEmpty(why) ? "new evidence" : why.Replace("|", "/");
            Store(voter, cand.Key, next, reason);
            if (Mathf.Abs(delta) >= 8)
                NpcProfileStore.AddMemory(voter, "My view of " + cand.Name + " changed: " + reason + ".");
        }

        /// <summary>Refresh opinions for every eligible voter toward each candidate before a ballot.</summary>
        public static void Prepare(List<NpcProfile> voters, List<NpcProfile> candidates, TownSim ts)
        {
            if (voters == null || candidates == null || ts == null)
                return;
            foreach (NpcProfile v in voters)
            {
                if (!EligibleVoter(v))
                    continue;
                foreach (NpcProfile c in candidates)
                    if (c != null)
                        Form(v, c, ts);
            }
        }

        static void Store(NpcProfile voter, string candKey, int score, string reason)
        {
            LifeState l = NpcSimStore.Life(voter);
            if (l.Lessons == null)
                l.Lessons = new List<string>();
            l.Lessons.RemoveAll(x => IsRowFor(x, candKey));
            if (reason == null) reason = "";
            reason = reason.Replace("|", "/");
            l.Lessons.Add(NpcWorldStore.Today() + Tag + score + "|" + reason + KeySep + candKey);
            NpcSimStore.MarkDirty();
        }

        static bool TryGet(NpcProfile voter, string candKey, out int score)
        {
            score = 0;
            LifeState l = NpcSimStore.Life(voter);
            if (l.Lessons == null || string.IsNullOrEmpty(candKey))
                return false;
            foreach (string row in l.Lessons)
            {
                if (!IsRowFor(row, candKey))
                    continue;
                int k = row.IndexOf(KeySep);
                if (k < 0) continue;
                string head = row.Substring(0, k);
                int t = head.IndexOf(Tag);
                if (t < 0) continue;
                string rest = head.Substring(t + Tag.Length);
                string[] parts = rest.Split('|');
                if (parts.Length > 0 && int.TryParse(parts[0], out score))
                    return true;
            }
            return false;
        }

        static bool IsRowFor(string row, string candKey)
        {
            if (row == null || row.IndexOf(Tag) < 0)
                return false;
            int k = row.IndexOf(KeySep);
            if (k < 0)
                return false;
            return row.Substring(k + KeySep.Length) == candKey;
        }

        static string ReasonLine(NpcProfile cand, string pref, string plat, string conduct)
        {
            if (conduct == NpcOfficial.Corrupt)
                return "known corrupt in office";
            if (!string.IsNullOrEmpty(plat) && plat == pref)
                return "platform matches my need (" + pref + ")";
            if (NpcOfficial.OfficeRep(cand) >= 70)
                return "strong public standing";
            LifeState cl = NpcSimStore.Life(cand);
            if (cl.Honesty >= 70 && cl.Deeds >= 2)
                return "honest record of deeds";
            return "mixed standing";
        }

        static bool Close(NpcProfile p, string name)
        {
            return p.Spouse == name || Tied(p, name, "friend", "family", "sweetheart", "parent", "child", "sibling");
        }

        static bool Foe(NpcProfile p, string name)
        {
            return Tied(p, name, "enemy", "rival");
        }

        static bool Tied(NpcProfile p, string name, params string[] kinds)
        {
            if (p.Relations == null || string.IsNullOrEmpty(name))
                return false;
            foreach (string r in p.Relations)
                foreach (string k in kinds)
                    if (r != null && r.Equals(k + ": " + name, System.StringComparison.OrdinalIgnoreCase))
                        return true;
            return false;
        }

        /// <summary>OT-E2 chord: honesty beats gold; opinions store+shift; child blocked; player not auto-picked.</summary>
        public static string Test(TownState t, TownSim ts, List<NpcProfile> folk)
        {
            if (t == null || ts == null || folk == null || folk.Count < 3)
                return "opinions ok=False need folk";
            NpcProfile crook = null, saint = null, voter = null, child = null;
            foreach (NpcProfile p in folk)
            {
                if (p == null) continue;
                if (child == null && p.Occupation == "child") child = p;
                if (NpcPlayerCouncil.IsPlayerKey(p.Key) || !EligibleVoter(p))
                    continue;
                // Reason: crook/saint/voter must all be eligible adults so voterIn is a real check.
                if (crook == null) { crook = p; continue; }
                if (saint == null) { saint = p; continue; }
                if (voter == null) voter = p;
            }
            if (crook == null || saint == null || voter == null)
                return "opinions ok=False short nEligible";
            LifeState cl = NpcSimStore.Life(crook);
            cl.Honesty = 15; cl.Generosity = 15; cl.Deeds = 0;
            NpcOfficial.SetRepPublic(crook, 20);
            crook.Gold = 900;
            LifeState sl = NpcSimStore.Life(saint);
            sl.Honesty = 90; sl.Generosity = 80; sl.Deeds = 6;
            NpcOfficial.SetRepPublic(saint, 75);
            saint.Gold = 8;
            NpcPolitics.SetPlayerPlatform(saint, PolicyPref(voter, ts));
            NpcPolitics.SetPlayerPlatform(crook, "gold for the rich");
            int sCrook = Form(voter, crook, ts);
            int sSaint = Form(voter, saint, ts);
            bool honestyWins = sSaint > sCrook;
            bool childOut = child == null || !EligibleVoter(child);
            bool voterIn = EligibleVoter(voter);
            int before = sSaint;
            Hear(voter, saint, -15, "failed to fund the cistern");
            int after;
            TryGet(voter, saint.Key, out after);
            bool shifted = after < before;
            // Reason: re-form after hear so Score reads the stored hit.
            int pickSaint = Score(voter, saint, ts);
            int pickCrook = Score(voter, crook, ts);
            bool ballotFollows = pickSaint > pickCrook;
            NpcProfile player = NpcPlayerCouncil.AsProfile(t, ts);
            player.Gold = 5000;
            LifeState pl = NpcSimStore.Life(player);
            pl.Honesty = 40; pl.Deeds = 0;
            NpcOfficial.SetRepPublic(player, 40);
            NpcPolitics.SetPlayerPlatform(player, "pave dirt roads");
            int sPlayer = Form(voter, player, ts);
            // Reason: wealth/player status alone must not beat the honest poor candidate.
            bool noAutoPlayer = sPlayer < sSaint;
            bool ok = honestyWins && childOut && voterIn && shifted && ballotFollows && noAutoPlayer;
            string result = "opinions honesty=" + honestyWins + " childOut=" + childOut + " voterIn=" + voterIn +
                            " shifted=" + shifted + " ballot=" + ballotFollows + " noAuto=" + noAutoPlayer +
                            " scores=" + sSaint + "/" + sCrook + "/" + sPlayer + " ok=" + ok;
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(Path.Combine(dir, "opinions_test.txt"), result);
            }
            catch { }
            return result;
        }
    }
}
