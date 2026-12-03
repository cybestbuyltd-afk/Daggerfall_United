// A replaced face that is only the "somebody messed up" card is not a person. The classic face is used instead.
using UnityEngine;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    public static class TalkPortraitFace
    {
        /// <summary>
        /// True when this picture is the stand-in card (parchment and red letters, no face).
        /// A texture that cannot be read on the CPU is drawn through the graphics card and read back small.
        /// </summary>
        public static bool IsStandIn(Texture2D picture)
        {
            if (picture == null)
                return false;
            Texture2D sample = null;
            RenderTexture rt = null;
            RenderTexture previous = RenderTexture.active;
            try
            {
                rt = RenderTexture.GetTemporary(32, 32, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(picture, rt);
                RenderTexture.active = rt;
                sample = new Texture2D(32, 32, TextureFormat.RGBA32, false);
                sample.ReadPixels(new Rect(0, 0, 32, 32), 0, 0);
                sample.Apply(false, false);
                Color32[] pixels = sample.GetPixels32();
                int cream = 0, red = 0, dark = 0, visible = 0;
                for (int i = 0; i < pixels.Length; i++)
                {
                    Color32 c = pixels[i];
                    if (c.a > 16)
                        visible++;
                    if (c.r > 170 && c.g > 140 && c.b > 90 && c.r + 10 > c.g && c.g > c.b)
                        cream++;
                    else if (c.r > 90 && c.r > c.g + 30 && c.r > c.b + 30 && c.g < 90 && c.b < 90)
                        red++;
                    else if (c.a > 16 && c.r < 25 && c.g < 25 && c.b < 25)
                        dark++;
                }
                // Reason: a missing replacement is a blank or black square. The stand-in card is parchment and red letters.
                // A real face has dark hair and eyes, so it is not almost entirely black.
                if (visible < pixels.Length / 5)
                    return true;
                if (visible > 0 && dark > visible * 9 / 10)
                    return true;
                return cream > pixels.Length / 2 && red > 12 && dark < 8;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("Talk portrait: " + ex.Message);
                return false;
            }
            finally
            {
                RenderTexture.active = previous;
                if (rt != null)
                    RenderTexture.ReleaseTemporary(rt);
                if (sample != null)
                    Object.Destroy(sample);
            }
        }
    }
}
