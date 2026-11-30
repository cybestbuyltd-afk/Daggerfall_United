// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Physical shield blocking: a shield held up in front of you, between your head and the attacker,
//                  stops melee hits and arrows. Daggerfall has no block of its own (shields only add armour), so
//                  this only works in immersive mode where the shield is a real object in your off hand.
//
//                  Weapon parry (optional): a blade held across the attacker's line, in the same zone, turns a
//                  close melee blow aside for most of its damage. It is weaker than a shield and can't stop arrows.
//

using DaggerfallWorkshop.Game.Entity;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public class VRShieldBlock : MonoBehaviour
    {
        const float minForward = 0.12f;     // Shield at least this far in front of the head, towards the attacker
        const float maxForward = 0.9f;
        const float maxSideways = 0.45f;    // Off the line between head and attacker
        const float maxBelowHead = 0.8f;    // Low enough to cover the chest
        const float maxAboveHead = 0.3f;
        const int fatigueCost = 11;         // Same as a weapon swing

        const float parryRange = 3.5f;      // Attackers further away are shooting, which a blade can't stop
        const float parryAcross = 0.7f;     // Blade must lie across the attack, not point along it
        const float parryDamageShare = 0.4f;

        void OnEnable()
        {
            EnemyAttack.FilterDamageToPlayer = FilterDamage;
        }

        void OnDisable()
        {
            if (EnemyAttack.FilterDamageToPlayer == FilterDamage)
                EnemyAttack.FilterDamageToPlayer = null;
        }

        int FilterDamage(DaggerfallEntityBehaviour attacker, int damage)
        {
            if (!attacker)
                return damage;

            bool shield = IsBlocking(attacker.transform.position);
            bool mainParry = false;
            if (!shield && !IsParrying(attacker.transform.position, out mainParry))
                return damage;

            EnemySounds sounds = attacker.GetComponent<EnemySounds>();
            if (sounds)
                sounds.PlayParrySound();
            GameManager.Instance.PlayerEntity.DecreaseFatigue(fatigueCost);

            VRDevices devices = VRDevices.Instance;
            if (devices != null)
                VRBindingInput.Haptic(shield || !mainParry ? devices.OffHand : devices.MainHand, 1f, 0.15f);
            // Reason: a blade deflects rather than stops, so some of a heavy blow still gets through
            return shield ? 0 : Mathf.RoundToInt(damage * parryDamageShare);
        }

        static bool IsBlocking(Vector3 attackerPosition)
        {
            VRWeaponModels models = VRWeaponModels.Instance;
            if (!VRSession.Config.ShieldBlock || VRClassicMode.Active || !models || !models.OffHoldsShield)
                return false;

            Vector3 toAttacker;
            return TryGetAttackLine(attackerPosition, out toAttacker) && InZone(models.OffRoot.position, toAttacker);
        }

        static bool IsParrying(Vector3 attackerPosition, out bool mainHand)
        {
            mainHand = false;
            VRWeaponModels models = VRWeaponModels.Instance;
            VRCameraRig rig = VRCameraRig.Instance;
            if (!VRSession.Config.WeaponParry || VRClassicMode.Active || !models || !rig || !rig.Camera)
                return false;
            if (Vector3.Distance(attackerPosition, rig.Camera.transform.position) > parryRange)
                return false;

            Vector3 toAttacker;
            if (!TryGetAttackLine(attackerPosition, out toAttacker))
                return false;

            bool mainBlade = models.MainVisible && VRHandClash.IsWeapon(models.MainSpec.Model) &&
                             models.MainSpec.Model != VRWeaponMeshes.Model.Bow;
            if (mainBlade && BladeAcross(models.MainRoot, models.MainReach, toAttacker))
            {
                mainHand = true;
                return true;
            }
            return models.OffHoldsWeapon && BladeAcross(models.OffRoot, models.OffReach, toAttacker);
        }

        static bool BladeAcross(Transform blade, float reach, Vector3 toAttacker)
        {
            if (!blade || reach <= 0f)
                return false;
            Vector3 middle = blade.TransformPoint(0f, 0f, reach * 0.5f);
            return Mathf.Abs(Vector3.Dot(blade.forward, toAttacker)) < parryAcross && InZone(middle, toAttacker);
        }

        static bool TryGetAttackLine(Vector3 attackerPosition, out Vector3 toAttacker)
        {
            toAttacker = Vector3.zero;
            VRCameraRig rig = VRCameraRig.Instance;
            if (!rig || !rig.Camera)
                return false;
            toAttacker = Vector3.ProjectOnPlane(attackerPosition - rig.Camera.transform.position, Vector3.up);
            if (toAttacker.sqrMagnitude < 0.0001f)
                return false;
            toAttacker.Normalize();
            return true;
        }

        /// <summary>Point is in front of the head toward the attacker, covering head and chest.</summary>
        static bool InZone(Vector3 point, Vector3 toAttacker)
        {
            Vector3 toPoint = point - VRCameraRig.Instance.Camera.transform.position;
            float forward = Vector3.Dot(toPoint, toAttacker);
            Vector3 flat = Vector3.ProjectOnPlane(toPoint, Vector3.up);
            float sideways = (flat - toAttacker * Vector3.Dot(flat, toAttacker)).magnitude;

            return forward >= minForward && forward <= maxForward && sideways <= maxSideways &&
                   toPoint.y >= -maxBelowHead && toPoint.y <= maxAboveHead;
        }
    }
}
