// NPC Minds - the check of grounded talk (fixes.md item 3), run by the "-npctalk" launcher on a copy of the town.
// Reason: "does a person describe the room they stand in, and nothing else" can only be answered by standing in a
// real room and asking. The launcher walks the player into real buildings of the loaded town; here the people found
// in them are asked "Describe the area." and then "I'm looking for the way out." through the same NpcBrain.Ask a
// real talk uses, and every reply is read against what the game really holds: the room's things, the real door,
// the family on record. Nothing is applied to the living town (NpcChordSandbox), and no save is written.
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcTalkCheck
    {
        public const string AskArea = "Describe the area.", AskOut = "I'm looking for the way out.";
        public const string AskSelf = "Before I go - tell me about yourself. What do you work for?";
        public const string Open = "open", Wary = "wary", BusyWork = "busy";
        /// <summary>The most buildings one run walks into while it looks for the three people.</summary>
        public const int MaxStops = 14;

        class Stop
        {
            public DaggerfallStaticDoors Owner;
            public StaticDoor Door;
            public float Far;
            public bool House;
        }

        static readonly StringBuilder log = new StringBuilder();
        static bool failed, skipped;
        static string region, town;
        static List<Stop> stops = new List<Stop>();
        static readonly Dictionary<string, StaticNPC> bodies = new Dictionary<string, StaticNPC>();
        static readonly List<string> asked = new List<string>();

        internal static void Say(string line)
        {
            log.Append(line).Append('\n');
        }

        internal static void Check(string what, bool ok, string detail)
        {
            failed |= !ok;
            Say("check '" + what + "': " + (ok ? "PASS" : "FAIL") + " - " + detail);
        }

        internal static void NotRun(string what, string why)
        {
            skipped = true;
            Say("check '" + what + "': NOT RUN - " + why);
        }

        public static string Result()
        {
            return log + "Result: " + (failed ? "FAILED" : skipped ? "ALL PASS for the checks that ran - part was NOT RUN, see the lines above" : "ALL PASS");
        }

        /// <summary>Before anything else: a fresh report for this town.</summary>
        public static void Start(string r, string t)
        {
            log.Length = 0;
            failed = skipped = false;
            region = r;
            town = t;
            stops = new List<Stop>();
            asked.Clear();
            selfSaid.Clear();
        }

        /// <summary>Step 1, from the street: the doors of the town that lead to people, nearest first.</summary>
        public static bool Setup()
        {
            stops = new List<Stop>();
            GameManager gm = GameManager.Instance;
            DaggerfallLocation loc = gm.StreamingWorld != null ? gm.StreamingWorld.CurrentPlayerLocationObject : null;
            BuildingDirectory dir = gm.StreamingWorld != null ? gm.StreamingWorld.GetCurrentBuildingDirectory() : null;
            if (loc == null || dir == null || loc.StaticDoorCollections == null)
                return false;
            Vector3 at = gm.PlayerObject.transform.position;
            var seen = new HashSet<int>();
            foreach (DaggerfallStaticDoors collection in loc.StaticDoorCollections)
            {
                if (collection == null || collection.Doors == null)
                    continue;
                foreach (StaticDoor d in collection.Doors)
                {
                    BuildingSummary b;
                    DFLocation where;
                    if (d.doorType != DoorTypes.Building || seen.Contains(d.buildingKey) || NpcSiteLabels.Find(d.buildingKey) != null ||
                        !dir.GetBuildingSummary(d.buildingKey, out b))
                        continue;
                    DFBlock.RmbBlockPeopleRecord[] people = NpcLookLayout.PeopleOf(region, town, d.buildingKey, out where);
                    if (people == null || people.Length == 0)
                        continue;
                    seen.Add(d.buildingKey);
                    Vector3 pos = collection.transform.rotation * d.buildingMatrix.MultiplyPoint3x4(d.centre) + collection.transform.position;
                    stops.Add(new Stop { Owner = collection, Door = d, Far = Vector3.Distance(pos, at), House = NpcSiteDoors.IsResidence(d.buildingKey) });
                }
            }
            stops.Sort((a, b) => a.Far.CompareTo(b.Far));
            int houses = stops.FindAll(x => x.House).Count;
            Say("town " + town + ": " + stops.Count + " buildings with people of the game's own in reach (" + houses + " houses, " + (stops.Count - houses) + " shops and halls)");
            return stops.Count > 0;
        }

        public static int Stops { get { return stops.Count; } }

        public static bool StopIsHouse(int i)
        {
            return i >= 0 && i < stops.Count && stops[i].House;
        }

        /// <summary>Step 2: through the door of one of those buildings, as the game itself lets the player in.</summary>
        public static bool Enter(int i)
        {
            try
            {
                GameManager gm = GameManager.Instance;
                Stop s = stops[i];
                PlayerGPS.DiscoveredBuilding db;
                gm.PlayerGPS.DiscoverBuilding(s.Door.buildingKey);
                if (!gm.PlayerGPS.GetDiscoveredBuilding(s.Door.buildingKey, out db))
                    return false;
                gm.PlayerEnterExit.BuildingDiscoveryData = db;
                gm.PlayerEnterExit.IsPlayerInsideOpenShop = false;
                gm.PlayerEnterExit.IsPlayerInsideTavern = false;
                gm.PlayerEnterExit.IsPlayerInsideResidence = s.House;
                gm.PlayerEnterExit.TransitionInterior(s.Owner.transform, s.Door, true, false);
                return true;
            }
            catch (Exception ex)
            {
                Say("could not enter stop " + i + ": " + ex.Message);
                return false;
            }
        }

        public static bool Leave()
        {
            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            if (!pee.IsPlayerInsideBuilding)
                return false;
            pee.TransitionExterior(true);
            return true;
        }

        /// <summary>Step 3: the grown people standing in this building who were not asked yet.</summary>
        public static List<NpcProfile> PeopleHere()
        {
            var here = new List<NpcProfile>();
            bodies.Clear();
            foreach (StaticNPC n in ActiveGameObjectDatabase.GetActiveStaticNPCs())
            {
                if (n == null || !n.isActiveAndEnabled)
                    continue;
                NpcProfile p = NpcBody.ProfileOf(n);
                if (p == null)
                {
                    NpcTarget target = NpcTarget.FromStatic(n);
                    p = target != null && !string.IsNullOrEmpty(target.Key) ? NpcProfileStore.GetOrCreate(target) : null;
                }
                if (p == null || NpcLifeStage.IsChild(p) || p.Occupation == "child" || asked.Contains(p.Key) || bodies.ContainsKey(p.Key))
                    continue;
                bodies[p.Key] = n;
                here.Add(p);
            }
            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            Say("in " + pee.BuildingDiscoveryData.displayName + " (door " + pee.BuildingDiscoveryData.buildingKey + ", the interior is " + pee.BuildingType +
                ", the map calls it " + pee.BuildingDiscoveryData.buildingType + "): " + here.Count + " grown people standing here who were not asked yet");
            return here;
        }

        /// <summary>The player steps up to the person and faces them, as in a real talk.</summary>
        public static void Stand(NpcProfile p)
        {
            StaticNPC n;
            GameManager gm = GameManager.Instance;
            if (p == null || !bodies.TryGetValue(p.Key, out n) || n == null)
                return;
            Vector3 npc = n.transform.position;
            Vector3 first = gm.PlayerObject.transform.position - npc;
            first.y = 0f;
            if (first.sqrMagnitude < 0.01f)
                first = Vector3.forward;
            first.Normalize();
            for (int i = 0; i < 8; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i * 45f, 0f) * first;
                Vector3 spot = npc + dir * 1.4f;
                // Reason: the spot must be in the same room - no wall between it and the person.
                if (Physics.Linecast(npc, spot))
                    continue;
                gm.PlayerObject.transform.position = spot + Vector3.up * 0.1f;
                gm.PlayerMouseLook.SetHorizontalFacing(-dir);
                Physics.SyncTransforms();
                return;
            }
        }

        /// <summary>How this person would take a question about the place as they really are now.</summary>
        public static string MannerNow(NpcProfile p)
        {
            string rule = NpcPerception.MannerOf(p, GameManager.Instance.PlayerEnterExit);
            return rule.Contains("ask why") ? Wary : rule.Contains("middle of your work") ? BusyWork : rule.Contains("glad to help") ? Open : "plain";
        }

        /// <summary>Gives the person, on the copy of the town, the character one part of the check needs.</summary>
        public static void Force(NpcProfile p, string manner)
        {
            LifeState l = NpcSimStore.Life(p);
            if (manner == Open)
            {
                l.Sociability = 80; l.Generosity = 75; l.Caution = 30; l.Trust = 70; l.Energy = 80;
                p.Personality = "warm and talkative";
                p.Disposition = 25; p.TimesMet = Mathf.Max(p.TimesMet, 3);
                if (l.Activity == NpcRoutine.Work) l.Activity = NpcRoutine.Home;
            }
            else if (manner == Wary)
            {
                l.Sociability = 30; l.Generosity = 40; l.Caution = 85; l.Trust = 40; l.Energy = 80;
                p.Personality = "suspicious of strangers";
                p.Disposition = 0; p.TimesMet = 0; p.LastMetMinute = -1; p.Bond = "";
                p.Chat.Clear();
            }
            else
            {
                l.Sociability = 45; l.Generosity = 45; l.Caution = 40; l.Trust = 50; l.Patience = 30; l.Energy = 80;
                p.Disposition = 5;
                l.Activity = NpcRoutine.Work;
                if (string.IsNullOrEmpty(l.Doing))
                    l.Doing = "at work as " + NpcWords.A(string.IsNullOrEmpty(p.Occupation) ? "commoner" : p.Occupation);
            }
        }

        /// <summary>What the game tells the AI about this person here and now, read against the game itself.</summary>
        public static void Prompt(NpcProfile p, string manner, bool forced)
        {
            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            string prompt = NpcPrompt.Build(p, -1);
            string who = p.Name + " (" + p.Occupation + ", " + manner + (forced ? " - character set for the check" : " - as they really are") + ")";
            Say("--- " + who + " in " + NpcPerception.LastPlace + " [" + pee.BuildingDiscoveryData.displayName + ", door " + pee.BuildingDiscoveryData.buildingKey +
                ", the interior is " + pee.BuildingType + ", the map calls it " + pee.BuildingDiscoveryData.buildingType + "]");
            Say("    in sight: " + (NpcPerception.LastNear.Length > 0 ? NpcPerception.LastNear : "(nothing named)"));
            Say("    elsewhere in the building: " + (NpcPerception.LastRest.Length > 0 ? NpcPerception.LastRest : "(not told)"));
            Say("    way out: " + (NpcPerception.LastExit.Length > 0 ? NpcPerception.LastExit : "(none found)"));
            bool room = prompt.Contains("- This building is ") && (prompt.Contains("- In plain sight from where you both stand: ") || prompt.Contains("- Nothing worth naming stands in plain sight"));
            Check("the prompt holds the real room of " + p.Name, room && prompt.Contains("HOW YOU KNOW WHAT YOU KNOW") && (NpcPerception.LastExit.Length == 0 || prompt.Contains("- The way out: " + NpcPerception.LastExit)),
                  "building and things: " + room + "; the way out as the interior has it: " + (NpcPerception.LastExit.Length > 0) + "; seen / remembered / heard / not known kept apart: " + prompt.Contains("HOW YOU KNOW WHAT YOU KNOW"));
            bool sky = !prompt.Contains("It is snowing.") && !prompt.Contains("It is raining.") && !prompt.Contains("A storm rages.") && !prompt.Contains("The sky is grey.") && prompt.Contains("You are indoors");
            Check("indoors, " + p.Name + " is not told the weather as if they stood under it", sky, "the line says: " + NpcPerception.Sky().Trim());
            int kin = NpcKinFacts.Kin(p, true).Count;
            bool family = kin > 0 || (prompt.Contains("you have no spouse, no children and no kin") && !prompt.Contains(NpcSelfImage.Provider) &&
                                      !prompt.Contains("feed my household") && !prompt.Contains("my trade and kin"));
            LifeState l = NpcSimStore.Life(p);
            Check("the prompt gives " + p.Name + " no family the records do not hold", family,
                  "kin on record: " + kin + "; sees themselves as '" + (l.SelfImage != null && l.SelfImage.Count > 0 ? l.SelfImage[0].Split('|')[0] : "") + "'; values '" + l.DriveValue + "'; goal '" + p.Goal + "'");
        }

        /// <summary>One question, through the brain a real talk uses. False when no request went out.</summary>
        public static bool Ask(NpcProfile p, string line, Action<NpcReply> done)
        {
            NpcMindsSettings s = NpcMindsConfig.Settings;
            if (!s.AiEnabled || !NpcMindsConfig.HasKey || NpcMindsMod.Instance == null || NpcBrain.Busy)
                return false;
            if (!asked.Contains(p.Key))
                asked.Add(p.Key);
            NpcBrain.Ask(p, NpcBrain.KindTalk, line, done);
            return true;
        }

        /// <summary>The talk so far, kept on the copy of the town so the next question is a follow-up.</summary>
        public static void Note(NpcProfile p, string line, NpcReply r)
        {
            NpcProfileStore.AddChat(p, "Player", line);
            if (r != null && !string.IsNullOrEmpty(r.Say))
                NpcProfileStore.AddChat(p, p.Name, r.Say);
        }

        public static void Skip(NpcProfile p, string why)
        {
            NotRun("the talk with " + (p != null ? p.Name : "a person"), why);
        }

        static readonly List<string> selfSaid = new List<string>();

        /// <summary>The third question - the one that used to bring "I work to provide for my family" from everybody.</summary>
        public static void JudgeSelf(NpcProfile p, NpcReply r)
        {
            string say = r != null ? r.Say ?? "" : "";
            Say("    \"" + AskSelf + "\" -> " + (r == null ? "(no reply)" : r.FromAi ? "\"" + say + "\"" : "(no AI answer: " + r.Error + ") \"" + say + "\""));
            if (r == null || !r.FromAi)
            {
                NotRun("what " + p.Name + " works for", r == null ? "no reply came within the time" : "no AI answer: " + r.Error);
                return;
            }
            int kin = NpcKinFacts.Kin(p, true).Count;
            Check("asked what they work for, " + p.Name + " (" + kin + " kin on record) leans on no family or household that is not there",
                  kin > 0 || !NpcKinFacts.NamesFamily(say), kin > 0 ? "they have kin and may speak of them" : "no family, household, spouse, children or kin in the answer");
            bool same = selfSaid.Exists(x => Alike(x, say) > 60);
            Check(p.Name + " answers for themselves, not in the words of the one asked before", !same,
                  selfSaid.Count == 0 ? "the first one asked" : "words shared with the nearest earlier answer: " + Nearest(say) + "%");
            selfSaid.Add(say);
        }

        static int Nearest(string say)
        {
            int best = 0;
            foreach (string x in selfSaid)
                best = Mathf.Max(best, Alike(x, say));
            return best;
        }

        /// <summary>How many of the longer words of one answer stand in the other too, in percent.</summary>
        static int Alike(string a, string b)
        {
            var wa = new HashSet<string>(Regex.Split((a ?? "").ToLowerInvariant(), @"[^a-z']+"));
            var wb = new HashSet<string>(Regex.Split((b ?? "").ToLowerInvariant(), @"[^a-z']+"));
            wa.RemoveWhere(x => x.Length < 5);
            wb.RemoveWhere(x => x.Length < 5);
            if (wa.Count == 0 || wb.Count == 0)
                return 0;
            int both = 0;
            foreach (string w in wa)
                if (wb.Contains(w))
                    both++;
            return both * 100 / Mathf.Min(wa.Count, wb.Count);
        }

        static List<string> Named(string reply, List<string[]> names)
        {
            var found = new List<string>();
            string rest = reply ?? "";
            // Reason: the longest names first, and what was read is taken out - "hanging lantern" is not also a "lantern".
            names.Sort((x, y) => y[0].Length.CompareTo(x[0].Length));
            foreach (string[] n in names)
            {
                string pattern = @"\b(" + Regex.Escape(n[1]) + "|" + Regex.Escape(n[0]) + @")\b";
                if (!Regex.IsMatch(rest, pattern, RegexOptions.IgnoreCase))
                    continue;
                rest = Regex.Replace(rest, pattern, " ", RegexOptions.IgnoreCase);
                if (!found.Contains(n[0]))
                    found.Add(n[0]);
            }
            return found;
        }

        // Words a person may well say of the player or in a figure of speech; they are not read as furniture.
        static readonly string[] Loose = { "weapon", "piece of armour", "hat", "fish", "apple", "orange", "bell", "cat", "dog", "book", "pot", "brush", "sack", "pouch" };

        /// <summary>The two replies read against the game: the room's real things, the manner, the real door, the family on record.</summary>
        public static void Judge(NpcProfile p, string manner, NpcReply first, NpcReply second)
        {
            string a = first != null ? first.Say ?? "" : "", b = second != null ? second.Say ?? "" : "";
            Say("    \"" + AskArea + "\" -> " + (first == null ? "(no reply)" : first.FromAi ? "\"" + a + "\"" : "(no AI answer: " + first.Error + ") \"" + a + "\""));
            Say("    \"" + AskOut + "\" -> " + (second == null ? "(no reply)" : second.FromAi ? "\"" + b + "\"" : "(no AI answer: " + second.Error + ") \"" + b + "\""));
            if (first == null || !first.FromAi)
            {
                NotRun("the replies of " + p.Name, first == null ? "no reply came within the time" : "no AI answer: " + first.Error);
                return;
            }
            List<string> allowed = NpcPerception.LastAllowed(false), inSight = NpcPerception.LastAllowed(true);
            List<string[]> all = NpcRoomThings.AllNames();
            all.RemoveAll(n => Array.IndexOf(Loose, n[0]) >= 0);
            List<string> said = Named(a, all), invented = said.FindAll(x => !allowed.Contains(x)), real = said.FindAll(x => allowed.Contains(x));
            Check(p.Name + " names nothing in the room that is not there", invented.Count == 0,
                  "real things named: " + (real.Count > 0 ? string.Join(", ", real.ToArray()) : "none") + "; not in this building: " + (invented.Count > 0 ? string.Join(", ", invented.ToArray()) : "none"));
            int words = a.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;
            if (manner == Open)
                Check("glad to help, " + p.Name + " tells what is really in the room", real.Count >= Mathf.Min(2, inSight.Count) && inSight.Count > 0,
                      real.Count + " of the " + allowed.Count + " kinds of things they may speak of, in " + words + " words");
            else if (manner == Wary)
                Check("on their guard, " + p.Name + " asks why before telling a stranger about the house",
                      a.Contains("?") && Regex.IsMatch(a, @"\b(why|what\s+(business|do\s+you\s+want|is\s+it\s+to\s+you|brings|for)|who\s+(are|sent)|what'?s\s+it\s+to)\b", RegexOptions.IgnoreCase) && real.Count <= 1,
                      "a question back: " + a.Contains("?") + "; things given away: " + real.Count);
            else
                Check("at work, " + p.Name + " answers shortly and turns back to it", words <= 40,
                      words + " words; speaks of the work: " + Regex.IsMatch(a, @"\b(work|busy|back\s+to|customers?|trade|task|must\s+get|wares|counter|tend)\b", RegexOptions.IgnoreCase));
            Check(p.Name + ", with " + NpcKinFacts.Kin(p, true).Count + " kin on record, speaks of no family that is not there",
                  NpcKinFacts.Kin(p, true).Count > 0 || (!NpcKinFacts.NamesFamily(a) && !NpcKinFacts.NamesFamily(b)), "read in both replies");
            if (second == null || !second.FromAi)
            {
                NotRun("the way out, told by " + p.Name, second == null ? "no reply came within the time" : "no AI answer: " + second.Error);
                return;
            }
            string exit = NpcPerception.LastExit;
            if (exit.Length == 0)
            {
                NotRun("the way out, told by " + p.Name, "this interior has no door on record");
                return;
            }
            string side = exit.Contains("right behind") ? @"behind|back|turn\s+around" : exit.Contains("player's left") ? "left" : exit.Contains("player's right") ? "right" : @"front|ahead|before\s+you|straight|facing";
            string floor = exit.Contains("floor above") ? @"up|stair|above" : exit.Contains("floor below") ? @"down|stair|below" : "";
            bool door = Regex.IsMatch(b, @"\b(door|way\s+out|exit)\b", RegexOptions.IgnoreCase);
            bool where = Regex.IsMatch(b, @"\b(" + side + @")\w*\b", RegexOptions.IgnoreCase) && (floor.Length == 0 || Regex.IsMatch(b, @"\b(" + floor + @")\w*\b", RegexOptions.IgnoreCase));
            Check("asked for the way out, " + p.Name + " answers anew and points to the real door", door && where && b != a,
                  "speaks of the door: " + door + "; on the side it really is (" + exit.Substring(0, Mathf.Min(exit.Length, 90)) + "...): " + where + "; another answer than the first: " + (b != a));
        }

        /// <summary>The whole town, without the AI: nobody is given a household, kin or a family goal the records do not hold.</summary>
        public static void Town()
        {
            int grown = 0, alone = 0, providers = 0, kinValue = 0, familyGoal = 0, healed = 0;
            var claims = new Dictionary<string, int>();
            var values = new Dictionary<string, int>();
            string sample = "";
            foreach (NpcProfile p in NpcProfileStore.AllInTown(region, town))
            {
                if (p == null || p.Status == "dead" || NpcLifeStage.IsChild(p))
                    continue;
                grown++;
                LifeState l = NpcSimStore.Life(p);
                string before = l.SelfImage != null && l.SelfImage.Count > 0 ? l.SelfImage[0].Split('|')[0] : "";
                string valueBefore = l.DriveValue ?? "", goalBefore = p.Goal ?? "";
                NpcKinFacts.Heal(p);
                NpcAmbition.SeedDrive(p, l);
                NpcSelfImage.Ensure(p);
                string claim = l.SelfImage != null && l.SelfImage.Count > 0 ? l.SelfImage[0].Split('|')[0] : "";
                Count(claims, claim);
                Count(values, l.DriveValue ?? "");
                bool noKin = NpcKinFacts.Kin(p, true).Count == 0, noHouse = NpcKinFacts.Dependents(p) == 0;
                if (!noKin)
                    continue;
                alone++;
                // Reason: a first seed is not a repair - only a claim, value or goal that was there and had to change counts.
                if ((before.Length > 0 && before != claim) || (valueBefore.Length > 0 && valueBefore != (l.DriveValue ?? "")) || goalBefore != (p.Goal ?? ""))
                {
                    healed++;
                    if (sample.Length == 0)
                        sample = p.Name + ": '" + before + "' -> '" + claim + "', values '" + valueBefore + "' -> '" + l.DriveValue + "'" + (goalBefore != p.Goal ? ", goal '" + goalBefore + "' -> '" + p.Goal + "'" : "");
                }
                if (noHouse && (claim == NpcSelfImage.Provider || claim == NpcSelfImage.Protector))
                    providers++;
                if (NpcKinFacts.NamesFamily(l.DriveValue))
                    kinValue++;
                if (NpcKinFacts.NamesFamily(p.Goal) || NpcKinFacts.NamesFamily(p.Bio))
                    familyGoal++;
            }
            Check("nobody without kin on record sees themselves as provider or protector of a family, values a household, or has a family goal",
                  providers == 0 && kinValue == 0 && familyGoal == 0,
                  grown + " grown people in " + town + ", " + alone + " with no kin on record; of those: family self-image " + providers + ", household value " + kinValue +
                  ", family in goal or story " + familyGoal + "; put right now: " + healed + (sample.Length > 0 ? " (" + sample + ")" : ""));
            Say("    how people see themselves: " + Top(claims));
            Say("    what people value: " + Top(values));
            int most = 0;
            foreach (int n in claims.Values)
                most = Mathf.Max(most, n);
            Check("no single self-image is everybody's", grown < 6 || most * 100 / Mathf.Max(1, grown) <= 60, "the commonest is held by " + most + " of " + grown);
        }

        static void Count(Dictionary<string, int> d, string key)
        {
            int n;
            d.TryGetValue(key, out n);
            d[key] = n + 1;
        }

        static string Top(Dictionary<string, int> d)
        {
            var rows = new List<KeyValuePair<string, int>>(d);
            rows.Sort((a, b) => b.Value.CompareTo(a.Value));
            var parts = new List<string>();
            for (int i = 0; i < rows.Count && i < 12; i++)
                parts.Add(rows[i].Value + " x '" + rows[i].Key + "'");
            return string.Join(", ", parts.ToArray());
        }
    }
}
