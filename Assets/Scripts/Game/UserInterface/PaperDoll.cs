// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity
// Original Author: Gavin Clayton (interkarma@dfworkshop.net)
// Contributors:    
// 
// Notes:
//

using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// Implements character paper doll.
    /// </summary>
    public class PaperDoll : Panel
    {
        #region UI Rects

        const int paperDollWidth = 110;
        const int paperDollHeight = 184;
        const int waistHeight = 40;

        readonly DFSize backgroundFullSize = new DFSize(125, 198);
        readonly Rect backgroundSubRect = new Rect(8, 7, paperDollWidth, paperDollHeight);

        #endregion

        #region Fields

        static readonly Color32 maskColor = new Color(255, 0, 200, 0);   // Special mask colour used on helmets, cloaks, etc.

        const bool showBackgroundLayer = true;

        /// <summary>False leaves out the painted backdrop behind the figure (a window that paints its own scene).</summary>
        public bool ShowBackground = true;
        const bool showCharacterLayer = true;

        readonly Panel backgroundPanel = new Panel();
        readonly Panel characterPanel = new Panel();

        readonly TextLabel[] armourLabels = new TextLabel[DaggerfallEntity.NumberBodyParts];
        readonly Vector2[] armourLabelPos = new Vector2[] { new Vector2(70, 12), new Vector2(20, 38), new Vector2(86, 38), new Vector2(12, 58), new Vector2(6, 90), new Vector2(18, 120), new Vector2(22, 168) };

        // Reason: the same arrangement as the armour card: a named label beside the figure, a line, a diamond on the part.
        // Order is Head, RightArm, LeftArm, Chest, Hands, Legs, Feet. Right arm is on the viewer's left.
        static readonly string[] calloutName = { "Head", "R. Arm", "L. Arm", "Chest", "Hands", "Legs", "Feet" };
        static readonly Vector2[] calloutGem = {
            new Vector2(56f, 20f), new Vector2(40f, 52f), new Vector2(70f, 52f), new Vector2(55f, 62f),
            new Vector2(38f, 104f), new Vector2(52f, 142f), new Vector2(64f, 163f) };
        static readonly bool[] calloutOnRight = { true, false, true, false, false, false, true };
        static readonly float[] calloutLabelY = { 22f, 50f, 50f, 84f, 108f, 134f, 158f };

        string lastBackgroundName = string.Empty;
        bool showArmorLabels;

        #endregion

        #region Properties

        public static Color32 MaskColor
        {
            get { return maskColor; }
        }

        #endregion

        #region Constructors

        public PaperDoll(bool showArmorValues=true)
        {
            // Setup panels
            Size = new Vector2(paperDollWidth, paperDollHeight);
            characterPanel.Size = new Vector2(paperDollWidth, paperDollHeight);

            // Add panels
            Components.Add(backgroundPanel);
            Components.Add(characterPanel);

            // Set initial display flags
            backgroundPanel.Enabled = showBackgroundLayer;
            characterPanel.Enabled = showCharacterLayer;

            showArmorLabels = showArmorValues;
            if (showArmorLabels)
            {
                for (int bpIdx = 0; bpIdx < DaggerfallEntity.NumberBodyParts; bpIdx++)
                {
                    armourLabels[bpIdx] = DaggerfallUI.AddDefaultShadowedTextLabel(armourLabelPos[bpIdx], characterPanel);
                    armourLabels[bpIdx].Text = "0";
                }
            }
        }

        #endregion

        #region Overrides

        public override void Update()
        {
            // Update display flags
            backgroundPanel.Enabled = showBackgroundLayer && ShowBackground;
            characterPanel.Enabled = showCharacterLayer;

            // Reason: the New Classic look draws these numbers itself, in its own lettering
            if (showArmorLabels)
            {
                bool classic = !RetroUI.Windows;
                for (int i = 0; i < armourLabels.Length; i++)
                    armourLabels[i].Enabled = classic;
            }

            base.Update();
        }

        public override void Draw()
        {
            base.Draw();
            if (showArmorLabels && RetroUI.Windows)
                DrawArmourCallouts();
        }

        // The armour numbers of the New Classic look, in the arrangement of the armour card: a slate label
        // with the part's name and its number, a brass line, and a diamond resting on that part of the figure.
        void DrawArmourCallouts()
        {
            Rect area = Rectangle;
            Vector2 s = LocalScale;
            float font = Mathf.Clamp(area.height / 20f, 11f, 22f);
            float line = Mathf.Max(1.5f, area.height / 240f);
            float gem = Mathf.Max(7f, area.height / 46f);
            float padX = font * 0.4f;
            for (int i = 0; i < armourLabels.Length; i++)
            {
                string value = armourLabels[i].Text;
                if (string.IsNullOrEmpty(value))
                    continue;
                string name = calloutName[i];
                float nameW = RetroUI.TextWidth(name, font);
                float valueW = RetroUI.TextWidth(value, font);
                float gap = font * 0.5f;
                float boxW = padX * 2f + nameW + gap + valueW;
                float boxH = font * 1.45f;
                float top = area.y + calloutLabelY[i] * s.y - boxH * 0.5f;
                float x = calloutOnRight[i] ? area.xMax - boxW - s.x : area.x + s.x;
                Rect box = new Rect(x, top, boxW, boxH);
                Vector2 mark = new Vector2(area.x + calloutGem[i].x * s.x, area.y + calloutGem[i].y * s.y);
                Vector2 from = new Vector2(calloutOnRight[i] ? box.xMin : box.xMax, box.center.y);
                Color valueColor = armourLabels[i].TextColor;
                if (valueColor == DaggerfallUI.DaggerfallDefaultTextColor)
                    valueColor = RetroUI.Ivory;
                // Reason: the label is drawn first so the line and the diamond stay visible where they meet the body
                DrawTag(box, name, value, font, nameW, valueW, gap, padX, valueColor);
                DrawLeader(from, mark, line, gem * 0.45f);
                DrawGem(mark, gem);
            }
        }

        // A line from the label to the diamond. When the two are not level it runs straight out, then turns.
        static void DrawLeader(Vector2 from, Vector2 to, float thick, float stop)
        {
            Vector2 d = to - from;
            float len = d.magnitude;
            if (len < 1f)
                return;
            to = from + d * ((len - Mathf.Min(stop, len * 0.4f)) / len);
            bool elbow = Mathf.Abs(to.y - from.y) > thick * 5f;
            Vector2 mid = elbow ? new Vector2(Mathf.Lerp(from.x, to.x, 0.42f), from.y) : to;
            Stroke(from, mid, thick + 1.6f, RetroUI.Ink);
            Stroke(from, mid, thick, RetroUI.Brass);
            if (elbow)
            {
                Stroke(mid, to, thick + 1.6f, RetroUI.Ink);
                Stroke(mid, to, thick, RetroUI.Brass);
            }
        }

        static void Stroke(Vector2 a, Vector2 b, float thick, Color color)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.5f)
                return;
            Matrix4x4 m = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
            RetroUI.Fill(new Rect(a.x, a.y - thick * 0.5f, len, thick), color);
            GUI.matrix = m;
        }

        // Reason: a square turned on its corner is the diamond of the armour card
        static void DrawGem(Vector2 c, float size)
        {
            Matrix4x4 m = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, c);
            float side = size * 0.7f;
            RetroUI.Fill(new Rect(c.x - side, c.y - side, side * 2f, side * 2f), RetroUI.Ink);
            float inner = side * 0.62f;
            RetroUI.Fill(new Rect(c.x - inner, c.y - inner, inner * 2f, inner * 2f), RetroUI.Brass);
            float hot = side * 0.24f;
            RetroUI.Fill(new Rect(c.x - hot, c.y - hot, hot * 2f, hot * 2f), RetroUI.Ivory);
            GUI.matrix = m;
        }

        static void DrawTag(Rect box, string name, string value, float font, float nameW, float valueW, float gap, float padX, Color valueColor)
        {
            RetroUI.Fill(box, RetroUI.Slate);
            float px = Mathf.Max(1f, Mathf.Round(font / 12f));
            RetroUI.Fill(new Rect(box.x, box.y, box.width, px), RetroUI.Brass);
            RetroUI.Fill(new Rect(box.x, box.yMax - px, box.width, px), RetroUI.Brass);
            RetroUI.Fill(new Rect(box.x, box.y, px, box.height), RetroUI.Brass);
            RetroUI.Fill(new Rect(box.xMax - px, box.y, px, box.height), RetroUI.Brass);
            RetroUI.Text(new Rect(box.x + padX, box.y, nameW, box.height), name, font, RetroUI.Ivory, TextAnchor.MiddleLeft, true, true);
            RetroUI.Text(new Rect(box.xMax - padX - valueW, box.y, valueW + 1f, box.height), value, font, valueColor, TextAnchor.MiddleRight, true, true);
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Redraws paper doll image and selection mask.
        /// Call this after changing equipment, loading a new game, etc.
        /// Only call when required as constructing paper doll image is expensive.
        /// </summary>
        /// <param name="playerEntity"></param>
        public void Refresh(PlayerEntity playerEntity = null)
        {
            // Get current player entity if one not provided
            if (playerEntity == null)
                playerEntity = GameManager.Instance.PlayerEntity;

            // Racial override can suppress body and items
            bool suppressBody = false;
            RacialOverrideEffect racialOverride = GameManager.Instance.PlayerEffectManager.GetRacialOverrideEffect();
            if (racialOverride != null)
                suppressBody = racialOverride.SuppressPaperDollBodyAndItems;

            // Update background
            RefreshBackground(playerEntity);

            // Display paper doll render
            DaggerfallUI.Instance.PaperDollRenderer.Refresh(PaperDollRenderer.LayerFlags.All, playerEntity);
            characterPanel.BackgroundTexture = DaggerfallUI.Instance.PaperDollRenderer.PaperDollTexture;

            // Update armour values
            RefreshArmourValues(playerEntity, suppressBody);
        }

        /// <summary>
        /// Gets equip index at position.
        /// </summary>
        /// <param name="x">X position to sample.</param>
        /// <param name="y">Y position to sample.</param>
        /// <returns>Equip index or 0xff if point empty.</returns>
        public byte GetEquipIndex(int x, int y)
        {
            return DaggerfallUI.Instance.PaperDollRenderer.GetEquipIndex(x, y);
        }

        #endregion

        #region Private Methods

        // Refresh armour value labels
        void RefreshArmourValues(PlayerEntity playerEntity, bool suppress = false)
        {
            if (!showArmorLabels)
                return;

            // "Increased" armor value modifier is negative or 0
            // "Decreased" armor value modifier is positive or 0
            // They are applied directly as a hit malus/bonus when an enemy attacks

            // For the purpose of UI, we invert this logic
            // We show bonuses as bigger numbers and maluses as small numbers
            // Also, 1 AC = 5 hit modifier
            // Therefore, a -5 "Increase" armor value gives +1 AC
            // and a +5 "Decrease" armopr values gives -1 AC

            int avMod = playerEntity.IncreasedArmorValueModifier + playerEntity.DecreasedArmorValueModifier;
            Color textColor = DaggerfallUI.DaggerfallDefaultTextColor;
            if (avMod > 0)
                textColor = DaggerfallUI.DaggerfallUnityStatDrainedTextColor;
            else if (avMod < 0)
                textColor = DaggerfallUI.DaggerfallUnityStatIncreasedTextColor;

            for (int bpIdx = 0; bpIdx < DaggerfallEntity.NumberBodyParts; bpIdx++)
            {
                sbyte av = playerEntity.ArmorValues[bpIdx];
                int ac = (100 - (av + avMod)) / 5;
                armourLabels[bpIdx].Text = (!suppress) ? ac.ToString() : string.Empty;
                armourLabels[bpIdx].TextColor = textColor;
            }
        }

        // Update player background panel
        void RefreshBackground(PlayerEntity entity)
        {
            // Allow racial override background (vampire / transformed were-creature)
            // If racial override is not present or returns null then standard racial background will be used
            // The racial override has full control over which texture is displayed, such as when were-creature transformed or not
            Texture2D customBackground;
            RacialOverrideEffect racialOverride = GameManager.Instance.PlayerEffectManager.GetRacialOverrideEffect();
            if (racialOverride != null && racialOverride.GetCustomPaperDollBackgroundTexture(entity, out customBackground))
            {
                backgroundPanel.BackgroundTexture = customBackground;
                backgroundPanel.Size = new Vector2(paperDollWidth, paperDollHeight);
                lastBackgroundName = string.Empty;
                return;
            }

            // Use standard racial background
            string backgroundName = GetPaperDollBackground(entity);
            if (lastBackgroundName != backgroundName)
            {
                Texture2D texture = ImageReader.GetTexture(backgroundName, 0, 0, false);
                backgroundPanel.BackgroundTexture = ImageReader.GetSubTexture(texture, backgroundSubRect, backgroundFullSize);
                backgroundPanel.Size = new Vector2(paperDollWidth, paperDollHeight);
                lastBackgroundName = backgroundName;
            }
        }

        readonly char[] regionBackgroundIdxChars =
            {'3','1','2','2', '2','0','5','1', '5','2','1','1', '2','2','2','0', '2','0','2','2', '3','0','5','6', '2','2','2','2', '0','0','0','0',
             '0','6','6','6', '0','6','6','0', '6','0','0','3', '3','3','3','3', '3','5','5','5', '5','1','3','3', '3','2','0','0', '2','3' };

        string GetPaperDollBackground(PlayerEntity entity)
        {
            if (DaggerfallUnity.Settings.EnableGeographicBackgrounds)
            {
                PlayerGPS playerGPS = GameManager.Instance.PlayerGPS;
                PlayerEnterExit playerEnterExit = GameManager.Instance.PlayerEnterExit;
                DFPosition position = playerGPS.CurrentMapPixel;
                int region = DaggerfallUnity.Instance.ContentReader.MapFileReader.GetPoliticIndex(position.X, position.Y) - 128;
                if (region < 0 || region >= DaggerfallUnity.Instance.ContentReader.MapFileReader.RegionCount || region >= regionBackgroundIdxChars.Length)
                    return entity.RaceTemplate.PaperDollBackground;

                // Set background based on location.
                if (playerGPS.IsPlayerInTown(true))
                    return "SCBG04I0.IMG";                                          // Town
                else if (playerEnterExit.IsPlayerInsideDungeon)
                    return "SCBG07I0.IMG";                                          // Dungeon
                else if (playerGPS.CurrentLocation.MapTableData.LocationType == DFRegion.LocationTypes.Graveyard && playerGPS.IsPlayerInLocationRect)
                    return "SCBG08I0.IMG";                                          // Graveyard
                else                            
                    return "SCBG0" + regionBackgroundIdxChars[region] + "I0.IMG";   // Region
            }
            else
            {
                return entity.RaceTemplate.PaperDollBackground;
            }
        }

        #endregion
    }
}