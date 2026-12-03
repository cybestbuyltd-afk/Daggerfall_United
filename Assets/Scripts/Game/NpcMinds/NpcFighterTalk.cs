// NPC Minds - clicking a townsperson who is using a fighter's body opens a talk with that person.
// The game otherwise says "You see a Warrior" because the click hits the class enemy under their picture.
using System;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    /// <summary>Marks a fighter body as one of our people, so a click talks to them.</summary>
    public class NpcFighterWho : MonoBehaviour
    {
        public string Key;
    }

    public static class NpcFighterTalk
    {
        static bool hooked;
        static MobilePersonNPC dummy;

        public static void Hook()
        {
            if (hooked)
                return;
            hooked = true;
            try
            {
                Assembly harm = null;
                foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                    if (a.GetType("HarmonyLib.Harmony") != null)
                        harm = a;
                if (harm == null)
                {
                    Debug.LogWarning("NPC Minds fighter talk: Harmony is not loaded.");
                    return;
                }
                Type harmonyTy = harm.GetType("HarmonyLib.Harmony");
                Type methodTy = harm.GetType("HarmonyLib.HarmonyMethod");
                object harmony = Activator.CreateInstance(harmonyTy, new object[] { "npcminds.fightertalk" });
                MethodInfo patch = null;
                MethodInfo[] methods = harmonyTy.GetMethods(BindingFlags.Public | BindingFlags.Instance);
                for (int i = 0; i < methods.Length; i++)
                    if (methods[i].Name == "Patch" && methods[i].GetParameters().Length >= 2)
                    {
                        patch = methods[i];
                        break;
                    }
                if (patch == null)
                    throw new Exception("Harmony.Patch not found");
                MethodInfo orig = typeof(PlayerActivate).GetMethod("ActivateMobileEnemy", BindingFlags.NonPublic | BindingFlags.Instance);
                MethodInfo prefix = typeof(NpcFighterTalk).GetMethod("ActivatePrefix", BindingFlags.Public | BindingFlags.Static);
                object harmPre = methodTy.GetConstructor(new Type[] { typeof(MethodInfo) }).Invoke(new object[] { prefix });
                ParameterInfo[] pars = patch.GetParameters();
                object[] args = new object[pars.Length];
                args[0] = orig;
                args[1] = harmPre;
                patch.Invoke(harmony, args);
                Debug.Log("NPC Minds fighter talk: a click on a person's fighter body talks to them.");
            }
            catch (Exception ex)
            {
                Exception inner = ex.InnerException != null ? ex.InnerException : ex;
                Debug.LogWarning("NPC Minds fighter talk: " + inner.Message);
            }
        }

        // Reason: Harmony prefix. Returning false skips "You see a Warrior".
        public static bool ActivatePrefix(RaycastHit hit, DaggerfallEntityBehaviour mobileEnemyBehaviour)
        {
            if (hit.distance > 5f)
                return true;
            return !Try(mobileEnemyBehaviour);
        }

        /// <summary>True when this click belonged to one of our people and was handled.</summary>
        public static bool Try(DaggerfallEntityBehaviour enemy)
        {
            if (enemy == null)
                return false;
            NpcFighterWho who = enemy.GetComponent<NpcFighterWho>();
            if (who == null || string.IsNullOrEmpty(who.Key))
                return false;
            PlayerActivate act = GameManager.Instance.PlayerActivate;
            if (act != null && act.CurrentMode == PlayerActivateModes.Steal)
                return false;
            NpcProfile p = NpcProfileStore.FindByKey(who.Key);
            if (p == null || p.Status == "dead")
                return false;
            GameObject go = enemy.gameObject;
            SetupDemoEnemy setup = go.GetComponent<SetupDemoEnemy>();
            bool allied = setup != null && setup.AlliedToPlayer;
            EnemySenses senses = go.GetComponent<EnemySenses>();
            bool fighting = !allied && senses != null && senses.Target == GameManager.Instance.PlayerEntityBehaviour;
            if (fighting)
            {
                DaggerfallUI.Instance.PopupMessage("You see " + p.Name + ".");
                return true;
            }
            try
            {
                return Open(p, go.transform.position);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds fighter talk: " + ex.Message);
                DaggerfallUI.Instance.PopupMessage("You see " + p.Name + ".");
                return true;
            }
        }

        static bool Open(NpcProfile p, Vector3 at)
        {
            MobilePersonNPC npc = Find(p);
            if (npc == null)
                npc = Dummy(p, at);
            if (npc == null)
            {
                DaggerfallUI.Instance.PopupMessage("You see " + p.Name + ".");
                return true;
            }
            NpcGreeting.ClearRejection();
            TalkWindowBridge.RequestAiMode();
            GameManager.Instance.TalkManager.TalkToMobileNPC(npc);
            return true;
        }

        static MobilePersonNPC Find(NpcProfile p)
        {
            MobilePersonNPC[] all = UnityEngine.Object.FindObjectsOfType<MobilePersonNPC>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || all[i] == dummy)
                    continue;
                NpcFighterWho who = all[i].GetComponent<NpcFighterWho>();
                if (who != null && who.Key == p.Key)
                    return all[i];
                NpcTarget t = NpcTarget.FromMobile(all[i]);
                if (t != null && t.Key == p.Key)
                    return all[i];
            }
            return null;
        }

        static MobilePersonNPC Dummy(NpcProfile p, Vector3 at)
        {
            if (dummy == null)
            {
                if (DaggerfallUnity.Instance == null || DaggerfallUnity.Instance.Option_MobileNPCPrefab == null || NpcMindsMod.Instance == null)
                    return null;
                GameObject go = GameObjectHelper.InstantiatePrefab(DaggerfallUnity.Instance.Option_MobileNPCPrefab.gameObject,
                    "NpcMinds Talk", NpcMindsMod.Instance.transform, at);
                MobilePersonMotor motor = go.GetComponent<MobilePersonMotor>();
                dummy = go.GetComponent<MobilePersonNPC>();
                if (dummy == null || motor == null)
                    return null;
                dummy.Motor = motor;
                dummy.Asset = motor.MobileAsset;
                motor.enabled = false;
            }
            dummy.raceToBeSet = NpcLooks.SpriteRace(p, Races.Breton);
            dummy.genderToBeSet = p.Gender == "Male" ? Genders.Male : Genders.Female;
            dummy.ApplyPersonSettingsViaInspector();
            dummy.NameNPC = p.Name;
            NpcFighterWho tag = dummy.GetComponent<NpcFighterWho>() ?? dummy.gameObject.AddComponent<NpcFighterWho>();
            tag.Key = p.Key;
            dummy.transform.position = at;
            dummy.gameObject.SetActive(true);
            // Reason: the picture the player sees is the fighter's own. This body exists only so the talk window can open.
            Renderer[] renderers = dummy.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
                renderers[i].enabled = false;
            Collider[] cols = dummy.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
                cols[i].enabled = false;
            return dummy;
        }
    }
}
