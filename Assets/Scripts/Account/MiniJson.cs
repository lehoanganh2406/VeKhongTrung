using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace VeCuChiTay.Account
{
    /// <summary>
    /// JSON tối giản (JsonUtility không làm được Dictionary): Parse → Dictionary&lt;string, object&gt; / List&lt;object&gt; /
    /// double / string / bool / null; Serialize ngược lại. Dùng cho payload RPC tài khoản và đồng bộ tiến độ.
    /// </summary>
    public static class MiniJson
    {
        public static object Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            int i = 0;
            var v = ParseValue(json, ref i);
            return v;
        }

        public static Dictionary<string, object> ParseObject(string json) => Parse(json) as Dictionary<string, object> ?? new Dictionary<string, object>();

        static void Skip(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        static object ParseValue(string s, ref int i)
        {
            Skip(s, ref i);
            if (i >= s.Length) throw new FormatException("JSON hết đột ngột");
            char c = s[i];
            if (c == '{') return ParseObj(s, ref i);
            if (c == '[') return ParseArr(s, ref i);
            if (c == '"') return ParseStr(s, ref i);
            if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (s.Length - i >= 5 && string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            int start = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            return double.Parse(s.Substring(start, i - start), CultureInfo.InvariantCulture);
        }

        static Dictionary<string, object> ParseObj(string s, ref int i)
        {
            var d = new Dictionary<string, object>();
            i++;
            Skip(s, ref i);
            if (s[i] == '}') { i++; return d; }
            while (true)
            {
                Skip(s, ref i);
                string k = ParseStr(s, ref i);
                Skip(s, ref i);
                i++;   // :
                d[k] = ParseValue(s, ref i);
                Skip(s, ref i);
                if (s[i] == ',') { i++; continue; }
                i++;   // }
                return d;
            }
        }

        static List<object> ParseArr(string s, ref int i)
        {
            var l = new List<object>();
            i++;
            Skip(s, ref i);
            if (s[i] == ']') { i++; return l; }
            while (true)
            {
                l.Add(ParseValue(s, ref i));
                Skip(s, ref i);
                if (s[i] == ',') { i++; continue; }
                i++;
                return l;
            }
        }

        static string ParseStr(string s, ref int i)
        {
            var sb = new StringBuilder();
            i++;
            while (s[i] != '"')
            {
                char c = s[i++];
                if (c != '\\') { sb.Append(c); continue; }
                char e = s[i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u': sb.Append((char)Convert.ToInt32(s.Substring(i, 4), 16)); i += 4; break;
                    default: sb.Append(e); break;
                }
            }
            i++;
            return sb.ToString();
        }

        public static string Serialize(object o)
        {
            var sb = new StringBuilder();
            Write(sb, o);
            return sb.ToString();
        }

        static void Write(StringBuilder sb, object o)
        {
            switch (o)
            {
                case null: sb.Append("null"); return;
                case string s: WriteStr(sb, s); return;
                case bool b: sb.Append(b ? "true" : "false"); return;
                case IDictionary d:
                    sb.Append('{');
                    bool first = true;
                    foreach (DictionaryEntry e in d)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        WriteStr(sb, e.Key.ToString());
                        sb.Append(':');
                        Write(sb, e.Value);
                    }
                    sb.Append('}');
                    return;
                case IEnumerable list:
                    sb.Append('[');
                    bool f = true;
                    foreach (var x in list) { if (!f) sb.Append(','); f = false; Write(sb, x); }
                    sb.Append(']');
                    return;
                case float fl: sb.Append(fl.ToString("R", CultureInfo.InvariantCulture)); return;
                case double db: sb.Append(db.ToString("R", CultureInfo.InvariantCulture)); return;
                case IFormattable n: sb.Append(n.ToString(null, CultureInfo.InvariantCulture)); return;
                default: WriteStr(sb, o.ToString()); return;
            }
        }

        static void WriteStr(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        // Tiện ích đọc giá trị
        public static string Str(Dictionary<string, object> d, string k, string def = "") => d != null && d.TryGetValue(k, out var v) && v != null ? v.ToString() : def;
        public static long Long(Dictionary<string, object> d, string k, long def = 0) => d != null && d.TryGetValue(k, out var v) && v is double x ? (long)x : def;
        public static int Int(Dictionary<string, object> d, string k, int def = 0) => (int)Long(d, k, def);
        public static bool Bool(Dictionary<string, object> d, string k, bool def = false) => d != null && d.TryGetValue(k, out var v) && v is bool b ? b : def;
        public static Dictionary<string, object> Obj(Dictionary<string, object> d, string k) => d != null && d.TryGetValue(k, out var v) ? v as Dictionary<string, object> : null;
        public static List<object> Arr(Dictionary<string, object> d, string k) => d != null && d.TryGetValue(k, out var v) ? v as List<object> : null;
    }
}
