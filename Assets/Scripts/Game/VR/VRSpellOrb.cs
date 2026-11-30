// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           The glowing orb of one readied spell above a palm: a soft element-coloured glow with a bright
//                  core, sparks that move like the element (flames rise, frost drifts, poison drips, lightning
//                  crackles) and an optional point light. Flares and fades when the spell is released.
//

using DaggerfallWorkshop.Game.MagicAndEffects;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public class VRSpellOrb
    {
        const float orbSize = 0.06f;
        const float flareDuration = 0.35f;

        readonly Transform root;
        readonly Transform orb;
        readonly Transform core;
        readonly Material orbMaterial;
        readonly Material coreMaterial;
        readonly ParticleSystem sparks;
        readonly Light glowLight;
        ElementTypes element = ElementTypes.None;
        float flareStart = -10f;
        bool holding;

        public VRSpellOrb(string name, Transform parent)
        {
            root = new GameObject(name).transform;
            root.SetParent(parent, false);

            orbMaterial = VRMaterials.CreateGlow(Color.white);
            coreMaterial = VRMaterials.CreateGlow(Color.white);
            orb = VRMaterials.CreateQuad(name + " Glow", root, orbMaterial).transform;
            core = VRMaterials.CreateQuad(name + " Core", root, coreMaterial).transform;

            GameObject sparkObject = new GameObject(name + " Sparks");
            sparkObject.transform.SetParent(root, false);
            sparks = sparkObject.AddComponent<ParticleSystem>();
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule mainModule = sparks.main;
            mainModule.loop = true;
            mainModule.playOnAwake = false;
            mainModule.simulationSpace = ParticleSystemSimulationSpace.World;
            mainModule.maxParticles = 120;
            ParticleSystem.ShapeModule shape = sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = orbSize * 0.3f;
            ParticleSystem.ColorOverLifetimeModule fade = sparks.colorOverLifetime;
            fade.enabled = true;
            Gradient gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                             new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            ParticleSystemRenderer sparkRenderer = sparkObject.GetComponent<ParticleSystemRenderer>();
            sparkRenderer.sharedMaterial = VRMaterials.CreateGlow(Color.white);
            sparkRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sparkRenderer.receiveShadows = false;

            GameObject lightObject = new GameObject(name + " Light");
            lightObject.transform.SetParent(root, false);
            glowLight = lightObject.AddComponent<Light>();
            glowLight.type = LightType.Point;
            glowLight.range = 2.5f;
            glowLight.shadows = LightShadows.None;

            root.gameObject.SetActive(false);
        }

        public bool Visible { get { return root.gameObject.activeSelf; } }

        /// <summary>Shows the orb while a spell is held, or while its release flare is still fading.</summary>
        public void SetState(bool show, bool holdingSpell, ElementTypes spellElement, bool light)
        {
            show = show && (holdingSpell || Flaring);
            if (root.gameObject.activeSelf != show)
            {
                root.gameObject.SetActive(show);
                if (show)
                    sparks.Play();
            }
            holding = holdingSpell;
            if (!show)
                return;

            if (holdingSpell)
                SetElement(spellElement);
            glowLight.enabled = light;
            if (!holdingSpell && sparks.isEmitting)
                sparks.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            else if (holdingSpell && !sparks.isEmitting)
                sparks.Play();
        }

        bool Flaring { get { return Time.time - flareStart < flareDuration; } }

        /// <summary>Spell released from this hand: burst of sparks and a swelling, fading glow.</summary>
        public void Flare(ElementTypes spellElement)
        {
            SetElement(spellElement);
            flareStart = Time.time;
            if (root.gameObject.activeSelf)
                sparks.Emit(30);
        }

        public void Place(Vector3 centre, Quaternion facing)
        {
            if (!root.gameObject.activeSelf)
                return;
            root.position = centre;

            // Orb grows in when readied, swells and fades on release, and flickers gently while held
            float flare = Mathf.Clamp01((Time.time - flareStart) / flareDuration);
            bool flaring = flare < 1f && !holding;
            float flicker = 1f + 0.08f * Mathf.Sin(Time.time * 17f) + 0.05f * Mathf.Sin(Time.time * 29f);
            float size = orbSize * flicker * (flaring ? 1f + flare * 1.5f : 1f);
            float alpha = flaring ? 1f - flare : 1f;

            orb.SetPositionAndRotation(centre, facing);
            core.SetPositionAndRotation(centre, facing);
            orb.localScale = Vector3.one * size;
            core.localScale = Vector3.one * size * 0.4f;

            Color colour = VRWeaponStyle.ElementColour(element);
            orbMaterial.color = new Color(colour.r, colour.g, colour.b, 0.85f * alpha);
            coreMaterial.color = new Color(1f, 1f, 1f, 0.9f * alpha);
            glowLight.color = colour;
            glowLight.intensity = 1.1f * flicker * alpha + (flaring ? 1.5f * (1f - flare) : 0f);
        }

        public void Hide()
        {
            if (root.gameObject.activeSelf)
                root.gameObject.SetActive(false);
        }

        void SetElement(ElementTypes newElement)
        {
            if (newElement == element)
                return;
            element = newElement;

            Color colour = VRWeaponStyle.ElementColour(element);
            ParticleSystem.MainModule mainModule = sparks.main;
            mainModule.startColor = colour;
            ParticleSystem.EmissionModule emission = sparks.emission;
            ParticleSystem.NoiseModule noise = sparks.noise;

            float lifetime, speed, sizeMin, sizeMax, gravity, rate, noiseStrength;
            switch (element)
            {
                case ElementTypes.Fire: lifetime = 0.5f; speed = 0.04f; sizeMin = 0.015f; sizeMax = 0.03f; gravity = -0.035f; rate = 45f; noiseStrength = 0.3f; break;
                case ElementTypes.Cold: lifetime = 0.9f; speed = 0.03f; sizeMin = 0.008f; sizeMax = 0.016f; gravity = 0.004f; rate = 30f; noiseStrength = 0.1f; break;
                case ElementTypes.Poison: lifetime = 0.8f; speed = 0.015f; sizeMin = 0.01f; sizeMax = 0.02f; gravity = 0.03f; rate = 25f; noiseStrength = 0.05f; break;
                case ElementTypes.Shock: lifetime = 0.12f; speed = 0.3f; sizeMin = 0.005f; sizeMax = 0.012f; gravity = 0f; rate = 70f; noiseStrength = 2f; break;
                default: lifetime = 0.6f; speed = 0.06f; sizeMin = 0.01f; sizeMax = 0.02f; gravity = -0.008f; rate = 35f; noiseStrength = 0.6f; break;
            }
            mainModule.startLifetime = lifetime;
            mainModule.startSpeed = speed;
            mainModule.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            mainModule.gravityModifier = gravity;
            emission.rateOverTime = rate;
            noise.enabled = noiseStrength > 0f;
            noise.strength = noiseStrength;
            noise.frequency = element == ElementTypes.Shock ? 8f : 2f;
        }
    }
}
