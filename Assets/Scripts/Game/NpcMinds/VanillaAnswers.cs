// NPC Minds - the normal topic list (Tell me about / Where is / People / Work) answered by the AI:
// vanilla still finds the facts (places, people, quest clues, map marks), then the NPC says them in
// their own voice and mood, curtly, for a coin, or not at all if the talk has gone badly
using System.Reflection;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace NpcMinds
{
    public static class VanillaAnswers
    {
        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo ConversationField = typeof(DaggerfallTalkWindow).GetField("listboxConversation", Hidden);
        static readonly MethodInfo UpdateScrollBar = typeof(DaggerfallTalkWindow).GetMethod("UpdateScrollBarConversation", Hidden);
        static readonly MethodInfo UpdateScrollButtons = typeof(DaggerfallTalkWindow).GetMethod("UpdateScrollButtonsConversation", Hidden);

        const string Thinking = "...";
        static int lastCount = -1;
        static bool greetingSpoken;

        public static void Reset()
        {
            lastCount = -1;
            greetingSpoken = false;
        }

        /// <summary>Marks the current log as seen, so pairs added by NPC Minds itself are not rewritten.</summary>
        public static void Sync(DaggerfallTalkWindow tw)
        {
            ListBox box = Box(tw);
            lastCount = box != null ? box.Count : -1;
        }

        /// <summary>Called every frame while the talk window is open: spots a new vanilla question/answer pair.</summary>
        public static void Tick(DaggerfallTalkWindow tw)
        {
            ListBox box = Box(tw);
            if (box == null)
                return;
            NpcGreeting.Tick(tw, box);
            // Reason: with a session NpcGreeting speaks the greeting; without one the vanilla greeting is spoken here.
            if (!greetingSpoken && NpcSession.Current == null && box.Count > 0)
            {
                greetingSpoken = true;
                NpcVoice.SayInTalk(box.GetItem(0).textLabel.Text);
            }
            int count = box.Count;
            if (lastCount < 0 || count < lastCount)
            {
                lastCount = count;
                return;
            }
            if (count == lastCount)
                return;
            int added = count - lastCount;
            lastCount = count;

            if (added != 2)
                return;
            string facts = box.GetItem(count - 1).textLabel.Text;
            NpcSession session = NpcSession.Current;
            if (session == null)
            {
                NpcVoice.SayInTalk(facts);
                return;
            }
            // Reason: an NPC who ended the conversation in anger (threats, abuse) does not answer through the topic list
            // either; after a friendly goodbye the plain topic answers still work.
            if (NpcProfileStore.Refuses(session.Profile) || NpcReactions.Pending || NpcRescue.Pending)
            {
                SetAnswer(tw, box, count - 1, session.Profile.Name + " turns away and will not answer you.");
                return;
            }
            // Reason: every answer the AI does not rewrite is still spoken as vanilla wrote it.
            if (TalkChatPanel.Locked || !NpcMindsConfig.Settings.AiVanillaAnswers)
            {
                NpcVoice.Say(session, facts);
                return;
            }
            string question = box.GetItem(count - 2).textLabel.Text;
            Rewrite(tw, box, count - 1, session, question, facts);
        }

        static void Rewrite(DaggerfallTalkWindow tw, ListBox box, int index, NpcSession session, string question, string facts)
        {
            NpcProfile p = session.Profile;
            NpcMindsSettings s = NpcMindsConfig.Settings;
            if (!s.AiEnabled || !NpcMindsConfig.HasKey || NpcBrain.Busy || string.IsNullOrEmpty(facts))
            {
                NpcVoice.Say(session, facts);
                return;
            }

            SetAnswer(tw, box, index, Thinking);
            NpcBrain.PlayerTone = TalkChatPanel.ToneWord();
            NpcBrain.Ask(p, NpcBrain.KindVanilla, BuildLine(question, facts), reply =>
            {
                bool open = NpcSession.Current == session && DaggerfallUI.UIManager.ContainsWindow(tw) && index < box.Count;
                if (!reply.FromAi || string.IsNullOrEmpty(reply.Say))
                {
                    if (open)
                    {
                        SetAnswer(tw, box, index, facts);
                        NpcVoice.Say(session, facts);
                    }
                    return;
                }
                // Reason: once the talk is over, the reply's deeds (gifts, trades, plans) would happen to nobody present.
                if (!open)
                {
                    NpcHud.Say(p.Name + ": " + NpcProfileStore.Clip(reply.Say, 160), 6f);
                    NpcVoice.SayReply(session, reply);
                    return;
                }
                NpcActions.PendingTrade = null;
                string extra;
                try { extra = NpcActions.Apply(p, reply, question); }
                catch (System.Exception ex) { Debug.LogWarning("NPC Minds answer: " + ex); extra = ""; }
                bool trade = NpcActions.PendingTrade == p;
                NpcActions.PendingTrade = null;
                string answer = string.IsNullOrEmpty(extra) ? reply.Say : reply.Say + "  " + extra;
                SetAnswer(tw, box, index, answer);
                NpcVoice.SayReply(session, reply);
                TalkWindowBridge.AfterReply(session, reply, null, trade);
            });
        }

        static string BuildLine(string question, string facts)
        {
            string tone = string.IsNullOrEmpty(NpcBrain.PlayerTone) ? "" : " (" + NpcBrain.PlayerTone + ")";
            return "(The player asks you" + tone + ": \"" + NpcProfileStore.Clip(question, 200) + "\"\n" +
                   "What you know that answers it: \"" + NpcProfileStore.Clip(facts, 500) + "\"\n" +
                   "First remember how this conversation went. If the player threatened you or insulted you badly, you do not answer as if " +
                   "nothing happened: a polite question does not undo it, so refuse, answer coldly or demand they leave, and keep player_hostility " +
                   "for this line at 0. Otherwise say it in your own words, voice and current mood. If you are willing to help, keep every name, place, direction and fact " +
                   "from it and invent nothing new; if it says the place is marked on the map, that has already happened. " +
                   "Answer helpfully unless you truly dislike them: with an opinion of -40 or better you tell what you know, at most a " +
                   "little curtly if the talk went badly. Only with an opinion below -40, or after threats, you may ask a coin for it " +
                   "or refuse. If the text above is only a vague brush-off but you are willing to help, say honestly that you do not know " +
                   "much about it. Never lie about it.)";
        }

        public static void SetAnswer(DaggerfallTalkWindow tw, ListBox box, int index, string text)
        {
            if (index < 0 || index >= box.Count)
                return;
            box.UpdateItem(index, text);
            // Reason: the new text has a different height; vanilla's scroll bar must be recomputed.
            try
            {
                if (UpdateScrollBar != null)
                    UpdateScrollBar.Invoke(tw, null);
                if (UpdateScrollButtons != null)
                    UpdateScrollButtons.Invoke(tw, null);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds topic answer: " + ex.Message);
            }
        }

        static ListBox Box(DaggerfallTalkWindow tw)
        {
            return tw != null && ConversationField != null ? ConversationField.GetValue(tw) as ListBox : null;
        }
    }
}
