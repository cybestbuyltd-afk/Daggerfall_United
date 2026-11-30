using System.IO;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using UnityEngine;

// Temporary: dumps a few classic sky images (east and west, noon frame) to PNG.
public static class VRSkyDump
{
    public static void Run()
    {
        string arena2 = @"C:\Program Files (x86)\Steam\steamapps\common\The Elder Scrolls Daggerfall\DF\DAGGER\ARENA2";
        string outDir = @"C:\Users\cybes\DAGGERFALL\vr-item-dump";
        foreach (int index in new[] { 0, 8, 16, 24, 29 })
        {
            string path = Path.Combine(arena2, SkyFile.IndexToFileName(index));
            if (!File.Exists(path))
            {
                Debug.Log("VRSkyDump: missing " + path);
                continue;
            }
            SkyFile sky = new SkyFile(path, FileUsage.UseMemory, true);
            foreach (int frame in new[] { 10, 31 })
            {
                sky.Palette = sky.GetDFPalette(frame);
                for (int record = 0; record < 2; record++)
                {
                    Color32[] colors = sky.GetColor32(record, frame);
                    Texture2D t = new Texture2D(512, 220, TextureFormat.RGBA32, false);
                    t.SetPixels32(colors);
                    t.Apply();
                    File.WriteAllBytes(Path.Combine(outDir, string.Format("sky_{0:00}_{1}_{2}.png", index, frame, record)), t.EncodeToPNG());
                }
            }
            Debug.Log("VRSkyDump: " + path);
        }
    }
}
