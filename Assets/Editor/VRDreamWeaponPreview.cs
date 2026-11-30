using System.IO;
using DaggerfallWorkshop.Game.VR;
using UnityEngine;

// Temporary: renders VRPixelWeapon slabs built from DREAM's HD paper-doll pictures.
public static class VRDreamWeaponPreview
{
    struct Case { public string Name; public float Length; public float Grip; public bool Guard; }

    public static void Render()
    {
        string pack = @"C:\Users\cybes\DAGGERFALL\A) DREAM 2026 - Windows-5-2-0-1766608321\Mods\dream - paperdoll.dfmod";
        string dir = @"C:\Users\cybes\DAGGERFALL\vr-item-dump";
        Case[] cases =
        {
            new Case { Name = "234_5-0_steel", Length = 0.383f, Grip = 0.18f, Guard = true },
            new Case { Name = "234_2-0_steel", Length = 0.93f, Grip = 0.11f, Guard = true },
            new Case { Name = "234_12-0_elven", Length = 1.0f, Grip = 0.11f, Guard = true },
            new Case { Name = "234_19-0_ebony", Length = 0.7f, Grip = 0.11f, Guard = true },
            new Case { Name = "234_0-0_daedric", Length = 1.12f, Grip = 0.25f, Guard = false },
            new Case { Name = "234_24-0_dwarven", Length = 1.12f, Grip = 0.25f, Guard = false },
            new Case { Name = "234_14-0_iron", Length = 0.83f, Grip = 0.19f, Guard = false },
            new Case { Name = "234_21-0", Length = 1.98f, Grip = 0.4f, Guard = false },
            new Case { Name = "234_17-0_mithril", Length = 1.0f, Grip = 0.11f, Guard = true },
            new Case { Name = "245_34-0" },
            new Case { Name = "245_35-0" },
        };

        AssetBundle bundle = AssetBundle.LoadFromFile(pack);
        GameObject lightGo = new GameObject("light");
        Light light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.2f;
        lightGo.transform.rotation = Quaternion.Euler(30, -60, 0);

        Camera cam = new GameObject("cam").AddComponent<Camera>();
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.25f, 0.3f, 0.35f);
        RenderTexture rt = new RenderTexture(256, 512, 24);
        rt.antiAliasing = 4;
        cam.targetTexture = rt;

        int cols = cases.Length, rows = 2;
        Texture2D sheet = new Texture2D(256 * cols, 512 * rows, TextureFormat.RGB24, false);
        for (int i = 0; i < cases.Length; i++)
        {
            string asset = "assets/game/mods/paperdoll/" + cases[i].Name + ".png";
            Texture2D src = bundle.LoadAsset<Texture2D>(asset);
            if (!src)
            {
                Debug.Log("VRDreamPreview: missing " + asset);
                continue;
            }
            Color32[] pixels;
            int w, h;
            VRPixelWeapon.ReadPixels(src, out pixels, out w, out h);
            bool filled = false;
            Mesh mesh = cases[i].Name.StartsWith("245")
                ? VRPixelWeapon.GetShield(src, new Bounds(new Vector3(0.097f, 0, 0), new Vector3(0.08f, 0.6f, 0.6f)))
                : VRPixelWeapon.Build(pixels, w, h, cases[i].Length, cases[i].Grip, cases[i].Guard, cases[i].Name, out filled);
            Texture shown = filled ? VRPixelWeapon.MakePicture(pixels, w, h, src) : (Texture)src;
            if (!mesh)
            {
                Debug.Log("VRDreamPreview: no mesh " + cases[i].Name);
                continue;
            }
            Material material = new Material(Shader.Find("DaggerfallVR/Weapon"));
            material.color = Color.white;
            material.SetFloat("_Metallic", 0.25f);
            material.SetFloat("_Smoothness", 0.4f);
            material.SetTexture("_PictureTex", shown);
            material.SetFloat("_UsePicture", 1f);

            GameObject go = new GameObject("w");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.transform.localScale = new Vector3(0.05f, 0.05f, 0.09f);
            Material red = new Material(Shader.Find("DaggerfallVR/Weapon"));
            red.color = new Color(0.9f, 0.1f, 0.1f);
            marker.GetComponent<MeshRenderer>().sharedMaterial = red;
            marker.SetActive(false);
            Bounds b = mesh.bounds;
            Debug.LogFormat("VRDreamPreview: {0} picture {1}x{2} verts {3} bounds {4}", cases[i].Name, w, h, mesh.vertexCount, b.size.ToString("F3"));

            for (int view = 0; view < rows; view++)
            {
                Vector3 centre = b.center;
                cam.orthographicSize = Mathf.Max(b.size.z, b.size.y * 2f) * 0.55f;
                Vector3 from = view == 0 ? Vector3.right : new Vector3(0.6f, 0.5f, -0.3f).normalized;
                cam.transform.position = centre + from * 3f;
                cam.transform.rotation = Quaternion.LookRotation(-from, Vector3.forward);
                cam.Render();
                RenderTexture.active = rt;
                sheet.ReadPixels(new Rect(0, 0, 256, 512), i * 256, (rows - 1 - view) * 512);
                RenderTexture.active = null;
            }
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(marker);
        }
        sheet.Apply();
        File.WriteAllBytes(Path.Combine(dir, "preview_dream_weapons.png"), sheet.EncodeToPNG());
        bundle.Unload(true);
        Debug.Log("VRDreamPreview: done");
    }
}
