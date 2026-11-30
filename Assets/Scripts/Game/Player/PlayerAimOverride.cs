// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity
// Original Author: Gavin Clayton (interkarma@dfworkshop.net)
// Contributors:
//
// Notes:
//

using System;
using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Lets an external system (e.g. VR motion controllers) replace the camera-centre ray
    /// used by the player for activating objects and aiming spells.
    /// When a provider is null or returns null, the normal camera ray is used.
    /// </summary>
    public static class PlayerAimOverride
    {
        /// <summary>Where a melee strike lands: the ray to test and how far along it the weapon reaches.</summary>
        public struct MeleeAim
        {
            public Ray Ray;
            public float Reach;
        }

        /// <summary>Ray used to activate objects in the world.</summary>
        public static Func<Ray?> ActivationRay;

        /// <summary>Ray used to aim player missiles: spells, touch spells and arrows.</summary>
        public static Func<Ray?> SpellRay;

        /// <summary>
        /// Melee hit test for the player's weapon (argument: true when striking with the off-hand weapon).
        /// Null falls back to the camera ray and the weapon's own reach.
        /// </summary>
        public static Func<bool, MeleeAim?> MeleeRay;

        /// <summary>
        /// Multiplier for damage the player deals (argument: true for an arrow hit), e.g. swing or draw strength.
        /// </summary>
        public static Func<bool, float> DamageScale;

        public static bool TryGetActivationRay(out Ray ray)
        {
            return TryGet(ActivationRay, out ray);
        }

        public static bool TryGetSpellRay(out Ray ray)
        {
            return TryGet(SpellRay, out ray);
        }

        public static bool TryGetMeleeAim(bool offHand, out MeleeAim aim)
        {
            aim = default(MeleeAim);
            MeleeAim? result = MeleeRay != null ? MeleeRay(offHand) : null;
            if (!result.HasValue)
                return false;

            aim = result.Value;
            return true;
        }

        /// <summary>Applies DamageScale to a hit; a hit that did damage always keeps at least 1 point.</summary>
        public static int ScaleDamage(int damage, bool arrowHit)
        {
            if (damage <= 0 || DamageScale == null)
                return damage;
            return Mathf.Max(1, Mathf.RoundToInt(damage * DamageScale(arrowHit)));
        }

        static bool TryGet(Func<Ray?> provider, out Ray ray)
        {
            ray = default(Ray);
            Ray? result = provider != null ? provider() : null;
            if (!result.HasValue)
                return false;

            ray = result.Value;
            return true;
        }
    }
}
