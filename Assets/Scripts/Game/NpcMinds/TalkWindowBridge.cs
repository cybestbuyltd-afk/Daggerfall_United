// NPC Minds - links the vanilla talk window to the AI: starts/ends sessions, runs the AI actions
// picked in the talk window's left column and writes every exchange into its conversation log
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace NpcMinds
{
    public static class TalkWindowBridge
    {
        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly MethodInfo AddPairMethod = typeof(DaggerfallTalkWindow).GetMethod("SetQuestionAnswerPairInConversationListbox", Hidden);

        const string MealLine = "Could I get something to eat?";
        const string HealLine = "I am hurt. Can you tend my wounds?";

        static bool talkOpen;
        // #region agent log
        static int dbgCount = -1;
        // #endregion

        /// <summary>Call right before opening the talk window with the talk key so it starts in AI chat.</summary>
        public static void RequestAiMode()
        {
            aiModeRequestedAt = Time.realtimeSinceStartup;
            guardTalkKey = true;
        }
        static float aiModeRequestedAt = -100f;
        static bool guardTalkKey;
        // Reason: by name, because only the game with the built-in mods has this switch on its talk window.
        static readonly FieldInfo CoveredField = typeof(DaggerfallTalkWindow).GetField("Covered", BindingFlags.Public | BindingFlags.Static);
        static readonly FieldInfo CloseDeferredField = typeof(DaggerfallTalkWindow).GetField("isCloseWindowDeferred", Hidden);

        static IUserInterfaceManager UI { get { return DaggerfallUI.UIManager; } }
        // Reason: DaggerfallUI re-creates its persistent windows when a mod registers a custom window, so its TalkWindow can be
        // a fresh, unshown instance while the talk on screen is the old one - follow the talk window really on the stack.
        static DaggerfallTalkWindow shown;
        static DaggerfallTalkWindow Talk
        {
            get
            {
                DaggerfallTalkWindow top = UI.TopWindow as DaggerfallTalkWindow;
                if (top != null)
                    return shown = top;
                return shown != null && UI.ContainsWindow(shown) ? shown : DaggerfallUI.Instance.TalkWindow;
            }
        }

        /// <summary>The talk window really on the stack (the new talk screen sits on top of it).</summary>
        public static DaggerfallTalkWindow Window { get { return Talk; } }

        // Reason: a goods list or a message draws the window it was opened from behind itself. From the new talk
        // screen that must be the screen, not the stone window hidden under it.
        public static IUserInterfaceWindow Front
        {
            get
            {
                IUserInterfaceWindow top = UI.TopWindow;
                return top is NpcTalkScreen ? top : Talk;
            }
        }

        /// <summary>A talk session is open (the talk window is on the stack, perhaps under a goods list or a message).</summary>
        public static bool IsOpen { get { return talkOpen; } }

        /// <summary>Called every frame by the mod: tracks talk sessions and the talk-window hotkey.</summary>
        public static void Tick(KeyCode talkKey)
        {
            DaggerfallTalkWindow tw = Talk;
            bool open = tw != null && UI.ContainsWindow(tw);
            // Reason: set every frame, also with no talk open, so the stone window is never drawn - not even for
            // the first frame of a talk - while the new screen is the one in use.
            bool covered = CoveredField != null && !NpcMindsConfig.Settings.ClassicTalk && !NpcTalkScreen.Yielded;
            if (CoveredField != null)
                CoveredField.SetValue(null, covered);
            // #region agent log
            if (UI.WindowCount != dbgCount) { dbgCount = UI.WindowCount; NpcHandover.Dbg("H59", "ui stack", "{\"frame\":" + Time.frameCount + ",\"count\":" + dbgCount + ",\"top\":" + NpcHandover.Q(UI.TopWindow != null ? UI.TopWindow.GetType().Name : "none") + ",\"topIsTalk\":" + NpcHandover.B(UI.TopWindow == tw) + ",\"contains\":" + NpcHandover.B(open) + ",\"esc\":" + NpcHandover.B(Input.GetKey(KeyCode.Escape)) + ",\"twId\":" + (tw != null ? tw.GetHashCode() : 0) + ",\"uiTalkId\":" + (DaggerfallUI.Instance.TalkWindow != null ? DaggerfallUI.Instance.TalkWindow.GetHashCode() : 0) + "}"); }
            // #endregion

            if (open && !talkOpen)
            {
                // #region agent log
                NpcHandover.Dbg("H54", "talk window open", "{\"frame\":" + Time.frameCount + "}");
                // #endregion
                talkOpen = true;
                NpcTarget target = NpcTarget.FromTalkManager();
                if (target != null)
                {
                    NpcGreeting.OnSessionBegin(NpcSession.Begin(target));
                    RefuseIfThreatened();
                }
            }
            else if (!open && talkOpen)
            {
                // #region agent log
                NpcHandover.Dbg("H54", "talk window gone", "{\"frame\":" + Time.frameCount + ",\"top\":" + NpcHandover.Q(UI.TopWindow != null ? UI.TopWindow.GetType().Name : "none") + "}");
                // #endregion
                talkOpen = false;
                closeAt = -1f;
                bareSince = -1f;
                NpcTalkScreen.Yielded = false;
                if (UI.TopWindow is NpcTalkScreen)
                    UI.PopWindow();
                NpcListen.Cancel();
                NpcTalkReplies.Clear();
                TalkChatPanel.Reset();
                VanillaAnswers.Reset();
                NpcGreeting.Reset();
                NpcSession.End();
            }

            if (!open)
                return;
            // Reason: the NPC shouted for help; close the talk so the watch, defender or mob can act.
            if (closeAt > 0f && Time.realtimeSinceStartup >= closeAt && (UI.TopWindow == tw || UI.TopWindow is NpcTalkScreen))
            {
                closeAt = -1f;
                if (UI.TopWindow is NpcTalkScreen)
                    UI.PopWindow();
                tw.CloseWindow();
                return;
            }
            if (NpcSession.Current != null)
                NpcSession.Current.KeepFacing();
            // Reason: a window builds its controls on its first update, a frame after it opens. The new screen is
            // put over it at once, so the stone window is built here instead of waiting for a frame of its own.
            if (covered && !tw.IsSetup && UI.TopWindow == tw)
                tw.Update();
            if (!TalkChatPanel.EnsureInjected(tw))
            {
                // Reason: a covered stone window that never gets its screen pauses the game with nothing on screen.
                if (covered && UI.TopWindow == tw)
                {
                    if (bareSince < 0f)
                        bareSince = Time.realtimeSinceStartup;
                    else if (Time.realtimeSinceStartup - bareSince > 1f)
                        tw.CloseWindow();
                }
                else
                    bareSince = -1f;
                return;
            }
            bareSince = -1f;

            // Reason: only honour a request made just now, so a failed open does not affect the next normal talk.
            if (Time.realtimeSinceStartup - aiModeRequestedAt < 1.5f)
            {
                aiModeRequestedAt = -100f;
                TalkChatPanel.SetActive(true);
            }
            CancelVanillaGoodbyeKey(tw, talkKey);
            VanillaAnswers.Tick(tw);
            TalkChatPanel.Tick(tw);
            // Reason: the new screen covers the stone window. It is not opened again after Topics > Old topic window.
            if (!NpcMindsConfig.Settings.ClassicTalk && !NpcTalkScreen.Yielded && UI.TopWindow == tw)
                UI.PushWindow(new NpcTalkScreen(UI));
            NpcListen.Tick(UI.TopWindow == tw || UI.TopWindow is NpcTalkScreen);
        }

        /// <summary>
        /// Vanilla binds GOODBYE to G (TalkExit) and closes the window when that key is released.
        /// Reason: the G press that opened AI chat would otherwise close the talk window while the NPC is answering.
        /// </summary>
        static void CancelVanillaGoodbyeKey(DaggerfallTalkWindow tw, KeyCode talkKey)
        {
            bool keyHeld = Input.GetKey(talkKey) || Input.GetKeyUp(talkKey);
            if (CloseDeferredField != null && (TalkChatPanel.Active || (guardTalkKey && keyHeld)))
                CloseDeferredField.SetValue(tw, false);
            if (!keyHeld)
                guardTalkKey = false;
        }

        /// <summary>Free speech typed into the talk window.</summary>
        public static void Say(string line)
        {
            Send(NpcBrain.KindTalk, line);
        }

        /// <summary>An entry of the AI action list (same order as TalkChatPanel.Actions).</summary>
        public static void RunAction(int index)
        {
            // Reason: the skill page is only a reading of the book, so a child can open it too.
            if (index == TalkChatPanel.SkillsAction)
            {
                ShowSkills();
                return;
            }
            // Reason: the mind page only reads the saved record, so a child can open it too.
            if (index == TalkChatPanel.MindAction)
            {
                NpcMindWindow.Open(NpcSession.Current != null ? NpcSession.Current.Profile : null);
                return;
            }
            // Reason: a child's menu is only free speech. The adult actions do not run.
            if (NpcSession.Current != null && NpcLifeStage.IsChild(NpcSession.Current.Profile))
                return;
            switch (index)
            {
                case 0: Send(NpcBrain.KindSelf, null); break;
                case 1: Send(NpcBrain.KindWork, null); break;
                case 2: Send(NpcBrain.KindRumor, null); break;
                case 3: Send(NpcBrain.KindReputation, null); break;
                case 4: Send(NpcBrain.KindNews, null); break;
                case 5: Send(NpcBrain.KindTrade, null); break;
                case 6: Send(NpcBrain.KindTalk, MealLine); break;
                case 7: Send(NpcBrain.KindTalk, HealLine); break;
                case 8: Send(NpcBrain.KindJoin, null); break;
                case 10: ShowBio(); break;
                case 12: UI.PushWindow(new NpcMindsSettingsWindow(UI)); break;
                case 13: Help(); break;
                // Reason: the list of regional places is a topic to pick. It has no key of its own any more.
                case TalkChatPanel.PlacesAction: NpcTalkKeys.AskPlaces(); break;
            }
        }

        static string QuestionFor(string kind, string playerLine)
        {
            switch (kind)
            {
                case NpcBrain.KindSelf: return "Tell me about yourself.";
                case NpcBrain.KindWork: return "Any work for me?";
                case NpcBrain.KindRumor: return "Heard any rumors?";
                case NpcBrain.KindReputation: return "What do people say of me?";
                case NpcBrain.KindNews: return "What's the news?";
                case NpcBrain.KindTrade: return "Show me your goods.";
                case NpcBrain.KindJoin: return "Will you travel with me?";
                default: return playerLine;
            }
        }

        static void Send(string kind, string playerLine)
        {
            NpcSession session = NpcSession.Current;
            if (session == null)
                return;
            // #region agent log
            NpcHandover.Dbg("H13", "send", "{\"kind\":" + NpcHandover.Q(kind) + ",\"busy\":" + NpcHandover.B(NpcBrain.Busy) + "}");
            // #endregion
            // Reason: a double-click on the action list sends twice; the repeat must not add a second (offline) answer.
            if (NpcBrain.Busy)
            {
                NpcHud.Say(session.Profile.Name + " is still thinking...", 2f);
                return;
            }
            NpcPlanFetch.NewTurn();
            // Reason: the player's typed words must not smuggle in game lines; list actions are game-written and untouched.
            if (kind == NpcBrain.KindTalk)
                playerLine = NpcBrain.CleanPlayerLine(playerLine);
            string question = QuestionFor(kind, playerLine);
            // Reason: the vanilla tone checkboxes (polite/normal/blunt) also colour how the AI hears the player.
            NpcBrain.PlayerTone = TalkChatPanel.ToneWord();

            NpcBrain.Ask(session.Profile, kind, playerLine, reply =>
            {
                // Reason: a reply that arrives after the talk ended belongs to no one; it changes nothing in the world.
                if (NpcSession.Current != session || !UI.ContainsWindow(Talk))
                {
                    // #region agent log
                    NpcHandover.Dbg("H12", "stale talk reply dropped", "{\"kind\":" + NpcHandover.Q(kind) + ",\"fromAi\":" + NpcHandover.B(reply.FromAi) + "}");
                    // #endregion
                    if (reply.FromAi)
                    {
                        NpcHud.Say(session.Profile.Name + ": " + NpcProfileStore.Clip(reply.Say, 160), 6f);
                        NpcVoice.SayReply(session, reply);
                    }
                    NpcHandover.Unstage();
                    return;
                }
                NpcActions.PendingTrade = null;
                // #region agent log
                NpcHandover.Dbg("H14", "reply in", "{\"kind\":" + NpcHandover.Q(kind) + ",\"gold\":" + GameManager.Instance.PlayerEntity.GoldPieces + "}");
                // #endregion
                // Reason: log the question (also for list actions) so the NPC knows what it was already asked.
                NpcShop.TalkTurn = kind == NpcBrain.KindTalk;
                string extra;
                // Reason: one failing subsystem must not swallow the answer - the NPC's words still show.
                try { NpcOfficeTalk.Settle(session.Profile, reply, playerLine); extra = NpcActions.Apply(session.Profile, reply, question); }
                catch (System.Exception ex) { Debug.LogWarning("NPC Minds apply: " + ex); extra = ""; }
                finally { NpcShop.TalkTurn = false; }
                bool trade = NpcActions.PendingTrade == session.Profile;
                NpcActions.PendingTrade = null;
                // Reason: anyone with goods who is asked for their wares shows them (as a shop does in vanilla), whatever the AI chose.
                if (kind == NpcBrain.KindTrade && session.Profile.Disposition >= -30 &&
                    (NpcShop.Keeps(session.Profile) || session.Profile.Goods.Count > 0 || session.Profile.Held.Count > 0))
                    trade = true;
                // Reason: in talk a shop sells by word (NpcShop.Settle); the goods page opens only for "Show me your goods".
                if (kind == NpcBrain.KindTalk && NpcShop.Keeps(session.Profile))
                    trade = false;
                // Reason: a distrusting NPC whose words said "take a look" showed nothing - the game says why, so no deed is left hanging.
                if (!trade && (kind == NpcBrain.KindTrade || reply.Action == "trade") && session.Profile.Disposition < -30)
                    extra = (string.IsNullOrEmpty(extra) ? "" : extra + "  ") + "(" + session.Profile.Name + " distrusts you too much to show you anything.)";
                // #region agent log
                NpcHandover.Dbg("H11", "trade open?", "{\"kind\":" + NpcHandover.Q(kind) + ",\"action\":" + NpcHandover.Q(reply.Action) + ",\"trade\":" + NpcHandover.B(trade) + "}");
                // #endregion
                string answer = reply.Say;
                if (!string.IsNullOrEmpty(extra))
                    answer += "  " + extra;
                if (!reply.FromAi && !string.IsNullOrEmpty(reply.Error))
                    answer += "  [offline: " + NpcProfileStore.Clip(reply.Error, 80) + "]";
                // Reason: players don't know shops sell by word; one tip per shopkeeper per talk shows the sentences.
                if (NpcShop.Keeps(session.Profile) && tipShownFor != session)
                {
                    tipShownFor = session;
                    answer += "  (Tip: say \"I want to buy a <item>\", pick \"Give or sell an item...\" to sell or gift, " +
                              "or \"How to talk (help)\" for more.)";
                }

                AddPair(question, answer);
                // Reason: only the NPC's own words are spoken, not the game notes and tips added to the answer
                NpcVoice.SayReply(session, reply);
                AfterReply(session, reply, playerLine, trade);
            });
        }

        /// <summary>Ends the talk, opens trading, or closes the window when the NPC is about to act against the player.</summary>
        public static void AfterReply(NpcSession session, NpcReply reply, string playerLine, bool trade)
        {
            NpcTalkReplies.Offer(reply);
            // Reason: after a threat they walk off; the window closing is them leaving, not a menu step.
            // Reason: a report on a running quest is settled by the quest itself, which only moves once the talk is closed.
            bool office = !NpcProfileStore.Refuses(session.Profile) && NpcOfficeTalk.Run(session, reply, playerLine, UI, Front);
            if (office || NpcReactions.Pending || NpcRescue.Pending || NpcProfileStore.Refuses(session.Profile))
            {
                NpcReward.Reset();
                TalkChatPanel.Locked = true;
                closeAt = Time.realtimeSinceStartup + ReactionCloseDelay;
            }
            else if (reply.EndConversation || IsFarewell(playerLine))
            {
                NpcReward.Reset();
                TalkChatPanel.Locked = true;
            }
            else if (NpcReward.ReadyToOpen(session.Profile))
                NpcReward.Open(UI, Front, session.Profile);
            else if (trade)
                NpcGoods.OpenTrade(UI, Front, session.Profile);
        }

        /// <summary>Someone the player threatened or abused will not talk again until RefuseUntil passes.</summary>
        static void RefuseIfThreatened()
        {
            NpcSession session = NpcSession.Current;
            if (session == null || !NpcProfileStore.Refuses(session.Profile))
                return;
            TalkChatPanel.Locked = true;
            closeAt = Time.realtimeSinceStartup + RefuseCloseDelay;
            NpcHud.Say(session.Profile.Name + " glares at you and refuses to speak.", 4f);
        }

        static NpcSession tipShownFor;
        const float ReactionCloseDelay = 3.5f, RefuseCloseDelay = 1.5f;
        static float closeAt = -1f;
        static float bareSince = -1f;

        static bool IsFarewell(string line)
        {
            if (string.IsNullOrEmpty(line))
                return false;
            string l = line.Trim().ToLowerInvariant().TrimEnd('.', '!');
            return l == "bye" || l == "goodbye" || l == "farewell" || l.StartsWith("goodbye ") || l.StartsWith("farewell ");
        }

        /// <summary>A line that arrives after the reply (the planner's plan): into the open talk with them, else on screen.</summary>
        public static void Note(NpcProfile p, string line)
        {
            if (string.IsNullOrEmpty(line))
                return;
            NpcSession session = NpcSession.Current;
            if (session != null && session.Profile == p && UI.ContainsWindow(Talk))
                AddPair("...", line);
            else
                NpcHud.Say(NpcProfileStore.Clip(line, 160), 6f);
        }

        static void AddPair(string question, string answer)
        {
            if (AddPairMethod == null)
                return;
            try
            {
                AddPairMethod.Invoke(Talk, new object[] { question, answer });
                VanillaAnswers.Sync(Talk);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds conversation log: " + ex.Message);
            }
        }

        static void Help()
        {
            if (UI.TopWindow is NpcTalkScreen)
                Page("How to talk", new List<string>(NpcHelpText.TalkHelp));
            else
                DaggerfallUI.MessageBox(NpcHelpText.TalkHelp);
        }

        static void ShowBio()
        {
            if (NpcSession.Current == null)
                return;
            NpcProfile p = NpcSession.Current.Profile;
            TownState town = NpcWorldStore.Town(p.Region, p.Town);
            var rows = new List<string>
            {
                p.Name + " - " + p.Race + " " + p.Gender.ToLowerInvariant(),
                p.Role + ", " + p.Town,
                "",
                NpcProfileStore.Clip(p.Bio, 300),
                "",
                "Personality: " + p.Personality,
                "Goal: " + NpcWords.Third(p.Goal),
                "Secret: " + (p.Disposition > 60 ? p.Secret : "???"),
                "Mood: " + p.Mood + "   Opinion of you: " + p.Disposition + " (" + OpinionWord(p.Disposition) + ")",
                "Met " + p.TimesMet + " time(s). Jobs given: " + p.QuestsGiven + ". Gold given: " + p.GoldGiven,
                "You are " + NpcWorldStore.StandingWord(town.Standing) + " in " + p.Town + ".",
                "Work: " + p.Occupation + " (skill " + p.Skill + ")   Purse: ~" + p.Gold + "g" + (p.Protected ? "   [protected]" : ""),
                "Goods: " + NpcGoods.Describe(p),
            };
            if (!string.IsNullOrEmpty(p.Spouse))
                rows.Add("Married to " + p.Spouse);
            if (p.HasShop)
                rows.Add("Owns the shop \"" + p.ShopName + "\"");
            NpcWorkplace.BioRows(p, rows);
            NpcSelfKnow.BioRows(p, rows);
            if (!string.IsNullOrEmpty(p.HomeName) || p.HomeKey != 0)
                rows.Add("- Home: " + (string.IsNullOrEmpty(p.HomeName) ? "house #" + p.HomeKey : p.HomeName) +
                         (p.Home == NpcHomes.Homeless ? " (marked homeless)" : ""));
            if (p.Beliefs.Count > 0)
                rows.Add("Believes: " + string.Join(", ", p.Beliefs.ConvertAll(b => b.Replace("|", " / ")).ToArray()));
            if (p.Relations.Count > 0)
                rows.Add("Relations: " + string.Join(", ", p.Relations.ToArray()));
            if (p.Memories.Count > 0)
            {
                rows.Add("");
                rows.Add("Remembers:");
                for (int i = Mathf.Max(0, p.Memories.Count - 4); i < p.Memories.Count; i++)
                    rows.Add("- " + NpcProfileStore.Clip(p.Memories[i], 90));
            }
            NpcCrew.BioRows(p, rows);
            if (NpcEconomy.On)
                NpcSimStore.BioRows(p, rows);
            if (NpcEconomy.On)
                NpcSkillShow.BioRows(p, rows);
            NpcHabits.BioRows(p, rows);

            Page("About " + p.Name, rows);
        }

        static void ShowSkills()
        {
            if (NpcSession.Current == null)
                return;
            var rows = new List<string>();
            NpcSkillShow.TalkRows(NpcSession.Current.Profile, rows);
            Page(NpcSession.Current.Profile.Name + " - skills", rows);
        }

        // Reason: on the new talk screen a page to read opens inside its box; the classic window keeps the message box.
        static void Page(string heading, List<string> rows)
        {
            NpcTalkScreen screen = UI.TopWindow as NpcTalkScreen;
            if (screen != null)
            {
                screen.ShowText(heading, rows);
                return;
            }
            var box = new DaggerfallMessageBox(UI, Front, true);
            box.SetText(rows.ToArray());
            box.ClickAnywhereToClose = true;
            box.Show();
        }

        /// <summary>Test help ("-talkshot"): opens the skill page (0), the bio (1) or the goods (2) as the talk does.</summary>
        public static string TestShow(int what)
        {
            if (NpcSession.Current == null)
                return "nothing - no talk is open";
            if (what == 0) ShowSkills();
            else if (what == 1) ShowBio();
            else NpcGoods.OpenTrade(UI, Front, NpcSession.Current.Profile);
            return UI.TopWindow != null ? UI.TopWindow.GetType().Name : "nothing";
        }

        public static string OpinionWord(int d)
        {
            if (d >= 60) return "devoted";
            if (d >= 25) return "friendly";
            if (d > -25) return "neutral";
            if (d > -60) return "wary";
            return "hostile";
        }
    }
}
