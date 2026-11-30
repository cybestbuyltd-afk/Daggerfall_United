// Reason: core port — JSON persistence under persistentDataPath/CustomClassLibrary (same folder as the old mod).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FullSerializer;
using UnityEngine;

namespace DaggerfallWorkshop.Game.CustomClassLibrary
{
    public static class SavedClassStore
    {
        const string FolderName = "CustomClassLibrary";
        const string FileExtension = ".json";

        static readonly fsSerializer Serializer = new fsSerializer();

        public static string StoreDirectory
        {
            get
            {
                string path = Path.Combine(Application.persistentDataPath, FolderName);
                if (!Directory.Exists(path))
                    Directory.CreateDirectory(path);
                return path;
            }
        }

        public static List<SavedClassTemplate> LoadAll()
        {
            var results = new List<SavedClassTemplate>();
            string[] files = Directory.GetFiles(StoreDirectory, "*" + FileExtension);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            foreach (string file in files)
            {
                try
                {
                    string json = File.ReadAllText(file);
                    fsData data = fsJsonParser.Parse(json);
                    SavedClassTemplate template = null;
                    fsResult result = Serializer.TryDeserialize(data, ref template);
                    if (result.Failed || template == null || template.Career == null)
                    {
                        Debug.LogWarning("Custom Class Library: skipped invalid template " + file);
                        continue;
                    }

                    if (string.IsNullOrEmpty(template.DisplayName))
                        template.DisplayName = template.Career.Name;

                    results.Add(template);
                }
                catch (Exception ex)
                {
                    Debug.LogError("Custom Class Library: failed to load " + file + " — " + ex.Message);
                }
            }

            return results.OrderBy(t => t.DisplayName, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static bool Save(SavedClassTemplate template)
        {
            if (template == null || template.Career == null)
                return false;

            if (string.IsNullOrEmpty(template.Id))
                template.Id = Guid.NewGuid().ToString("N");

            if (string.IsNullOrEmpty(template.DisplayName))
                template.DisplayName = template.Career.Name;

            template.SavedUtc = DateTime.UtcNow.ToString("o");

            try
            {
                // Reason: re-saving the same display name updates the file instead of duplicating
                foreach (SavedClassTemplate existing in LoadAll())
                {
                    if (string.Equals(existing.DisplayName, template.DisplayName, StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(existing.Id, template.Id, StringComparison.OrdinalIgnoreCase))
                    {
                        Delete(existing.Id);
                    }
                }

                fsData data;
                fsResult result = Serializer.TrySerialize(template, out data);
                if (result.Failed)
                {
                    Debug.LogError("Custom Class Library: serialize failed for " + template.DisplayName);
                    return false;
                }

                string path = Path.Combine(StoreDirectory, SanitizeFileName(template.Id) + FileExtension);
                File.WriteAllText(path, fsJsonPrinter.PrettyJson(data));
                Debug.Log("Custom Class Library: saved '" + template.DisplayName + "' to " + path);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError("Custom Class Library: save failed — " + ex.Message);
                return false;
            }
        }

        public static bool Delete(string id)
        {
            if (string.IsNullOrEmpty(id))
                return false;

            string path = Path.Combine(StoreDirectory, SanitizeFileName(id) + FileExtension);
            if (!File.Exists(path))
                return false;

            File.Delete(path);
            return true;
        }

        static string SanitizeFileName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return name;
        }
    }
}
