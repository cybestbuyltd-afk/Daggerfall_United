// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           One horizontal stat bar for the VR HUD: bronze frame, shaded fill, a pale trail that
//                  shows recent loss before draining away, and a "current / max" readout.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public class VRHudBar
    {
        const float border = 0.0035f;
        const float fillSpeed = 10f;            // Fill catches up with the real value this fast (1/s)
        const float trailDelay = 0.7f;          // Seconds the loss trail waits before draining
        const float trailSpeed = 0.6f;          // Fraction of the bar per second
        static readonly Color trailColor = new Color(1f, 0.86f, 0.55f, 0.85f);

        readonly VRHudQuad frame;
        readonly VRHudQuad back;
        readonly VRHudQuad trail;
        readonly VRHudQuad fill;
        readonly VRHudText value;
        readonly Vector2 centre;
        readonly Vector2 size;
        readonly Color fillColor;

        float shown = -1f;
        float trailFraction;
        float trailTimer;
        bool active = true;
        bool mounted;

        public VRHudBar(string name, Transform parent, Vector2 centre, Vector2 size, Color fillColor)
        {
            this.centre = centre;
            this.size = size;
            this.fillColor = fillColor;

            frame = new VRHudQuad(name + " Frame", parent, VRHudShapes.Bronze, null, 10);
            frame.Place(centre, size + Vector2.one * border * 2f);
            back = new VRHudQuad(name + " Back", parent, VRHudShapes.DarkBack, null, 11);
            back.Place(centre, size);
            trail = new VRHudQuad(name + " Trail", parent, trailColor, VRHudShapes.BarGradient, 12);
            fill = new VRHudQuad(name + " Fill", parent, fillColor, VRHudShapes.BarGradient, 13);
            value = new VRHudText(name + " Value", parent, size.y * 1.15f, VRHudText.Align.Center, 15);
            value.Transform.localPosition = new Vector3(centre.x, centre.y + size.y * 1.25f, 0);
        }

        public void SetActive(bool active)
        {
            this.active = active;
            frame.SetActive(active);
            back.SetActive(active);
            trail.SetActive(active);
            fill.SetActive(active);
            value.SetActive(active && !mounted);
        }

        /// <summary>
        /// Mounted on the bracer: depth-tested so the arm hides it when the wrist turns away, and without the
        /// number readout, which would be too small to read there.
        /// </summary>
        public void SetMounted(bool mounted)
        {
            if (this.mounted == mounted)
                return;
            this.mounted = mounted;
            float zTest = (float)(mounted ? UnityEngine.Rendering.CompareFunction.LessEqual : UnityEngine.Rendering.CompareFunction.Always);
            foreach (VRHudQuad quad in new[] { frame, back, trail, fill })
                quad.Material.SetFloat("_ZTest", zTest);
            value.SetActive(active && !mounted);
        }

        /// <param name="pulse">0..1 brightness boost, used to flash a dangerously low bar.</param>
        public void Update(int current, int max, float alpha, float pulse, float dt)
        {
            float target = max > 0 ? Mathf.Clamp01(current / (float)max) : 0f;
            if (shown < 0f)
            {
                shown = target;
                trailFraction = target;
            }
            shown = Mathf.Lerp(shown, target, 1f - Mathf.Exp(-fillSpeed * dt));

            // Loss trail: holds at the old value briefly so a hit is easy to read, then drains
            if (target >= trailFraction)
            {
                trailFraction = target;
                trailTimer = 0f;
            }
            else
            {
                trailTimer += dt;
                if (trailTimer > trailDelay)
                    trailFraction = Mathf.MoveTowards(trailFraction, target, trailSpeed * dt);
            }

            PlaceFill(trail, trailFraction);
            PlaceFill(fill, shown);
            fill.Color = Color.Lerp(fillColor, Color.white, pulse * 0.45f);

            frame.Apply(alpha);
            back.Apply(alpha);
            trail.Apply(alpha);
            fill.Apply(alpha);
            Color text = VRHudShapes.Parchment;
            text.a = alpha;
            value.Set(current + " / " + max, text);
        }

        void PlaceFill(VRHudQuad quad, float fraction)
        {
            float width = size.x * fraction;
            quad.SetActive(width > 0.0005f);
            float left = centre.x - size.x * 0.5f;
            quad.Place(new Vector2(left + width * 0.5f, centre.y), new Vector2(width, size.y));
        }
    }
}
