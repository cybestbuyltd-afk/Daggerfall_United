using System.IO;
using System.Reflection;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.VR;
using UnityEngine;

// Temporary: renders the VR sky dome for a few classic skies, looking at the horizon, 45 degrees up and overhead.
public static class VRSkyPreview
{
    public static void Render()
    {
        string arena2 = @"C:\Program Files (x86)\Steam\steamapps\common\The Elder Scrolls Daggerfall\DF\DAGGER\ARENA2";
        string outDir = @"C:\Users\cybes\DAGGERFALL\vr-item-dump";
        int[][] skies = { new[] { 0, 31 }, new[] { 24, 10 }, new[] { 8, 2 } };
        BindingFlags any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        Camera cam = new GameObject("cam").AddComponent<Camera>();
        cam.fieldOfView = 90f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 1000f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.magenta;
        RenderTexture rt = new RenderTexture(400, 300, 24);
        cam.targetTexture = rt;
        float[] pitches = { -5f, -25f, -45f, -89f };
        Texture2D sheet = new Texture2D(400 * pitches.Length, 300 * skies.Length, TextureFormat.RGB24, false);

        for (int s = 0; s < skies.Length; s++)
        {
            SkyFile file = new SkyFile(Path.Combine(arena2, SkyFile.IndexToFileName(skies[s][0])), FileUsage.UseMemory, true);
            int frame = skies[s][1];
            file.Palette = file.GetDFPalette(frame);
            DaggerfallSky.SkyColors colors = new DaggerfallSky.SkyColors();
            colors.east = file.GetColor32(0, frame);
            colors.west = file.GetColor32(1, frame);
            colors.imageSize = new Vector2Int(512, 220);
            Texture2D west = new Texture2D(512, 220, TextureFormat.ARGB32, false) { wrapMode = TextureWrapMode.Clamp };
            Texture2D east = new Texture2D(512, 220, TextureFormat.ARGB32, false) { wrapMode = TextureWrapMode.Clamp };
            west.SetPixels32(colors.west); west.Apply();
            east.SetPixels32(colors.east); east.Apply();

            GameObject go = new GameObject("sky");
            VRSky sky = go.AddComponent<VRSky>();
            typeof(VRSky).GetMethod("Awake", any).Invoke(sky, null);
            typeof(VRSky).GetMethod("MeasureImages", any).Invoke(sky, new object[] { colors });
            float haze = (float)typeof(VRSky).GetField("hazeFraction", any).GetValue(sky);
            typeof(VRSky).GetMethod("BuildDome", any).Invoke(sky, new object[] { 60f, haze });
            Material wm = (Material)typeof(VRSky).GetField("westMaterial", any).GetValue(sky);
            Material em = (Material)typeof(VRSky).GetField("eastMaterial", any).GetValue(sky);
            foreach (Material m in new[] { wm, em })
            {
                m.SetColor("_GapColor", (Color)typeof(VRSky).GetField("gapColor", any).GetValue(sky));
                m.SetColor("_HorizonColor", (Color)typeof(VRSky).GetField("horizonColor", any).GetValue(sky));
                m.SetColor("_CloudColor", (Color)typeof(VRSky).GetField("cloudColor", any).GetValue(sky));
                m.SetFloat("_CloudCover", (float)typeof(VRSky).GetField("cloudCover", any).GetValue(sky));
                m.color = new Color(0.5f, 0.5f, 0.5f, 1f);
            }
            wm.mainTexture = west;
            em.mainTexture = east;
            GameObject dome = go.transform.Find("VR Classic Sky").gameObject;
            dome.SetActive(true);
            Debug.LogFormat("VRSkyPreview: sky {0} frame {1} haze {2} gap {3} cloud {4} cover {5}", skies[s][0], frame, haze,
                typeof(VRSky).GetField("gapColor", any).GetValue(sky), typeof(VRSky).GetField("cloudColor", any).GetValue(sky),
                typeof(VRSky).GetField("cloudCover", any).GetValue(sky));

            for (int p = 0; p < pitches.Length; p++)
            {
                cam.transform.position = Vector3.zero;
                cam.transform.rotation = Quaternion.Euler(pitches[p], 30f, 0f);
                cam.Render();
                RenderTexture.active = rt;
                sheet.ReadPixels(new Rect(0, 0, 400, 300), p * 400, (skies.Length - 1 - s) * 300);
                RenderTexture.active = null;
            }
            Object.DestroyImmediate(go);
        }
        sheet.Apply();
        File.WriteAllBytes(Path.Combine(outDir, "preview_sky.png"), sheet.EncodeToPNG());
        Debug.Log("VRSkyPreview: done");
    }
}
