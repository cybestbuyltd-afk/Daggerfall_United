// NPC Minds - the classic talk window's own questions, asked from the new talk screen: a topic of the game's
// lists (tell me about; where is a place, a person, a thing), work, and the tone (polite, normal, blunt).
// The game still finds the answer (directions, map marks, quest clues); it is written into the talk exactly as
// the classic window writes it, so the person then says it in their own words (VanillaAnswers), as there.
using System.Reflection;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.UserInterface;
using TalkTone = DaggerfallWorkshop.Game.UserInterface.DaggerfallTalkWindow.TalkTone;

namespace NpcMinds
{
    public static class NpcTalkClassic
    {
        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo ToneField = typeof(DaggerfallTalkWindow).GetField("selectedTalkTone", Hidden);
        static readonly MethodInfo ShowTone = typeof(DaggerfallTalkWindow).GetMethod("UpdateCheckboxes", Hidden);
        static readonly MethodInfo AddPair = typeof(DaggerfallTalkWindow).GetMethod("SetQuestionAnswerPairInConversationListbox", Hidden);

        static TalkTone Current
        {
            get
            {
                DaggerfallTalkWindow tw = TalkWindowBridge.Window;
                object tone = tw != null && ToneField != null ? ToneField.GetValue(tw) : null;
                return tone is TalkTone ? (TalkTone)tone : TalkTone.Normal;
            }
        }

        /// <summary>"Polite", "Normal" or "Blunt" - the tone of the talk window under the screen.</summary>
        public static string Tone { get { return Current.ToString(); } }

        /// <summary>Polite, then normal, then blunt, then polite again. The classic window shows the same choice.</summary>
        public static void NextTone()
        {
            SetTone(((int)Current + 1) % 3);
        }

        /// <summary>Sets the tone the player speaks in from now on: 0 polite, 1 normal, 2 blunt.</summary>
        public static void SetTone(int next)
        {
            DaggerfallTalkWindow tw = TalkWindowBridge.Window;
            if (tw == null || ToneField == null || next < 0 || next > 2)
                return;
            try
            {
                ToneField.SetValue(tw, (TalkTone)next);
                if (ShowTone != null && tw.IsSetup)
                    ShowTone.Invoke(tw, null);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds tone: " + ex.Message);
            }
        }

        /// <summary>Asks one topic of the game's lists, in the chosen tone.</summary>
        public static void Ask(TalkManager.ListItem item)
        {
            DaggerfallTalkWindow tw = TalkWindowBridge.Window;
            if (item == null || tw == null || AddPair == null || NpcBrain.Busy)
                return;
            try
            {
                TalkManager tm = TalkManager.Instance;
                string question = tm.GetQuestionText(item, Current);
                string answer = tm.GetAnswerText(item);
                // Reason: added the way the classic window adds it and not marked as seen, so VanillaAnswers finds
                // the new pair on its next look and lets the person say the facts in their own voice.
                AddPair.Invoke(tw, new object[] { question, answer });
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds topic: " + ex);
            }
        }

        /// <summary>The classic "Where is - Work" question: is there any work around here?</summary>
        public static void AskWork()
        {
            TalkManager.ListItem item = new TalkManager.ListItem();
            item.questionType = TalkManager.QuestionType.Work;
            Ask(item);
        }
    }
}
