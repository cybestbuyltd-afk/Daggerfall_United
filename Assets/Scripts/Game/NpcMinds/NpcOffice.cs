// NPC Minds - the office a person holds in the game itself: guild officer (which one service), banker, smith,
// innkeeper, witch, a named great person, somebody with paid work to hand out, a person of a running quest.
// Everything here is read from the game's own data, the same way a click on that person reads it.
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    /// <summary>What the game says one standing person is and does.</summary>
    public class Office
    {
        public StaticNPC Npc;
        public bool Officer;                    // gives one guild service
        public GuildServices Service;
        public FactionFile.GuildGroups Group = FactionFile.GuildGroups.None;
        public int BuildingFaction;
        public IGuild Guild;                    // the player's standing with that guild (a member's or a non-member's)
        public string House = "";               // name of the guild, temple or order
        public string Merchant = "";            // "bank", "smith", "inn" or "" (a plain shop is NPC Minds' own trade)
        public bool Witch;
        public bool HasWork;                    // the game has a paid task waiting with this person
        public bool QuestPerson;                // the game placed or marked them for a running quest
        public string Great = "";               // faction name of a named great person (a king, a queen, a lord)
        public string Court = "";               // what that person belongs to
        public string Title = "";               // short label, e.g. "Quest giver of The Fighters Guild"

        public bool Any { get { return Officer || Merchant.Length > 0 || Witch || HasWork || QuestPerson || Great.Length > 0; } }
        /// <summary>True when the game has a window of its own for this person's work.</summary>
        public bool HasService { get { return Officer || Merchant.Length > 0 || Witch || HasWork; } }
    }

    public static class NpcOffice
    {
        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo WorkField = typeof(TalkManager).GetField("npcsWithWork", Hidden);

        /// <summary>The office of the person the player is talking with, or null.</summary>
        public static Office Live(NpcProfile p)
        {
            NpcSession s = NpcSession.Current;
            if (s == null || p == null || s.Profile != p || s.Target == null || s.Target.Static == null || s.Target.Body)
                return null;
            return Of(s.Target.Static);
        }

        /// <summary>Reads the office the way a click on this person does. Never changes anything.</summary>
        public static Office Of(StaticNPC npc)
        {
            if (npc == null || !GameManager.HasInstance || GameManager.Instance.PlayerEntity == null || npc.IsChildNPC)
                return null;
            var o = new Office { Npc = npc };
            try
            {
                Fill(o, npc);
            }
            catch (System.Exception ex)
            {
                // Reason: a broken faction row must cost the office, never the talk.
                Debug.LogWarning("NPC Minds office: " + ex.Message);
                return null;
            }
            return o.Any ? o : null;
        }

        static void Fill(Office o, StaticNPC npc)
        {
            int id = npc.Data.factionID;
            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            bool inside = pee != null && pee.IsPlayerInsideBuilding;
            o.QuestPerson = npc.GetComponent<QuestResourceBehaviour>() != null || NpcOfficeQuests.Involves(npc);
            o.HasWork = WorkWaits(npc.Data.nameSeed) && !NpcOfficeQuests.IsQuestor(npc);
            FactionFile.FactionData fd;
            if (id == 0 || !GameManager.Instance.PlayerEntity.FactionData.GetFactionData(id, out fd))
            {
                o.Title = o.HasWork ? "Somebody with paid work to give" : "";
                return;
            }
            FactionFile.FactionData bfd = new FactionFile.FactionData();
            int bid = inside ? pee.BuildingDiscoveryData.factionID : 0;
            if (!inside || !GameManager.Instance.PlayerEntity.FactionData.GetFactionData(bid, out bfd))
                bfd.ggroup = (int)FactionFile.GuildGroups.None;

            if (Services.HasGuildService(id))
            {
                // Reason: the same rules as PlayerActivate.StaticNPCClick, so the AI never offers what a click would not.
                FactionFile.GuildGroups group = (FactionFile.GuildGroups)bfd.ggroup;
                bool here = true;
                if (group == FactionFile.GuildGroups.None)
                {
                    group = (FactionFile.GuildGroups)fd.ggroup;
                    if (group == FactionFile.GuildGroups.HolyOrder && !Temple.IsDivine(bfd.id) ||
                        id == (int)GuildNpcServices.TG_Spymaster && bfd.id == 0)
                        here = false;
                }
                if (here)
                {
                    o.Officer = true;
                    o.Group = group;
                    o.BuildingFaction = bid;
                    o.Service = Services.GetService((GuildNpcServices)id);
                    o.Guild = GameManager.Instance.GuildManager.GetGuild(group, bid);
                    o.House = HouseName(group, bid, bfd.name);
                    o.Title = Post(o.Service) + " of " + o.House;
                    // Reason: the game may also pick an officer for a townsman's errand; at their desk the house's work is their work.
                    o.HasWork = false;
                }
            }
            else if (fd.sgroup == (int)FactionFile.SocialGroups.Merchants && inside)
            {
                DFLocation.BuildingTypes type = pee.BuildingDiscoveryData.buildingType;
                if (RMBLayout.IsRepairShop(type))
                    o.Merchant = "smith";
                else if (type == DFLocation.BuildingTypes.Bank)
                    o.Merchant = "bank";
                else if (type == DFLocation.BuildingTypes.Tavern)
                    o.Merchant = "inn";
                if (o.Merchant.Length > 0)
                    o.Title = o.Merchant == "smith" ? "Smith of this shop" : o.Merchant == "bank" ? "Banker of this bank" : "Innkeeper of this house";
            }
            else if (fd.type == (int)FactionFile.FactionTypes.WitchesCoven)
            {
                o.Witch = true;
                o.House = fd.name;
                o.Title = "Witch of " + fd.name;
            }
            if (fd.type == (int)FactionFile.FactionTypes.Individual)
            {
                o.Great = fd.name;
                o.Court = Above(fd);
                o.Title = fd.name + (o.Court.Length > 0 ? " of " + o.Court : "");
            }
            if (o.Title.Length == 0 && o.HasWork)
                o.Title = "Somebody with paid work to give";
        }

        /// <summary>True when the game still holds a task this person has not offered yet.</summary>
        static bool WorkWaits(int nameSeed)
        {
            TalkManager tm = GameManager.Instance.TalkManager;
            if (tm == null || WorkField == null)
                return false;
            var work = WorkField.GetValue(tm) as Dictionary<int, TalkManager.NpcWorkEntry>;
            return work != null && work.ContainsKey(nameSeed);
        }

        /// <summary>The names above a great person: their court, people or province.</summary>
        static string Above(FactionFile.FactionData fd)
        {
            var names = new List<string>();
            int parent = fd.parent, guard = 0;
            FactionFile.FactionData up;
            while (parent != 0 && guard++ < 4 && GameManager.Instance.PlayerEntity.FactionData.GetFactionData(parent, out up))
            {
                if (!string.IsNullOrEmpty(up.name) && !names.Contains(up.name))
                    names.Add(up.name);
                parent = up.parent;
            }
            return string.Join(", ", names.ToArray());
        }

        static string HouseName(FactionFile.GuildGroups group, int buildingFaction, string buildingName)
        {
            try
            {
                // Reason: a guild object made for the asking knows its own name whether or not the player belongs.
                IGuild g = GameManager.Instance.GuildManager.JoinGuild(group, buildingFaction);
                string n = g != null ? g.GetGuildName() : "";
                if (!string.IsNullOrEmpty(n) && n != "unknown-guild")
                    return n;
            }
            catch (System.Exception)
            {
            }
            return string.IsNullOrEmpty(buildingName) ? "this hall" : buildingName;
        }

        /// <summary>The post in a few words, as a title.</summary>
        public static string Post(GuildServices s)
        {
            switch (s)
            {
                case GuildServices.Quests: return "Quest giver";
                case GuildServices.Training: return "Trainer";
                case GuildServices.Repair: return "Smith";
                case GuildServices.Identify: return "Identifier of magic items";
                case GuildServices.Donate: return "Keeper of the offerings";
                case GuildServices.CureDisease: return "Healer of diseases";
                case GuildServices.BuyPotions: return "Potion seller";
                case GuildServices.MakePotions: return "Keeper of the potion bench";
                case GuildServices.BuySpells:
                case GuildServices.BuySpellsMages: return "Spell seller";
                case GuildServices.MakeSpells: return "Keeper of the spell maker";
                case GuildServices.BuyMagicItems: return "Seller of magic items";
                case GuildServices.MakeMagicItems: return "Keeper of the item maker";
                case GuildServices.SellMagicItems: return "Buyer of magic items";
                case GuildServices.Teleport: return "Teleporter";
                case GuildServices.DaedraSummoning: return "Summoner of Daedra";
                case GuildServices.Spymaster: return "Spymaster";
                case GuildServices.BuySoulgems: return "Seller of soul gems";
                case GuildServices.ReceiveArmor: return "Armourer of the order";
                case GuildServices.ReceiveHouse: return "Seneschal";
            }
            return "Officer";
        }

        /// <summary>What that post does, said to the person holding it.</summary>
        public static string Duty(GuildServices s)
        {
            switch (s)
            {
                case GuildServices.Quests: return "you hand out the house's paid tasks (its quests) and you are the one who receives the report and pays when a task is done";
                case GuildServices.Training: return "you train people in the house's skills for a fee";
                case GuildServices.Repair: return "you repair arms and armour for a fee";
                case GuildServices.Identify: return "you identify magic items for a fee";
                case GuildServices.Donate: return "you take offerings of gold for the temple";
                case GuildServices.CureDisease: return "you cure diseases";
                case GuildServices.BuyPotions: return "you sell potions";
                case GuildServices.MakePotions: return "you keep the bench where people mix their own potions";
                case GuildServices.BuySpells:
                case GuildServices.BuySpellsMages: return "you sell spells";
                case GuildServices.MakeSpells: return "you keep the spell maker, where people build their own spells";
                case GuildServices.BuyMagicItems: return "you sell magic items";
                case GuildServices.MakeMagicItems: return "you keep the item maker, where people enchant their own items";
                case GuildServices.SellMagicItems: return "you buy magic items";
                case GuildServices.Teleport: return "you send people to far towns by magic for a fee";
                case GuildServices.DaedraSummoning: return "you summon Daedra princes for a great fee";
                case GuildServices.Spymaster: return "you are the spymaster and trade in what is known";
                case GuildServices.BuySoulgems: return "you sell soul gems";
                case GuildServices.ReceiveArmor: return "you hand a knight of the order the armour their rank has earned";
                case GuildServices.ReceiveHouse: return "you grant a knight of high rank the house the order owes them";
            }
            return "you serve the house";
        }

        /// <summary>
        /// The office of somebody the game stands in a building, known from the two faction numbers alone
        /// (the census has no body to look at). Empty when they hold none.
        /// </summary>
        public static string TitleFor(int npcFaction, int buildingFaction)
        {
            try
            {
                if (npcFaction == 0 || !Services.HasGuildService(npcFaction))
                    return "";
                FactionFile.FactionData fd, bfd;
                if (!GameManager.Instance.PlayerEntity.FactionData.GetFactionData(npcFaction, out fd))
                    return "";
                FactionFile.GuildGroups group = FactionFile.GuildGroups.None;
                string name = "";
                if (buildingFaction != 0 && GameManager.Instance.PlayerEntity.FactionData.GetFactionData(buildingFaction, out bfd))
                {
                    group = (FactionFile.GuildGroups)bfd.ggroup;
                    name = bfd.name;
                }
                if (group == FactionFile.GuildGroups.None)
                    group = (FactionFile.GuildGroups)fd.ggroup;
                return Post(Services.GetService((GuildNpcServices)npcFaction)) + " of " + HouseName(group, buildingFaction, name);
            }
            catch (System.Exception)
            {
                return "";
            }
        }

        /// <summary>Writes the office on the person's record so they hold it whether or not the player is in the room.</summary>
        public static bool Stamp(NpcProfile p, string title)
        {
            if (p == null || string.IsNullOrEmpty(title) || p.Office == title)
                return false;
            p.Office = title;
            // Reason: "Townsperson" on a guild's quest giver was the reason he did not know what he was (user report).
            if (string.IsNullOrEmpty(p.Role) || p.Role == "Townsperson" || p.Role == "Resident" || p.Role.StartsWith("Member of ") ||
                p.Role.StartsWith("Works at the ") || p.Role == "Notable person")
                p.Role = title;
            NpcProfileStore.MarkDirty();
            return true;
        }
    }
}
