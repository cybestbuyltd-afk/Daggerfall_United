using System.IO;
using DaggerfallWorkshop.Game.VR;
using UnityEngine;

// Temporary: renders arm-sized cylinders wearing swatches cut from DREAM armour pictures, with the picture beside it.
public static class VRArmorPreview
{
    public static void Render()
    {
        string pack = @"C:\Users\cybes\DAGGERFALL\A) DREAM 2026 - Windows-5-2-0-1766608321\Mods\dream - paperdoll.dfmod";
        string dir = @"C:\Users\cybes\DAGGERFALL\vr-item-dump";
        string[] names = (args ?? new string[0]);
        AssetBundle bundle = AssetBundle.LoadFromFile(pack);

        GameObject lightGo = new GameObject("light");
        Light light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.1f;
        lightGo.transform.rotation = Quaternion.Euler(25, -40, 0);

        Camera cam = new GameObject("cam").AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 0.2f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.25f, 0.3f, 0.35f);
        RenderTexture rt = new RenderTexture(200, 400, 24) { antiAliasing = 4 };
        cam.targetTexture = rt;
        cam.transform.position = new Vector3(0, 0, -2);

        Texture2D sheet = new Texture2D(200 * names.Length, 600, TextureFormat.RGB24, false);
        Mesh cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
        for (int i = 0; i < names.Length; i++)
        {
            Texture2D picture = bundle.LoadAsset<Texture2D>("assets/game/mods/paperdoll/" + names[i] + ".png");
            Texture2D swatch = picture ? VRArmorSwatch.Get(picture) : null;
            Debug.LogFormat("VRArmorPreview: {0} picture {1} swatch {2}", names[i], picture ? picture.width + "x" + picture.height : "missing",
                swatch ? swatch.width.ToString() : "none");
            if (!swatch)
                continue;
            Material m = new Material(Shader.Find("DaggerfallVR/Weapon"));
            m.color = Color.white;
            m.SetFloat("_Metallic", names[i].Contains("leather") ? 0f : 0.5f);
            m.SetFloat("_Smoothness", 0.5f);
            m.SetTexture("_ItemTex", swatch);
            m.SetFloat("_UseItemTex", 1f);
            m.SetFloat("_ItemScale", 0.1f);
            GameObject go = new GameObject("arm");
            go.AddComponent<MeshFilter>().sharedMesh = cylinder;
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
            // Reason: an arm is about 0.1 m across and 0.35 m long; the mesh is 1 x 2 x 1
            go.transform.localScale = new Vector3(0.1f, 0.17f, 0.1f);
            cam.Render();
            RenderTexture.active = rt;
            sheet.ReadPixels(new Rect(0, 0, 200, 400), i * 200, 200);
            RenderTexture.active = null;
            Object.DestroyImmediate(go);

            // The source picture, small, underneath
            Texture2D small = Scale(picture, 200, 200);
            sheet.SetPixels(i * 200, 0, 200, 200, small.GetPixels());
        }
        sheet.Apply();
        File.WriteAllBytes(Path.Combine(dir, "preview_armour.png"), sheet.EncodeToPNG());
        bundle.Unload(true);
        Debug.Log("VRArmorPreview: done");
    }

    public static string[] args;

    public static void RenderDefault()
    {
        args = System.Environment.GetEnvironmentVariable("VR_ARMOUR_NAMES").Split(',');
        Render();
    }

    static Texture2D Scale(Texture source, int w, int h)
    {
        RenderTexture t = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(source, t);
        RenderTexture.active = t;
        Texture2D r = new Texture2D(w, h, TextureFormat.RGBA32, false);
        r.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        r.Apply();
        RenderTexture.active = null;
        RenderTexture.ReleaseTemporary(t);
        Color[] p = r.GetPixels();
        for (int i = 0; i < p.Length; i++)
            p[i] = Color.Lerp(new Color(0.25f, 0.3f, 0.35f), p[i], p[i].a);
        r.SetPixels(p);
        return r;
    }
}
