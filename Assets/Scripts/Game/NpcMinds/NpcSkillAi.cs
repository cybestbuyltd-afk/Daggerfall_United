// NPC Minds - the AI names a skill nobody taught (D21). When a practised person in the player's town works out a way
// of their own, the AI is asked - at most twice a game day - what it is called and how they do it, from who they are
// and what they can already do. The AI only names and words it: the game checks the answer, binds it to one of its
// own domains (so it can do nothing the simulation cannot), and it starts at the bottom. No answer: the tables do it.
using System;
using System.Collections.Generic;
using System.Text;
using FullSerializer;
using UnityEngine;
using DaggerfallWorkshop.Game;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcSkillAi
    {
        const int PerDay = 2;
        static bool asking;
        static int askDay = -1, asked;

        /// <summary>The AI is on, has a key, the person lives where the player stands, and today's two asks are not used up.</summary>
        public static bool CanAsk(NpcProfile p)
        {
            if (NpcChordSandbox.Active || asking || !Ready() || p == null)
                return false;
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            // Reason: only the town the player is in is worth a request; the rest of the world uses the tables.
            if (gps == null || !gps.CurrentLocation.Loaded || gps.CurrentRegionName != p.Region || gps.CurrentLocation.Name != p.Town)
                return false;
            int day = NpcProfileStore.CurrentDay();
            if (askDay != day)
            {
                askDay = day;
                asked = 0;
            }
            return asked < PerDay;
        }

        static bool Ready()
        {
            NpcMindsSettings s = NpcMindsConfig.Settings;
            return s.AiEnabled && NpcMindsConfig.HasKey && NpcMindsMod.Instance != null && GameManager.HasInstance;
        }

        /// <summary>Asks; the answer (checked) becomes their skill, anything else falls back to the table's idea.</summary>
        public static void Ask(NpcProfile p, LifeState l, LearnedSkill from, Action fallback)
        {
            asked++;
            asking = true;
            string parent = from.Id;
            NpcMindsMod.Instance.StartCoroutine(LlmClient.SendBackground(Messages(p, l, from),
                text =>
                {
                    asking = false;
                    string name, domain, how;
                    if (Read(text, NpcSimStore.Life(p), out name, out domain, out how) && NpcSkillInvent.Made(p, name, domain, how, parent, true) != null)
                        return;
                    fallback();
                },
                err =>
                {
                    asking = false;
                    Debug.LogWarning("NPC Minds new skill: " + err);
                    fallback();
                }));
        }

        /// <summary>Test help: one real request; the raw answer ("" = the AI is off, "error: ..." = no answer) is handed
        /// back and nothing is changed.</summary>
        public static void TestSend(List<string[]> messages, Action<string> done)
        {
            if (!Ready() || messages == null)
            {
                done("");
                return;
            }
            NpcMindsMod.Instance.StartCoroutine(LlmClient.SendBackground(messages, text => done(text ?? ""), err => done("error: " + err)));
        }

        public static List<string[]> Messages(NpcProfile p, LifeState l, LearnedSkill from)
        {
            var sb = new StringBuilder();
            sb.Append("A person in a town of The Elder Scrolls II: Daggerfall (late-medieval, no machines) has practised for a long time and now works out ")
              .Append("a new skill of their own - one nobody taught them. Name it and say how they do it.\n");
            sb.Append(p.Name).Append(", ").Append(p.Occupation).Append(" of ").Append(p.Town).Append(". Character: ").Append(NpcTraits.Words(l, 4)).Append(".\n");
            sb.Append("What they can already do: ");
            int n = 0;
            foreach (LearnedSkill s in NpcSkills.Of(l))
                if (!s.Told)
                    sb.Append(n++ > 0 ? "; " : "").Append(s.Name).Append(" (").Append(s.Domain).Append(", ").Append(NpcSkillBook.Word(s.Level)).Append(')');
            sb.Append(".\nThe new skill grows out of: ").Append(from.Name).Append(" - their way so far: ").Append(from.How).Append('\n');
            string need, domain, why;
            if (NpcSkillUrge.Need(p, l, NpcSimStore.Town(p.Region, p.Town), NpcProfileStore.AllInTown(p.Region, p.Town), out need, out domain, out why))
                sb.Append("What presses them now: ").Append(why).Append(".\n");
            if (l.Lessons.Count > 0)
                sb.Append("What life taught them lately: ").Append(NpcSkillShow.Text(l.Lessons[l.Lessons.Count - 1])).Append('\n');
            sb.Append("Rules: a practical skill a real townsperson of that age could have - no magic, nothing modern. It must not be one they already have. ")
              .Append("\"name\" is 2 to 4 plain words of that age, the way a craftsman would call it (like \"Seed saving\", \"Bone setting\", \"Reading a buyer\"). ")
              .Append("\"how\" is ONE rule of thumb in the imperative, as they would tell an apprentice (like \"Cool the work slowly in ash; it bends where the ")
              .Append("quick-cooled piece breaks.\"), at most 140 characters, never \"they\" or \"I\", with no names of people or places and no events. ")
              .Append("\"domain\" is what the skill is mostly used for, exactly one of: ")
              .Append(string.Join(", ", NpcSkillBook.Domains)).Append(" (hunting, fishing and foraging are gather; cooking and making things are craft).\n")
              .Append("Reply with only {\"name\":\"...\",\"domain\":\"...\",\"how\":\"...\"}.");
            return new List<string[]>
            {
                new[] { "system", sb.ToString() },
                new[] { "user", "What new skill do they work out? Reply with only the JSON object." },
            };
        }

        /// <summary>Reads and checks the AI's answer. False when it is not a usable new skill for this person.</summary>
        public static bool Read(string text, LifeState l, out string name, out string domain, out string how)
        {
            name = domain = how = "";
            if (string.IsNullOrEmpty(text))
                return false;
            int a = text.IndexOf('{'), b = text.LastIndexOf('}');
            fsData data;
            if (a < 0 || b <= a || !NpcJsonSafe.Parse(text.Substring(a, b - a + 1), out data) || !data.IsDictionary)
                return false;
            Dictionary<string, fsData> d = data.AsDictionary;
            return Check(Str(d, "name"), Str(d, "domain"), Str(d, "how"), l, out name, out domain, out how);
        }

        /// <summary>The game's check of a skill the AI put into words: a plain name, one of the game's domains, a way of
        /// doing it, and not something they already have.</summary>
        public static bool Check(string rawName, string rawDomain, string rawHow, LifeState l, out string name, out string domain, out string how)
        {
            name = (rawName ?? "").Trim().Trim('.');
            domain = NpcSkillBook.Domain(rawDomain);
            how = NpcProfileStore.Clip((rawHow ?? "").Trim().Replace("|", "/"), 160);
            if (name.Length < 4 || name.Length > 40 || how.Length < 12 || !NpcSkillBook.IsDomain(domain) || NpcSkills.Find(l, name) != null)
                return false;
            // Reason: a name is letters, spaces, hyphens and apostrophes - no numbers, no sentences.
            foreach (char c in name)
                if (!char.IsLetter(c) && c != ' ' && c != '-' && c != '\'')
                    return false;
            name = char.ToUpperInvariant(name[0]) + name.Substring(1).ToLowerInvariant();
            return true;
        }

        static string Str(Dictionary<string, fsData> d, string key)
        {
            fsData v;
            return d.TryGetValue(key, out v) && v != null && v.IsString ? v.AsString : "";
        }
    }
}
