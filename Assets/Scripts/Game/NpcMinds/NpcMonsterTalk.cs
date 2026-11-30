// NPC Minds - parley with monsters. Face a creature that speaks a language (orcs, giants, harpies, daedra,
// bandits...) and press the talk key: ask for safe passage, tell it to leave, pay it off or ask what lurks here.
// The player's language skill (Orcish, Giantish, Daedric... or Streetwise/Etiquette for people) decides it, as in vanilla.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace NpcMinds
{
    public static class NpcMonsterTalk
    {
        const float Reach = 4.5f;
        const int MaxTalks = 2;
        // Reason: one static brush-off made foes feel dumb; count talks per body so a second bargain can still happen.
        static readonly Dictionary<int, int> talks = new Dictionary<int, int>();

        /// <summary>True when a speaking foe is in reach (looked-at, else nearest); opens the parley.</summary>
        public static bool TryTalk()
        {
            DaggerfallEntityBehaviour b;
            EnemyEntity enemy;
            EnemyMotor motor;
            if (!FindSpeaker(out b, out enemy, out motor))
                return false;
            DFCareer.Skills lang = enemy.GetLanguageSkill();
            string name = TextManager.Instance.GetLocalizedEnemyName(enemy.MobileEnemy.ID);
            if (lang == DFCareer.Skills.None)
            {
                NpcHud.Say("The " + name + " does not understand speech.");
                return true;
            }
            int id = b.GetInstanceID(), n = 0;
            talks.TryGetValue(id, out n);
            if (n >= MaxTalks)
            {
                NpcHud.Say("The " + name + " will not waste more words on you.", 3f);
                return true;
            }
            talks[id] = n + 1;
            Open(b, enemy, motor, lang, name, n > 0);
            return true;
        }

        // Reason: a moving thief often leaves the crosshair; nearest speaking foe in Reach still lets a second bargain land.
        static bool FindSpeaker(out DaggerfallEntityBehaviour b, out EnemyEntity enemy, out EnemyMotor motor)
        {
            b = null; enemy = null; motor = null;
            Camera cam = GameManager.Instance.MainCamera;
            if (cam == null)
                return false;
            int mask = ~(1 << LayerMask.NameToLayer("Player"));
            RaycastHit hit;
            if (Physics.Raycast(cam.transform.position, cam.transform.forward, out hit, Reach, mask))
            {
                b = hit.transform.GetComponentInParent<DaggerfallEntityBehaviour>();
                enemy = b != null ? b.Entity as EnemyEntity : null;
                motor = b != null ? b.GetComponent<EnemyMotor>() : null;
                if (enemy != null && motor != null && enemy.CurrentHealth > 0 && enemy.Team != MobileTeams.PlayerAlly)
                    return true;
            }
            Vector3 at = cam.transform.position;
            float best = Reach;
            foreach (EnemyMotor m in DaggerfallWorkshop.ActiveGameObjectDatabase.GetActiveEnemyMotors())
            {
                if (m == null || !m.gameObject.activeInHierarchy)
                    continue;
                DaggerfallEntityBehaviour eb = m.GetComponent<DaggerfallEntityBehaviour>();
                EnemyEntity ee = eb != null ? eb.Entity as EnemyEntity : null;
                if (ee == null || ee.CurrentHealth <= 0 || ee.Team == MobileTeams.PlayerAlly)
                    continue;
                if (ee.GetLanguageSkill() == DFCareer.Skills.None)
                    continue;
                float d = Vector3.Distance(at, m.transform.position);
                if (d >= best)
                    continue;
                best = d; b = eb; enemy = ee; motor = m;
            }
            return b != null;
        }

        public static void Reset()
        {
            talks.Clear();
        }

        /// <summary>Calm a talkable foe (clear chase) and sheath steel so G can open a parley without a fight.</summary>
        public static void ReadyParleySpawn(GameObject go)
        {
            if (go == null)
                return;
            Calm(go.GetComponent<EnemyMotor>(), go.GetComponent<EnemySenses>());
            if (!GameManager.Instance.WeaponManager.Sheathed)
                GameManager.Instance.WeaponManager.ToggleSheath();
        }

        // Reason: Passive spawn alone is not enough if senses already locked onto the player; clear target too.
        static void Calm(EnemyMotor motor, EnemySenses senses)
        {
            if (motor != null)
            {
                motor.IsHostile = false;
                motor.GiveUpTimer = 0;
            }
            if (senses != null)
            {
                senses.Target = null;
                senses.SecondaryTarget = null;
            }
        }

        static void Open(DaggerfallEntityBehaviour b, EnemyEntity enemy, EnemyMotor motor, DFCareer.Skills lang, string name, bool again)
        {
            Calm(motor, b != null ? b.GetComponent<EnemySenses>() : null);
            int bribe = 25 * Mathf.Max(1, enemy.Level);
            var picker = new DaggerfallListPickerWindow(DaggerfallUI.UIManager, DaggerfallUI.UIManager.TopWindow);
            picker.ListBox.AddItem("Ask for safe passage");
            picker.ListBox.AddItem("Tell it to leave");
            picker.ListBox.AddItem("Offer " + bribe + " gold");
            picker.ListBox.AddItem(again ? "Ask what it wants" : "Ask what lurks here");
            picker.OnItemPicked += (index, item) =>
            {
                picker.CloseWindow();
                Resolve(index, b, enemy, motor, lang, name, bribe, again);
            };
            string place = GameManager.Instance.PlayerEnterExit.IsPlayerInside ? "here in the dark" : "out in the open";
            NpcHud.Say((again ? "You press the " + name + " again" : "You speak to the " + name) +
                       " in " + DaggerfallUnity.Instance.TextProvider.GetSkillName(lang) + " (" + place + ").", 3f);
            DaggerfallUI.UIManager.PushWindow(picker);
        }

        static void Resolve(int choice, DaggerfallEntityBehaviour b, EnemyEntity enemy, EnemyMotor motor, DFCareer.Skills lang, string name, int bribe, bool again)
        {
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            bool common = lang == DFCareer.Skills.Etiquette || lang == DFCareer.Skills.Streetwise;
            bool sheathed = GameManager.Instance.WeaponManager.Sheathed;
            int skill = pe.Skills.GetLiveSkillValue(lang);
            int chance = (common ? skill / 2 + pe.Stats.LivePersonality / 4 : skill + pe.Stats.LivePersonality / 10) +
                         (sheathed ? 10 : -25) - (motor.IsHostile ? 15 : 0) - (again ? 20 : 0);
            if (choice == 1) chance += (pe.Level - enemy.Level) * 3 - 15;
            if (choice == 2)
            {
                if (pe.GoldPieces < bribe)
                {
                    // Reason: empty purse is a situation, not a spent bargain - refund the talk slot and answer cleverly.
                    int id = b.GetInstanceID(), n = 0;
                    if (talks.TryGetValue(id, out n) && n > 0)
                        talks[id] = n - 1;
                    string placeBroke = GameManager.Instance.PlayerEnterExit.IsPlayerInside ? "this dark place" : "the open road";
                    string steelBroke = sheathed ? "empty hands" : "drawn steel";
                    NpcHud.Say("The " + name + " snorts at your empty purse and your " + steelBroke +
                               " — come back with " + bribe + " gold if you want words in " + placeBroke + ".", 6f);
                    NpcHandover.Dbg("H194", "parley no gold", "{\"name\":" + NpcHandover.Q(name) +
                        ",\"need\":" + bribe + ",\"weapon\":" + NpcHandover.Q(steelBroke) + "}");
                    return;
                }
                chance += 35;
            }
            // Reason: test/parley asks should land a situation line (weapon/gold/place) so foes feel clever, not RNG mute.
            bool ask = choice == 3;
            bool ok = ask || UnityEngine.Random.Range(0, 120) < chance;
            pe.TallySkill(lang, (short)(ok ? 3 : 1));
            string place = GameManager.Instance.PlayerEnterExit.IsPlayerInside ? "this dark place" : "the open road";
            string steel = sheathed ? "empty hands" : "drawn steel";
            if (!ok)
            {
                motor.IsHostile = true;
                string fail = sheathed
                    ? "The " + name + " laughs at your " + steel + " and comes on."
                    : "The " + name + " snarls at your " + steel + ". Talking is over.";
                NpcHud.Say(fail, 4f);
                NpcHandover.Dbg("H194", "parley fail", "{\"name\":" + NpcHandover.Q(name) + ",\"choice\":" + choice +
                    ",\"weapon\":" + NpcHandover.Q(steel) + ",\"again\":" + (again ? "true" : "false") + "}");
                return;
            }
            Calm(motor, b != null ? b.GetComponent<EnemySenses>() : null);
            string say;
            switch (choice)
            {
                case 0:
                    say = again
                        ? "The " + name + " eyes your " + steel + " and waves you through " + place + " once more."
                        : "The " + name + " eyes your " + steel + " and lets you pass through " + place + ".";
                    break;
                case 1:
                    // Reason: quest monsters must stay - removing them would break the quest.
                    if (b.GetComponent<QuestResourceBehaviour>() != null)
                        say = "The " + name + " stops, but will not leave " + place + ".";
                    else
                    {
                        say = "The " + name + " backs away from your " + steel + " and slinks out of " + place + ".";
                        b.gameObject.SetActive(false);
                    }
                    break;
                case 2:
                    pe.GoldPieces -= bribe;
                    say = "The " + name + " snatches your " + bribe + " gold, nods at your " + steel +
                          ", and leaves you be in " + place + ".";
                    break;
                default:
                    int kin = HostilesNearby(enemy, b);
                    int purse = pe.GoldPieces;
                    // Reason: foes notice the purse and steel so a second ask is not the same static growl (T4.14).
                    string purseLine = purse <= 0 ? "empty purse" : purse + " gold on your belt";
                    if (again)
                        say = kin > 0
                            ? "The " + name + " spat: \"Still asking? Your " + steel + " and " + purseLine +
                              " mean little. Coin, or we " + kin + " cut you down in " + place + ".\""
                            : "The " + name + " spat: \"I already said — leave gold here, or your " + steel +
                              " and " + purseLine + " will not save you.\"";
                    else
                        say = kin > 0
                            ? "The " + name + " growls of " + kin + " kin still in " + place +
                              ", eyes your " + steel + " and the " + purseLine + "."
                            : "The " + name + " growls: alone in " + place + " — it wants gold, not your " +
                              steel + ", and it sees your " + purseLine + ".";
                    break;
            }
            NpcHud.Say(say, 6f);
            NpcHandover.Dbg("H194", "parley ok", "{\"name\":" + NpcHandover.Q(name) + ",\"choice\":" + choice +
                ",\"weapon\":" + NpcHandover.Q(steel) + ",\"gold\":" + bribe + ",\"place\":" + NpcHandover.Q(place) +
                ",\"again\":" + (again ? "true" : "false") + "}");
        }

        /// <summary>An active creature hostile to the player (allies excluded).</summary>
        public static bool IsFoe(EnemyMotor m)
        {
            if (!m.IsHostile || !m.gameObject.activeInHierarchy)
                return false;
            DaggerfallEntityBehaviour b = m.GetComponent<DaggerfallEntityBehaviour>();
            return b == null || b.Entity == null || b.Entity.Team != MobileTeams.PlayerAlly;
        }

        /// <summary>Other hostile creatures of the same kind as this one.</summary>
        static int HostilesNearby(EnemyEntity enemy, DaggerfallEntityBehaviour self)
        {
            int n = 0;
            foreach (EnemyMotor m in DaggerfallWorkshop.ActiveGameObjectDatabase.GetActiveEnemyMotors())
            {
                if (!IsFoe(m) || m.gameObject == self.gameObject)
                    continue;
                DaggerfallEntityBehaviour b = m.GetComponent<DaggerfallEntityBehaviour>();
                EnemyEntity other = b != null ? b.Entity as EnemyEntity : null;
                if (other != null && other.MobileEnemy.ID == enemy.MobileEnemy.ID)
                    n++;
            }
            return n;
        }
    }
}
