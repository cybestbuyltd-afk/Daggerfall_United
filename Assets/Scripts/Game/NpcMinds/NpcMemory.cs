// NPC Minds - structured memories (T3.01): ledger id, day, place, source, confidence next to the string list.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace NpcMinds
{
    [Serializable]
    public class MemoryRecord
    {
        public string LedgerId = "";
        public int Day = -1;
        public string Place = "";
        public string Source = "";
        public int Confidence = 50;
        public string Text = "";
    }

    public static class NpcMemory
    {
        // Reason: MaxRecords 40 × ~1500 folk put ~2.5MB of MemoryRecords in Profiles; match MemoryLength (12).
        const int MaxRecords = 12;

        static int Cap()
        {
            int configured = NpcMindsConfig.Settings != null ? NpcMindsConfig.Settings.MemoryLength : 0;
            int max = configured > 0 ? configured : MaxRecords;
            return System.Math.Max(1, System.Math.Min(MaxRecords, max));
        }

        /// <summary>
        /// Trim to Cap; drop Memories dups; pack MemoryRecords → MemoryPacks and clear objects for disk.
        /// Reason: object records were ~1.5MB JSON overhead; packs are one escaped string each.
        /// </summary>
        public static int CompactAll(List<NpcProfile> profiles)
        {
            if (profiles == null)
                return 0;
            int max = Cap(), cut = 0;
            for (int i = 0; i < profiles.Count; i++)
            {
                NpcProfile p = profiles[i];
                if (p == null)
                    continue;
                // Reason: load of packed save has empty MemoryRecords until Hydrate; rebuild before trim/pack.
                if ((p.MemoryRecords == null || p.MemoryRecords.Count == 0) &&
                    p.MemoryPacks != null && p.MemoryPacks.Count > 0)
                    UnpackInto(p);
                if (p.MemoryRecords != null)
                {
                    while (p.MemoryRecords.Count > max)
                    {
                        p.MemoryRecords.RemoveAt(0);
                        cut++;
                    }
                }
                if (p.Memories == null)
                    p.Memories = new List<string>();
                while (p.Memories.Count > max)
                {
                    int at = p.Memories.FindIndex(m => !Lasting(m));
                    p.Memories.RemoveAt(at >= 0 ? at : 0);
                    cut++;
                }
                // Reason: string list mirrored record Text — strip dups for serialize; HydrateStrings restores RAM views.
                if (p.MemoryRecords != null && p.MemoryRecords.Count > 0)
                {
                    var inRec = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    for (int r = 0; r < p.MemoryRecords.Count; r++)
                        if (p.MemoryRecords[r] != null && !string.IsNullOrEmpty(p.MemoryRecords[r].Text))
                            inRec.Add(p.MemoryRecords[r].Text);
                    int before = p.Memories.Count;
                    p.Memories.RemoveAll(m => m != null && inRec.Contains(m));
                    cut += before - p.Memories.Count;
                }
                // Reason: disk Memories keep Lasting only; Hydrate restores pack texts; was ~508KB non-lasting chatter.
                {
                    int before = p.Memories.Count;
                    p.Memories.RemoveAll(m => m == null || !Lasting(m));
                    cut += before - p.Memories.Count;
                }
                cut += PackInto(p);
                // Reason: OfflineBio is regenerable (~200KB); keep AI bios (BioFromAi) on disk.
                if (!p.BioFromAi && !string.IsNullOrEmpty(p.Bio))
                {
                    p.Bio = "";
                    cut++;
                }
                // Reason: chat prompts stay short; 16 lines × folk was ~28KB and mostly stale talk.
                if (p.Chat != null)
                {
                    while (p.Chat.Count > 8)
                    {
                        p.Chat.RemoveAt(0);
                        cut++;
                    }
                }
                // Reason: stale FeelingWhy after moods fade still sat in Profiles (~33KB).
                if (p.Joy + p.Anger + p.Fear + p.Sadness + p.Jealousy < 15)
                {
                    if (!string.IsNullOrEmpty(p.FeelingWhy) || !string.IsNullOrEmpty(p.FearWhy) || !string.IsNullOrEmpty(p.AngerWhy))
                    {
                        p.FeelingWhy = "";
                        p.FearWhy = "";
                        p.AngerWhy = p.SadWhy = "";
                        cut++;
                    }
                }
            }
            return cut;
        }

        /// <summary>After load/save: unpack MemoryPacks → MemoryRecords; rebuild Memories + OfflineBio for readers.</summary>
        public static void HydrateStrings(List<NpcProfile> profiles)
        {
            if (profiles == null)
                return;
            for (int i = 0; i < profiles.Count; i++)
            {
                NpcProfile p = profiles[i];
                if (p == null)
                    continue;
                if ((p.MemoryRecords == null || p.MemoryRecords.Count == 0) &&
                    p.MemoryPacks != null && p.MemoryPacks.Count > 0)
                    UnpackInto(p);
                if (!p.BioFromAi && string.IsNullOrEmpty(p.Bio))
                    p.Bio = NpcProfileStore.OfflineBio(p);
                if (p.MemoryRecords == null || p.MemoryRecords.Count == 0)
                    continue;
                if (p.Memories == null)
                    p.Memories = new List<string>();
                for (int r = 0; r < p.MemoryRecords.Count; r++)
                {
                    MemoryRecord rec = p.MemoryRecords[r];
                    if (rec == null || string.IsNullOrEmpty(rec.Text))
                        continue;
                    bool have = false;
                    for (int m = 0; m < p.Memories.Count; m++)
                        if (string.Equals(p.Memories[m], rec.Text, StringComparison.OrdinalIgnoreCase))
                        {
                            have = true;
                            break;
                        }
                    if (!have)
                        p.Memories.Add(rec.Text);
                }
                int max = Cap();
                while (p.Memories.Count > max)
                {
                    int at = p.Memories.FindIndex(m => !Lasting(m));
                    p.Memories.RemoveAt(at >= 0 ? at : 0);
                }
            }
        }

        // Reason: day|conf|source|place|ledger|text with \| and \\ escapes so Text may contain '|'.
        static string Encode(MemoryRecord r)
        {
            if (r == null)
                return "";
            return r.Day + "|" + r.Confidence + "|" + Esc(r.Source) + "|" + Esc(r.Place) + "|" + Esc(r.LedgerId) + "|" + Esc(r.Text);
        }

        static MemoryRecord Decode(string row)
        {
            if (string.IsNullOrEmpty(row))
                return null;
            string[] p = SplitEsc(row);
            if (p.Length < 6)
                return null;
            int day, conf;
            int.TryParse(p[0], out day);
            int.TryParse(p[1], out conf);
            return new MemoryRecord
            {
                Day = day,
                Confidence = conf,
                Source = p[2] != null ? p[2] : "",
                Place = p[3] != null ? p[3] : "",
                LedgerId = p[4] != null ? p[4] : "",
                Text = p[5] != null ? p[5] : ""
            };
        }

        static string Esc(string s)
        {
            if (string.IsNullOrEmpty(s))
                return "";
            return s.Replace("\\", "\\\\").Replace("|", "\\|");
        }

        static string[] SplitEsc(string row)
        {
            var parts = new List<string>();
            var sb = new StringBuilder();
            for (int i = 0; i < row.Length; i++)
            {
                char c = row[i];
                if (c == '\\' && i + 1 < row.Length)
                {
                    sb.Append(row[++i]);
                    continue;
                }
                if (c == '|')
                {
                    parts.Add(sb.ToString());
                    sb.Length = 0;
                    continue;
                }
                sb.Append(c);
            }
            parts.Add(sb.ToString());
            return parts.ToArray();
        }

        static int PackInto(NpcProfile p)
        {
            if (p.MemoryPacks == null)
                p.MemoryPacks = new List<string>();
            int before = p.MemoryPacks.Count;
            p.MemoryPacks.Clear();
            if (p.MemoryRecords != null)
            {
                for (int r = 0; r < p.MemoryRecords.Count; r++)
                {
                    MemoryRecord rec = p.MemoryRecords[r];
                    if (rec == null || string.IsNullOrEmpty(rec.Text))
                        continue;
                    p.MemoryPacks.Add(Encode(rec));
                }
                int n = p.MemoryRecords.Count;
                p.MemoryRecords.Clear();
                // Reason: empty object list + packs; count a change when we moved rows off MemoryRecords.
                return n > 0 || before != p.MemoryPacks.Count ? 1 : 0;
            }
            return before != 0 ? 1 : 0;
        }

        static void UnpackInto(NpcProfile p)
        {
            if (p.MemoryRecords == null)
                p.MemoryRecords = new List<MemoryRecord>();
            p.MemoryRecords.Clear();
            if (p.MemoryPacks == null)
                return;
            for (int i = 0; i < p.MemoryPacks.Count; i++)
            {
                MemoryRecord rec = Decode(p.MemoryPacks[i]);
                if (rec != null && !string.IsNullOrEmpty(rec.Text))
                    p.MemoryRecords.Add(rec);
            }
        }

        /// <summary>String memory plus a structured record; duplicates of the same text are skipped.</summary>
        public static void Note(NpcProfile p, string memory, string source, int confidence, string ledgerId, string place)
        {
            if (p == null || string.IsNullOrEmpty(memory))
                return;
            if (p.Memories == null)
                p.Memories = new List<string>();
            string clipped = NpcProfileStore.Clip(memory, 160);
            foreach (string m in p.Memories)
            {
                if (string.Equals(m, clipped, StringComparison.OrdinalIgnoreCase))
                    return;
            }
            if (p.MemoryRecords != null)
            {
                for (int r = 0; r < p.MemoryRecords.Count; r++)
                    if (p.MemoryRecords[r] != null && string.Equals(p.MemoryRecords[r].Text, clipped, StringComparison.OrdinalIgnoreCase))
                        return;
            }
            p.Memories.Add(clipped);
            int max = Cap();
            while (p.Memories.Count > max)
            {
                int i = p.Memories.FindIndex(m => !Lasting(m));
                p.Memories.RemoveAt(i >= 0 ? i : 0);
            }
            if (p.MemoryRecords == null)
                p.MemoryRecords = new List<MemoryRecord>();
            p.MemoryRecords.Add(new MemoryRecord
            {
                LedgerId = string.IsNullOrEmpty(ledgerId) ? "" : ledgerId,
                Day = NpcWorldStore.Today(),
                Place = string.IsNullOrEmpty(place) ? (p.Town != null ? p.Town : "") : place,
                Source = string.IsNullOrEmpty(source) ? "self" : source,
                Confidence = Mathf.Clamp(confidence, 0, 100),
                Text = clipped
            });
            while (p.MemoryRecords.Count > max)
                p.MemoryRecords.RemoveAt(0);
        }

        static bool Lasting(string m)
        {
            return m.Contains("really gave me") || m.Contains("brought me everything I asked for") || m.StartsWith(NpcHandover.UsedPrefix) ||
                   m.StartsWith("I married ") || m.StartsWith("I made the stranger a healing potion") || m.StartsWith(NpcCraft.MadePrefix);
        }

        /// <summary>T3.01 chord: plan/bond/witness notes land as MemoryRecords with source + day.</summary>
        public static string Test(TownState t, List<NpcProfile> folk)
        {
            string result = "memory ok=False";
            try
            {
                if (t == null || folk == null || folk.Count == 0)
                {
                    result = "memory ok=False need folk";
                    return Write(result);
                }
                NpcProfile p = folk.Find(x => x != null && SocietySim.CanAct(x));
                if (p == null)
                {
                    result = "memory ok=False need act";
                    return Write(result);
                }
                if (p.MemoryRecords == null)
                    p.MemoryRecords = new List<MemoryRecord>();
                int before = p.MemoryRecords.Count;
                Note(p, "Test plan memory for structured records.", "plan", 95, "E-test", t.Town);
                Note(p, "Test bond memory for structured records.", "bond", 80, "", t.Town);
                Note(p, "Test witness memory for structured records.", "witness", 100, "", t.Town);
                MemoryRecord plan = p.MemoryRecords.Find(r => r != null && r.Source == "plan" && r.Text != null && r.Text.Contains("Test plan"));
                MemoryRecord bond = p.MemoryRecords.Find(r => r != null && r.Source == "bond" && r.Text != null && r.Text.Contains("Test bond"));
                MemoryRecord wit = p.MemoryRecords.Find(r => r != null && r.Source == "witness" && r.Text != null && r.Text.Contains("Test witness"));
                bool have = plan != null && bond != null && wit != null;
                bool ledger = plan != null && plan.LedgerId == "E-test";
                bool dayOk = plan != null && plan.Day == NpcWorldStore.Today();
                bool placeOk = plan != null && plan.Place == t.Town;
                bool conf = wit != null && wit.Confidence == 100;
                // Reason: at Cap the three notes replace oldest rows — Count does not grow past Cap.
                bool grew = p.MemoryRecords.Count >= System.Math.Min(before + 3, Cap());
                bool ok = have && ledger && dayOk && placeOk && conf && grew;
                // Reason: drop the three test rows so a chord does not permanently inflate MemoryRecords.
                p.MemoryRecords.RemoveAll(r => r != null && r.Text != null && r.Text.StartsWith("Test "));
                p.Memories.RemoveAll(m => m != null && m.StartsWith("Test "));
                result = "memory have=" + have + " ledger=" + ledger + " day=" + dayOk + " place=" + placeOk +
                    " conf=" + conf + " grew=" + grew + " ok=" + ok;
            }
            catch (Exception ex)
            {
                result = "memory ok=False err=" + (ex.Message != null ? ex.Message : "ex");
            }
            return Write(result);
        }

        static string Write(string result)
        {
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "memory_test.txt"), result);
            }
            catch { }
            return result;
        }
    }
}
