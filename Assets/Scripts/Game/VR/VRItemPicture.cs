// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Daggerfall has no 3D armour or weapon meshes, only the flat inventory pictures.
//                  This draws that picture on the chest and on the held weapon so the equipped item
//                  is the game's own art, not only the stand-in shape and pattern.

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public static class VRItemPicture
    {
        public static void Show(ref GameObject quad, ref Material material, Transform parent, Texture texture,
            Vector3 localPosition, Quaternion localRotation, Vector2 size)
        {
            if (!parent || !texture)
            {
                if (quad)
                    quad.SetActive(false);
                return;
            }

            if (!quad)
            {
                material = VRMaterials.CreateOverlay(Color.white, null, 3);
                quad = VRMaterials.CreateQuad("Game item picture", parent, material);
            }

            if (material.mainTexture != texture)
                material.mainTexture = texture;

            Transform t = quad.transform;
            t.localPosition = localPosition;
            t.localRotation = localRotation;
            t.localScale = new Vector3(Mathf.Max(size.x, 0.02f), Mathf.Max(size.y, 0.02f), 1f);
            if (!quad.activeSelf)
                quad.SetActive(true);
        }
    }
}
