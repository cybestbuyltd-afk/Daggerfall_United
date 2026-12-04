// Living World - the builder. It is the player's own tool and follows its own Enabled setting (Living World page,
// Configure). Its keys are moved off F8 (picture) and F9 (quick save) to Scroll Lock and Pause. What the player
// builds in a town is read here (Placed) and the townsfolk take note of it (NpcMinds.NpcBuilt).
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingWorldBuilder
    {
        static bool logged;

        /// <summary>Called after every mod has started.</summary>
        public static void TakeOver()
        {
            Type type = Find("WaysideWorldBuilderMod.WaysideWorldBuilder");
            object mod = Instance(type);
            if (mod == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living World Builder: the builder catalog is not loaded.");
                }
                return;
            }
            // Reason: F8 is the picture key and F9 the quick save. A key the player chose in the editor is left alone.
            object prefs = Property(type, "Preferences", mod);
            if (prefs != null)
            {
                MoveKey(prefs, "ToggleBuilderKey", KeyCode.ScrollLock);
                MoveKey(prefs, "TestModeKey", KeyCode.Pause);
            }
            Open(Property(type, "BuilderUI", mod));
            Open(Property(type, "Construction", mod));
            if (logged)
                return;
            logged = true;
            Debug.Log("Living World Builder: the player's tool, on Scroll Lock and Pause; F8 and F9 stay the game's. " + Status());
        }

        /// <summary>Whether the builder can open, which keys it watches, and how many objects it has placed.</summary>
        public static string Status()
        {
            Type type = Find("WaysideWorldBuilderMod.WaysideWorldBuilder");
            object mod = Instance(type);
            if (mod == null)
                return "missing";
            object prefs = Property(type, "Preferences", mod);
            object ui = Property(type, "BuilderUI", mod);
            object construction = Property(type, "Construction", mod);
            return "open=" + Bool(type, "Enabled", mod)
                + " toggle=" + Key(prefs, "ToggleBuilderKey")
                + " test=" + Key(prefs, "TestModeKey")
                + " ui=" + Bool(ui != null ? ui.GetType() : null, "IsOpen", ui)
                + " live=" + Live(construction);
        }

        static int Live(object construction)
        {
            if (construction == null)
                return -1;
            MethodInfo method = construction.GetType().GetMethod("GetCurrentLocationObjects", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
            if (method == null)
                return -1;
            try
            {
                object list = method.Invoke(construction, null);
                if (list == null)
                    return -1;
                PropertyInfo count = list.GetType().GetProperty("Count");
                if (count == null)
                    return -1;
                object n = count.GetValue(list, null);
                return n is int ? (int)n : -1;
            }
            catch (Exception)
            {
                return -1;
            }
        }

        static void Open(object behaviour)
        {
            Behaviour part = behaviour as Behaviour;
            if (part != null && !part.enabled)
                part.enabled = true;
        }

        static void MoveKey(object prefs, string name, KeyCode to)
        {
            FieldInfo field = prefs.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (field == null)
                return;
            object now = field.GetValue(prefs);
            if (now is KeyCode && ((KeyCode)now == KeyCode.F8 || (KeyCode)now == KeyCode.F9 || (KeyCode)now == KeyCode.None))
                field.SetValue(prefs, to);
        }

        /// <summary>What stands in the place the player is in that was built with the builder: id and name of each piece.</summary>
        public static System.Collections.Generic.List<string[]> Placed()
        {
            var found = new System.Collections.Generic.List<string[]>();
            try
            {
                Type type = Find("WaysideWorldBuilderMod.WaysideWorldBuilder");
                object mod = Instance(type);
                object construction = mod != null ? Property(type, "Construction", mod) : null;
                MethodInfo method = construction != null ? construction.GetType().GetMethod("GetCurrentLocationObjects", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null) : null;
                System.Collections.IEnumerable list = method != null ? method.Invoke(construction, null) as System.Collections.IEnumerable : null;
                if (list == null)
                    return found;
                foreach (object o in list)
                {
                    object data = o != null ? Property(o.GetType(), "Data", o) : null;
                    if (data == null)
                        continue;
                    object generated = Member(data, "Generated");
                    // Reason: pieces a pack laid down by itself are not the player's work.
                    if (generated is bool && (bool)generated)
                        continue;
                    object asset = Member(data, "Asset");
                    string name = asset != null ? Convert.ToString(Member(asset, "DisplayName")) : "";
                    found.Add(new[] { Convert.ToString(Member(data, "Id")), name.Length > 0 ? name : "a piece of building" });
                }
            }
            catch (Exception)
            {
            }
            return found;
        }

        /// <summary>Opens or closes the builder as its key would. Returns whether it is open afterwards (it changes on the next frame).</summary>
        public static bool Show(bool open)
        {
            Type type = Find("WaysideWorldBuilderMod.WaysideWorldBuilder");
            object mod = Instance(type);
            object ui = mod != null ? Property(type, "BuilderUI", mod) : null;
            if (ui == null)
                return false;
            MethodInfo method = ui.GetType().GetMethod(open ? "Open" : "Close", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);
            if (method != null)
                method.Invoke(ui, null);
            return Bool(ui.GetType(), "IsOpen", ui);
        }

        /// <summary>Test help: builds one plain block at a spot through the builder's own door, as the player would place a piece. Returns what the builder answered.</summary>
        public static string TestPlace(Vector3 at, string name)
        {
            try
            {
                Type type = Find("WaysideWorldBuilderMod.WaysideWorldBuilder");
                object mod = Instance(type);
                MethodInfo commit = type != null ? type.GetMethod("CommitVisualFromBridge", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance) : null;
                if (mod == null || commit == null)
                    return "the builder is not there";
                GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                block.name = name;
                block.transform.position = at;
                var request = new System.Collections.Generic.Dictionary<string, object>();
                request["requestId"] = "npcminds-test";
                request["sourceObject"] = block;
                request["persistent"] = false;
                request["position"] = at;
                request["displayName"] = name;
                string answer = "no answer";
                DFModMessageCallback back = (message, data) =>
                {
                    var d = data as System.Collections.IDictionary;
                    answer = d != null && d.Contains("success") && d["success"] is bool && (bool)d["success"] ? "placed" : "refused: " + (d != null && d.Contains("error") ? d["error"] : data);
                };
                commit.Invoke(mod, new object[] { "worldbuilder.commitvisual", request, back });
                UnityEngine.Object.Destroy(block);
                return answer;
            }
            catch (Exception e)
            {
                return "failed: " + (e.InnerException != null ? e.InnerException.Message : e.Message);
            }
        }

        static object Member(object owner, string name)
        {
            if (owner == null)
                return null;
            FieldInfo field = owner.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (field != null)
                return field.GetValue(owner);
            return Property(owner.GetType(), name, owner);
        }

        static string Key(object prefs, string name)
        {
            if (prefs == null)
                return "missing";
            FieldInfo field = prefs.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            object value = field != null ? field.GetValue(prefs) : null;
            return value != null ? value.ToString() : "missing";
        }

        static object Instance(Type type)
        {
            if (type == null)
                return null;
            PropertyInfo property = type.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
            return property != null ? property.GetValue(null, null) : null;
        }

        static void SetBool(Type type, string name, object target, bool value)
        {
            FieldInfo backing = type.GetField("<" + name + ">k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance);
            if (backing != null && backing.FieldType == typeof(bool))
            {
                backing.SetValue(target, value);
                return;
            }
            PropertyInfo property = type.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (property != null && property.CanWrite && property.PropertyType == typeof(bool))
                property.SetValue(target, value, null);
        }

        static bool Bool(Type type, string name, object target)
        {
            if (type == null || target == null)
                return false;
            object value = Property(type, name, target);
            return value is bool && (bool)value;
        }

        static object Property(Type type, string name, object target)
        {
            if (type == null)
                return null;
            PropertyInfo property = type.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (property == null)
                return null;
            try { return property.GetValue(target, null); }
            catch (Exception) { return null; }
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
