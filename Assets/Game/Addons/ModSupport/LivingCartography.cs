// Living World - the atlas. The pack still draws the travel map (compass, closer zoom, bearings).
// Our code stops it writing a survey chit into the player's papers. Armies and followed people
// stay off. Quest routes stay on: Directions fills them from the active quests.
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingCartography
    {
        static bool logged;

        /// <summary>Called after every mod has started. Their settings load first, so this has the last word.</summary>
        public static void TakeOver()
        {
            Type type = ModType();
            if (type == null)
            {
                if (!logged)
                    Debug.Log("Living Cartography: the atlas is not loaded.");
                return;
            }
            // Reason: the chit is added to the inventory on its own and called a quest. The atlas is still sold and still opens the map.
            bool chit = Set(type, "enableStarterSurveyChit", false) && Set(type, "starterQuestOffered", true);
            // Reason: armies and followed people are still sent by modules that are not our town. Quest routes come from Directions and the active quests.
            bool layers = Set(type, "showArmiesOnAtlas", false) && Set(type, "showFollowedCharacters", false) && Set(type, "enableQuestRoutes", true);
            if (logged)
                return;
            logged = true;
            Debug.Log(chit && layers
                ? "Living Cartography: the travel map keeps the compass, zoom and bearings. No survey chit is written into your papers. Quest routes are drawn from the active quests. Armies and followed people are not drawn."
                : "Living Cartography: the atlas is loaded, but its survey chit could not be held.");
        }

        static bool Set(Type type, string field, object value)
        {
            FieldInfo info = type.GetField(field, BindingFlags.NonPublic | BindingFlags.Static);
            if (info == null)
            {
                Debug.Log("Living Cartography: missing field " + field);
                return false;
            }
            info.SetValue(null, value);
            return true;
        }

        static Type ModType()
        {
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type type = assemblies[i].GetType("WaysideCartographyClean.WaysideCartographyMod", false);
                if (type != null)
                    return type;
            }
            return null;
        }
    }
}
