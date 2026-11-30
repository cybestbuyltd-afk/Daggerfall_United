// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Spell signs: hold the grip of an empty hand and draw a shape in the air (circle, triangle,
//                  square, zigzag or swipe up). A glowing trail follows the hand; on release the shape readies its
//                  assigned spellbook spell in that hand (VR Settings > Magic). A short press without drawing
//                  keeps the grip's normal binding (recast, activate), because the press is only taken over once
//                  the hand has moved far enough to be drawing.
//

using System.Collections.Generic;
using DaggerfallWorkshop.Game.MagicAndEffects;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public class VRSpellGestures : MonoBehaviour
    {
        const float startDistance = 0.12f;          // Path length before the press counts as drawing
        const float minimumSize = 0.15f;            // Smallest sign accepted, in metres
        const float trailWidth = 0.008f;
        const int maxPoints = 400;

        static readonly Color trailColour = new Color(0.6f, 0.75f, 1f, 0.8f);

        class Stroke
        {
            public bool Tracking;
            public bool Drawing;
            public float Length;
            public Vector3 StartHead;
            public Quaternion StartRotation;
            public Vector3 LastPosition;
            public readonly List<Vector2> Points = new List<Vector2>();
            public LineRenderer Trail;
            public readonly List<Vector3> TrailPoints = new List<Vector3>();
        }

        readonly Stroke main = new Stroke();
        readonly Stroke off = new Stroke();

        public static VRSpellGestures Instance { get; private set; }

        void Awake()
        {
            Instance = this;
            main.Trail = CreateTrail("VR Spell Sign Main");
            off.Trail = CreateTrail("VR Spell Sign Off");
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        LineRenderer CreateTrail(string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = VRMaterials.CreateGlow(trailColour);
            line.useWorldSpace = true;
            line.startWidth = trailWidth;
            line.endWidth = trailWidth;
            line.numCapVertices = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
            return line;
        }

        /// <summary>An empty hand (no weapon, shield or bow in it) can draw signs.</summary>
        public static bool CanDraw(bool mainHand)
        {
            if (!VRSession.Config.SpellGestures || !VRHandSpells.Enabled)
                return false;
            Vector3 palm, normal;
            VRWeaponModels models = VRWeaponModels.Instance;
            return models && models.TryGetPalm(mainHand, out palm, out normal);
        }

        public void Begin(bool mainHand, VRDevices devices)
        {
            Stroke stroke = mainHand ? main : off;
            Cancel(stroke);
            if (!CanDraw(mainHand))
            {
                if (VRSession.Config.SpellGestures)
                    Debug.LogFormat("DaggerfallVR: {0} can't draw a spell sign ({1})", HandName(mainHand),
                        !VRHandSpells.Enabled ? "spells in hands are off" : "the hand is holding something");
                return;
            }
            VRHand hand = mainHand ? devices.MainHand : devices.OffHand;
            stroke.Tracking = true;
            stroke.StartHead = devices.HeadPosition;
            // Reason: the drawing plane faces where the head looked at the start, so turning the head mid-sign
            // doesn't bend the shape
            stroke.StartRotation = Quaternion.Euler(0f, VRCameraRig.HeadingOf(devices.HeadRotation), 0f);
            stroke.LastPosition = hand.Position;
            AddPoint(stroke, hand.Position, mainHand);
        }

        /// <summary>Follows a held grip; returns true once the hand is drawing, so the press should be consumed.</summary>
        public bool Track(bool mainHand, VRDevices devices)
        {
            Stroke stroke = mainHand ? main : off;
            if (!stroke.Tracking)
                return false;
            VRHand hand = mainHand ? devices.MainHand : devices.OffHand;
            stroke.Length += Vector3.Distance(stroke.LastPosition, hand.Position);
            stroke.LastPosition = hand.Position;
            if (stroke.Points.Count < maxPoints)
                AddPoint(stroke, hand.Position, mainHand);

            if (!stroke.Drawing && stroke.Length > startDistance)
            {
                stroke.Drawing = true;
                stroke.Trail.enabled = true;
                VRBindingInput.Haptic(hand, 0.2f, 0.04f);
            }
            if (stroke.Drawing)
            {
                stroke.Trail.positionCount = stroke.TrailPoints.Count;
                stroke.Trail.SetPositions(stroke.TrailPoints.ToArray());
            }
            return stroke.Drawing;
        }

        public void End(bool mainHand, VRDevices devices)
        {
            Stroke stroke = mainHand ? main : off;
            bool drawing = stroke.Drawing;
            List<Vector2> points = new List<Vector2>(stroke.Points);
            Cancel(stroke);
            if (!drawing)
                return;

            VRHand hand = mainHand ? devices.MainHand : devices.OffHand;
            float size = Size(points);
            VRGestureShapes.Shape shape = size < minimumSize ? VRGestureShapes.Shape.None : VRGestureShapes.Recognise(points);
            if (shape == VRGestureShapes.Shape.None)
            {
                Debug.LogFormat("DaggerfallVR: {0} spell sign not recognised ({1:0.00} m wide, {2} points{3})", HandName(mainHand),
                    size, points.Count, size < minimumSize ? ", too small" : "");
                DaggerfallUI.AddHUDText(size < minimumSize ? "Draw the sign bigger" : "Sign not recognised");
                VRBindingInput.Haptic(hand, 0.15f, 0.03f);
                return;
            }

            EntityEffectBundle spell = VRHandSpells.FindSpell(SpellFor(shape));
            bool readied = spell != null && VRHandSpells.Ready(mainHand, spell);
            Debug.LogFormat("DaggerfallVR: {0} drew a {1} sign: {2}", HandName(mainHand), shape,
                spell == null ? "no spell for it" : readied ? "readied " + spell.Settings.Name : "could not ready " + spell.Settings.Name);
            if (!readied)
            {
                VRBindingInput.Haptic(hand, 0.15f, 0.03f);
                return;
            }
            VRBindingInput.Haptic(hand, 0.6f, 0.12f);
        }

        static string HandName(bool mainHand)
        {
            return mainHand ? "weapon hand" : "off hand";
        }

        public void CancelAll()
        {
            Cancel(main);
            Cancel(off);
        }

        static void Cancel(Stroke stroke)
        {
            stroke.Tracking = false;
            stroke.Drawing = false;
            stroke.Length = 0f;
            stroke.Points.Clear();
            stroke.TrailPoints.Clear();
            stroke.Trail.enabled = false;
        }

        static void AddPoint(Stroke stroke, Vector3 trackingPosition, bool mainHand)
        {
            Vector3 local = Quaternion.Inverse(stroke.StartRotation) * (trackingPosition - stroke.StartHead);
            stroke.Points.Add(new Vector2(local.x, local.y));
            VRCameraRig rig = VRCameraRig.Instance;
            stroke.TrailPoints.Add(rig ? rig.TrackingToWorldPoint(trackingPosition) : trackingPosition);
        }

        static float Size(List<Vector2> points)
        {
            if (points.Count == 0)
                return 0f;
            Vector2 min = points[0], max = points[0];
            foreach (Vector2 p in points)
            {
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            return Mathf.Max(max.x - min.x, max.y - min.y);
        }

        public static string SpellFor(VRGestureShapes.Shape shape)
        {
            VRConfig config = VRSession.Config;
            switch (shape)
            {
                case VRGestureShapes.Shape.Circle: return config.GestureCircle;
                case VRGestureShapes.Shape.Triangle: return config.GestureTriangle;
                case VRGestureShapes.Shape.Square: return config.GestureSquare;
                case VRGestureShapes.Shape.Zigzag: return config.GestureZigzag;
                default: return config.GestureSwipeUp;
            }
        }

        public static void SetSpellFor(VRGestureShapes.Shape shape, string spell)
        {
            VRConfig config = VRSession.Config;
            switch (shape)
            {
                case VRGestureShapes.Shape.Circle: config.GestureCircle = spell; break;
                case VRGestureShapes.Shape.Triangle: config.GestureTriangle = spell; break;
                case VRGestureShapes.Shape.Square: config.GestureSquare = spell; break;
                case VRGestureShapes.Shape.Zigzag: config.GestureZigzag = spell; break;
                default: config.GestureSwipeUp = spell; break;
            }
        }
    }
}
