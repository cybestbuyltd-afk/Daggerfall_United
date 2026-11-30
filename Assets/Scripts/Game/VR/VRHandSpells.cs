// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           A spell in each hand. Daggerfall holds a single readied spell, so the hand that owns it is
//                  tracked here, and a spell readied into the other hand waits beside it. Releasing a hand swaps
//                  its spell into Daggerfall's slot first; the waiting spell moves into the slot by itself once
//                  the slot is free. Spell points are only spent when a spell is actually cast, as in the game.
//

using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.Serialization;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-105)]
    public class VRHandSpells : MonoBehaviour
    {
        static EntityEffectBundle mainWaiting;
        static EntityEffectBundle offWaiting;
        static bool ownerMain;
        static bool? readyingFor;
        static bool lastCastFromMain;
        static int suspendedUntilFrame = -1;

        EntityEffectManager subscribed;

        /// <summary>Per-hand spells need both controllers and immersive mode; otherwise the game's own casting applies.</summary>
        public static bool Enabled
        {
            get
            {
                VRHands hands = VRHands.Instance;
                return !VRClassicMode.Active && hands && hands.MainValid && hands.OffValid;
            }
        }

        static bool DefaultOwnerMain { get { return !VRSession.Config.CastFromOffHand; } }

        static EntityEffectManager Effects
        {
            get { return GameManager.HasInstance ? GameManager.Instance.PlayerEffectManager : null; }
        }

        static bool Casting
        {
            get { return GameManager.HasInstance && GameManager.Instance.PlayerSpellCasting && GameManager.Instance.PlayerSpellCasting.IsPlayingAnim; }
        }

        /// <summary>Hand the game's readied spell (or the cast now playing) belongs to.</summary>
        public static bool CastingHandIsMain
        {
            get
            {
                if (!Enabled)
                    return VRClassicMode.Active || !VRSession.Config.CastFromOffHand || !VRHands.Instance || !VRHands.Instance.OffValid;
                EntityEffectManager effects = Effects;
                if (effects && effects.HasReadySpell)
                    return ownerMain;
                return lastCastFromMain;
            }
        }

        /// <summary>The spell glowing in a hand: the game's readied spell if that hand owns it, else the one waiting there.</summary>
        public static EntityEffectBundle SpellIn(bool main)
        {
            EntityEffectManager effects = Effects;
            if (!effects)
                return null;
            if (effects.HasReadySpell && (Enabled ? ownerMain == main : main == CastingHandIsMain))
                return effects.ReadySpell;
            return Enabled ? (main ? mainWaiting : offWaiting) : null;
        }

        public static bool HasSpell(bool main)
        {
            return SpellIn(main) != null;
        }

        /// <summary>Readies a spell in one hand, keeping whatever the other hand holds.</summary>
        public static bool Ready(bool main, EntityEffectBundle spell)
        {
            EntityEffectManager effects = Effects;
            if (!effects || spell == null)
                return false;

            if (!effects.HasReadySpell && !Casting)
                return SetReady(effects, main, spell);

            if (effects.HasReadySpell && ownerMain == main && !Casting)
            {
                effects.AbortReadySpell();
                return SetReady(effects, main, spell);
            }

            // Reason: spells that act on the caster go off at once, so they jump the queue instead of waiting
            if (spell.Settings.TargetType == TargetTypes.CasterOnly && !Casting)
            {
                StashReadySpell(effects);
                return SetReady(effects, main, spell);
            }

            if (main)
                mainWaiting = spell;
            else
                offWaiting = spell;
            DaggerfallUI.AddHUDText(spell.Settings.Name);
            return true;
        }

        /// <summary>
        /// Makes the game's readied spell the one in this hand so the next activate releases it from there.
        /// Returns false when the hand holds nothing or a cast is still playing.
        /// </summary>
        public static bool PrepareRelease(bool main)
        {
            EntityEffectManager effects = Effects;
            if (!effects || Casting)
                return false;
            if (!Enabled)
                return effects.HasReadySpell;
            if (effects.HasReadySpell && ownerMain == main)
                return true;

            EntityEffectBundle waiting = main ? mainWaiting : offWaiting;
            if (waiting == null)
                return false;
            StashReadySpell(effects);
            if (main)
                mainWaiting = null;
            else
                offWaiting = null;
            return SetReady(effects, main, waiting);
        }

        /// <summary>
        /// Keeps the readied spell in its hand for a few frames, so using a door or chest doesn't cast it.
        /// Call every frame the use press is held; the spell returns to the game's slot after release.
        /// </summary>
        // Reason: Daggerfall casts a readied spell on any activate press and blocks activation while one is
        // readied; with a spell in each hand, the other hand's spell must not take over a "use" press
        public static void SuspendReadySpell()
        {
            EntityEffectManager effects = Effects;
            if (!Enabled || !effects || Casting)
                return;
            suspendedUntilFrame = Time.frameCount + 3;
            StashReadySpell(effects);
        }

        /// <summary>Moves the game's readied spell back into its hand's waiting slot (nothing is spent).</summary>
        static void StashReadySpell(EntityEffectManager effects)
        {
            if (!effects.HasReadySpell)
                return;
            if (ownerMain)
                mainWaiting = effects.ReadySpell;
            else
                offWaiting = effects.ReadySpell;
            effects.AbortReadySpell();
        }

        static bool SetReady(EntityEffectManager effects, bool main, EntityEffectBundle spell)
        {
            readyingFor = main;
            bool ok = effects.SetReadySpell(spell);
            readyingFor = null;
            if (ok)
                ownerMain = main;
            return ok;
        }

        void OnEnable()
        {
            SaveLoadManager.OnLoad += SaveLoadManager_OnLoad;
        }

        void OnDisable()
        {
            SaveLoadManager.OnLoad -= SaveLoadManager_OnLoad;
            Subscribe(null);
        }

        void SaveLoadManager_OnLoad(SaveData_v1 saveData)
        {
            mainWaiting = offWaiting = null;
        }

        void LateUpdate()
        {
            EntityEffectManager effects = Effects;
            Subscribe(effects);
            if (!effects)
                return;
            if (!Enabled)
            {
                mainWaiting = offWaiting = null;
                return;
            }

            // A waiting spell takes the game's slot as soon as it is free
            if (!effects.HasReadySpell && !Casting && !GameManager.IsGamePaused && Time.frameCount > suspendedUntilFrame)
            {
                bool main = mainWaiting != null && (offWaiting == null || !lastCastFromMain);
                EntityEffectBundle waiting = main ? mainWaiting : offWaiting;
                if (waiting != null)
                {
                    if (main)
                        mainWaiting = null;
                    else
                        offWaiting = null;
                    SetReady(effects, main, waiting);
                }
            }
        }

        void Subscribe(EntityEffectManager manager)
        {
            if (manager == subscribed)
                return;
            if (subscribed)
            {
                subscribed.OnNewReadySpell -= OnNewReadySpell;
                subscribed.OnCastReadySpell -= OnCastReadySpell;
            }
            subscribed = manager;
            if (subscribed)
            {
                subscribed.OnNewReadySpell += OnNewReadySpell;
                subscribed.OnCastReadySpell += OnCastReadySpell;
            }
        }

        static void OnNewReadySpell(EntityEffectBundle spell)
        {
            // Spells readied by the game itself (spellbook, recast, magic items) go to the usual casting hand
            ownerMain = readyingFor ?? DefaultOwnerMain;
        }

        static void OnCastReadySpell(EntityEffectBundle spell)
        {
            lastCastFromMain = ownerMain;
        }

        /// <summary>Finds a spellbook spell by name (empty = the last spell cast), as a bundle ready to cast.</summary>
        public static EntityEffectBundle FindSpell(string name)
        {
            GameManager gm = GameManager.Instance;
            if (!gm.PlayerEntity.Items.Contains(ItemGroups.MiscItems, (int)MiscItems.Spellbook))
            {
                DaggerfallUI.AddHUDText(TextManager.Instance.GetLocalizedText("noSpellbook"));
                return null;
            }
            if (string.IsNullOrEmpty(name))
            {
                EntityEffectBundle last = gm.PlayerEffectManager.LastSpell;
                if (last != null && !string.IsNullOrEmpty(last.Settings.Name) && last.Settings.Effects != null && last.Settings.Effects.Length > 0)
                    return last;
                // Reason: a loaded game (or a mod restoring it) can leave an empty "last spell" that casts nothing;
                // the first spell in the book is used instead until a spell has been cast
                EffectBundleSettings[] book = gm.PlayerEntity.GetSpells();
                if (book != null && book.Length > 0)
                    return new EntityEffectBundle(book[0], gm.PlayerEntityBehaviour);
                DaggerfallUI.AddHUDText("No spells in your spellbook");
                return null;
            }

            foreach (EffectBundleSettings settings in gm.PlayerEntity.GetSpells())
            {
                if (settings.Name == name)
                    return new EntityEffectBundle(settings, gm.PlayerEntityBehaviour);
            }
            DaggerfallUI.AddHUDText(name + "?");
            return null;
        }
    }
}
