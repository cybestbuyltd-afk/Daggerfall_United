// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Makes melee hits follow the weapon in the hand instead of the centre of the view.
//                  During a swing the blade is swept each frame; an enemy it passes through is the one struck
//                  when Daggerfall's attack reaches its hit frame. With no enemy touched the strike tests along
//                  the blade itself, so swinging at empty air misses even with an enemy in front of the eyes.
//                  The game's own rolls (skill, armour, parry chance) still decide whether the hit lands.
//
//                  Swing strength: damage scales from 50% for a gentle swing to 100% for a hard one, and arrow
//                  damage with how far the string was drawn (physical bow). Off by setting, or in classic mode.
//

using DaggerfallWorkshop.Game.Entity;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-100)]
    public class VRBladeHits : MonoBehaviour
    {
        const float swingWindow = 0.8f;             // How long after the swing starts its hit frame can come
        const float bladeRadius = 0.08f;
        const float hitMargin = 0.5f;               // Reach past the enemy's centre, so the sphere cast reaches it
        const float minScale = 0.5f;

        static VRBladeHits instance;

        readonly Collider[] overlaps = new Collider[16];
        System.Func<bool, PlayerAimOverride.MeleeAim?> meleeProvider;
        System.Func<bool, float> damageProvider;
        int enemyMask;
        float swingStart = -10f;
        bool swingOffHand;
        float peakSpeed;
        DaggerfallEntityBehaviour struck;
        Vector3 lastTip;
        bool hasLastTip;

        /// <summary>Called when a physical swing starts an attack, so the blade's path is recorded for that attack.</summary>
        public static void NotifySwing(bool offHand, float speed)
        {
            if (!instance)
                return;
            instance.swingStart = Time.time;
            instance.swingOffHand = offHand;
            instance.peakSpeed = speed;
            instance.struck = null;
            instance.hasLastTip = false;
        }

        void Awake()
        {
            instance = this;
            // Reason: the engine's own melee mask is everything except the player
            enemyMask = ~(1 << LayerMask.NameToLayer("Player"));
        }

        void OnEnable()
        {
            meleeProvider = GetMeleeAim;
            damageProvider = GetDamageScale;
            PlayerAimOverride.MeleeRay = meleeProvider;
            PlayerAimOverride.DamageScale = damageProvider;
        }

        void OnDisable()
        {
            if (PlayerAimOverride.MeleeRay == meleeProvider)
                PlayerAimOverride.MeleeRay = null;
            if (PlayerAimOverride.DamageScale == damageProvider)
                PlayerAimOverride.DamageScale = null;
        }

        void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }

        void Update()
        {
            if (!InSwing())
                return;

            VRDevices devices = VRDevices.Instance;
            VRHand hand = swingOffHand ? devices.OffHand : devices.MainHand;
            if (hand.Valid)
                peakSpeed = Mathf.Max(peakSpeed, hand.Velocity.magnitude);

            Vector3 hilt, tip;
            if (struck || !TryGetBlade(swingOffHand, out hilt, out tip))
                return;

            // The blade itself, then the path its tip travelled since last frame (fast swings skip past thin enemies)
            struck = FindEnemy(hilt, tip);
            if (!struck && hasLastTip)
                struck = FindEnemy(lastTip, tip);
            lastTip = tip;
            hasLastTip = true;
        }

        bool InSwing()
        {
            return Time.time - swingStart < swingWindow && VRDevices.Instance != null;
        }

        static bool Active()
        {
            return VRSession.Config.BladeHits && !VRClassicMode.Active && VRWeaponModels.Instance;
        }

        static bool TryGetBlade(bool offHand, out Vector3 hilt, out Vector3 tip)
        {
            hilt = tip = Vector3.zero;
            VRWeaponModels models = VRWeaponModels.Instance;
            if (!models)
                return false;
            Transform root = offHand ? models.OffRoot : models.MainRoot;
            bool visible = offHand ? models.OffVisible : models.MainVisible;
            if (!root || !visible)
                return false;

            float reach = Mathf.Max(offHand ? models.OffReach : models.MainReach, 0.1f);
            hilt = root.position;
            tip = root.TransformPoint(0f, 0f, reach);
            return true;
        }

        DaggerfallEntityBehaviour FindEnemy(Vector3 a, Vector3 b)
        {
            // Reason: townspeople walking the streets only have a trigger collider; the entity check below skips other triggers
            int count = Physics.OverlapCapsuleNonAlloc(a, b, bladeRadius, overlaps, enemyMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                DaggerfallEntityBehaviour entity = overlaps[i].GetComponentInParent<DaggerfallEntityBehaviour>();
                if (entity && entity.Entity != null && entity.EntityType != EntityTypes.Player && entity.Entity.CurrentHealth > 0)
                    return entity;
            }
            return null;
        }

        PlayerAimOverride.MeleeAim? GetMeleeAim(bool offHand)
        {
            if (!Active() || !InSwing() || offHand != swingOffHand)
                return null;
            Transform head = Camera.main ? Camera.main.transform : null;
            if (!head)
                return null;

            Vector3 eye = head.position;
            if (struck && struck.gameObject.activeInHierarchy)
            {
                Collider body = struck.GetComponent<Collider>();
                Vector3 target = body ? body.bounds.center : struck.transform.position;
                return Aim(eye, target, hitMargin);
            }

            Vector3 hilt, tip;
            if (!TryGetBlade(offHand, out hilt, out tip))
                return null;
            // Reason: the engine sphere-casts 0.25 m wide, so stopping short of the tip keeps a near miss a miss
            return Aim(eye, tip, 0f);
        }

        static PlayerAimOverride.MeleeAim? Aim(Vector3 from, Vector3 to, float margin)
        {
            Vector3 dir = to - from;
            float distance = dir.magnitude;
            if (distance < 0.01f)
                dir = Camera.main.transform.forward;
            return new PlayerAimOverride.MeleeAim
            {
                Ray = new Ray(from, dir.normalized),
                Reach = distance + margin,
            };
        }

        float GetDamageScale(bool arrowHit)
        {
            VRConfig config = VRSession.Config;
            if (!config.SwingStrength || VRClassicMode.Active)
                return 1f;

            float strength;
            if (arrowHit)
            {
                if (!VRBowPull.Active)
                    return 1f;
                strength = VRBowPull.LastShotStrength;
            }
            else
            {
                if (!InSwing())
                    return 1f;
                float threshold = config.SwingSpeedThreshold;
                strength = Mathf.Clamp01((peakSpeed - threshold) / threshold);
            }
            return Mathf.Lerp(minScale, 1f, strength);
        }
    }
}
