// NPC Minds - "give it to me": a thing an NPC made from the stranger's materials and kept in their goods is really
// handed over when the NPC hands it over - free, unless the NPC named a price in this talk (then it waits in the
// goods for sale). Before the reply the AI is only told what is true; the move happens when the reply is applied.
using System.Text.RegularExpressions;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcCraftGive
    {
        const RegexOptions I = RegexOptions.IgnoreCase;
        const string KeptMark = "in my goods";

        static readonly Regex AskGive = new Regex(@"\b(give|hand|pass)\s+(it|me|them|that|this|the|over)\b|\b(didn'?t|did\s+not|never|still)\s+(give|gave|hand\w*|get|got)\b|" +
            @"\bwhere\s+is\s+(it|my|the)\b|\b(can|could|may)\s+i\s+(have|get|take)\s+(it|the|my|that)\b|\bstill\s+(you\s+)?ha(ve|s)\s+it\b", I);
        static readonly Regex Free = new Regex(@"\b(free|won'?t\s+charge|will\s+not\s+charge|no\s+charge|not\s+charg\w*|didn'?t\s+ask\s+for\s+gold|no\s+gold|share|gift|for\s+you|yours)\b", I);
        static readonly Regex Price = new Regex(@"\b\d+\s*(gold|septims?|coins?|crowns?)\b|\b(costs?|price|pay\s+me|that'?ll\s+be)\b", I);

        /// <summary>Before the reply: what this NPC made and kept, when the player asks for it. Returns the prompt truth, or "".</summary>
        public static string Truth(NpcProfile p, string playerLine)
        {
            if (p == null || string.IsNullOrEmpty(playerLine) || !AskGive.IsMatch(playerLine))
                return "";
            int at;
            string made;
            string name = Kept(p, out made, out at);
            if (name == null)
                return "";
            // Reason: a price the NPC set in this talk stands; otherwise what was made from the stranger's things is theirs.
            if (Priced(p))
                return "\n(The truth the game knows: the " + name + " you made is in your goods, for the price you named - the stranger buys it from " +
                       "your goods (\"Show me your goods\"). Never say you handed it over. " + NpcBrain.GameTag + ")";
            return "\n(The truth the game knows: the " + name + " you made from the stranger's things is in your goods and is theirs by right. " +
                   "If you hand it over now, set meaning.gives_item to \"" + name + "\" - the game moves it into their pack; never say you still " +
                   "have it or that it costs gold. " + NpcBrain.GameTag + ")";
        }

        /// <summary>
        /// After the reply (typed talk only): the kept thing goes to the player when the AI says the NPC hands it over
        /// (meaning.gives_item) - without a judged meaning, when the player's line asks for it. Returns a game line, or "".
        /// </summary>
        public static string Settle(NpcProfile p, string playerLine)
        {
            if (p == null || !NpcShop.TalkTurn)
                return "";
            bool judged = NpcMeaning.Judged;
            string gives = NpcMeaning.Now.GivesItem;
            if (judged ? gives.Length == 0 : string.IsNullOrEmpty(playerLine) || !AskGive.IsMatch(playerLine))
                return "";
            int at;
            string made;
            string name = Kept(p, out made, out at);
            bool named = name != null && (!judged || NpcGoods.Shared(gives, name) > 0);
            // #region agent log
            if (judged)
                NpcHandover.Dbg("H47", "crafted give judged", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"givesItem\":" + NpcHandover.Q(gives) +
                    ",\"kept\":" + NpcHandover.Q(name) + ",\"named\":" + NpcHandover.B(named) + "}");
            // #endregion
            if (!named)
                return "";
            if (Priced(p))
                return judged ? "(The " + name + " waits in " + p.Name + "'s goods for the price they named - nothing changed hands.)" : "";
            DaggerfallWorkshop.Game.Items.DaggerfallUnityItem item = NpcGoods.Create(p.Goods[at]);
            if (item == null)
                return "";
            p.Goods.RemoveAt(at);
            GameManager.Instance.PlayerEntity.Items.AddItem(item);
            NpcOwnWordKeep.Gave(p, name);
            p.Memories.Remove(made);
            NpcProfileStore.AddMemory(p, NpcCraft.MadePrefix + name + " from the stranger's things and gave it to them.");
            NpcProfileStore.AddChat(p, "Game note", p.Name + " really handed the stranger the " + name + ".");
            NpcProfileStore.MarkDirty();
            if (judged)
                NpcMeaning.Now.GivesItem = "";
            // #region agent log
            NpcHandover.Dbg("H39", "crafted handed over", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"item\":" + NpcHandover.Q(name) + "}");
            // #endregion
            return "(" + p.Name + " gives you the " + name + ". It is in your pack.)";
        }

        /// <summary>The name of the last thing this NPC made and keeps in their goods (with its note and goods index), or null.</summary>
        static string Kept(NpcProfile p, out string made, out int at)
        {
            at = -1;
            made = p.Memories.FindLast(m => m.StartsWith(NpcCraft.MadePrefix) && m.Contains(KeptMark));
            if (made == null)
                return null;
            int from = NpcCraft.MadePrefix.Length, to = made.IndexOf(" from the ", from);
            string name = to > from ? made.Substring(from, to - from) : "";
            at = p.Goods.FindIndex(k => NpcGoods.NameOf(k) == name);
            return name.Length == 0 || at < 0 ? null : name;
        }

        /// <summary>The NPC named a price for it in this talk (and did not call it free).</summary>
        static bool Priced(NpcProfile p)
        {
            string said = NpcLines(p);
            return Price.IsMatch(said) && !Free.IsMatch(said);
        }

        static string NpcLines(NpcProfile p)
        {
            var sb = new System.Text.StringBuilder();
            string me = p.Name + ": ";
            for (int i = System.Math.Max(0, p.Chat.Count - 12); i < p.Chat.Count; i++)
                if (p.Chat[i].StartsWith(me))
                    sb.Append(p.Chat[i]).Append(' ');
            return sb.ToString();
        }
    }
}
