// NPC Minds - notes in the game's notebook, all in one shape: the date and town (the game's own header), a highlighted
// topic line ("RUMOUR - Theodastyr Ashcroft"), then the whole text. Notes also go into the story log (J > Notes).
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcNotes
    {
        const int Width = 66;

        /// <summary>topic: "Rumour", "Job offer", "Letter"...; about: the person or place it concerns (may be empty).</summary>
        public static void Add(string topic, string about, string text)
        {
            if (string.IsNullOrEmpty(text))
                return;
            string head = topic.ToUpperInvariant() + (string.IsNullOrEmpty(about) ? "" : " - " + about);
            try
            {
                var tokens = new List<TextFile.Token> { new TextFile.Token { text = head, formatting = TextFile.Formatting.TextHighlight } };
                foreach (string para in text.Replace("\r", "").Split('\n'))
                {
                    // Reason: the notebook wraps lines at the first space before 70 characters and fails on longer words.
                    foreach (string line in QuestForge.Wrap(para.Trim(), Width))
                        tokens.Add(new TextFile.Token { text = line.Length > Width ? line.Substring(0, Width) : line, formatting = TextFile.Formatting.Text });
                }
                tokens.Add(new TextFile.Token { text = "", formatting = TextFile.Formatting.Text });
                GameManager.Instance.PlayerEntity.Notebook.AddNote(tokens);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds note: " + ex.Message);
            }
            NpcStoryLog.Add("note", about, topic + ": " + text);
        }
    }
}
