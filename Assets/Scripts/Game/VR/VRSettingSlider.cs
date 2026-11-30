// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Slider for number settings in the VR Settings window: point at the bar and pull the trigger to
//                  jump to that spot, or hold the trigger on the handle and drag. The - and + buttons beside it
//                  still step one notch at a time.
//

using System;
using DaggerfallWorkshop.Game.UserInterface;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public class VRSettingSlider : HorizontalSlider
    {
        readonly float min;
        readonly float step;
        readonly int steps;
        readonly Action<float> onChanged;
        bool syncing;

        public VRSettingSlider(float min, float max, float step, Action<float> onChanged)
        {
            this.min = min;
            this.step = step;
            this.onChanged = onChanged;
            steps = Mathf.Max(1, Mathf.RoundToInt((max - min) / step));
            // Reason: the handle's width is DisplayUnits out of TotalUnits; about a sixth of the bar is easy to hit
            DisplayUnits = Mathf.Max(1, steps / 5);
            TotalUnits = steps + DisplayUnits;
            OnScroll += Scrolled;
        }

        /// <summary>Moves the handle to a value without reporting it as a change.</summary>
        public void Show(float value)
        {
            syncing = true;
            ScrollIndex = Mathf.Clamp(Mathf.RoundToInt((value - min) / step), 0, steps);
            syncing = false;
        }

        void Scrolled()
        {
            if (!syncing)
                onChanged(min + ScrollIndex * step);
        }

        protected override void MouseClick(Vector2 clickPosition)
        {
            // Jump to the clicked spot instead of paging one handle-width at a time
            if (Size.x > 0f)
                ScrollIndex = Mathf.RoundToInt(Mathf.Clamp01(clickPosition.x / Size.x) * steps);
        }
    }
}
