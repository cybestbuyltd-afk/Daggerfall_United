// NPC Minds - the journal with VR controllers (Daggerfall Unity VR). The VR build already turns the laser into the
// mouse, the trigger into a click, the grip into a right click and B / Menu into "back"; this adds the thumbsticks
// (up / down scrolls the page under the laser or turns the entry list's pages, left / right changes chapter) and a
// hidden text box so the VR on-screen keyboard appears while the search field is being typed in.
// Reason: read through reflection - the flat (non-VR) game has no VR classes and the mod must still compile there.
using System;
using System.Reflection;
using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;

namespace NpcMinds
{
    public static class NpcJournalVR
    {
        static bool looked;
        static PropertyInfo instance, mainHand, offHand, stick, valid;

        static void Look()
        {
            looked = true;
            try
            {
                Type devices = Type.GetType("DaggerfallWorkshop.Game.VR.VRDevices, Assembly-CSharp");
                Type hand = Type.GetType("DaggerfallWorkshop.Game.VR.VRHand, Assembly-CSharp");
                if (devices == null || hand == null)
                    return;
                instance = devices.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
                mainHand = devices.GetProperty("MainHand");
                offHand = devices.GetProperty("OffHand");
                stick = hand.GetProperty("Stick");
                valid = hand.GetProperty("Valid");
            }
            catch (Exception) { instance = null; }
        }

        /// <summary>True when the VR build is running with its controllers set up.</summary>
        public static bool Present
        {
            get
            {
                if (!looked) Look();
                return instance != null && stick != null && instance.GetValue(null, null) != null;
            }
        }

        /// <summary>The stronger of the two thumbsticks (either hand works in menus), or zero without VR.</summary>
        public static Vector2 Stick()
        {
            if (!Present)
                return Vector2.zero;
            try
            {
                object dev = instance.GetValue(null, null);
                Vector2 a = Read(mainHand.GetValue(dev, null)), b = Read(offHand.GetValue(dev, null));
                return a.sqrMagnitude >= b.sqrMagnitude ? a : b;
            }
            catch (Exception) { return Vector2.zero; }
        }

        static Vector2 Read(object hand)
        {
            if (hand == null || (valid != null && !(bool)valid.GetValue(hand, null)))
                return Vector2.zero;
            return (Vector2)stick.GetValue(hand, null);
        }

        /// <summary>
        /// An invisible game text box, enabled only while the search is being typed. Reason: the VR keyboard shows
        /// when the top window holds an active TextBox; its keys reach the journal as ordinary typed characters.
        /// </summary>
        public static TextBox TypingBox(Panel parent)
        {
            var box = new TextBox();
            box.Position = new Vector2(-4000f, -4000f);
            box.Size = new Vector2(1f, 1f);
            box.Enabled = false;
            parent.Components.Add(box);
            return box;
        }
    }
}
