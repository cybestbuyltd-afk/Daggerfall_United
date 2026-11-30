// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Contact between the two hands' items: a blade stops against the other blade or the shield instead
//                  of passing through it, and clangs when they meet at speed. Only the weapon-hand model moves, the
//                  same way weapons stop at walls (VRWeaponCollision); the controllers and the game are unchanged.
//                  Blades are capsules along their length; the shield is its mesh's box, pushed out along its face.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public class VRHandClash
    {
        const float bladeRadius = 0.02f;
        const float maxPush = 0.6f;                 // Hands this far through each other: let go rather than drag the model away
        const float clangSpeed = 0.5f;              // Relative hand speed (m/s) for an audible hit
        const float soundInterval = 0.12f;
        const int parryClips = 9;

        // Reason: whether a blade has passed through is decided by which side of the other item it is on, not by how
        // close it is. A fast swing moves several centimetres per frame and jumps straight past a thin blade or shield;
        // the side only changes legitimately when the blade goes around a tip or edge.
        bool hasSide;
        Vector3 bladeSide;                          // World direction from the off blade's line to the main blade's line
        float shieldSide;                           // Side of the shield face (+1 / -1 along its thinnest axis)
        bool touching;
        float nextSound;

        static AudioClip[] clips;
        static AudioSource source;

        /// <summary>Models that are blades or hafts, as opposed to hands, shields and bows.</summary>
        public static bool IsWeapon(VRWeaponMeshes.Model model)
        {
            switch (model)
            {
                case VRWeaponMeshes.Model.None:
                case VRWeaponMeshes.Model.OpenHand:
                case VRWeaponMeshes.Model.Fist:
                case VRWeaponMeshes.Model.Shield:
                case VRWeaponMeshes.Model.Bow:
                    return false;
                default:
                    return true;
            }
        }

        /// <summary>
        /// Pushes the main weapon out of the off-hand item. Reach and rearReach are how far each item extends
        /// along its model's +Z and -Z; offMesh gives the shield's size.
        /// </summary>
        public void Resolve(Transform main, float mainReach, float mainRear, Transform off, VRWeaponMeshes.Model offModel,
                            Mesh offMesh, float offReach, float offRear, VRDevices devices)
        {
            bool shield = offModel == VRWeaponMeshes.Model.Shield;
            if (!VRSession.Config.WeaponCollision || mainReach < 0.05f || (!shield && !IsWeapon(offModel)) || (shield && !offMesh))
            {
                touching = hasSide = false;
                return;
            }
            PrepareSounds();

            Vector3 a = main.position - main.forward * mainRear;
            Vector3 b = main.position + main.forward * mainReach;
            Vector3 push, contact;
            bool hit = shield
                ? ClashShield(a, b, main.position, off, offMesh.bounds, out push, out contact)
                : ClashBlades(a, b, off.position - off.forward * offRear, off.position + off.forward * offReach, out push, out contact);

            if (hit)
                main.position += push;
            if (hit && !touching && devices != null)
                Impact(contact, devices, shield);
            touching = hit;
        }

        bool ClashBlades(Vector3 a1, Vector3 b1, Vector3 a2, Vector3 b2, out Vector3 push, out Vector3 contact)
        {
            const float minDistance = bladeRadius * 2f;
            push = Vector3.zero;
            contact = a2;
            Vector3 d1 = b1 - a1, d2 = b2 - a2;
            Vector3 normal = Vector3.Cross(d1, d2);
            float lineS = 0f, lineT = 0f;
            bool crossing = normal.sqrMagnitude > 1e-8f && LineParameters(a1, d1, a2, d2, out lineS, out lineT) &&
                            lineS >= 0f && lineS <= 1f && lineT >= 0f && lineT <= 1f;

            if (crossing)
            {
                // The blades overlap as seen along their common normal: keep the main blade on its side of the other
                normal.Normalize();
                if (!hasSide)
                    bladeSide = Vector3.Dot(a1 - a2, normal) >= 0f ? normal : -normal;
                if (Vector3.Dot(normal, bladeSide) < 0f)
                    normal = -normal;
                bladeSide = normal;
                hasSide = true;

                float separation = Vector3.Dot(a1 - a2, normal);
                contact = a2 + d2 * lineT;
                if (separation >= minDistance)
                    return false;
                push = normal * (minDistance - separation);
                return Accept(push);
            }

            // Past a tip or end: ordinary contact between the nearest points, and the blade may change sides here
            float s, t;
            ClosestPoints(a1, b1, a2, b2, out s, out t);
            Vector3 d = Vector3.Lerp(a1, b1, s) - Vector3.Lerp(a2, b2, t);
            float distance = d.magnitude;
            contact = Vector3.Lerp(a2, b2, t);
            if (distance > 0.0001f)
            {
                bladeSide = d / distance;
                hasSide = true;
            }
            if (distance >= minDistance || distance <= 0.0001f)
                return false;
            push = d / distance * (minDistance - distance);
            return Accept(push);
        }

        bool ClashShield(Vector3 a, Vector3 b, Vector3 grip, Transform shield, Bounds bounds, out Vector3 push, out Vector3 contact)
        {
            push = contact = Vector3.zero;
            Vector3 la = shield.InverseTransformPoint(a) - bounds.center;
            Vector3 lb = shield.InverseTransformPoint(b) - bounds.center;
            Vector3 extents = bounds.extents + Vector3.one * bladeRadius;

            // The thinnest side of the shield's box is its face normal
            int axis = 0;
            if (bounds.extents.y < bounds.extents[axis]) axis = 1;
            if (bounds.extents.z < bounds.extents[axis]) axis = 2;

            // Overlap with the face as seen straight on; depth is checked separately so a blade that jumped
            // right through the shield between two frames is still caught
            Vector3 faceExtents = extents;
            faceExtents[axis] = float.MaxValue;
            float t0, t1;
            if (!ClipToBox(la, lb, faceExtents, out t0, out t1))
            {
                shieldSide = (la[axis] + lb[axis]) >= 0f ? 1f : -1f;
                hasSide = true;
                return false;
            }
            if (!hasSide)
            {
                shieldSide = (shield.InverseTransformPoint(grip) - bounds.center)[axis] >= 0f ? 1f : -1f;
                hasSide = true;
            }

            // Move the blade until the part over the face is back on its own side
            float c0 = Mathf.Lerp(la[axis], lb[axis], t0);
            float c1 = Mathf.Lerp(la[axis], lb[axis], t1);
            float needed = extents[axis] - Mathf.Min(shieldSide * c0, shieldSide * c1);
            if (needed <= 0f)
                return false;

            Vector3 localAxis = Vector3.zero;
            localAxis[axis] = shieldSide;
            push = shield.TransformDirection(localAxis) * needed;
            Vector3 inside = Vector3.Lerp(la, lb, (t0 + t1) * 0.5f);
            inside[axis] = shieldSide * bounds.extents[axis];
            contact = shield.TransformPoint(bounds.center + inside);
            return Accept(push);
        }

        bool Accept(Vector3 push)
        {
            if (push.sqrMagnitude <= maxPush * maxPush)
                return true;
            hasSide = false;
            return false;
        }

        void Impact(Vector3 contact, VRDevices devices, bool shield)
        {
            float speed = (devices.MainHand.Velocity - devices.OffHand.Velocity).magnitude;
            float strength = Mathf.Clamp01(speed / 3f);
            VRBindingInput.Haptic(devices.MainHand, Mathf.Max(0.25f, strength), 0.06f);
            VRBindingInput.Haptic(devices.OffHand, Mathf.Max(0.25f, strength), 0.06f);

            if (speed < clangSpeed || Time.unscaledTime < nextSound || !source || clips == null)
                return;
            AudioClip clip = clips[shield ? Random.Range(0, 4) : Random.Range(0, parryClips)];
            if (!clip)
                return;
            nextSound = Time.unscaledTime + soundInterval;
            source.transform.position = contact;
            source.PlayOneShot(clip, Mathf.Lerp(0.4f, 1f, strength) * DaggerfallUnity.Settings.SoundVolume);
        }

        /// <summary>
        /// Loads the parry sounds once, with their silent lead-in cut, and a ready 3D audio source,
        /// so the first clash plays the instant the items touch.
        /// </summary>
        static void PrepareSounds()
        {
            if (clips != null || !DaggerfallUI.HasInstance)
                return;
            clips = new AudioClip[parryClips];
            for (int i = 0; i < parryClips; i++)
                clips[i] = TrimLeadIn(DaggerfallUI.Instance.GetAudioClip((SoundClips)((int)SoundClips.Parry1 + i)));

            GameObject holder = new GameObject("VR Clash Sound");
            Object.DontDestroyOnLoad(holder);
            source = holder.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.minDistance = 0.5f;
            source.maxDistance = 15f;
        }

        static AudioClip TrimLeadIn(AudioClip clip)
        {
            const float threshold = 0.03f;
            if (!clip || clip.loadType != AudioClipLoadType.DecompressOnLoad || clip.channels != 1)
                return clip;
            float[] data = new float[clip.samples];
            if (!clip.GetData(data, 0))
                return clip;
            int start = 0;
            while (start < data.Length && Mathf.Abs(data[start]) < threshold)
                start++;
            if (start == 0 || start >= data.Length - 1)
                return clip;
            float[] trimmed = new float[data.Length - start];
            System.Array.Copy(data, start, trimmed, 0, trimmed.Length);
            AudioClip result = AudioClip.Create(clip.name + " (VR)", trimmed.Length, 1, clip.frequency, false);
            result.SetData(trimmed, 0);
            return result;
        }

        /// <summary>Parameters along d1 and d2 of the closest points between two infinite lines.</summary>
        static bool LineParameters(Vector3 a1, Vector3 d1, Vector3 a2, Vector3 d2, out float s, out float t)
        {
            Vector3 r = a1 - a2;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), bb = Vector3.Dot(d1, d2);
            float c = Vector3.Dot(d1, r), f = Vector3.Dot(d2, r);
            float denom = a * e - bb * bb;
            s = t = 0f;
            if (denom < 1e-10f)
                return false;
            s = (bb * f - c * e) / denom;
            t = (a * f - bb * c) / denom;
            return true;
        }

        /// <summary>Parameters (0-1) of the closest points between segments a1-b1 and a2-b2.</summary>
        static void ClosestPoints(Vector3 a1, Vector3 b1, Vector3 a2, Vector3 b2, out float s, out float t)
        {
            Vector3 d1 = b1 - a1, d2 = b2 - a2, r = a1 - a2;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
            float c = Vector3.Dot(d1, r), bb = Vector3.Dot(d1, d2);
            float denom = a * e - bb * bb;
            s = denom > 1e-8f ? Mathf.Clamp01((bb * f - c * e) / denom) : 0f;
            t = e > 1e-8f ? (bb * s + f) / e : 0f;
            if (t < 0f)
            {
                t = 0f;
                s = a > 1e-8f ? Mathf.Clamp01(-c / a) : 0f;
            }
            else if (t > 1f)
            {
                t = 1f;
                s = a > 1e-8f ? Mathf.Clamp01((bb - c) / a) : 0f;
            }
        }

        /// <summary>Part (t0..t1) of segment a-b inside the box of half-size extents around the origin.</summary>
        static bool ClipToBox(Vector3 a, Vector3 b, Vector3 extents, out float t0, out float t1)
        {
            t0 = 0f;
            t1 = 1f;
            Vector3 d = b - a;
            for (int i = 0; i < 3; i++)
            {
                if (Mathf.Abs(d[i]) < 1e-6f)
                {
                    if (a[i] < -extents[i] || a[i] > extents[i])
                        return false;
                    continue;
                }
                float u0 = (-extents[i] - a[i]) / d[i];
                float u1 = (extents[i] - a[i]) / d[i];
                if (u0 > u1)
                {
                    float swap = u0;
                    u0 = u1;
                    u1 = swap;
                }
                t0 = Mathf.Max(t0, u0);
                t1 = Mathf.Min(t1, u1);
                if (t0 > t1)
                    return false;
            }
            return true;
        }
    }
}
