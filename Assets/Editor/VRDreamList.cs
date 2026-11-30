using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

// Temporary: lists the asset names inside every DREAM pack.
public static class VRDreamList
{
    public static void Run()
    {
        string dir = @"C:\Users\cybes\DAGGERFALL\A) DREAM 2026 - Windows-5-2-0-1766608321\Mods";
        string outDir = @"C:\Users\cybes\DAGGERFALL\vr-item-dump";
        Directory.CreateDirectory(outDir);
        foreach (string file in Directory.GetFiles(dir, "*.dfmod"))
        {
            AssetBundle bundle = AssetBundle.LoadFromFile(file);
            if (bundle == null)
            {
                Debug.Log("VRDreamList: cannot open " + file);
                continue;
            }
            string[] names = bundle.GetAllAssetNames();
            var sb = new StringBuilder();
            foreach (string n in names)
                sb.AppendLine(n);
            File.WriteAllText(Path.Combine(outDir, "dream_" + Path.GetFileNameWithoutExtension(file).Replace(' ', '_') + ".txt"), sb.ToString());
            Debug.Log("VRDreamList: " + Path.GetFileName(file) + " " + names.Length);
            bundle.Unload(true);
        }
    }
}
