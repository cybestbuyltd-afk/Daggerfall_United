using System.IO;
using System.Reflection;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.VR;
using UnityEngine;

// Temporary: renders the VR sky the way a headset shows it (wide view, about headset pixel density), for the
// skies the player really gets: woodland winter, overcast, snow and rain, plus clear days, dusk and night.
public static class VRSkyTruePreview
{
    const int size = 1024;

    public static void Render()
    {
        string arena2 = @"C:\Program Files (x86)\Steam\steamapps\common\The Elder Scrolls Daggerfall\DF\DAGGER\ARENA2";
        string outDir = @"C:\Users\cybes\DAGGERFALL\vr-item-dump\truesky";
        Directory.CreateDirectory(outDir);
        // index, frame, night (1 = night image)
        int[][] skies =
        {
            new[] { 19, 25, 0 }, new[] { 22, 25, 0 }, new[] { 20, 25, 0 }, new[] { 16, 31, 0 },
            new[] { 17, 6, 0 }, new[] { 19, 2, 0 }, new[] { 19, 0, 1 }, new[] { 0, 28, 0 }, new[] { 8, 20, 0 }, new[] { 24, 12, 0 },
        };
        BindingFlags any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        // Ground stand-in so the horizon and the amount of sky in view can be judged
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.transform.position = new Vector3(0, -1.7f, 0);
        ground.transform.localScale = Vector3.one * 60f;
        ground.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Unlit/Color")) { color = new Color(0.55f, 0.56f, 0.58f) };

        Camera cam = new GameObject("cam").AddComponent<Camera>();
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 2000f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.magenta;
        RenderTexture rt = new RenderTexture(size, size, 24);
        cam.targetTexture = rt;
        Texture2D shot = new Texture2D(size, size, TextureFormat.RGB24, false);

        for (int s = 0; s < skies.Length; s++)
        {
            int index = skies[s][0], frame = skies[s][1];
            bool night = skies[s][2] == 1;
            DaggerfallSky.SkyColors colors = night ? Night(arena2, index) : Day(arena2, index, frame);
            int w = colors.imageSize.x, h = colors.imageSize.y;
            Texture2D west = new Texture2D(w, h, TextureFormat.ARGB32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            Texture2D east = new Texture2D(w, h, TextureFormat.ARGB32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            west.SetPixels32(colors.west); west.Apply();
            east.SetPixels32(colors.east); east.Apply();

            GameObject go = new GameObject("sky");
            VRSky sky = go.AddComponent<VRSky>();
            typeof(VRSky).GetMethod("Awake", any).Invoke(sky, null);
            MethodInfo show = typeof(VRSky).GetMethod("ShowImages", any);
            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            show.Invoke(sky, new object[] { colors, west, false, night, index, new Color(0.5f, 0.5f, 0.5f, 1f) });
            Debug.LogFormat("VRSkyTruePreview: sky {0} frame {1} set up in {2} ms", index, frame, watch.ElapsedMilliseconds);
            GameObject dome = go.transform.Find("VR Classic Sky").gameObject;
            dome.SetActive(true);

            // Wide view like one eye of the headset, then a closer view at about headset sharpness
            Shoot(cam, rt, shot, 96f, 0f, 30f, Path.Combine(outDir, string.Format("sky{0:00}_f{1:00}{2}_ahead.png", index, frame, night ? "n" : "")));
            Shoot(cam, rt, shot, 96f, -50f, 120f, Path.Combine(outDir, string.Format("sky{0:00}_f{1:00}{2}_up.png", index, frame, night ? "n" : "")));
            Shoot(cam, rt, shot, 50f, -14f, 200f, Path.Combine(outDir, string.Format("sky{0:00}_f{1:00}{2}_close.png", index, frame, night ? "n" : "")));
            Object.DestroyImmediate(go);
        }
        TintTest();
        Debug.Log("VRSkyTruePreview: done");
    }

    // How bright the flat game draws a sky pixel with DaggerfallSky's 0.5 tint (Graphics.DrawTexture), for comparison
    static void TintTest()
    {
        Texture2D source = new Texture2D(4, 4, TextureFormat.ARGB32, false);
        Color32[] fill = new Color32[16];
        for (int i = 0; i < fill.Length; i++)
            fill[i] = new Color32(190, 205, 250, 255);
        source.SetPixels32(fill);
        source.Apply();
        RenderTexture target = new RenderTexture(16, 16, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture.active = target;
        GL.Clear(true, true, Color.black);
        GL.PushMatrix();
        GL.LoadPixelMatrix(0, 16, 16, 0);
        Graphics.DrawTexture(new Rect(0, 0, 16, 16), source, new Rect(0, 0, 1, 1), 0, 0, 0, 0, new Color(0.5f, 0.5f, 0.5f, 1f), null);
        GL.PopMatrix();
        Texture2D read = new Texture2D(16, 16, TextureFormat.RGB24, false);
        read.ReadPixels(new Rect(0, 0, 16, 16), 0, 0);
        read.Apply();
        RenderTexture.active = null;
        Debug.LogFormat("VRSkyTruePreview: tint test, source (190,205,250) drawn by DrawTexture with 0.5 tint reads {0}, colour space {1}",
            (Color32)read.GetPixel(8, 8), QualitySettings.activeColorSpace);
    }

    static void Shoot(Camera cam, RenderTexture rt, Texture2D shot, float fov, float pitch, float yaw, string path)
    {
        cam.fieldOfView = fov;
        cam.transform.position = Vector3.zero;
        cam.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        cam.Render();
        RenderTexture.active = rt;
        shot.ReadPixels(new Rect(0, 0, size, size), 0, 0);
        shot.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(path, shot.EncodeToPNG());
    }

    static DaggerfallSky.SkyColors Day(string arena2, int index, int frame)
    {
        SkyFile file = new SkyFile(Path.Combine(arena2, SkyFile.IndexToFileName(index)), FileUsage.UseMemory, true);
        file.Palette = file.GetDFPalette(frame);
        DaggerfallSky.SkyColors colors = new DaggerfallSky.SkyColors();
        colors.east = file.GetColor32(0, frame);
        colors.west = file.GetColor32(1, frame);
        colors.imageSize = new Vector2Int(512, 220);
        return colors;
    }

    static DaggerfallSky.SkyColors Night(string arena2, int index)
    {
        int nightSky = index <= 7 ? 3 : index <= 15 ? 1 : index <= 23 ? 2 : 0;
        ImgFile img = new ImgFile(Path.Combine(arena2, string.Format("NITE{0:00}I0.IMG", nightSky)), FileUsage.UseMemory, true);
        img.Palette.Load(Path.Combine(arena2, img.PaletteName));
        DFBitmap bitmap = img.GetDFBitmap(0, 0);
        // Same stars DaggerfallSky paints into the image (chance 0.004, clear-sky palette indices only)
        System.Random random = new System.Random(0);
        byte[] starIndices = { 16, 32, 74, 105, 112, 120 };
        for (int i = 0; i < bitmap.Data.Length; i++)
            if (bitmap.Data[i] > 16 && bitmap.Data[i] < 32 && random.NextDouble() < 0.004)
                bitmap.Data[i] = starIndices[random.Next(0, starIndices.Length)];
        DaggerfallSky.SkyColors colors = new DaggerfallSky.SkyColors();
        colors.west = img.GetColor32(bitmap);
        colors.east = colors.west;
        colors.imageSize = new Vector2Int(512, 219);
        return colors;
    }
}
