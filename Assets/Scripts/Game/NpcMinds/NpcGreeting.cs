// NPC Minds - the opening line of every talk is spoken by the AI from the NPC's own opinion and memories
// (not vanilla's random faction greeting), and it knows how long ago you last spoke and what was said.
using System.Reflection;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace NpcMinds
{
    public static class NpcGreeting
    {
        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo RejectedField = typeof(TalkManager).GetField("alreadyRejectedOnce", Hidden);
        static readonly FieldInfo ToneField = typeof(TalkManager).GetField("toneReactionForTalkSession", Hidden);

        const int CivilOpinion = -40, HelpfulToneReaction = 60, JustNowMinutes = 90;

        const float ApproachValidSeconds = 5f;

        static bool pending;
        static string approachReason;     // set before the talk opens
        static float approachAt;
        static string sessionReason;      // taken by the session that the approach opened

        /// <summary>Set just before an NPC who walked up to the player opens the talk.</summary>
        public static void SetApproach(string reason)
        {
            approachReason = reason;
            approachAt = Time.realtimeSinceStartup;
        }

        /// <summary>True while an approach is waiting for its talk window (vanilla may refuse to open it).</summary>
        public static bool ApproachPending { get { return approachReason != null; } }

        public static void CancelApproach()
        {
            approachReason = null;
        }

        /// <summary>Undoes vanilla's random "rejected" greeting, which makes the next talk attempt fail.</summary>
        public static void ClearRejection()
        {
            try
            {
                if (RejectedField != null && GameManager.HasInstance)
                    RejectedField.SetValue(GameManager.Instance.TalkManager, false);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds rejection reset: " + ex.Message);
            }
        }

        /// <summary>A talk session started: prepares the AI greeting and undoes vanilla's random rejection.</summary>
        public static void OnSessionBegin(NpcSession s)
        {
            NpcProfile p = s.Profile;
            pending = true;
            sessionReason = approachReason != null && Time.realtimeSinceStartup - approachAt < ApproachValidSeconds ? approachReason : null;
            approachReason = null;
            TalkManager tm = GameManager.Instance.TalkManager;
            try
            {
                // Reason: vanilla rolls a random "rejected" greeting and then answers "you get no response" to the
                // next talk attempt; the NPC's own opinion decides that here instead.
                if (RejectedField != null && !NpcProfileStore.Refuses(p))
                    RejectedField.SetValue(tm, false);
                // Reason: vanilla topic answers depend on a dice roll per tone; when the AI speaks them, the
                // facts must be there and the NPC's opinion and mood choose how they are said.
                NpcMindsSettings set = NpcMindsConfig.Settings;
                if (ToneField != null && set.AiEnabled && set.AiVanillaAnswers && NpcMindsConfig.HasKey && p.Disposition > CivilOpinion)
                {
                    var tones = ToneField.GetValue(tm) as int[];
                    if (tones != null)
                        for (int i = 0; i < tones.Length; i++)
                            tones[i] = HelpfulToneReaction;
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds greeting setup: " + ex.Message);
            }

            if (p.Chat.Count > 0 && p.LastMetMinute >= 0)
                NpcProfileStore.AddChat(p, "(later)", "The talk ended; the player came back " + Ago(p) + " later.");
        }

        public static void Reset()
        {
            pending = false;
            sessionReason = null;
        }

        /// <summary>Called every frame while the talk window is open: replaces the vanilla greeting once.</summary>
        public static void Tick(DaggerfallTalkWindow tw, ListBox box)
        {
            NpcSession session = NpcSession.Current;
            if (!pending || session == null || box == null || box.Count < 1 || NpcBrain.Busy)
                return;
            pending = false;
            NpcProfile p = session.Profile;
            string reason = sessionReason;
            sessionReason = null;

            if (NpcProfileStore.Refuses(p))
            {
                VanillaAnswers.SetAnswer(tw, box, 0, p.Name + " glares at you and says nothing.");
                return;
            }
            string vanilla = box.GetItem(0).textLabel.Text;
            NpcMindsSettings s = NpcMindsConfig.Settings;
            // Reason: a quest NPC's vanilla greeting carries the quest text, which must not be lost.
            if (!s.AiEnabled || !NpcMindsConfig.HasKey || (session.Target.Static != null && NpcTarget.IsQuestNpc(session.Target.Static)))
            {
                NpcVoice.Say(session, vanilla);
                return;
            }

            VanillaAnswers.SetAnswer(tw, box, 0, "...");
            NpcBrain.Ask(p, NpcBrain.KindGreet, GreetLine(p, reason), reply =>
            {
                bool open = NpcSession.Current == session && DaggerfallUI.UIManager.ContainsWindow(tw) && box.Count > 0;
                if (!reply.FromAi || string.IsNullOrEmpty(reply.Say))
                {
                    if (open)
                    {
                        // Reason: vanilla often says "stranger" even when TimesMet/Chat prove they know the player.
                        string fall = vanilla;
                        if (NpcClever.KnowsPlayer(p) && NpcClever.HasStranger(fall))
                            fall = NpcClever.KnownGreetPublic(p);
                        VanillaAnswers.SetAnswer(tw, box, 0, fall);
                        NpcVoice.Say(session, fall);
                    }
                    return;
                }
                // Reason: the player has not said anything yet, so nothing in the greeting is their hostility.
                reply.Hostility = 0;
                NpcActions.PendingTrade = null;
                // Reason: a greeting that arrives after the talk closed does nothing to anyone.
                if (!open)
                    return;
                string extra;
                try { extra = NpcActions.Apply(p, reply, null); }
                catch (System.Exception ex) { Debug.LogWarning("NPC Minds greeting: " + ex); extra = ""; }
                NpcActions.PendingTrade = null;
                if (open)
                {
                    NpcGreetVariety.Said(p, reply.Say);
                    VanillaAnswers.SetAnswer(tw, box, 0, string.IsNullOrEmpty(extra) ? reply.Say : reply.Say + "  " + extra);
                    NpcVoice.SayReply(session, reply);
                    TalkWindowBridge.AfterReply(session, reply, null, false);
                }
            });
        }

        static string GreetLine(NpcProfile p, string reason)
        {
            string bond = string.IsNullOrEmpty(p.Bond) ? "" : " They are your " + p.Bond + "; greet them as such.";
            // Reason: the rule against opening with the same story stands last, where the model heeds it most.
            string own = " Greet them from YOUR OWN opinion of them and what happened between you, not from rumour alone; " +
                         "with an opinion above " + CivilOpinion + " you are at least civil." + NpcGreetVariety.Rule(p);
            if (!string.IsNullOrEmpty(reason))
                return "(You walked up to the player yourself and started this conversation, because " + reason +
                       ". Open with it in your own words and character." + bond + ")";
            WorldState w = NpcWorldStore.World;
            if (w.DateKey == p.Key && w.DateMet && NpcPartnerBody.CurrentBuilding() == w.DateBuilding &&
                p.LastMetMinute < w.DateAtMinute - 60)
            {
                // #region agent log
                NpcHandover.Dbg("H88", "greeting at the kept meeting", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"place\":" + NpcHandover.Q(w.DatePlace) + "}");
                // #endregion
                return "(The player has just arrived at " + w.DatePlace + " to meet you, as the two of you agreed earlier. " +
                       "Greet them as someone who kept their word - glad, relieved or teasing, as fits you - and start the " +
                       "meeting itself; this is not trade - do not list or offer your wares, and leave news and rumours unless they ask." + bond + ")";
            }
            // Reason: TimesMet is the durable record of knowing them; LastMetMinute alone could still yield "stranger".
            if (p.TimesMet <= 0 && p.LastMetMinute < 0)
                return "(A stranger you have never spoken to before approaches you. Greet them as fits your mood and personality." + own + ")";
            int minutes = p.LastMetMinute < 0 ? 99999 : NpcProfileStore.CurrentMinute() - p.LastMetMinute;
            if (minutes <= JustNowMinutes)
                return "(The player comes back to you only " + Ago(p) + " after your last talk ended. You remember all of it " +
                       "(see the conversation so far). React to them coming back and pick up where you left off - never greet " +
                       "them like a stranger or as if you had not just spoken." + bond + own + ")";
            return "(The player approaches you again; you have met them " + p.TimesMet + " time(s) before" +
                   (p.LastMetMinute >= 0 ? ", last " + Ago(p) + " ago" : "") +
                   ". Remember what you talked about and how it went, greet them as someone you know - never as a stranger." +
                   bond + own + ")";
        }

        /// <summary>"a few minutes", "45 minutes", "2 hours", "3 days" since the last talk ended.</summary>
        public static string Ago(NpcProfile p)
        {
            int minutes = Mathf.Max(0, NpcProfileStore.CurrentMinute() - p.LastMetMinute);
            if (minutes < 10) return "a few minutes";
            if (minutes < 120) return minutes + " minutes";
            if (minutes < 1440) return (minutes / 60) + " hours";
            return (minutes / 1440) + " days";
        }
    }
}
