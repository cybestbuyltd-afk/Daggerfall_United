// NPC Minds - honesty / hard-times helpers (split from NpcEconomy for the 500-line cap).
namespace NpcMinds
{
    public static class NpcHonesty
    {
        /// <summary>Tempted to steal: dishonest nature AND hard times - poverty alone is not enough.</summary>
        public static bool Tempted(NpcProfile p)
        {
            if (p.Occupation == "thief")
                return true;
            LifeState l = NpcSimStore.Life(p);
            bool hard = p.Gold < 10 && (l.IdleDays >= 3 || l.Hunger >= 70);
            return hard && (l.Honesty < 35 || ((p.Personality ?? "").Contains("greedy") && l.Honesty < 55));
        }

        public static void Doing(LifeState l, string what, string why)
        {
            l.Doing = what;
            l.Why = why;
        }
    }
}
