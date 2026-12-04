// Living World - quest directions. The pack writes a bearing into the quest journal and answers
// the atlas when it asks for those routes. Our code keeps the talk window. During a conversation
// the regional-places key opens their list of real places in the region.
using System;
using System.Reflection;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using NpcMinds;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public class LivingDirections : MonoBehaviour
    {
        static bool logged;
        static LivingDirections hook;
        static MethodInfo pressed;
        static MethodInfo open;

        /// <summary>Called after every mod has started. Their init registers the talk window, so this puts it back.</summary>
        public static void TakeOver()
        {
            Type mod = ModType();
            Type talk = TalkType();
            if (mod == null || talk == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Directions: the pack is not loaded.");
                }
                return;
            }
            // Reason: their window replaces the location topics. Our people keep that conversation.
            UIWindowFactory.RegisterCustomUIWindow(UIWindowType.Talk, typeof(DaggerfallTalkWindow));
            if (pressed == null)
            {
                pressed = mod.GetMethod("RegionalTalkKeyPressed", BindingFlags.NonPublic | BindingFlags.Static);
                open = talk.GetMethod("OpenRegionalPlacePicker", BindingFlags.Public | BindingFlags.Static);
            }
            if (hook == null)
            {
                GameObject go = new GameObject("Living Directions");
                DontDestroyOnLoad(go);
                hook = go.AddComponent<LivingDirections>();
            }
            if (logged)
                return;
            logged = true;
            Debug.Log(pressed != null && open != null
                ? "Living Directions: a quest writes its bearing into the journal, and the atlas draws that route. The talk window stays ours. The regional-places key opens their list of real places."
                : "Living Directions: the journal and the atlas routes are on, but the regional-places key could not be reached.");
        }

        void Update()
        {
            if (pressed == null || open == null)
                return;
            object hit = pressed.Invoke(null, null);
            if (!(hit is bool) || (bool)hit == false)
                return;
            if (DaggerfallUI.UIManager == null || !(DaggerfallUI.UIManager.TopWindow is NpcTalkScreen))
                return;
            open.Invoke(null, null);
        }

        static Type ModType()
        {
            return Find("WaysideDirections.WaysideDirections");
        }

        static Type TalkType()
        {
            return Find("WaysideDirections.WaysideDirectionsTalkWindow");
        }

        static Type Find(string name)
        {
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type type = assemblies[i].GetType(name, false);
                if (type != null)
                    return type;
            }
            return null;
        }
    }
}
