// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Scrolling strip compass for the VR HUD, always centred at the top of the view:
//                  cardinal and intercardinal letters, tick marks, a heading readout and Detect spell markers.
//

using System.Collections.Generic;
using DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public class VRHudCompass
    {
        const float width = 0.6f;
        const float height = 0.045f;
        const float range = 100f;                // Degrees of heading from the centre to either end
        const int maxMarkers = 24;
        static readonly string[] directionNames = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
        static readonly Color northColor = new Color(1f, 0.45f, 0.3f, 1f);
        static readonly Color markerColor = new Color(0.45f, 1f, 0.55f, 1f);

        readonly VRHudQuad back;
        readonly VRHudQuad topLine;
        readonly VRHudQuad bottomLine;
        readonly VRHudQuad pointer;
        readonly VRHudQuad[] ticks;
        readonly float[] tickAngles;
        readonly VRHudText[] labels = new VRHudText[8];
        readonly VRHudText headingText;
        readonly List<VRHudQuad> markers = new List<VRHudQuad>();
        float zTest = (float)UnityEngine.Rendering.CompareFunction.Always;

        /// <summary>Area covered by everything drawn, from the heading readout to the Detect markers.</summary>
        public static readonly Vector2 Size = new Vector2(width + 0.06f, 0.12f);
        public static readonly Vector2 Centre = new Vector2(0f, -0.008f);

        public VRHudCompass(Transform parent)
        {
            back = new VRHudQuad("Compass Back", parent, VRHudShapes.DarkBack, VRHudShapes.EdgeFade, 10);
            back.Place(Vector2.zero, new Vector2(width, height));
            topLine = new VRHudQuad("Compass Top", parent, VRHudShapes.Bronze, VRHudShapes.EdgeFade, 11);
            topLine.Place(new Vector2(0, height * 0.5f), new Vector2(width, 0.0025f));
            bottomLine = new VRHudQuad("Compass Bottom", parent, VRHudShapes.Bronze, VRHudShapes.EdgeFade, 11);
            bottomLine.Place(new Vector2(0, -height * 0.5f), new Vector2(width, 0.0025f));

            // Diamond pointer marking straight ahead, sitting on the top edge
            pointer = new VRHudQuad("Compass Pointer", parent, VRHudShapes.Bronze, null, 16);
            pointer.Place(new Vector2(0, height * 0.5f), new Vector2(0.014f, 0.014f));
            pointer.Transform.localRotation = Quaternion.Euler(0, 0, 45f);

            // Small ticks every 15 degrees between the lettered directions
            List<float> angles = new List<float>();
            for (int a = 0; a < 360; a += 15)
            {
                if (a % 45 != 0)
                    angles.Add(a);
            }
            tickAngles = angles.ToArray();
            ticks = new VRHudQuad[tickAngles.Length];
            for (int i = 0; i < ticks.Length; i++)
                ticks[i] = new VRHudQuad("Compass Tick", parent, VRHudShapes.Parchment, null, 12);

            for (int i = 0; i < labels.Length; i++)
            {
                float labelHeight = i % 2 == 0 ? height * 0.85f : height * 0.6f;
                labels[i] = new VRHudText("Compass " + directionNames[i], parent, labelHeight, VRHudText.Align.Center, 14);
            }
            headingText = new VRHudText("Compass Heading", parent, height * 0.55f, VRHudText.Align.Center, 14);
            headingText.Transform.localPosition = new Vector3(0, -height * 0.95f, 0);
        }

        /// <summary>
        /// Worn on the forearm: depth-tested so the arm hides it when turned away; otherwise always drawn on top.
        /// </summary>
        public void SetMounted(bool mounted)
        {
            zTest = (float)(mounted ? UnityEngine.Rendering.CompareFunction.LessEqual : UnityEngine.Rendering.CompareFunction.Always);
            foreach (VRHudQuad quad in new[] { back, topLine, bottomLine, pointer })
                quad.Material.SetFloat("_ZTest", zTest);
            foreach (VRHudQuad quad in ticks)
                quad.Material.SetFloat("_ZTest", zTest);
            foreach (VRHudQuad quad in markers)
                quad.Material.SetFloat("_ZTest", zTest);
            foreach (VRHudText label in labels)
                label.SetZTest(zTest);
            headingText.SetZTest(zTest);
        }

        /// <param name="heading">View heading in degrees, 0 = north, clockwise.</param>
        public void Update(float heading, Vector3 playerPosition, IEnumerable<DetectEffect> detectors, float alpha)
        {
            back.Apply(alpha);
            topLine.Apply(alpha);
            bottomLine.Apply(alpha);
            pointer.Apply(alpha);

            for (int i = 0; i < ticks.Length; i++)
            {
                float x, fade;
                bool visible = Project(heading, tickAngles[i], out x, out fade);
                ticks[i].SetActive(visible);
                if (!visible)
                    continue;
                ticks[i].Place(new Vector2(x, -height * 0.22f), new Vector2(0.002f, height * 0.32f));
                ticks[i].Apply(alpha * fade * 0.8f);
            }

            for (int i = 0; i < labels.Length; i++)
            {
                float x, fade;
                bool visible = Project(heading, i * 45f, out x, out fade);
                labels[i].SetActive(visible);
                if (!visible)
                    continue;
                labels[i].Transform.localPosition = new Vector3(x, 0, 0);
                Color color = i == 0 ? northColor : VRHudShapes.Parchment;
                color.a = alpha * fade;
                labels[i].Set(directionNames[i], color);
            }

            Color headingColor = VRHudShapes.Parchment;
            headingColor.a = alpha * 0.8f;
            headingText.Set(Mathf.RoundToInt(Mathf.Repeat(heading, 360f)) % 360 + "", headingColor);

            UpdateMarkers(heading, playerPosition, detectors, alpha);
        }

        void UpdateMarkers(float heading, Vector3 playerPosition, IEnumerable<DetectEffect> detectors, float alpha)
        {
            int used = 0;
            if (detectors != null)
            {
                foreach (DetectEffect detector in detectors)
                {
                    if (detector == null || detector.HasEnded || detector.DetectedObjects == null)
                        continue;
                    foreach (PlayerGPS.NearbyObject nearby in detector.DetectedObjects)
                    {
                        if (used >= maxMarkers || nearby.gameObject == null)
                            continue;
                        Vector3 to = nearby.gameObject.transform.position - playerPosition;
                        float bearing = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                        // Reason: targets behind the player pin to the nearest end so their side is still shown
                        float delta = Mathf.Clamp(Mathf.DeltaAngle(heading, bearing), -range, range);
                        VRHudQuad marker = GetMarker(used++);
                        marker.SetActive(true);
                        marker.Place(new Vector2(delta / range * width * 0.5f, height * 0.5f + 0.012f), new Vector2(0.011f, 0.011f));
                        marker.Apply(alpha);
                    }
                }
            }
            for (int i = used; i < markers.Count; i++)
                markers[i].SetActive(false);
        }

        VRHudQuad GetMarker(int index)
        {
            while (markers.Count <= index)
            {
                VRHudQuad marker = new VRHudQuad("Compass Marker", back.Transform.parent, markerColor, null, 15);
                marker.Transform.localRotation = Quaternion.Euler(0, 0, 45f);
                marker.Material.SetFloat("_ZTest", zTest);
                markers.Add(marker);
            }
            return markers[index];
        }

        /// <summary>Strip position of a bearing; false when it is beyond either end.</summary>
        static bool Project(float heading, float bearing, out float x, out float fade)
        {
            float delta = Mathf.DeltaAngle(heading, bearing);
            float t = Mathf.Abs(delta) / range;
            x = delta / range * width * 0.5f;
            fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1f, t));
            return t < 1f;
        }
    }
}
