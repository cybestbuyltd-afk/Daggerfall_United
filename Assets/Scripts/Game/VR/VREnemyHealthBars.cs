// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Health bars floating over enemies (monsters, guards, people fighting back) within 40 m that you
//                  can see, with health in numbers above. Health bar mods draw on Daggerfall's flat HUD, which
//                  is not shown in the headset, so VR draws its own in the world. Each bar faces the head's
//                  position and grows with distance so it stays readable. Recent damage drains as a dark red trail.
//

using System.Collections.Generic;
using DaggerfallWorkshop.Game.Entity;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public class VREnemyHealthBars : MonoBehaviour
    {
        const float maxRange = 40f;
        const float aboveHead = 0.18f;
        const float barHeightRatio = 0.12f;         // Bar height as a share of its width
        static readonly Color frameColor = new Color(0.45f, 0.36f, 0.18f, 0.95f);
        static readonly Color trackColor = new Color(0.05f, 0.05f, 0.05f, 0.85f);
        static readonly Color ghostColor = new Color(0.55f, 0.1f, 0.06f, 1f);
        static readonly Color fillHigh = new Color(0.1f, 0.75f, 0.15f, 1f);
        static readonly Color fillMid = new Color(0.9f, 0.74f, 0.1f, 1f);
        static readonly Color fillLow = new Color(0.9f, 0.15f, 0.1f, 1f);
        static readonly Color textColor = new Color(0.95f, 0.9f, 0.7f, 1f);

        class Bar
        {
            public Transform Root;
            public Transform Fill;
            public Transform Ghost;
            public Material FillMaterial;
            public VRHudText Label;
            public DaggerfallEntityBehaviour Owner;
            public float GhostRatio;
        }

        readonly List<Bar> bars = new List<Bar>();
        readonly Dictionary<DaggerfallEntityBehaviour, int> lastHealth = new Dictionary<DaggerfallEntityBehaviour, int>();
        readonly List<DaggerfallEntityBehaviour> goneEnemies = new List<DaggerfallEntityBehaviour>();
        VRCameraRig rig;
        int sightMask;

        void Awake()
        {
            int ignore = 1 << LayerMask.NameToLayer("Player");
            int enemies = LayerMask.NameToLayer("Enemies");
            if (enemies >= 0)
                ignore |= 1 << enemies;
            sightMask = ~ignore;
        }

        void Update()
        {
            if (rig == VRCameraRig.Instance)
                return;
            if (rig)
                rig.PoseApplied -= Place;
            rig = VRCameraRig.Instance;
            if (rig)
                rig.PoseApplied += Place;
        }

        void OnDisable()
        {
            HideFrom(0);
        }

        void OnDestroy()
        {
            if (rig)
                rig.PoseApplied -= Place;
        }

        /// <summary>Runs after each head pose so the bars face where the head is this frame.</summary>
        void Place()
        {
            int used = 0;
            // Reason: HasInstance must come first; IsGamePaused reads GameManager.Instance, which on the startup
            // screen creates an empty GameManager, and then every VR check fails looking for the player
            bool show = VRSession.Config.EnemyHealthBars && !VRClassicMode.Active && GameManager.HasInstance &&
                        !VRUIPanel.IsMenuMode && rig && rig.Camera;
            if (show)
            {
                Vector3 eye = rig.Camera.transform.position;
                foreach (DaggerfallEntityBehaviour enemy in ActiveGameObjectDatabase.GetActiveEnemyBehaviours())
                {
                    LogDamage(enemy);
                    if (!IsValidEnemy(enemy) || (enemy.transform.position - eye).sqrMagnitude > maxRange * maxRange)
                        continue;
                    Vector3 head = HeadPoint(enemy);
                    if (!InSight(eye, enemy.transform.position, head))
                        continue;
                    Layout(GetBar(used++), enemy, head + Vector3.up * aboveHead, eye);
                }
            }
            HideFrom(used);
        }

        /// <summary>Writes each loss of an enemy's health to Player.log, so damage dealt can be checked after play.</summary>
        void LogDamage(DaggerfallEntityBehaviour enemy)
        {
            if (!enemy || enemy.Entity == null)
                return;
            int health = enemy.Entity.CurrentHealth;
            int before;
            if (lastHealth.TryGetValue(enemy, out before) && health < before)
                Debug.LogFormat("DaggerfallVR: {0} lost {1} health ({2}/{3}){4}", enemy.Entity.Name, before - health,
                    Mathf.Max(0, health), enemy.Entity.MaxHealth, health <= 0 ? ", killed" : "");
            lastHealth[enemy] = health;

            // Reason: enemies come and go (despawned, scene changes); forget the ones that no longer exist
            if (lastHealth.Count > 64)
            {
                goneEnemies.Clear();
                foreach (DaggerfallEntityBehaviour known in lastHealth.Keys)
                {
                    if (!known)
                        goneEnemies.Add(known);
                }
                foreach (DaggerfallEntityBehaviour gone in goneEnemies)
                    lastHealth.Remove(gone);
            }
        }

        void HideFrom(int index)
        {
            for (int i = index; i < bars.Count; i++)
            {
                bars[i].Owner = null;
                if (bars[i].Root.gameObject.activeSelf)
                    bars[i].Root.gameObject.SetActive(false);
            }
        }

        Bar GetBar(int index)
        {
            while (bars.Count <= index)
            {
                Bar bar = new Bar { Root = new GameObject("VR Enemy Health Bar").transform };
                bar.Root.SetParent(transform, false);
                Quad("Frame", bar.Root, frameColor, 20, 0.002f).localScale = new Vector3(1.04f, barHeightRatio + 0.04f, 1f);
                Quad("Track", bar.Root, trackColor, 21, 0.0015f).localScale = new Vector3(1f, barHeightRatio, 1f);
                bar.Ghost = Quad("Ghost", bar.Root, ghostColor, 22, 0.001f);
                bar.Fill = Quad("Fill", bar.Root, fillHigh, 23, 0.0005f);
                bar.FillMaterial = bar.Fill.GetComponent<MeshRenderer>().sharedMaterial;
                bar.Label = new VRHudText("Health", bar.Root, 0.16f, VRHudText.Align.Center, 24);
                bar.Label.Transform.localPosition = new Vector3(0f, barHeightRatio * 0.5f + 0.1f, 0f);
                bars.Add(bar);
            }
            return bars[index];
        }

        static Transform Quad(string name, Transform parent, Color color, int queue, float behind)
        {
            Transform quad = VRMaterials.CreateQuad(name, parent, VRMaterials.CreateOverlay(color, null, queue)).transform;
            quad.localPosition = new Vector3(0f, 0f, behind);
            return quad;
        }

        void Layout(Bar bar, DaggerfallEntityBehaviour enemy, Vector3 position, Vector3 eye)
        {
            if (!bar.Root.gameObject.activeSelf)
                bar.Root.gameObject.SetActive(true);
            Vector3 away = position - eye;
            float distance = away.magnitude;
            // Reason: a fixed share of the view, from 0.35 m wide up close to 1.6 m far away
            float width = Mathf.Clamp(distance * 0.05f, 0.35f, 1.6f);
            bar.Root.SetPositionAndRotation(position, Quaternion.LookRotation(away / Mathf.Max(distance, 0.01f), Vector3.up));
            bar.Root.localScale = Vector3.one * width;

            int current = enemy.Entity.CurrentHealth;
            int max = enemy.Entity.MaxHealth;
            float ratio = Mathf.Clamp01(current / (float)max);
            // Reason: bars are reused between enemies; a new owner starts its trail at its own health
            if (bar.Owner != enemy)
            {
                bar.Owner = enemy;
                bar.GhostRatio = ratio;
            }
            bar.GhostRatio = Mathf.Max(ratio, Mathf.MoveTowards(bar.GhostRatio, ratio, Time.unscaledDeltaTime * 0.6f));

            SetPart(bar.Fill, ratio);
            SetPart(bar.Ghost, bar.GhostRatio);
            bar.FillMaterial.color = ratio > 0.55f ? fillHigh : ratio > 0.28f ? fillMid : fillLow;
            bar.Label.Set(current + "/" + max, textColor);
        }

        /// <summary>A part of the bar filled from the left edge to the given share.</summary>
        static void SetPart(Transform part, float ratio)
        {
            bool visible = ratio > 0.001f;
            if (part.gameObject.activeSelf != visible)
                part.gameObject.SetActive(visible);
            part.localScale = new Vector3(ratio, barHeightRatio, 1f);
            part.localPosition = new Vector3((ratio - 1f) * 0.5f, 0f, part.localPosition.z);
        }

        static bool IsValidEnemy(DaggerfallEntityBehaviour enemy)
        {
            if (!enemy || !enemy.isActiveAndEnabled || enemy.Entity == null)
                return false;
            if (enemy.EntityType != EntityTypes.EnemyMonster && enemy.EntityType != EntityTypes.EnemyClass)
                return false;
            return enemy.Entity.Team != MobileTeams.PlayerAlly && enemy.Entity.CurrentHealth > 0 && enemy.Entity.MaxHealth > 0;
        }

        /// <summary>Top of the enemy's idle sprite (the collision capsule is often taller).</summary>
        static Vector3 HeadPoint(DaggerfallEntityBehaviour enemy)
        {
            Vector3 position = enemy.transform.position;
            MobileUnit mobile = enemy.GetComponentInChildren<MobileUnit>();
            if (mobile)
            {
                Vector3 size = mobile.GetSize();
                if (size.y > 0.1f)
                    return position + Vector3.up * (size.y * 0.5f);
            }
            Collider body = enemy.GetComponent<Collider>();
            return body ? new Vector3(position.x, body.bounds.max.y, position.z) : position + Vector3.up;
        }

        /// <summary>Feet, chest or head in view past walls and furniture (enemies never block).</summary>
        bool InSight(Vector3 eye, Vector3 feet, Vector3 head)
        {
            return Reaches(eye, feet) || Reaches(eye, Vector3.Lerp(feet, head, 0.6f)) || Reaches(eye, head - Vector3.up * 0.1f);
        }

        bool Reaches(Vector3 from, Vector3 to)
        {
            Vector3 delta = to - from;
            float distance = delta.magnitude;
            return distance < 0.05f || !Physics.Raycast(from, delta / distance, distance, sightMask, QueryTriggerInteraction.Ignore);
        }
    }
}
