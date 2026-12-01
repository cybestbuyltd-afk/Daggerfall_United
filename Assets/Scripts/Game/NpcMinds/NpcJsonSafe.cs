// NPC Minds - reading the AI's JSON without ever throwing. The JSON reader throws (it does not just fail) when an
// object names a field twice, and a model now and then does: {"taught":"", ... ,"taught":"Trading"}. Thrown inside
// the answer callback, that left the talk line "still thinking" for the rest of the session. Here such an answer is
// read anyway - each field once, a later value replacing an earlier one unless the later one says nothing - and
// anything else unreadable is a plain "no", never an exception.
using System;
using System.Collections.Generic;
using System.Text;
using FullSerializer;

namespace NpcMinds
{
    public static class NpcJsonSafe
    {
        /// <summary>True when the text was read as JSON (data is set); false - never an exception - when it cannot be.</summary>
        public static bool Parse(string json, out fsData data)
        {
            data = null;
            try
            {
                if (fsJsonParser.Parse(json ?? "", out data).Succeeded && data != null)
                    return true;
            }
            catch (Exception)
            {
                // a field named twice - read below
            }
            try
            {
                string once = Once(json ?? "");
                bool ok = once != null && fsJsonParser.Parse(once, out data).Succeeded && data != null;
                // #region agent log
                NpcHandover.Dbg("H276", "json read again", "{\"ok\":" + NpcHandover.B(ok) + ",\"length\":" + (json ?? "").Length + "}");
                // #endregion
                if (!ok)
                    data = null;
                return ok;
            }
            catch (Exception)
            {
                data = null;
                return false;
            }
        }

        /// <summary>The same JSON with every field of every object written once; null when the text is not JSON.</summary>
        public static string Once(string json)
        {
            int i = 0;
            var sb = new StringBuilder();
            return Val(json, ref i, sb) ? sb.ToString() : null;
        }

        static void Space(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i]))
                i++;
        }

        static bool Val(string s, ref int i, StringBuilder sb)
        {
            Space(s, ref i);
            if (i >= s.Length)
                return false;
            char c = s[i];
            if (c == '{') return Obj(s, ref i, sb);
            if (c == '[') return Arr(s, ref i, sb);
            if (c == '"') return Str(s, ref i, sb);
            int start = i;
            while (i < s.Length && s[i] != ',' && s[i] != '}' && s[i] != ']' && !char.IsWhiteSpace(s[i]))
                i++;
            sb.Append(s, start, i - start);
            return i > start;
        }

        static bool Str(string s, ref int i, StringBuilder sb)
        {
            int start = i++;
            while (i < s.Length && s[i] != '"')
                i += s[i] == '\\' ? 2 : 1;
            if (i >= s.Length)
                return false;
            i++;
            sb.Append(s, start, i - start);
            return true;
        }

        static bool Arr(string s, ref int i, StringBuilder sb)
        {
            sb.Append('[');
            i++;
            for (int n = 0; ; n++)
            {
                Space(s, ref i);
                if (i < s.Length && s[i] == ']') { i++; break; }
                if (n > 0)
                    sb.Append(',');
                if (!Val(s, ref i, sb))
                    return false;
                Space(s, ref i);
                if (i < s.Length && s[i] == ',') { i++; continue; }
                if (i < s.Length && s[i] == ']') { i++; break; }
                return false;
            }
            sb.Append(']');
            return true;
        }

        static bool Obj(string s, ref int i, StringBuilder sb)
        {
            var keys = new List<string>();
            var values = new List<string>();
            i++;
            while (true)
            {
                Space(s, ref i);
                if (i < s.Length && s[i] == '}') { i++; break; }
                var key = new StringBuilder();
                if (i >= s.Length || s[i] != '"' || !Str(s, ref i, key))
                    return false;
                Space(s, ref i);
                if (i >= s.Length || s[i] != ':')
                    return false;
                i++;
                var val = new StringBuilder();
                if (!Val(s, ref i, val))
                    return false;
                string k = key.ToString(), v = val.ToString();
                int at = keys.IndexOf(k);
                if (at < 0)
                {
                    keys.Add(k);
                    values.Add(v);
                }
                // Reason: the second time a field is written is the model making up its mind - unless it says nothing.
                else if (v != "\"\"" && v != "null" && v != "{}" && v != "[]")
                    values[at] = v;
                Space(s, ref i);
                if (i < s.Length && s[i] == ',') { i++; continue; }
                if (i < s.Length && s[i] == '}') { i++; break; }
                return false;
            }
            sb.Append('{');
            for (int n = 0; n < keys.Count; n++)
                sb.Append(n > 0 ? "," : "").Append(keys[n]).Append(':').Append(values[n]);
            sb.Append('}');
            return true;
        }
    }
}
