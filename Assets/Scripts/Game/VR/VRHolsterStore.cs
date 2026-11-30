// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Remembers which inventory item each holster holds, per character, in
//                  DaggerfallVR-holsters.json next to DaggerfallVR.json. Holstered weapons stay in the inventory;
//                  only their item IDs are kept here, so selling or dropping one simply empties its holster.
//

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public static class VRHolsterStore
    {
        [Serializable]
        class Entry
        {
            public string Character;
            public int Slot;
            // Reason: item IDs are 64-bit; kept as text so the JSON stays exact whatever the serializer does with ulong
            public string Item;
        }

        [Serializable]
        class Data
        {
            public List<Entry> Entries = new List<Entry>();
        }

        static Data data;

        static string FilePath
        {
            get { return Path.Combine(Application.persistentDataPath, "DaggerfallVR-holsters.json"); }
        }

        public static ulong Get(string character, int slot)
        {
            Entry entry = Find(character, slot);
            ulong uid;
            return entry != null && ulong.TryParse(entry.Item, out uid) ? uid : 0;
        }

        /// <summary>Sets the item in a holster (0 empties it) and saves.</summary>
        public static void Set(string character, int slot, ulong uid)
        {
            Entry entry = Find(character, slot);
            if (uid == 0)
            {
                if (entry == null)
                    return;
                data.Entries.Remove(entry);
            }
            else
            {
                if (entry == null)
                {
                    entry = new Entry { Character = character, Slot = slot };
                    data.Entries.Add(entry);
                }
                string text = uid.ToString();
                if (entry.Item == text)
                    return;
                entry.Item = text;
            }
            Save();
        }

        static Entry Find(string character, int slot)
        {
            Load();
            foreach (Entry entry in data.Entries)
            {
                if (entry.Slot == slot && entry.Character == character)
                    return entry;
            }
            return null;
        }

        static void Load()
        {
            if (data != null)
                return;
            data = new Data();
            try
            {
                if (File.Exists(FilePath))
                    JsonUtility.FromJsonOverwrite(File.ReadAllText(FilePath), data);
            }
            catch (Exception e)
            {
                Debug.LogWarningFormat("DaggerfallVR: could not read holsters ({0})", e.Message);
                data = new Data();
            }
            if (data.Entries == null)
                data.Entries = new List<Entry>();
        }

        static void Save()
        {
            try
            {
                File.WriteAllText(FilePath, JsonUtility.ToJson(data, true));
            }
            catch (Exception e)
            {
                Debug.LogWarningFormat("DaggerfallVR: could not save holsters ({0})", e.Message);
            }
        }
    }
}
