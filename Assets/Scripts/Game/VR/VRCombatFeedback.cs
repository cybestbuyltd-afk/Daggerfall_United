// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Controller feedback for melee: a strong pulse when a swing lands on an enemy, felt in both
//                  hands while a two-handed weapon is held with both. Spell casts pulse from VRSpellHand.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public class VRCombatFeedback : MonoBehaviour
    {
        WeaponManager subscribed;

        void Update()
        {
            WeaponManager weapons = GameManager.HasInstance ? GameManager.Instance.WeaponManager : null;
            if (weapons == subscribed)
                return;
            Unsubscribe();
            subscribed = weapons;
            if (subscribed)
                subscribed.OnMeleeStrike += OnMeleeStrike;
        }

        void OnDisable()
        {
            Unsubscribe();
        }

        void Unsubscribe()
        {
            if (subscribed)
                subscribed.OnMeleeStrike -= OnMeleeStrike;
            subscribed = null;
        }

        void OnMeleeStrike(bool hitEnemy)
        {
            VRDevices devices = VRDevices.Instance;
            if (!hitEnemy || devices == null)
                return;
            bool offHandSwing = subscribed && subscribed.AttackingWithOffHand;
            VRBindingInput.Haptic(offHandSwing ? devices.OffHand : devices.MainHand, 0.9f, 0.12f);
            VRWeaponModels models = VRWeaponModels.Instance;
            if (models && models.TwoHandedGripEngaged)
                VRBindingInput.Haptic(devices.OffHand, 0.7f, 0.1f);
        }
    }
}
