using System.IO;
using DaggerfallWorkshop.Game.VR;
using UnityEngine;

// Temporary: renders the VR torso in each chest look, from the front and from the player's own eyes.
public static class VRBodyPreview
{
    const int cell = 384;

    public static void Render()
    {
        Shader.SetGlobalFloat("_DFVR_Retro", 1f);
        GameObject lightGo = new GameObject("light");
        Light light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        lightGo.transform.rotation = Quaternion.Euler(40, -30, 0);

        Shader shader = Shader.Find("DaggerfallVR/Weapon");
        VRSurface shirt = new VRSurface(new Color(0.52f, 0.12f, 0.1f), 0f, 0.15f, VRArmorKind.Cloth);
        VRSurface[] chests =
        {
            shirt,
            new VRSurface(new Color(0.55f, 0.55f, 0.57f), 0.7f, 0.45f, VRArmorKind.Chain),
            new VRSurface(new Color(0.68f, 0.7f, 0.74f), 0.7f, 0.6f, VRArmorKind.Plate),
            new VRSurface(new Color(0.36f, 0.23f, 0.13f), 0f, 0.35f, VRArmorKind.Leather),
        };
        Mesh tunic = VRBodyMeshes.Build(VRBodyMeshes.Part.Torso);
        Mesh cuirass = VRBodyMeshes.Build(VRBodyMeshes.Part.Cuirass);

        Camera cam = new GameObject("cam").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.22f, 0.26f, 0.3f);
        cam.nearClipPlane = 0.02f;
        RenderTexture rt = new RenderTexture(cell, cell, 24);
        cam.targetTexture = rt;
        Texture2D sheet = new Texture2D(cell * chests.Length, cell * 2, TextureFormat.RGB24, false);

        for (int c = 0; c < chests.Length; c++)
        {
            Material[] materials = new Material[4];
            for (int i = 0; i < 4; i++)
                materials[i] = new Material(shader);
            chests[c].ApplyTo(materials[0]);
            new VRSurface(new Color(0.22f, 0.14f, 0.08f), 0f, 0.3f, VRArmorKind.Leather).ApplyTo(materials[1]);
            materials[2].color = new Color(0.72f, 0.56f, 0.25f);
            shirt.ApplyTo(materials[3]);

            GameObject go = new GameObject("torso");
            go.AddComponent<MeshFilter>().sharedMesh = c == 0 ? tunic : cuirass;
            go.AddComponent<MeshRenderer>().sharedMaterials = materials;
            // Torso space: +Y chest, +Z spine; stand it upright facing the camera (world -Z)
            go.transform.rotation = Quaternion.LookRotation(Vector3.up, Vector3.back);

            for (int v = 0; v < 2; v++)
            {
                if (v == 0)
                {
                    cam.fieldOfView = 40f;
                    cam.transform.position = new Vector3(0.25f, 0.4f, -1.3f);
                    cam.transform.LookAt(new Vector3(0, 0.3f, 0));
                }
                else
                {
                    // Eyes a little above the neck, looking down at the chest as a player does
                    cam.fieldOfView = 90f;
                    cam.transform.position = new Vector3(0, VRBodyMeshes.TorsoLength + 0.17f, -0.06f);
                    cam.transform.LookAt(new Vector3(0, 0.15f, -0.45f));
                }
                cam.Render();
                RenderTexture.active = rt;
                sheet.ReadPixels(new Rect(0, 0, cell, cell), c * cell, (1 - v) * cell);
                RenderTexture.active = null;
            }
            Object.DestroyImmediate(go);
        }
        sheet.Apply();
        File.WriteAllBytes(@"C:\Users\cybes\DAGGERFALL\vr-item-dump\preview_body.png", sheet.EncodeToPNG());
        Debug.Log("VRBodyPreview: done");
    }
}
