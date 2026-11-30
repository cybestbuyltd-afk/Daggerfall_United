// NPC Minds - shared readers for fields in parsed AI JSON replies (strings and whole numbers, given as numbers or text).
using System.Collections.Generic;

namespace NpcMinds
{
    public static class NpcJsonRead
    {
        public static string Str(Dictionary<string, FullSerializer.fsData> d, string key)
        {
            FullSerializer.fsData v;
            return d.TryGetValue(key, out v) && v != null && v.IsString ? v.AsString.Trim() : "";
        }

        /// <summary>Reason: models send counts as 3, 3.0 or "3" - all read as 3; anything else is 0.</summary>
        public static int Int(Dictionary<string, FullSerializer.fsData> d, string key)
        {
            FullSerializer.fsData v;
            if (!d.TryGetValue(key, out v) || v == null) return 0;
            if (v.IsInt64) return (int)v.AsInt64;
            if (v.IsDouble) return (int)v.AsDouble;
            int n;
            return v.IsString && int.TryParse(v.AsString, out n) ? n : 0;
        }
    }
}
