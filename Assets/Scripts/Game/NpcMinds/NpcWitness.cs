// NPC Minds - witnesses: townsfolk who see the player commit a crime remember it themselves, even when
// the watch never catches on. Each decides as fits them: keep quiet, confront, demand silence money, or
// report it days later.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace NpcMinds
{
    public static class NpcWitness
    {
        const float SeeOutdoors = 25f, SeeIndoors = 15f;
        const int MaxWitnesses = 3, FreshDays = 4, ReportPercent = 30, MaxHush = 100, HushPerLevel = 25;
        const string Open = "open", Silenced = "silenced", Reported = "reported";

        /// <summary>Called when the game records a crime by the player.</summary>
        public static void OnCrime(PlayerEntity.Crimes crime)
        {
            try
            {
                GameManager gm = GameManager.Instance;
                if (gm.PlayerObject == null || gm.PlayerEnterExit.IsPlayerInsideDungeon || !gm.PlayerGPS.CurrentLocation.Loaded)
                    return;
                string crimeName = crime.ToString().Replace('_', ' ').ToLowerInvariant();
                string town = gm.PlayerGPS.CurrentLocation.Name;
                string region = gm.PlayerGPS.CurrentRegionName;
                string place = gm.PlayerEnterExit.IsPlayerInsideBuilding && !string.IsNullOrEmpty(gm.PlayerEnterExit.BuildingDiscoveryData.displayName)
                    ? gm.PlayerEnterExit.BuildingDiscoveryData.displayName : town;
                // Reason: T3.04 - one ledger id for the incident; all witnesses and later reports share it.
                int ledgerId = NpcLedger.Record("crime", "witnessed", "", "player", region, town,
                    "player committed " + crimeName + " at " + place, "seen by townsfolk", 0, place);
                int seen = 0;
                foreach (NpcTarget t in Onlookers())
                {
                    if (seen >= MaxWitnesses)
                        break;
                    NpcProfile p = NpcProfileStore.GetOrCreate(t);
                    if (p.Status == "dead")
                        continue;
                    Remember(p, crime, crimeName, place, ledgerId);
                    seen++;
                }
                if (seen > 0)
                    NpcProfileStore.MarkDirty(); // Reason: witness batch must not dump Profiles mid-tick.
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds witnesses: " + ex.Message);
            }
        }

        static void Remember(NpcProfile p, PlayerEntity.Crimes crime, string crimeName, string place, int ledgerId)
        {
            // Reason: T3.04 - same incident must not hit disposition or memory twice on one person.
            if (AlreadySaw(p, ledgerId))
                return;
            int hit = crime == PlayerEntity.Crimes.Murder ? -45 : crime == PlayerEntity.Crimes.Assault ? -30 :
                      crime == PlayerEntity.Crimes.Trespassing ? -8 : -20;
            p.Seeded = true;
            p.Disposition = Mathf.Clamp(p.Disposition + hit, -100, 100);
            p.Witnessed.Add(NpcProfileStore.CurrentDay() + "|" + crimeName + "|" + place + "|" + Open + "|" + ledgerId);
            NpcProfileStore.TrimList(p.Witnessed, 4);
            // Reason: T3.01 - eyewitness memory is structured with source=witness and place of the crime.
            NpcMemory.Note(p, "I saw it with my own eyes: the stranger committed " + crimeName + " at " + place + ".",
                "witness", 100, ledgerId > 0 ? ("E" + ledgerId) : "", place);
            NpcFeelings.Feel(p, 0, 20, crime == PlayerEntity.Crimes.Murder ? 50 : 25, 5, 0, "I saw the stranger commit " + crimeName);
            NpcTreatment.Note(p, NpcTreatment.SawCrime, hit / 2, "did this before your eyes: " + crimeName + " at " + place);
        }

        static bool AlreadySaw(NpcProfile p, int ledgerId)
        {
            if (p == null || ledgerId <= 0 || p.Witnessed == null)
                return false;
            foreach (string w in p.Witnessed)
            {
                string[] parts = w.Split('|');
                int id;
                if (parts.Length >= 5 && int.TryParse(parts[4], out id) && id == ledgerId)
                    return true;
            }
            return false;
        }

        /// <summary>Walkers (outdoors) or house and shop people (indoors) who can see the player.</summary>
        static List<NpcTarget> Onlookers()
        {
            var list = new List<NpcTarget>();
            GameManager gm = GameManager.Instance;
            Vector3 eye = gm.MainCamera.transform.position;
            int mask = ~(1 << LayerMask.NameToLayer("Player"));
            if (gm.PlayerEnterExit.IsPlayerInside)
            {
                foreach (StaticNPC npc in DaggerfallWorkshop.ActiveGameObjectDatabase.GetActiveStaticNPCs())
                {
                    if (npc == null || !npc.gameObject.activeInHierarchy || Vector3.Distance(npc.transform.position, eye) > SeeIndoors)
                        continue;
                    if (!Physics.Linecast(npc.transform.position + Vector3.up * 0.8f, eye, mask))
                        list.Add(NpcTarget.FromStatic(npc));
                }
                return list;
            }
            foreach (GameObject go in ActiveGameObjectDatabase.GetActiveCivilianMobileObjects())
            {
                MobilePersonNPC npc = go != null ? go.GetComponent<MobilePersonNPC>() : null;
                if (npc == null || npc.IsGuard || !go.activeInHierarchy || Vector3.Distance(go.transform.position, eye) > SeeOutdoors)
                    continue;
                if (!Physics.Linecast(go.transform.position + Vector3.up * 0.8f, eye, mask))
                    list.Add(NpcTarget.FromMobile(npc));
            }
            return list;
        }

        /// <summary>Prompt lines: crimes this NPC saw that are not settled yet.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            string seen = OpenCrimes(p);
            if (seen.Length == 0)
                return;
            sb.Append("You personally WITNESSED the player commit: ").Append(seen).Append(". Nobody had to tell you - you saw it. ")
              .Append("Decide as fits who you are: keep quiet out of fear, confront them, demand money for your silence ")
              .Append("(only if you are greedy or bold: say your price, and only once the player agrees to pay use action \"hush_money\" with gift_gold = the price), ")
              .Append("or refuse and threaten to tell the watch (call_guards).\n");
        }

        public static void Rules(StringBuilder sb)
        {
            sb.Append(", \"hush_money\" (the player agreed to pay you to keep quiet about a crime you witnessed; gift_gold = the amount)");
        }

        public static bool HasOpen(NpcProfile p)
        {
            return OpenCrimes(p).Length > 0;
        }

        /// <summary>The player pays for silence: gold changes hands and the witness keeps quiet.</summary>
        public static string HushMoney(NpcProfile p, NpcReply r, string playerLine)
        {
            if (!HasOpen(p))
                return "";
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            int cap = MaxHush + pe.Level * HushPerLevel;
            int agreed = NpcSkillCheck.AgreedGold(p, playerLine, r.GiftGold);
            if (agreed <= 0)
                return "(" + p.Name + " waits for you to agree to a price.)";
            int amount = Mathf.Clamp(agreed, 10, cap);
            if (pe.GoldPieces < amount)
                return "(You do not have the " + amount + " gold " + p.Name + " wants.)";
            pe.GoldPieces -= amount;
            p.Gold += amount;
            SetAll(p, Silenced);
            p.Disposition = Mathf.Clamp(p.Disposition + 5, -100, 100);
            NpcProfileStore.AddMemory(p, "The stranger paid me " + amount + " gold to keep quiet about what I saw.");
            return "(You pay " + p.Name + " " + amount + " gold for " + NpcRomance.Her(p) + " silence.)";
        }

        /// <summary>One town day: witnesses who still resent the player may go to the watch.</summary>
        public static void Day(TownState t, List<NpcProfile> folk, int day, System.Random rng)
        {
            foreach (NpcProfile p in folk)
            {
                if (!SocietySim.CanAct(p) || p.Disposition > -20 || !HasOpen(p) || rng.Next(100) >= ReportPercent)
                    continue;
                ReportToWatch(t, p);
            }
        }

        /// <summary>Reason: T3.04 - report text always; standing+legal only on the first ledger hit.</summary>
        public static bool ReportToWatch(TownState t, NpcProfile p)
        {
            if (t == null || p == null || !HasOpen(p))
                return false;
            string crimes = OpenCrimes(p);
            int lid = FirstOpenLedger(p);
            SetAll(p, Reported);
            NpcProfileStore.AddMemory(p, "I told the watch what I saw the stranger do.");
            bool first = NpcWorldStore.TakeIncidentHit(t, lid, -6);
            NpcWorldStore.AddGossip(t, p.Name + " went to the watch and swore the stranger committed " + crimes + ".", 0);
            if (first)
                LegalHit(t.Region, 5);
            return first;
        }

        /// <summary>
        /// Lowers the player's standing with the law of the region where it happened. Reason: the player's current region
        /// was hit instead, so a crime reported in one region could ruin their name in another.
        /// </summary>
        public static void LegalHit(string regionName, int amount)
        {
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            if (pe == null || pe.RegionData == null || string.IsNullOrEmpty(regionName))
                return;
            int region = DaggerfallWorkshop.DaggerfallUnity.Instance.ContentReader.MapFileReader.GetRegionIndex(regionName);
            if (region >= 0 && region < pe.RegionData.Length)
                pe.RegionData[region].LegalRep = (short)Mathf.Clamp(pe.RegionData[region].LegalRep - amount, -100, 100);
        }

        /// <summary>True when this witness would walk up to the player about it (bold people, recent crimes).</summary>
        public static bool WantsToConfront(NpcProfile p)
        {
            // Reason: one confrontation per few hours, not every time they pass the player.
            if (!HasOpen(p) || (p.LastMetMinute >= 0 && NpcProfileStore.CurrentMinute() - p.LastMetMinute < 360))
                return false;
            return NpcThreats.IsBrave(p) || NpcFeelings.IsHotHeaded(p) || (p.Personality ?? "").Contains("greedy");
        }

        static string OpenCrimes(NpcProfile p)
        {
            int today = NpcProfileStore.CurrentDay();
            var crimes = new List<string>();
            foreach (string w in p.Witnessed)
            {
                string[] parts = w.Split('|');
                int day;
                // Reason: T3.04 - 5 fields include ledger id; older saves still have 4.
                if (parts.Length >= 4 && parts[3] == Open && int.TryParse(parts[0], out day) && today - day <= FreshDays * 4)
                    crimes.Add(parts[1] + " at " + parts[2] + (today - day <= FreshDays ? " (days ago: " + (today - day) + ")" : ""));
            }
            return string.Join("; ", crimes.ToArray());
        }

        static int FirstOpenLedger(NpcProfile p)
        {
            if (p == null || p.Witnessed == null)
                return 0;
            foreach (string w in p.Witnessed)
            {
                string[] parts = w.Split('|');
                int id;
                if (parts.Length >= 5 && parts[3] == Open && int.TryParse(parts[4], out id))
                    return id;
            }
            return 0;
        }

        static void SetAll(NpcProfile p, string state)
        {
            for (int i = 0; i < p.Witnessed.Count; i++)
            {
                string[] parts = p.Witnessed[i].Split('|');
                if (parts.Length >= 4 && parts[3] == Open)
                {
                    string lid = parts.Length >= 5 ? "|" + parts[4] : "";
                    p.Witnessed[i] = parts[0] + "|" + parts[1] + "|" + parts[2] + "|" + state + lid;
                }
            }
        }

        /// <summary>T3.04 chord: same ledger hits disposition once; two reports move standing/legal once.</summary>
        public static string TestPenalty(TownState t, List<NpcProfile> folk)
        {
            string result = "penalty ok=False";
            try
            {
                if (t == null || folk == null || folk.Count < 2)
                {
                    result = "penalty ok=False need folk";
                    return WritePenalty(result);
                }
                NpcProfile a = folk.Find(x => x != null && SocietySim.CanAct(x));
                NpcProfile b = folk.Find(x => x != null && x != a && SocietySim.CanAct(x));
                if (a == null || b == null)
                {
                    result = "penalty ok=False need two";
                    return WritePenalty(result);
                }
                int lid = NpcLedger.Record("crime", "witnessed", "", "player", t.Region, t.Town,
                    "test assault at square", "chord", 0, t.Town);
                int dispA = a.Disposition;
                Remember(a, PlayerEntity.Crimes.Assault, "assault", t.Town, lid);
                Remember(a, PlayerEntity.Crimes.Assault, "assault", t.Town, lid);
                bool onceDisp = a.Disposition == Mathf.Clamp(dispA - 30, -100, 100);
                bool oneMem = a.Witnessed.FindAll(w => w != null && w.Contains("|" + lid)).Count == 1;
                a.Disposition = -40;
                b.Disposition = -40;
                Remember(b, PlayerEntity.Crimes.Assault, "assault", t.Town, lid);
                if (t.IncidentHits == null)
                    t.IncidentHits = new List<int>();
                t.IncidentHits.RemoveAll(id => id == lid);
                int stand0 = t.Standing;
                bool first = ReportToWatch(t, a);
                bool second = ReportToWatch(t, b);
                bool oneHit = first && !second;
                bool standOnce = t.Standing == Mathf.Clamp(stand0 - 6, -100, 100);
                bool listed = t.IncidentHits != null && t.IncidentHits.Contains(lid);
                bool ok = onceDisp && oneMem && oneHit && standOnce && listed;
                result = "penalty onceDisp=" + onceDisp + " oneMem=" + oneMem + " oneHit=" + oneHit +
                    " standOnce=" + standOnce + " listed=" + listed + " ok=" + ok;
            }
            catch (Exception ex)
            {
                result = "penalty ok=False err=" + (ex.Message != null ? ex.Message : "ex");
            }
            return WritePenalty(result);
        }

        static string WritePenalty(string result)
        {
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "penalty_test.txt"), result);
            }
            catch { }
            return result;
        }
    }
}
