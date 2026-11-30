using System.IO;
using DaggerfallWorkshop.Game.VR;
using UnityEngine;

// Temporary: renders the VR hand models from several angles so the design can be checked outside the headset.
public static class VRHandPreview
{
    const int cell = 384;

    public static void Render()
    {
        RenderTo(Path.Combine(@"C:\Users\cybes\DAGGERFALL\vr-item-dump", "preview_hands.png"));
    }

    public static void RenderTo(string path)
    {
        GameObject lightGo = new GameObject("light");
        Light light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.1f;
        lightGo.transform.rotation = Quaternion.Euler(35, -40, 0);
        Shader.SetGlobalFloat("_DFVR_Retro", 0f);

        Material skin = new Material(Shader.Find("DaggerfallVR/Weapon"));
        skin.color = new Color(0.9f, 0.68f, 0.55f);
        skin.SetFloat("_Metallic", 0f);
        skin.SetFloat("_Smoothness", 0.3f);
        Material metal = new Material(skin) { color = new Color(0.7f, 0.72f, 0.76f) };
        metal.SetFloat("_Metallic", 0.8f);
        metal.SetFloat("_Smoothness", 0.6f);
        Material wood = new Material(skin) { color = new Color(0.3f, 0.2f, 0.12f) };
        Material brass = new Material(metal) { color = new Color(0.72f, 0.56f, 0.25f) };

        Camera cam = new GameObject("cam").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.22f, 0.26f, 0.3f);
        cam.fieldOfView = 30f;
        cam.nearClipPlane = 0.01f;
        RenderTexture rt = new RenderTexture(cell, cell, 24);
        cam.targetTexture = rt;

        VRWeaponMeshes.Model[] models = { VRWeaponMeshes.Model.OpenHand, VRWeaponMeshes.Model.Fist, VRWeaponMeshes.Model.Dagger, VRWeaponMeshes.Model.Fist };
        bool[] armour = { false, false, false, true };
        Vector3[] views = { new Vector3(1, 0.3f, 0.2f), new Vector3(-1, 0.2f, 0.4f), new Vector3(0.3f, 0.2f, 1f), new Vector3(0.5f, 1f, -0.3f) };
        Texture2D sheet = new Texture2D(cell * views.Length, cell * models.Length, TextureFormat.RGB24, false);

        for (int m = 0; m < models.Length; m++)
        {
            Mesh mesh = VRWeaponMeshes.Build(models[m], false, armour[m]);
            GameObject go = new GameObject("hand");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { metal, wood, brass, armour[m] ? metal : skin };
            Bounds b = mesh.bounds;
            Vector3 centre = models[m] == VRWeaponMeshes.Model.Dagger ? new Vector3(0.02f, -0.02f, 0.03f) : b.center;
            float distance = models[m] == VRWeaponMeshes.Model.Dagger ? 0.75f : 0.5f;
            for (int v = 0; v < views.Length; v++)
            {
                cam.transform.position = centre + views[v].normalized * distance;
                cam.transform.LookAt(centre, Vector3.up);
                cam.Render();
                RenderTexture.active = rt;
                sheet.ReadPixels(new Rect(0, 0, cell, cell), v * cell, (models.Length - 1 - m) * cell);
                RenderTexture.active = null;
            }
            Object.DestroyImmediate(go);
        }
        sheet.Apply();
        File.WriteAllBytes(path, sheet.EncodeToPNG());
        Debug.Log("VRHandPreview: done " + path);
    }
}
