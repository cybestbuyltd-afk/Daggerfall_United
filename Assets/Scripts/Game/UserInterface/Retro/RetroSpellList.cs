// Project:         Daggerfall United
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           The list of spells written on the left page of the New Classic spellbook.

using UnityEngine;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// Shows what one of the game's list boxes holds as lines of ink on a page, the chosen line on a brushed
    /// burgundy bar with a gold arrow. A click chooses a line, the wheel turns the list.
    /// Reason: the list box itself draws the game's pixel lettering in fixed rows; it keeps doing the work
    /// (items, choice, keys) and this only shows it and passes clicks on.
    /// </summary>
    public class RetroSpellList : BaseScreenComponent
    {
        /// <summary>Height of one line in pixels of a design picture.</summary>
        public const float Pitch = 51.5f;

        readonly ListBox list;
        readonly int rows;

        public RetroSpellList(ListBox list, Rect rect, int rows)
        {
            this.list = list;
            this.rows = rows;
            Position = rect.position;
            Size = rect.size;
            OnMouseClick += (sender, position) => Choose(position);
            OnMouseScrollUp += sender => Turn(-1);
            OnMouseScrollDown += sender => Turn(1);
        }

        void Choose(Vector2 position)
        {
            int index = list.ScrollIndex + Mathf.FloorToInt(position.y / (Pitch * RetroUI.Unit));
            if (index < 0 || index >= list.Count || index == list.SelectedIndex)
                return;
            DaggerfallUI.Instance.PlayOneShot(SoundClips.PageTurn);
            list.SelectIndex(index);
        }

        void Turn(int step)
        {
            int last = Mathf.Max(0, list.Count - rows);
            list.ScrollIndex = Mathf.Clamp(list.ScrollIndex + step, 0, last);
        }

        public override void Draw()
        {
            if (!Enabled)
                return;
            base.Draw();
            Rect rect = Rectangle;
            float unit = RetroUI.Unit * LocalScale.y;
            float pitch = Pitch * unit;
            Texture2D bar = RetroUI.Tex("GrimoireRow"), arrow = RetroUI.Tex("GrimoireArrow");
            for (int row = 0; row < rows; row++)
            {
                int index = list.ScrollIndex + row;
                if (index < 0 || index >= list.Count)
                    break;
                ListBox.ListItem item = list.GetItem(index);
                bool chosen = index == list.SelectedIndex;
                float y = rect.y + row * pitch;
                if (chosen)
                {
                    if (bar != null)
                        DaggerfallUI.DrawTexture(new Rect(rect.x, y, rect.width, 53 * unit), bar, ScaleMode.StretchToFill, true);
                    if (arrow != null)
                        DaggerfallUI.DrawTexture(new Rect(rect.x + 10 * unit, y + 10 * unit, 30 * unit, 32 * unit), arrow, ScaleMode.StretchToFill, true);
                }
                // Reason: the game greys a spell the player has too few spell points for; here its ink is faded
                bool faded = item.textColor != DaggerfallUI.DaggerfallDefaultTextColor;
                Color fadedInk = new Color32(0x8A, 0x78, 0x62, 255);
                Color color = chosen ? (faded ? RetroUI.Dim : RetroUI.Ivory) : (faded ? fadedInk : RetroUI.Ink);
                string text = item.textLabel.Text.Replace(" - ", " \u2013 ");
                RetroUI.Text(new Rect(rect.x + 61 * unit, y, rect.width - 70 * unit, 53 * unit), text, 38 * unit, color, TextAnchor.MiddleLeft, true, chosen);
            }
        }
    }
}
