// NPC Minds - the character dossier. Opened from the talk screen. Four pages of what is really written for this
// person: their face, character, feelings, body and experience; their life and ties; every skill; the whole record.
using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace NpcMinds
{
    /// <summary>One line with a bar: its name, how full the bar is (0..100), and the words at its end.</summary>
    public class MindRow
    {
        public string Label, Icon, Fill, Tail;
        public int Value;
        public float Mark = -1f;

        public MindRow(string label, int value, string fill)
        {
            Label = label;
            Value = Mathf.Clamp(value, 0, 100);
            Fill = fill;
        }
    }

    /// <summary>Everything the dossier draws, taken from the saved life before the page opens.</summary>
    public class NpcMindFacts
    {
        public string Name, Line, Overview, Mood, Purse, Opinion, Goal, Change;
        public int DaysWork, DaysIdle;
        public Texture2D Face;
        public int[] Trait = new int[12];
        public float[] Mark = new float[12];
        // Reason: these are lists, not fixed fields, so a feeling, need or skill added later gets its own line.
        public readonly List<MindRow> Feelings = new List<MindRow>();
        public readonly List<MindRow> Body = new List<MindRow>();
        public readonly List<MindRow> Experience = new List<MindRow>();
        public readonly List<MindRow> SkillRows = new List<MindRow>();
        public readonly List<string> Notes = new List<string>();
        public readonly List<string> More = new List<string>();
        /// <summary>The "Life and ties" page (NpcMindLife). A line that starts with '#' is a heading.</summary>
        public readonly List<string> Life = new List<string>();
    }

    /// <summary>The dossier itself. The wheel moves the box under the pointer, or turns the page. Escape and Back close it.</summary>
    public class NpcMindWindow : DaggerfallPopupWindow
    {
        readonly NpcProfile who;
        NpcMindFacts facts;
        NpcMindDossier sheet;
        int page;

        readonly NpcMindFacts given;

        /// <summary>The picture test's page: it shows the facts handed in, so every box can be filled past its height.</summary>
        public NpcMindWindow(IUserInterfaceManager manager, NpcProfile profile, NpcMindFacts shown)
            : this(manager, profile)
        {
            given = shown;
        }

        /// <summary>Moves every box of the page by some lines (the picture test).</summary>
        public void ScrollAll(int step)
        {
            if (sheet != null)
                sheet.ScrollAll(step);
        }

        public NpcMindWindow(IUserInterfaceManager manager, NpcProfile profile)
            : base(manager)
        {
            who = profile;
            // Reason: the wide panel of the New Classic windows; it stands in the middle of the screen at any shape.
            NativePanel.Size = new Vector2(RetroUI.NativeWidth, RetroUI.NativeHeight);
        }

        public static void Open(NpcProfile profile)
        {
            if (profile == null || DaggerfallUI.Instance == null || DaggerfallUI.Instance.UserInterfaceManager == null)
                return;
            DaggerfallUI.Instance.UserInterfaceManager.PushWindow(new NpcMindWindow(DaggerfallUI.UIManager, profile));
        }

        public override void OnPush()
        {
            base.OnPush();
            ParentPanel.BackgroundColor = Color.clear;
            NativePanel.Components.Clear();
            facts = given != null ? given : Build(who);
            if (facts.Face == null)
                facts.Face = FaceOf(who);
            if (facts.Life.Count == 0)
                NpcMindLife.Fill(who, NpcSimStore.Life(who), facts.Life);
            sheet = new NpcMindDossier(facts);
            sheet.Position = new Vector2(0, 0);
            sheet.Size = new Vector2(RetroUI.NativeWidth, RetroUI.NativeHeight);
            sheet.OnMouseClick += OnSheetClick;
            NativePanel.Components.Add(sheet);
            Debug.Log("Mind page: " + who.Name + " - " + sheet.Summary());
        }

        /// <summary>Shows one of the pages (0 is the dashboard).</summary>
        public void ShowPage(int index)
        {
            page = Mathf.Clamp(index, 0, NpcMindDossier.Pages - 1);
            if (sheet != null)
                sheet.Page = page;
        }

        /// <summary>What the page holds, after it has been drawn once (the wrapped lines are counted then).</summary>
        public string Summary() { return sheet != null ? sheet.Summary() : "closed"; }

        void OnSheetClick(BaseScreenComponent sender, Vector2 position)
        {
            int asked = sheet.Click(position);
            if (asked == NpcMindDossier.Back)
                CloseWindow();
            else if (asked == NpcMindDossier.PageUp)
                ShowPage(page - 1);
            else if (asked == NpcMindDossier.PageDown)
                ShowPage(page + 1);
        }

        public override void Update()
        {
            base.Update();
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                CloseWindow();
                return;
            }
            float wheel = Input.GetAxis("Mouse ScrollWheel");
            int step = wheel > 0.01f ? -1 : wheel < -0.01f ? 1 : 0;
            // Reason: the wheel belongs to the list under the pointer first; only elsewhere does it turn the page.
            if (step != 0 && sheet != null && sheet.Wheel(step))
                return;
            if (step < 0 || Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.PageUp))
                ShowPage(page - 1);
            else if (step > 0 || Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.PageDown))
                ShowPage(page + 1);
        }

        static NpcMindFacts Build(NpcProfile p)
        {
            NpcMindFacts f = new NpcMindFacts();
            f.Name = p.Name;
            string trade = NpcTalkFacts.Trade(p);
            f.Line = (string.IsNullOrEmpty(p.Race) ? "Person" : p.Race) + " " +
                (p.Gender == "Male" ? "male" : "female") + "  ·  " + trade.ToLowerInvariant();
            LifeState life = NpcSimStore.Life(p);
            string words = NpcTraits.Words(life, 3);
            if (words.Length > 0)
                words = char.ToUpper(words[0]) + words.Substring(1) + ".";
            f.Overview = words;
            f.Mood = "Mood: " + NpcTalkFacts.Mood(p).ToLowerInvariant();
            f.Purse = "Purse: " + p.Gold + " gold";
            f.Opinion = "Opinion of you: " + p.Disposition;
            f.Goal = string.IsNullOrEmpty(p.Goal) ? "none written" : p.Goal;
            f.DaysWork = life.WorkDays;
            f.DaysIdle = life.IdleDays;
            f.Face = FaceOf(p);
            int[] now = Sides(life);
            int[] was = Baseline(life.Was);
            for (int i = 0; i < 12; i++)
            {
                f.Trait[i] = now[i];
                f.Mark[i] = was != null ? was[i] / 100f : -1f;
            }
            int since;
            List<string> changed = NpcSelfKnow.Changes(life, out since);
            f.Change = changed.Count == 0 ? "" : string.Join(", ", changed.ToArray());
            f.Feelings.Add(new MindRow("Joy", p.Joy, "ProgressFill"));
            f.Feelings.Add(new MindRow("Anger", p.Anger, "ProgressFill"));
            f.Feelings.Add(new MindRow("Fear", p.Fear, "ProgressFill"));
            f.Feelings.Add(new MindRow("Sadness", p.Sadness, "ProgressFill"));
            f.Feelings.Add(new MindRow("Jealousy", p.Jealousy, "ProgressFill"));
            f.Body.Add(new MindRow("Hunger", life.Hunger, "HealthFill"));
            f.Body.Add(new MindRow("Thirst", life.Thirst, "HealthFill"));
            f.Body.Add(new MindRow("Rest", life.Energy, "FatigueFill"));
            f.Experience.Add(new MindRow("Fighting", p.Skill, "ProgressFill"));
            MindRow practice = new MindRow("Trade practice", NpcSkillBook.LevelOf(life.Xp), "ProgressFill");
            practice.Tail = life.Xp + " xp";
            f.Experience.Add(practice);
            f.Experience.Add(new MindRow("Toward their goal", p.GoalProgress, "ProgressFill"));
            f.Experience.Add(new MindRow("Urge to learn", life.LearnUrge, "ProgressFill"));
            // Every skill they have learned follows, so the box grows as they learn.
            foreach (LearnedSkill skill in NpcSkillShow.Sorted(p))
            {
                f.Experience.Add(new MindRow(skill.Name, skill.Level, "ProgressFill"));
                MindRow full = new MindRow(skill.Name, skill.Level, "ProgressFill");
                full.Tail = NpcSkillBook.Word(skill.Level) + "  ·  " + skill.Xp + " xp  ·  used " + skill.Uses;
                f.SkillRows.Add(full);
            }
            Notes(p, life, f);
            return f;
        }

        /// <summary>The face already on the talk window, or the painted head this person wears. Never a made-up face.</summary>
        static Texture2D FaceOf(NpcProfile p)
        {
            DaggerfallTalkWindow talk = DaggerfallUI.Instance != null ? DaggerfallUI.Instance.TalkWindow : null;
            if (talk != null && talk.CurrentPortrait != null)
                return talk.CurrentPortrait;
            if (p.Outfit < 0 || p.FaceRecord < 0)
                return null;
            Races race = Races.Breton;
            string named = !string.IsNullOrEmpty(p.LookRace) ? p.LookRace : p.Race;
            try { race = (Races)Enum.Parse(typeof(Races), named, true); }
            catch (Exception) { }
            Genders gender = p.Gender == "Male" ? Genders.Male : Genders.Female;
            int archive = PeopleSprites.ArchiveOf(race, gender, p.Outfit, false);
            return PeopleSprites.Portrait(archive, PeopleSprites.HeadIndex(race, gender, p.Outfit, p.FaceRecord));
        }

        static int[] Sides(LifeState life)
        {
            return new int[]
            {
                life.Courage < 0 ? 50 : life.Courage, life.Caution, life.Ambition, life.Generosity, life.Honesty, life.Empathy,
                life.Patience, life.Curiosity, life.Sociability, life.Loyalty,
                life.Trust < 0 ? 50 : life.Trust, life.Reliable > 0 ? life.Reliable : 50,
            };
        }

        static int[] Baseline(string was)
        {
            if (string.IsNullOrEmpty(was))
                return null;
            string[] parts = was.Split('|');
            if (parts.Length < 2)
                return null;
            string[] nums = parts[1].Split(',');
            if (nums.Length < 12)
                return null;
            int[] values = new int[12];
            for (int i = 0; i < 12; i++)
                int.TryParse(nums[i], out values[i]);
            return values;
        }

        /// <summary>
        /// Only lines the record already holds, whole: the newest memories and lessons for the first page, and
        /// everything (memories, lessons, a secret they would tell) for the last.
        /// </summary>
        static void Notes(NpcProfile p, LifeState life, NpcMindFacts f)
        {
            if (p.Memories != null)
            {
                for (int i = p.Memories.Count - 1; i >= 0 && f.Notes.Count < 8; i--)
                    Add(f.Notes, p.Memories[i]);
            }
            if (life.Lessons != null)
            {
                for (int i = life.Lessons.Count - 1; i >= 0 && f.Notes.Count < 12; i--)
                    Add(f.Notes, Lesson(life.Lessons[i]));
            }
            if (f.Notes.Count == 0)
                Add(f.Notes, p.Personality);
            if (f.Notes.Count == 0)
                f.Notes.Add("Nothing written yet.");
            Add(f.More, p.Personality);
            if (p.Memories != null)
                for (int i = p.Memories.Count - 1; i >= 0; i--)
                    Add(f.More, p.Memories[i]);
            if (life.Lessons != null)
                for (int i = life.Lessons.Count - 1; i >= 0; i--)
                    Add(f.More, Lesson(life.Lessons[i]));
            // Reason: family and ties are written out on the "Life and ties" page, so their raw rows are not repeated here.
            if (!string.IsNullOrEmpty(p.Secret) && (p.SecretKnown || p.Disposition > 60))
                Add(f.More, p.Secret);
            if (f.More.Count == 0)
                f.More.Add("Nothing written yet.");
        }

        static string Lesson(string saved)
        {
            string[] parts = saved.Split('|');
            return parts.Length > 1 ? parts[1] : saved;
        }

        // Reason: the whole sentence is kept; the page wraps it and the box scrolls, so nothing is cut.
        static void Add(List<string> into, string line)
        {
            if (string.IsNullOrEmpty(line))
                return;
            line = line.Replace("\r", " ").Replace("\n", " ").Trim();
            if (line.Length > 0 && !into.Contains(line))
                into.Add(line);
        }
    }
}
