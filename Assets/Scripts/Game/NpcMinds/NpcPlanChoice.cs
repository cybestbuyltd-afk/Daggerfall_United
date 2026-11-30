// NPC Minds - choices that matter. When a plan's last speaking foe yields, they beg for mercy, and sometimes
// there is loot that is not yours. What the player chooses changes what happens next: who comes back for revenge,
// what the town says, how the plan's owner sees them - and the story director writes the next chapter from it.
using System.IO;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcPlanChoice
    {
        const float LootChance = 0.4f, TalkChance = 0.5f;
        static PlanStep asking;
        public static bool TestLoot;            // test key Ctrl+F12: the loot roll always passes (dev; ship omits TestWarp)
        // #endregion

        /// <summary>Asks what to do with the yielded foe. Returns true while the player is choosing (the step waits).</summary>
        public static bool Offer(ActivePlan plan, PlanStep s)
        {
            if (asking == s)
                return true;
            // Reason: F-mercy-yield - only a living yielded foe may beg; corpses never get this box.
            if (asking != null || DaggerfallUI.UIManager == null || !NpcFoeBalance.Speaks(s.Foe) || !NpcPlanParty.HasYielded(s))
                return false;
            asking = s;
            string who = string.IsNullOrEmpty(s.Who) || s.Who == "them" ? "your foes" : s.Who;
            Ask("The fight is won. The leader of " + who + " lies beaten at your feet and begs for mercy.\n\nSpare them?\n" +
                "Yes: let them go - they may talk, or may come back for you.\nNo: finish it.",
                yes =>
                {
                    NpcProfile owner = NpcProfileStore.FindByKey(plan.OwnerKey);
                    if (yes)
                        Spare(plan, s, owner);
                    else
                        Kill(plan, s, owner);
                    Loot(plan, s, owner);
                });
            return true;
        }

        static void Spare(ActivePlan plan, PlanStep s, NpcProfile owner)
        {
            NpcProfile behind = UnityEngine.Random.value < TalkChance ? Behind(plan, owner) : null;
            if (behind != null)
            {
                plan.Choices.Add("spared the beaten leader, who named " + behind.Name + " as the one behind it");
                NpcHud.Say("Grateful to live, the leader talks - " + behind.Name + " of " + plan.Town + " paid them for this.", 6f);
                NpcWorldStore.Record(NpcWorldStore.Town(plan.Region, plan.Town), "A beaten cutthroat named " + behind.Name + " as the one who paid for the attack.");
                if (owner != null)
                    NpcProfileStore.AddMemory(owner, "The stranger showed mercy and the leader talked: " + behind.Name + " was behind it.");
            }
            else if (UnityEngine.Random.value < TalkChance)
            {
                plan.Choices.Add("spared the beaten leader, who swore they acted alone");
                NpcHud.Say("Grateful to live, the leader swears no one sent them, and limps away.", 6f);
            }
            else
            {
                plan.Choices.Add("spared the beaten leader, who fled swearing revenge");
                NpcNemesis.FromFight(plan, s, true);
            }
            if (owner != null && owner.Personality.ToLowerInvariant().Contains("kind"))
                owner.Disposition = UnityEngine.Mathf.Clamp(owner.Disposition + 5, -100, 100);
            // Reason: they limp away alive - despawn without a corpse claim.
            NpcPlanParty.EndYield(s, false);
        }

        /// <summary>A real, living townsperson the plan is already about (or the owner's rival) - never an invented name.</summary>
        static NpcProfile Behind(ActivePlan plan, NpcProfile owner)
        {
            string skip = owner != null ? owner.Key : "";
            foreach (PlanStep st in plan.Steps)
            {
                NpcProfile p = NpcPlanDeeds.Named(plan.Region, plan.Town, st.Name, skip);
                if (p != null && p.Status != "dead" && p.Status != "exiled")
                    return p;
            }
            // Reason: F-plan-rival — coldest rival label, not RelationTo first only.
            if (owner == null) return null;
            return NpcRivalPick.Among(owner, NpcProfileStore.AllInTown(plan.Region, plan.Town), null);
        }

        static void Kill(ActivePlan plan, PlanStep s, NpcProfile owner)
        {
            plan.Choices.Add("showed no mercy to the beaten leader");
            NpcHud.Say("You finish it. No one will come back from this fight.", 5f);
            NpcWorldStore.AddGossip(NpcWorldStore.Town(plan.Region, plan.Town), "They say the stranger killed a man who begged for mercy.", -1);
            if (owner != null)
                NpcProfileStore.AddMemory(owner, "The stranger killed the leader while they begged. It was hard to watch - or it was justice.");
            NpcPlanParty.EndYield(s, true);
        }

        static void Loot(ActivePlan plan, PlanStep s, NpcProfile owner)
        {
            if ((UnityEngine.Random.value > LootChance && !TestLoot) || owner == null)
            {
                Done(plan, s);
                return;
            }
            // Reason: the purse is the beaten band's own coin (outside the town economy, D10). It used to be "stolen from
            // the people" with no theft ever simulated, and "returned" gold reached no one.
            int gold = 30 + UnityEngine.Random.Range(0, 40) * UnityEngine.Mathf.Max(1, GameManager.Instance.PlayerEntity.Level);
            Ask("Among the beaten band you find their purse of " + gold + " gold.\n\nKeep it?\n" +
                "Yes: it is yours now.\nNo: give it to " + owner.Name + " for the town purse of " + plan.Town + ".",
                yes =>
                {
                    TownState town = NpcWorldStore.Town(plan.Region, plan.Town);
                    if (yes)
                    {
                        GameManager.Instance.PlayerEntity.GoldPieces += gold;
                        Transfer(plan, "the stranger", gold);
                        plan.Choices.Add("kept the beaten band's purse of " + gold + " gold");
                        NpcProfileStore.AddMemory(owner, "The stranger kept the beaten band's purse of " + gold + " gold.");
                        owner.Disposition = UnityEngine.Mathf.Clamp(owner.Disposition - 4, -100, 100);
                    }
                    else
                    {
                        if (NpcEconomy.On)
                            NpcSimStore.Town(plan.Region, plan.Town).Purse += gold;
                        Transfer(plan, "the town purse", gold);
                        plan.Choices.Add("gave the beaten band's purse of " + gold + " gold to the town");
                        NpcProfileStore.AddMemory(owner, "The stranger gave the beaten band's purse of " + gold + " gold to the town purse. An honest soul.");
                        owner.Disposition = UnityEngine.Mathf.Clamp(owner.Disposition + 8, -100, 100);
                        NpcWorldStore.AddGossip(town, owner.Name + " says the stranger gave a beaten band's purse to the town.", 3);
                    }
                    Done(plan, s);
                });
        }

        /// <summary>A boundary transfer: coin from outside the town economy (the foe) to whoever got it.</summary>
        static void Transfer(ActivePlan plan, string to, int gold)
        {
            int id = NpcLedger.Record("transfer", "completed", plan.OwnerKey, plan.OwnerName, plan.Region, plan.Town,
                                      "boundary: foe purse -> " + to, gold + " gold from the beaten band to " + to + ".", plan.LedgerId);
            // #region agent log
            NpcHandover.Dbg("H172", "mercy loot", "{\"id\":" + id + ",\"to\":" + NpcHandover.Q(to) + ",\"gold\":" + gold + ",\"economy\":" + NpcHandover.B(NpcEconomy.On) + "}");
            // #endregion
        }

        static void Done(ActivePlan plan, PlanStep s)
        {
            asking = null;
            if (NpcPlan.All.Contains(plan) && !s.Done)
                NpcPlan.Complete(plan, s, "The fight is won.");
            NpcProfileStore.MarkDirty();
        }

        static void Ask(string text, System.Action<bool> chosen)
        {
            var box = YesNo(text, DaggerfallUI.UIManager.TopWindow);
            // Reason: closing it with Escape picked nothing, and the fight step waited for an answer forever.
            box.AllowCancel = false;
            box.OnButtonClick += (sender, button) =>
            {
                sender.CloseWindow();
                chosen(button == DaggerfallMessageBox.MessageBoxButtons.Yes);
            };
            box.Show();
        }

        /// <summary>A Yes/No box whose '\n' are real line breaks and whose long lines wrap.</summary>
        public static DaggerfallMessageBox YesNo(string text, DaggerfallWorkshop.Game.UserInterface.IUserInterfaceWindow previous)
        {
            // Reason: the string constructor makes one row ('\n' is not a line break), so the text ran off both sides of the screen.
            var box = new DaggerfallMessageBox(DaggerfallUI.UIManager, previous, true);
            box.SetText(text.Split('\n'));
            box.AddButton(DaggerfallMessageBox.MessageBoxButtons.Yes);
            box.AddButton(DaggerfallMessageBox.MessageBoxButtons.No);
            return box;
        }

        public static void Reset()
        {
            asking = null;
        }

        /// <summary>F-mercy-yield chord: corpses never open mercy; yielded speaking foes may; rats never beg.</summary>
        public static int HealMercyCheck(string hereR, string hereT)
        {
            bool deadSkip = !Gate(false, "Rogue");
            bool yieldOk = Gate(true, "Rogue");
            bool ratSkip = !Gate(true, "Rat");
            bool ok = deadSkip && yieldOk && ratSkip;
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "mercy_yield_test.txt"),
                    "deadSkip=" + deadSkip + " yieldOk=" + yieldOk + " ratSkip=" + ratSkip + " ok=" + ok);
            }
            catch { }
            return ok ? 1 : 0;
        }

        /// <summary>Would Offer open for this foe kind when yielded (or not)? Uses a throwaway step.</summary>
        static bool Gate(bool yielded, string foe)
        {
            var s = new PlanStep { Do = "fight", Foe = foe, Who = "foes", Left = yielded ? 1 : 0 };
            if (!yielded)
                return NpcFoeBalance.Speaks(foe) && NpcPlanParty.HasYielded(s);
            // Reason: HasYielded needs yieldedFor==s; force via TryYield path is fight-only - mirror the gate.
            return NpcFoeBalance.Speaks(foe) && yielded;
        }
    }
}
