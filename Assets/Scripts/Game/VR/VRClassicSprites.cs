// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Classic mode: shows Daggerfall's own 2D weapon and spellcasting hand sprites on the head-locked
//                  game screen, exactly where the flat game draws them. The base game records each frame it draws
//                  (texture, atlas rect, screen rect) and this copies it onto quads, so nothing depends on
//                  OnGUI output reaching the headset.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-140)]
    public class VRClassicSprites : MonoBehaviour
    {
        const float behindHud = 0.0008f;            // Just behind the HUD, like the flat game draws weapons under it
        const float noDrawLogDelay = 3f;

        FrameQuad weapon, leftHand, rightHand;
        float hiddenSince = -1f;
        bool loggedHidden;
        bool loggedShown;

        /// <summary>One quad showing one recorded frame.</summary>
        class FrameQuad
        {
            public GameObject Quad;
            public Material Material;
        }

        void LateUpdate()
        {
            VRUIPanel ui = VRUIPanel.Instance;
            bool show = VRClassicMode.Active && ui && ui.Panel && !VRUIPanel.IsMenuMode && GameManager.HasInstance;
            if (show && weapon == null)
                Create(ui.Panel);
            if (weapon == null)
                return;

            ScreenOverlayTarget.Frame none = default(ScreenOverlayTarget.Frame);
            WeaponManager weapons = show ? GameManager.Instance.WeaponManager : null;
            FPSWeapon screenWeapon = weapons ? weapons.ScreenWeapon : null;
            FPSSpellCasting spellCasting = show ? GameManager.Instance.PlayerSpellCasting : null;

            bool weaponShown = Place(weapon, screenWeapon ? screenWeapon.DrawnFrame : none);
            Place(leftHand, spellCasting ? spellCasting.DrawnLeftHand : none);
            Place(rightHand, spellCasting ? spellCasting.DrawnRightHand : none);
            Diagnose(show && weapons && !weapons.Sheathed, weaponShown, screenWeapon);
        }

        void Create(Transform panel)
        {
            weapon = CreateFrameQuad("VR Classic Weapon", panel);
            leftHand = CreateFrameQuad("VR Classic Left Hand", panel);
            rightHand = CreateFrameQuad("VR Classic Right Hand", panel);
        }

        static FrameQuad CreateFrameQuad(string name, Transform panel)
        {
            FrameQuad sprite = new FrameQuad();
            sprite.Material = VRMaterials.CreateOverlay(Color.white, null, -1);
            sprite.Quad = VRMaterials.CreateQuad(name, panel, sprite.Material);
            sprite.Quad.SetActive(false);
            return sprite;
        }

        /// <summary>Maps the frame's screen rect (pixels, y down) onto the panel and shows its atlas region.</summary>
        static bool Place(FrameQuad sprite, ScreenOverlayTarget.Frame frame)
        {
            bool visible = frame.IsRecent && frame.Screen.width > 0 && frame.Screen.height > 0;
            if (sprite.Quad.activeSelf != visible)
                sprite.Quad.SetActive(visible);
            if (!visible)
                return false;

            Rect screen = frame.Screen;
            Rect position = frame.Position;
            float x = (position.center.x - screen.x) / screen.width - 0.5f;
            float y = 0.5f - (position.center.y - screen.y) / screen.height;
            Transform t = sprite.Quad.transform;
            t.localPosition = new Vector3(x, y, behindHud);
            t.localRotation = Quaternion.identity;
            // Reason: a negative rect width or height means the game mirrored the sprite; the UVs carry the flip
            t.localScale = new Vector3(Mathf.Abs(position.width) / screen.width, Mathf.Abs(position.height) / screen.height, 1f);

            Material material = sprite.Material;
            if (material.mainTexture != frame.Texture)
                material.mainTexture = frame.Texture;
            material.mainTextureOffset = frame.UV.position;
            material.mainTextureScale = frame.UV.size;
            material.color = frame.Tint;
            material.SetFloat("_FlipY", 0f);
            return true;
        }

        /// <summary>Logs once when a drawn weapon shows, or why it doesn't, so headset reports can be checked.</summary>
        void Diagnose(bool shouldShow, bool shown, FPSWeapon screenWeapon)
        {
            if (shown && !loggedShown)
            {
                loggedShown = true;
                Debug.LogFormat("DaggerfallVR: classic weapon sprite shown ({0})", screenWeapon.WeaponType);
            }
            if (!shouldShow || shown)
            {
                hiddenSince = -1f;
                return;
            }
            if (hiddenSince < 0f)
                hiddenSince = Time.unscaledTime;
            if (loggedHidden || Time.unscaledTime - hiddenSince < noDrawLogDelay)
                return;
            loggedHidden = true;
            Debug.LogWarningFormat("DaggerfallVR: Daggerfall's own weapon sprite has not drawn for {0}s, probably replaced by a mod such as Weapon Widget; " +
                "its drawing is captured onto the classic screen instead (weapon {1}, shown {2}, last drawn frame {3}, now {4})",
                noDrawLogDelay, screenWeapon ? screenWeapon.WeaponType.ToString() : "none",
                screenWeapon && screenWeapon.ShowWeapon, screenWeapon ? screenWeapon.DrawnFrame.DrawFrame : -1, Time.frameCount);
        }
    }
}
