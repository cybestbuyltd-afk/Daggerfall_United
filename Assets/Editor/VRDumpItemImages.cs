using System.IO;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using UnityEditor;
using UnityEngine;

// Temporary: writes Daggerfall item archives to PNG so the VR extrusion can be checked against the real art.
public static class VRDumpItemImages
{
    public static void Dump()
    {
        const string arena2 = @"C:\Program Files (x86)\Steam\steamapps\common\The Elder Scrolls Daggerfall\DF\DAGGER\ARENA2";
        string outDir = @"C:\Users\cybes\DAGGERFALL\vr-item-dump";
        Directory.CreateDirectory(outDir);
        foreach (int archive in new[] { 234, 245, 239, 241, 249 })
        {
            string name = TextureFile.IndexToFileName(archive);
            TextureFile file = new TextureFile(Path.Combine(arena2, name), FileUsage.UseMemory, true);
            file.LoadPalette(Path.Combine(arena2, file.PaletteName));
            for (int r = 0; r < file.RecordCount; r++)
            {
                DFSize size = file.GetSize(r);
                if (size.Width <= 0 || size.Height <= 0)
                    continue;
                Color32[] colors = file.GetColor32(r, 0, 0);
                Texture2D tex = new Texture2D(size.Width, size.Height, TextureFormat.RGBA32, false);
                tex.SetPixels32(colors);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(outDir, string.Format("{0}_{1:00}.png", archive, r)), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }
            Debug.Log("VRDump: " + name + " records " + file.RecordCount);
        }
    }
}
