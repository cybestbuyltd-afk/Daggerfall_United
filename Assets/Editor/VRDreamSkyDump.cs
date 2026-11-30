using System.IO;
using System.Linq;
using UnityEngine;

// Temporary: lists the sky images inside DREAM - BACKGROUNDS and writes a few of them out as PNG.
public static class VRDreamSkyDump
{
    public const string Pack = @"c:\Users\cybes\DAGGERFALL\daggerfall-unity-master\daggerfall-unity-master\Build\DaggerfallUnity_Data\StreamingAssets\Dream\dream - backgrounds.dfmod";

    public static void Run()
    {
        string outDir = @"C:\Users\cybes\DAGGERFALL\vr-item-dump\dreamsky";
        Directory.CreateDirectory(outDir);
        AssetBundle bundle = AssetBundle.LoadFromFile(Pack);
        if (!bundle)
        {
            Debug.Log("VRDreamSkyDump: bundle did not load");
            return;
        }
        string[] names = bundle.GetAllAssetNames();
        Debug.LogFormat("VRDreamSkyDump: {0} assets", names.Length);
        File.WriteAllLines(Path.Combine(outDir, "names.txt"), names);
        string[] wanted = { "sky19_0-30", "sky19_1-30", "sky22_0-25", "sky22_1-25", "sky16_0-31", "sky16_1-31", "sky00_0-28", "sky00_1-28", "nite02i0" };
        foreach (string want in wanted)
        {
            string name = names.FirstOrDefault(n => Path.GetFileName(n).StartsWith(want));
            if (name == null)
            {
                Debug.LogFormat("VRDreamSkyDump: no asset for {0}", want);
                continue;
            }
            Texture2D texture = bundle.LoadAsset<Texture2D>(name);
            if (!texture)
            {
                Debug.LogFormat("VRDreamSkyDump: {0} is not a texture", name);
                continue;
            }
            Debug.LogFormat("VRDreamSkyDump: {0} is {1}x{2} {3} readable {4}", name, texture.width, texture.height, texture.format, texture.isReadable);
            File.WriteAllBytes(Path.Combine(outDir, want + ".png"), Readable(texture).EncodeToPNG());
        }
        bundle.Unload(true);
        Debug.Log("VRDreamSkyDump: done");
    }

    // A readable copy of any texture (the pack's textures may be compressed or unreadable)
    public static Texture2D Readable(Texture2D texture)
    {
        RenderTexture target = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(texture, target);
        RenderTexture.active = target;
        Texture2D copy = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
        copy.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
        copy.Apply();
        RenderTexture.active = null;
        RenderTexture.ReleaseTemporary(target);
        return copy;
    }
}
