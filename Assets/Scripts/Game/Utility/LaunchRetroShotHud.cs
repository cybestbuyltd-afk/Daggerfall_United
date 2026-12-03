// Project:         Daggerfall United
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Test help: the "-retroshot" pictures of the HUD parts, the pop-ups and the title screen.

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game.Utility
{
    public partial class LaunchRetroShot
    {
        // Messages, the task list (long enough to scroll, moved, folded), the freed pointer and the four bearings
        IEnumerator HudChecks(string folder)
        {
            DaggerfallUI.AddHUDText("You see a small stone.");
            DaggerfallUI.AddHUDText("The door is locked.");
            DaggerfallUI.AddHUDText("A long message is wrapped inside the panel so that every word of it can be read without leaving the frame however long the sentence runs on.");
            DaggerfallUI.AddHUDText("This is the newest message.");
            yield return new WaitForSecondsRealtime(0.6f);
            Debug.Log("Retro shot: messages held " + RetroMessageLog.Count + ", old floating lines " + DaggerfallUI.Instance.DaggerfallHUD.PopupText.HasText +
                ", in play " + RetroHud.InPlay);
            yield return Snap(folder, "retro-hud-messages.png");

            List<string[]> tasks = new List<string[]>();
            for (int i = 1; i <= 9; i++)
                tasks.Add(new string[] { "test task " + i + " of the picture run", "go to the place of step " + i + " and speak with the one who waits there." });
            RetroQuestTracker.TestTasks = tasks;
            PlayerMouseLook look = GameManager.Instance.PlayerMouseLook;
            look.cursorActive = true;
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Snap(folder, "retro-hud-free.png");
            RetroQuestTracker.TestScroll = 400;
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Snap(folder, "retro-hud-scrolled.png");
            RetroQuestTracker.Collapsed = true;
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Snap(folder, "retro-hud-collapsed.png");
            RetroQuestTracker.Collapsed = false;
            RetroQuestTracker.TestTasks = null;
            // The message panel: folded with the pointer free, still there with the pointer taken back, then the thin top place
            RetroMessageLog.Collapsed = true;
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Snap(folder, "retro-hud-msg-folded.png");
            RetroMessageLog.Collapsed = false;
            look.cursorActive = false;
            yield return new WaitForSecondsRealtime(10f);
            yield return Snap(folder, "retro-hud-msg-locked.png");
            RetroMessageLog.TestTop = true;
            DaggerfallUI.AddHUDText("First of two messages for the top line.");
            DaggerfallUI.AddHUDText("Second of two messages for the top line.");
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Snap(folder, "retro-hud-msg-top1.png");
            Debug.Log("Retro shot: message line top1 - pointer free " + RetroHudInput.CursorFree + ", frame " + Time.frameCount + ", time " + Time.realtimeSinceStartup.ToString("0.0"));
            yield return new WaitForSecondsRealtime(2.6f);
            yield return Snap(folder, "retro-hud-msg-top2.png");
            Debug.Log("Retro shot: message line top2 - pointer free " + RetroHudInput.CursorFree + ", frame " + Time.frameCount + ", time " + Time.realtimeSinceStartup.ToString("0.0"));
            look.cursorActive = true;
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Snap(folder, "retro-hud-msg-topfree.png");
            Debug.Log("Retro shot: message line topfree - pointer free " + RetroHudInput.CursorFree + ", frame " + Time.frameCount + ", time " + Time.realtimeSinceStartup.ToString("0.0"));
            look.cursorActive = false;
            yield return new WaitForSecondsRealtime(8f);
            yield return Snap(folder, "retro-hud-msg-topgone.png");
            Debug.Log("Retro shot: message line topgone - pointer free " + RetroHudInput.CursorFree + ", frame " + Time.frameCount + ", time " + Time.realtimeSinceStartup.ToString("0.0"));
            RetroMessageLog.TestTop = null;
            Debug.Log("Retro shot: pointer freed and taken back, cursor active now " + look.cursorActive);

            string[] names = { "north", "east", "south", "west" };
            for (int i = 0; i < 4; i++)
            {
                look.SetFacing(i * 90f, 0f);
                yield return new WaitForSecondsRealtime(0.5f);
                Debug.Log("Retro shot: facing " + names[i] + ", yaw " + look.Yaw.ToString("0"));
                yield return Snap(folder, "retro-compass-" + names[i] + ".png");
            }
        }

        // The pop-ups the sheet opens and the shared ones: a question, a stat's text, a typing box, a pick list
        IEnumerator PopupChecks(string folder, UserInterfaceManager ui, IUserInterfaceWindow sheet)
        {
            DaggerfallMessageBox ask = new DaggerfallMessageBox(ui, DaggerfallMessageBox.CommonMessageBoxButtons.YesNo, "Are you sure you want to exit the game?", sheet);
            ask.Show();
            yield return new WaitForSecondsRealtime(1f);
            yield return Snap(folder, "retro-msg-yesno.png");
            ui.PopWindow();

            DaggerfallMessageBox stat = new DaggerfallMessageBox(ui, sheet);
            stat.SetTextTokens(DaggerfallUnity.Instance.TextProvider.GetStatDescriptionTextID(DFCareer.Stats.Strength), GameManager.Instance.PlayerEntity.Stats);
            stat.ClickAnywhereToClose = true;
            stat.Show();
            yield return new WaitForSecondsRealtime(1f);
            yield return Snap(folder, "retro-msg-stat.png");
            ui.PopWindow();

            DaggerfallInputMessageBox input = new DaggerfallInputMessageBox(ui, sheet as DaggerfallBaseWindow);
            input.SetTextBoxLabel("How much gold? ");
            input.TextBox.Text = "250";
            input.Show();
            yield return new WaitForSecondsRealtime(1f);
            yield return Snap(folder, "retro-msg-input.png");
            ui.PopWindow();

            DaggerfallListPickerWindow picker = new DaggerfallListPickerWindow(ui, sheet);
            for (int i = 1; i <= 14; i++)
                picker.ListBox.AddItem("Choice number " + i);
            ui.PushWindow(picker);
            yield return new WaitForSecondsRealtime(1f);
            yield return Snap(folder, "retro-msg-list.png");
            ui.PopWindow();
            yield return new WaitForSecondsRealtime(0.3f);

            // The small menus that wear the look through their own buttons
            ui.PushWindow(new DaggerfallTransportWindow(ui));
            yield return new WaitForSecondsRealtime(1f);
            yield return Snap(folder, "retro-menu-transport.png");
            ui.PopWindow();
            ui.PushWindow(new DaggerfallRestWindow(ui, true));
            yield return new WaitForSecondsRealtime(1f);
            yield return Snap(folder, "retro-menu-rest.png");
            ui.PopWindow();
            yield return new WaitForSecondsRealtime(0.3f);
        }

        // Back to the title screen: nothing of the playing screen may be left on it
        IEnumerator TitleCheck(string folder, UserInterfaceManager ui)
        {
            DaggerfallUI.AddHUDText("A message just before leaving the game.");
            GameManager.Instance.StartGameBehaviour.StartMethod = StartGameBehaviour.StartMethods.TitleMenu;
            yield return new WaitForSecondsRealtime(4f);
            IUserInterfaceWindow top = ui.TopWindow;
            Debug.Log("Retro shot: title -> " + (top == null ? "no window" : top.GetType().Name) + ", in play " + RetroHud.InPlay + ", messages held " + RetroMessageLog.Count);
            yield return Snap(folder, "retro-title.png");
            // Reason: the HUD window itself is looked at too, as it is the screen in front right before a game starts
            for (int i = 0; i < 6 && ui.TopWindow != null && !(ui.TopWindow is DaggerfallHUD); i++)
                ui.PopWindow();
            yield return new WaitForSecondsRealtime(0.8f);
            Debug.Log("Retro shot: title with the HUD in front, in play " + RetroHud.InPlay);
            yield return Snap(folder, "retro-title-hud.png");
        }
    }
}
