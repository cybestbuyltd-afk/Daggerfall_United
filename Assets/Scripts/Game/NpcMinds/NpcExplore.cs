// NPC Minds - OT-H1: exploration leads grounded in real registry places, people, and town history.
// Certainty is stated: fact | rumour | legend. Rumours/legends may be false; places are never invented.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcExplore
    {
        public const string Fact = "fact", Rumour = "rumour", Legend = "legend";
        public const string Open = "open", Done = "done", Failed = "failed", Abandoned = "abandoned";
        // Row: id|day|certainty|truth|placeId|placeName|tellerKey|tellerName|reason|objective|status
        const char Sep = '|';

        /// <summary>Open a lead only when the place is already in the registry.</summary>
        public static int Offer(TownSim ts, NpcProfile teller, RegistryPlace place,
            string certainty, string truth, string reason, string objective)
        {
            if (ts == null || place == null || string.IsNullOrEmpty(place.Name) || place.ProjectId == 0)
                return 0;
            if (!InRegistry(ts, place.ProjectId, place.Name))
                return 0;
            if (ts.Explores == null)
                ts.Explores = new List<string>();
            string cert = NormalizeCert(certainty);
            string tru = NormalizeTruth(truth, cert);
            string why = Clip(reason, 80);
            string goal = Clip(objective, 80);
            if (string.IsNullOrEmpty(why) || string.IsNullOrEmpty(goal))
                return 0;
            int id = ts.NextExploreId++;
            int day = NpcWorldStore.Today();
            string tellerKey = teller != null ? teller.Key : "";
            string tellerName = teller != null ? teller.Name : "someone";
            ts.Explores.Add(id + "" + Sep + day + Sep + cert + Sep + tru + Sep + place.ProjectId + Sep +
                            Safe(place.Name) + Sep + Safe(tellerKey) + Sep + Safe(tellerName) + Sep +
                            Safe(why) + Sep + Safe(goal) + Sep + Open);
            if (teller != null)
                NpcProfileStore.AddMemory(teller, "I spoke of exploring " + place.Name + ": " + goal +
                    " (" + cert + (tru == "false" ? ", may be false" : "") + ").");
            NpcSimStore.MarkDirty();
            return id;
        }

        /// <summary>Fact lead from a done public place plus a real journal/history line when available.</summary>
        public static int OfferFromTown(TownState t, TownSim ts, List<NpcProfile> folk)
        {
            if (ts == null || folk == null)
                return 0;
            NpcCityRegistry.Refresh(ts, folk, NpcWorldStore.Today());
            RegistryPlace place = PickPublic(ts);
            if (place == null)
                return 0;
            // Reason: F-explore-teller — first Knows/CanAct Find ignored Skill and Ambition.
            NpcProfile teller = NpcExploreTellerPick.Among(folk, place.ProjectId);
            string hist = HistoryHint(t, place.Name);
            string reason = !string.IsNullOrEmpty(hist)
                ? "Town record: " + hist
                : place.Name + " stands finished and people wonder what lies about it.";
            string objective = "Look into " + place.Name + " and bring back what you find.";
            return Offer(ts, teller, place, Fact, "true", reason, objective);
        }

        /// <summary>Rumour/legend about a real place; truth may be false and must be presented as uncertain.</summary>
        public static int OfferRumour(TownSim ts, List<NpcProfile> folk, bool asLegend, bool isFalse)
        {
            if (ts == null || folk == null)
                return 0;
            RegistryPlace place = PickPublic(ts);
            if (place == null)
                return 0;
            // Reason: F-explore-teller — rumour teller also ranks Skill+Ambition, not list order.
            NpcProfile teller = NpcExploreTellerPick.Among(folk, 0);
            string cert = asLegend ? Legend : Rumour;
            string truth = isFalse ? "false" : "unknown";
            string reason = asLegend
                ? "An old legend about " + place.Name + " (uncertain)."
                : "A rumour about " + place.Name + " (may be false).";
            string objective = isFalse
                ? "Seek the hidden vault under " + place.Name + " (unverified)."
                : "Check the tale about " + place.Name + ".";
            return Offer(ts, teller, place, cert, truth, reason, objective);
        }

        /// <summary>Player/NPC finishes a lead; consequences are recorded only when status was open.</summary>
        public static bool Complete(TownState t, TownSim ts, int id, bool success)
        {
            int i;
            string[] f = Find(ts, id, out i);
            if (f == null || f[10] != Open)
                return false;
            f[10] = success ? Done : Failed;
            ts.Explores[i] = string.Join("" + Sep, f);
            string place = f[5], teller = f[7], goal = f[9];
            if (t != null)
                NpcWorldStore.Record(t, success
                    ? "The exploration of " + place + " (" + goal + ") was completed; " + teller + " heard the outcome."
                    : "The exploration of " + place + " failed; " + teller + " was told.");
            NpcProfile p = NpcProfileStore.FindByKey(f[6]);
            if (p != null)
                NpcProfileStore.AddMemory(p, success
                    ? "Word returned: the exploration of " + place + " succeeded."
                    : "Word returned: the exploration of " + place + " failed.");
            NpcSimStore.MarkDirty();
            return true;
        }

        public static string PromptLine(string row)
        {
            string[] f = Split(row);
            if (f == null)
                return "";
            string cert = f[2], truth = f[3], place = f[5], teller = f[7], reason = f[8], goal = f[9], status = f[10];
            string doubt = cert == Fact ? "" : cert == Legend ? " (legend, uncertain)" : " (rumour, may be false)";
            if (truth == "false")
                doubt = cert == Fact ? " (claimed as fact but false)" : doubt;
            return teller + " offers to explore " + place + ": " + goal + doubt + " [" + status + "]. Why: " + reason;
        }

        static bool InRegistry(TownSim ts, int id, string name)
        {
            foreach (RegistryPlace e in NpcCityRegistry.Places(ts))
                if (e != null && e.ProjectId == id && e.Name == name)
                    return true;
            return false;
        }

        static RegistryPlace PickPublic(TownSim ts)
        {
            foreach (RegistryPlace e in NpcCityRegistry.Places(ts))
            {
                if (e == null || e.Status != "done" || e.ProjectId == 0 || string.IsNullOrEmpty(e.Name))
                    continue;
                string k = (e.Kind ?? "").ToLowerInvariant();
                if (k.Contains("house") || k.Contains("home"))
                    continue;
                return e;
            }
            foreach (RegistryPlace e in NpcCityRegistry.Places(ts))
                if (e != null && e.Status == "done" && e.ProjectId != 0 && !string.IsNullOrEmpty(e.Name))
                    return e;
            return null;
        }

        static string HistoryHint(TownState t, string placeName)
        {
            if (t == null || t.Journal == null || string.IsNullOrEmpty(placeName))
                return "";
            string low = placeName.ToLowerInvariant();
            for (int i = t.Journal.Count - 1; i >= 0; i--)
            {
                string line = t.Journal[i];
                if (line != null && line.ToLowerInvariant().IndexOf(low) >= 0)
                    return Clip(line, 70);
            }
            return "";
        }

        static string[] Find(TownSim ts, int id, out int index)
        {
            index = -1;
            if (ts == null || ts.Explores == null)
                return null;
            string head = id + "" + Sep;
            for (int i = 0; i < ts.Explores.Count; i++)
            {
                string row = ts.Explores[i];
                if (row == null || !row.StartsWith(head))
                    continue;
                string[] f = Split(row);
                if (f == null)
                    continue;
                index = i;
                return f;
            }
            return null;
        }

        static string[] Split(string row)
        {
            if (string.IsNullOrEmpty(row))
                return null;
            string[] f = row.Split(Sep);
            return f.Length >= 11 ? f : null;
        }

        static string NormalizeCert(string c)
        {
            if (c == Rumour || c == Legend)
                return c;
            return Fact;
        }

        static string NormalizeTruth(string t, string cert)
        {
            if (t == "true" || t == "false" || t == "unknown")
                return t;
            return cert == Fact ? "true" : "unknown";
        }

        static string Safe(string s)
        {
            return (s ?? "").Replace("" + Sep, "/");
        }

        static string Clip(string s, int n)
        {
            if (string.IsNullOrEmpty(s))
                return "";
            s = Safe(s.Trim());
            return s.Length <= n ? s : s.Substring(0, n);
        }

        /// <summary>OT-H1 chord: fact+rumour leads use registry places; fake place rejected; complete records outcome.</summary>
        public static string Test(TownState t, TownSim ts, List<NpcProfile> folk)
        {
            if (ts == null || folk == null || folk.Count < 1)
                return "explore ok=False need town";
            NpcCityRegistry.Refresh(ts, folk, NpcWorldStore.Today());
            if (ts.Explores == null)
                ts.Explores = new List<string>();
            ts.Explores.Clear();
            ts.NextExploreId = 1;

            int factId = OfferFromTown(t, ts, folk);
            bool factOk = factId > 0;
            int factIx;
            string[] fact = Find(ts, factId, out factIx);
            bool grounded = fact != null && InRegistry(ts, int.Parse(fact[4]), fact[5]) && fact[2] == Fact && fact[3] == "true";

            int rumId = OfferRumour(ts, folk, false, true);
            int rumIx;
            string[] rum = Find(ts, rumId, out rumIx);
            bool rumourOk = rum != null && rum[2] == Rumour && rum[3] == "false" && InRegistry(ts, int.Parse(rum[4]), rum[5]);

            var fake = new RegistryPlace { ProjectId = 999999, Name = "Invented Crypt Of Nowhere", Status = "done", Kind = "monument" };
            NpcProfile teller = folk.Find(x => x != null && SocietySim.CanAct(x));
            int fakeId = Offer(ts, teller, fake, Fact, "true", "made up", "find nothing");
            bool noInvent = fakeId == 0;

            bool done = Complete(t, ts, factId, true);
            fact = Find(ts, factId, out factIx);
            bool consequence = done && fact != null && fact[10] == Done;

            string prompt = rum != null ? PromptLine(string.Join("" + Sep, rum)) : "";
            bool labeled = prompt.IndexOf("rumour") >= 0 || prompt.IndexOf("may be false") >= 0;

            bool ok = factOk && grounded && rumourOk && noInvent && consequence && labeled;
            string result = "explore fact=" + factOk + " grounded=" + grounded + " rumour=" + rumourOk +
                            " noInvent=" + noInvent + " done=" + consequence + " labeled=" + labeled + " ok=" + ok;
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "explore_test.txt"), result);
            }
            catch { }
            return result;
        }
    }
}
