// NPC Minds - in-game settings (F10): provider, model, API key, behaviour toggles
using System;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace NpcMinds
{
    public class NpcMindsSettingsWindow : DaggerfallListPickerWindow
    {
        static readonly int[] GiftSteps = { 0, 25, 50, 100, 250 };
        static readonly string[] Lengths = { "Short", "Medium", "Long" };

        // Row indices (kept as constants so labels and handlers stay in sync)
        // Reason: CLEAN MEMORY sits at the top; lower rows are only reachable by scrolling the list.
        const int RowForget = 1, RowAi = 2, RowProvider = 3, RowModel = 4, RowKeyStatus = 5, RowPaste = 6, RowType = 7,
                  RowLength = 8, RowQuests = 9, RowGifts = 10, RowGiftMax = 11, RowRumors = 12, RowLife = 13,
                  RowSociety = 14, RowDeaths = 15, RowCompanions = 16, RowVanilla = 17, RowHostility = 18, RowRomance = 19,
                  RowApproach = 20, RowChatter = 21, RowStories = 22, RowStrict = 23, RowAbandon = 24, RowDismiss = 25, RowCustomUrl = 26,
                  RowTest = 27, RowReload = 28, RowFiles = 29, RowClose = 30;

        public NpcMindsSettingsWindow(IUserInterfaceManager uiManager)
            : base(uiManager, null)
        {
        }

        protected override void Setup()
        {
            base.Setup();
            NpcMindsSettings s = NpcMindsConfig.Settings;

            listBox.AddItem(s.AiEnabled && !NpcMindsConfig.HasKey ? "-- SET UP: copy key > Paste key --" : "-- NPC Minds settings (scroll for more) --");
            listBox.AddItem(">> CLEAN MEMORY: NPCs forget everything <<");
            listBox.AddItem("AI replies: " + OnOff(s.AiEnabled));
            listBox.AddItem("Provider: " + s.Provider);
            listBox.AddItem("Model: " + NpcProfileStore.Clip(s.Model, 22));
            listBox.AddItem("Key: " + NpcMindsConfig.MaskedKey());
            listBox.AddItem("Paste key from clipboard");
            listBox.AddItem("Type key...");
            listBox.AddItem("Reply length: " + s.ReplyLength);
            listBox.AddItem("NPCs give quests: " + OnOff(s.AllowQuests));
            listBox.AddItem("NPCs give gold: " + OnOff(s.AllowGifts));
            listBox.AddItem("Max gift: " + s.MaxGiftGold + " gold");
            listBox.AddItem("Rumors: " + OnOff(s.AllowRumors));
            listBox.AddItem("Life between visits: " + OnOff(s.LifeBetweenVisits));
            listBox.AddItem("Society simulation: " + OnOff(s.SocietySim));
            listBox.AddItem("Deaths & trials: " + OnOff(s.AllowDeaths));
            listBox.AddItem("Companions: " + OnOff(s.AllowCompanions));
            listBox.AddItem("AI answers normal topics: " + OnOff(s.AiVanillaAnswers));
            listBox.AddItem("NPCs fight back / guards: " + OnOff(s.AllowHostility));
            listBox.AddItem("Romance & going out: " + OnOff(s.AllowRomance));
            listBox.AddItem("NPCs come to talk to you: " + OnOff(s.NpcsApproach));
            listBox.AddItem("Street chatter you overhear: " + OnOff(s.StreetChatter));
            listBox.AddItem("Plans & stories: " + OnOff(s.AllowStories));
            listBox.AddItem("Strict truth (no inventions): " + OnOff(s.StrictTruth));
            listBox.AddItem(NpcPlan.All.Count > 0 ? "Your plans (" + NpcPlan.All.Count + ")..." : "(no plans)");
            listBox.AddItem(NpcCompanion.Active ? "Dismiss companion" : "(no companion)");
            listBox.AddItem("Custom URL...");
            listBox.AddItem("Test connection");
            listBox.AddItem("Reload config files");
            listBox.AddItem("Show file locations");
            listBox.AddItem("Close");

            OnItemPicked += OnPicked;
        }

        static string OnOff(bool b) { return b ? "ON" : "OFF"; }

        void OnPicked(int index, string item)
        {
            NpcMindsSettings s = NpcMindsConfig.Settings;
            switch (index)
            {
                case RowAi: s.AiEnabled = !s.AiEnabled; SaveAndRefresh(); break;
                case RowProvider: NpcMindsConfig.NextProvider(); Refresh(); break;
                case RowModel:
                    NpcModelPicker.Open(uiManager, this,
                        () => EditText("Model name (e.g. openai/gpt-4.1-mini):", s.Model, 80, v => { s.Model = v; SaveAndRefresh(); }), Refresh);
                    break;
                case RowKeyStatus: ShowInfo("API key: " + NpcMindsConfig.MaskedKey(), "Stored in: " + NpcMindsConfig.KeyPath); break;
                case RowPaste: PasteKey(); break;
                case RowType: EditText("Paste or type your API key:", "", 220, v => { NpcMindsConfig.SetApiKey(v); Refresh(); }); break;
                case RowLength: s.ReplyLength = Lengths[(Array.IndexOf(Lengths, s.ReplyLength) + 1) % Lengths.Length]; SaveAndRefresh(); break;
                case RowQuests: s.AllowQuests = !s.AllowQuests; SaveAndRefresh(); break;
                case RowGifts: s.AllowGifts = !s.AllowGifts; SaveAndRefresh(); break;
                case RowGiftMax: s.MaxGiftGold = NextGift(s.MaxGiftGold); SaveAndRefresh(); break;
                case RowRumors: s.AllowRumors = !s.AllowRumors; SaveAndRefresh(); break;
                case RowLife: s.LifeBetweenVisits = !s.LifeBetweenVisits; SaveAndRefresh(); break;
                case RowSociety: s.SocietySim = !s.SocietySim; SaveAndRefresh(); break;
                case RowDeaths: s.AllowDeaths = !s.AllowDeaths; SaveAndRefresh(); break;
                case RowCompanions: s.AllowCompanions = !s.AllowCompanions; if (!s.AllowCompanions && NpcCompanion.Active) NpcCompanion.Dismiss("The player sent me home."); SaveAndRefresh(); break;
                case RowVanilla: s.AiVanillaAnswers = !s.AiVanillaAnswers; SaveAndRefresh(); break;
                case RowHostility: s.AllowHostility = !s.AllowHostility; SaveAndRefresh(); break;
                case RowRomance: s.AllowRomance = !s.AllowRomance; SaveAndRefresh(); break;
                case RowApproach: s.NpcsApproach = !s.NpcsApproach; if (!s.NpcsApproach) NpcApproach.Reset(); SaveAndRefresh(); break;
                case RowChatter: s.StreetChatter = !s.StreetChatter; if (!s.StreetChatter) NpcStreetChatter.Reset(); SaveAndRefresh(); break;
                case RowStories:
                    s.AllowStories = !s.AllowStories;
                    if (!s.AllowStories)
                        NpcPlan.PutAway();
                    SaveAndRefresh();
                    break;
                case RowStrict:
                    s.StrictTruth = !s.StrictTruth;
                    NpcHud.Say(s.StrictTruth ? "Strict truth ON: NPCs only speak of what really exists." : "Strict truth OFF: what NPCs tell can become real.");
                    SaveAndRefresh();
                    break;
                case RowAbandon: if (NpcPlan.All.Count > 0) { CloseWindow(); uiManager.PushWindow(new NpcTasksWindow(uiManager, null)); } break;
                case RowDismiss: if (NpcCompanion.Active) NpcCompanion.Dismiss("The player sent me home."); Refresh(); break;
                case RowForget: ConfirmForget(); break;
                case RowCustomUrl: EditText("Custom OpenAI-compatible base URL:", s.CustomBaseUrl, 120, v => { s.CustomBaseUrl = v; SaveAndRefresh(); }); break;
                case RowTest: TestConnection(); break;
                case RowReload: NpcMindsConfig.Load(); NpcHud.Say("NPC Minds config reloaded."); Refresh(); break;
                case RowFiles: ShowInfo("Config: " + NpcMindsConfig.ConfigPath, "Key: " + NpcMindsConfig.KeyPath); break;
                case RowClose: CloseWindow(); break;
            }
        }

        static int NextGift(int current)
        {
            for (int i = 0; i < GiftSteps.Length; i++)
            {
                if (GiftSteps[i] > current)
                    return GiftSteps[i];
            }
            return GiftSteps[0];
        }

        void PasteKey()
        {
            string clip = GUIUtility.systemCopyBuffer;
            if (string.IsNullOrEmpty(clip) || clip.Trim().Length < 10)
            {
                NpcHud.Say("Clipboard is empty. Copy your key first.");
                return;
            }
            NpcMindsConfig.SetApiKey(clip.Trim());
            NpcHud.Say("API key saved: " + NpcMindsConfig.MaskedKey());
            Refresh();
        }

        void ConfirmForget()
        {
            // Reason: an open conversation holds the old profile and would write it straight back.
            if (NpcSession.Current != null)
            {
                ShowInfo("Close the conversation first.", "Then press F10 on the map and choose CLEAN MEMORY again.");
                return;
            }
            string who = NpcProfileStore.PlayerName();
            var box = NpcPlanChoice.YesNo(
                "Erase everything NPCs remember about " + who + "? All conversations, memories, opinions, gossip, " +
                "town news, beliefs and town talk are wiped, like a fresh install. A backup is kept in the Backup folders.", this);
            box.OnButtonClick += (sender, button) =>
            {
                sender.CloseWindow();
                if (button != DaggerfallMessageBox.MessageBoxButtons.Yes)
                    return;
                NpcMindsMod.CleanMemory();
                NpcHud.Say("NPC Minds: everyone has forgotten " + who + ". Clean start.");
                Refresh();
            };
            box.Show();
        }

        void TestConnection()
        {
            if (!NpcMindsConfig.HasKey)
            {
                NpcHud.Say("Set an API key first.");
                return;
            }
            NpcHud.Say("Testing " + NpcMindsConfig.Settings.Provider + "...");
            LlmClient.Test(result => ShowInfo("Connection test", result));
        }

        void EditText(string label, string current, int maxChars, Action<string> onDone)
        {
            var prompt = new TextFile.Token { text = label, formatting = TextFile.Formatting.Text };
            var box = new DaggerfallInputMessageBox(uiManager, new[] { prompt }, maxChars, "", true, this);
            box.TextBox.WidthOverride = 300;
            box.TextBox.Text = current ?? "";
            box.OnGotUserInput += (sender, input) =>
            {
                sender.CloseWindow();
                if (!string.IsNullOrEmpty(input) && input.Trim().Length > 0)
                    onDone(input.Trim());
            };
            box.Show();
        }

        void ShowInfo(string line1, string line2)
        {
            var box = new DaggerfallMessageBox(uiManager, this, true);
            box.SetText(new[] { line1, "", NpcProfileStore.Clip(line2, 260) });
            box.ClickAnywhereToClose = true;
            box.Show();
        }

        void SaveAndRefresh()
        {
            NpcMindsConfig.Save();
            Refresh();
        }

        void Refresh()
        {
            // Reason: list picker has no in-place relabel; reopening keeps the same window position.
            CloseWindow();
            uiManager.PushWindow(new NpcMindsSettingsWindow(uiManager));
        }
    }
}
