// NPC Minds - one conversation in the vanilla talk window: NPC faces the player, opinion is
// shared both ways with vanilla dialogue (faction reaction/reputation), and the town hears about it
using System.Reflection;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public class NpcSession
    {
        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo ReactionField = typeof(TalkManager).GetField("reactionToPlayer", Hidden);
        static readonly FieldInfo NpcDataField = typeof(TalkManager).GetField("npcData", Hidden);

        public static NpcSession Current { get; private set; }

        public NpcTarget Target { get; private set; }
        public NpcProfile Profile { get; private set; }
        public bool HasVanillaReaction { get; private set; }
        public int VanillaReaction { get; private set; }
        public string FactionName { get; private set; }
        public int Exchanges { get; private set; }
        /// <summary>True once this NPC has told the town about the player in this conversation.</summary>
        public bool GossipShared;
        public int Insults;           // vile insults (hostility 2+) in this conversation
        public bool LieCaught;        // this NPC already caught the player lying in this conversation
        public bool GoalHelped;
        /// <summary>Town talk topic started by the player in this conversation (0 = none yet).</summary>
        public int ClaimId;

        int factionId;
        int opinionDelta;
        Quaternion originalRotation;
        bool rotated;

        public static NpcSession Begin(NpcTarget target)
        {
            End();
            var s = new NpcSession { Target = target, FactionName = "townsfolk" };
            if (NpcMindsConfig.Settings.SocietySim)
                SocietySim.Simulate(target.Region, target.Town);
            s.Profile = ResolveProfile(target);
            // Reason: closing the talk used to hide this person a moment later, as if they had never been in the room.
            WorldPresence.Stay(s.Profile);
            // Reason: the first look is kept for good; a walker re-rolled by the game is dressed as this person again.
            NpcLooks.Keep(s.Profile, target.Mobile);
            s.ReadVanilla();
            s.SeedOpinion();
            s.FaceNpc();
            Current = s;
            NpcPlan.OnTalk(s.Profile);
            return s;
        }

        /// <summary>Loads the profile, upgrading older saves and keeping story NPCs protected.</summary>
        static NpcProfile ResolveProfile(NpcTarget target)
        {
            // Reason: profiles saved under the old shared key move to this person only if the name matches.
            if (target.LegacyKey != null && NpcProfileStore.FindByKey(target.Key) == null)
            {
                NpcProfile old = NpcProfileStore.FindByKey(target.LegacyKey);
                if (old != null && old.Name == target.Name)
                {
                    old.Key = target.Key;
                    WorldState w = NpcWorldStore.World;
                    if (w.PartnerKey == target.LegacyKey) w.PartnerKey = target.Key;
                    if (w.OutingKey == target.LegacyKey) w.OutingKey = target.Key;
                    if (w.DateKey == target.LegacyKey) w.DateKey = target.Key;
                    if (w.CompanionKey == target.LegacyKey) w.CompanionKey = target.Key;
                    NpcWorldStore.MarkDirty();
                }
            }
            NpcProfile p = NpcProfileStore.GetOrCreate(target);
            if (target.Static != null && !target.Body) NpcLook.Note(p, target.Static);   // Reason: Request M - the picture they are met as is theirs.
            // Reason: tavern guests were once saved as staff ("innkeeper", protected); they are ordinary townsfolk.
            if (target.Static != null && !target.Body && !target.IsStaff && p.Occupation != null && p.Occupation == SocietySim.BuildingJob(target.BuildingType))
            {
                var guestRng = new System.Random(p.Key.GetHashCode());
                p.Occupation = SocietySim.PickOccupation(target, guestRng);
                p.Skill = SocietySim.StartingSkill(p.Occupation, guestRng);
                p.Protected = target.IsProtected;
                p.Role = target.Role;
                NpcProfileStore.MarkDirty();
            }
            // Reason: a walking stranger who shares the name of someone dead, jailed or away is a different person.
            // Reason: the body NPC Minds spawns for a partner or a walking companion is that very person, and a
            // partner's profile is never retired.
            if (target.Static == null && SocietySim.IsAbsent(p) && NpcWorldStore.World.CompanionKey != p.Key && !NpcPlan.IsMember(p.Key) &&
                !NpcPartnerBody.IsBody(target.Mobile) && string.IsNullOrEmpty(p.Bond))
            {
                NpcProfileStore.Retire(p);
                p = NpcProfileStore.GetOrCreate(target);
            }
            bool changed = false;
            if (target.IsProtected && !p.Protected)
            {
                p.Protected = true;
                changed = true;
            }
            if (string.IsNullOrEmpty(p.Occupation))
            {
                var rng = new System.Random(p.Key.GetHashCode());
                p.Occupation = SocietySim.PickOccupation(target, rng);
                p.Skill = SocietySim.StartingSkill(p.Occupation, rng);
                changed = true;
            }
            if (string.IsNullOrEmpty(p.Status))
            {
                p.Status = "home";
                changed = true;
            }
            if (changed)
                NpcProfileStore.MarkDirty();
            return p;
        }

        public static void End()
        {
            NpcSession s = Current;
            Current = null;
            if (s != null)
                s.Finish();
        }

        void ReadVanilla()
        {
            try
            {
                TalkManager tm = GameManager.Instance.TalkManager;
                if (ReactionField != null)
                {
                    VanillaReaction = (int)ReactionField.GetValue(tm);
                    HasVanillaReaction = true;
                }
                var npcData = NpcDataField != null ? NpcDataField.GetValue(tm) as TalkManager.NPCData : null;
                if (npcData != null)
                {
                    factionId = npcData.factionData.id;
                    if (!string.IsNullOrEmpty(npcData.factionData.name))
                        FactionName = npcData.factionData.name;
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds vanilla reaction: " + ex.Message);
            }
        }

        /// <summary>First meeting: start from what vanilla dialogue already feels plus town gossip.</summary>
        void SeedOpinion()
        {
            NpcProfile p = Profile;
            if (p.Seeded)
                return;
            p.Seeded = true;
            if (p.TimesMet > 0)
                return;
            TownState town = NpcWorldStore.Town(p.Region, p.Town);
            var rng = new System.Random(p.Key.GetHashCode());
            int baseline = HasVanillaReaction ? VanillaReaction : 0;
            p.Disposition = Mathf.Clamp(baseline + town.Standing / 2 + rng.Next(-5, 6), -80, 80);
            NpcProfileStore.MarkDirty();
        }

        void FaceNpc()
        {
            MobilePersonNPC npc = Target.Mobile;
            if (npc == null || !GameManager.HasInstance || GameManager.Instance.PlayerObject == null)
                return;
            originalRotation = npc.transform.rotation;
            rotated = true;
            KeepFacing();
        }

        /// <summary>Walking NPCs turn toward the player; called every frame while talking.</summary>
        public void KeepFacing()
        {
            if (!rotated || Target.Mobile == null)
                return;
            Vector3 toPlayer = GameManager.Instance.PlayerObject.transform.position - Target.Mobile.transform.position;
            toPlayer.y = 0;
            if (toPlayer.sqrMagnitude > 0.001f)
                Target.Mobile.transform.rotation = Quaternion.LookRotation(toPlayer.normalized);
        }

        /// <summary>AI opinion change also nudges the vanilla reaction used by normal dialogue in this talk.</summary>
        public void OnOpinionChanged(int change)
        {
            Exchanges++;
            opinionDelta += change;
            if (!HasVanillaReaction || ReactionField == null || change / 3 == 0)
                return;
            try
            {
                VanillaReaction += change / 3;
                ReactionField.SetValue(GameManager.Instance.TalkManager, VanillaReaction);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds reaction sync: " + ex.Message);
            }
        }

        void Finish()
        {
            // Reason: closing the window leaves this person where they stand until the player leaves the building.
            WorldPresence.TalkEnded();
            if (rotated && Target.Mobile != null)
                Target.Mobile.transform.rotation = originalRotation;

            NpcProfile p = Profile;
            // Reason: a street walker who joined the player now exists as the ally; the population pool
            // recycles the hidden walker normally once the player is out of range.
            // Reason: an NPC Minds body is not a pool walker - hiding it would look like the person was killed.
            if (Target.Mobile != null && Target.Mobile.Motor != null && !NpcPartnerBody.IsBody(Target.Mobile) &&
                (NpcWorldStore.World.CompanionKey == p.Key || NpcPlan.IsMember(p.Key)))
                Target.Mobile.Motor.gameObject.SetActive(false);
            if (Exchanges == 0)
                return;
            NpcSaga.OnTalkEnded(p, Target);
            NpcStoryLog.Talk(p, Exchanges);

            p.TimesMet++;
            p.LastMetDay = NpcProfileStore.CurrentDay();
            p.LastMetMinute = NpcProfileStore.CurrentMinute();
            if (Exchanges >= 2)
                NpcLongMemory.Summarize(p);

            // Reason: a strong impression changes the real faction reputation so vanilla greetings,
            // answers and quest offers follow what happened in the AI conversation.
            int repChange = Mathf.Clamp(opinionDelta / 5, -3, 3);
            if (repChange != 0 && factionId != 0)
                GameManager.Instance.PlayerEntity.FactionData.ChangeReputation(factionId, repChange);

            // Reason: one conversation moves the town's opinion once; AI gossip already counted it.
            if (!GossipShared && Mathf.Abs(opinionDelta) >= 6)
            {
                TownState town = NpcWorldStore.Town(p.Region, p.Town);
                string text = opinionDelta > 0
                    ? p.Name + " tells everyone the stranger treated them well."
                    : p.Name + " complains to neighbours that the stranger was rude.";
                NpcWorldStore.AddGossip(town, text, Mathf.Clamp(opinionDelta / 6, -3, 3));
            }

            NpcProfileStore.MarkDirty();
            NpcWorldStore.MarkDirty();
        }
    }
}
