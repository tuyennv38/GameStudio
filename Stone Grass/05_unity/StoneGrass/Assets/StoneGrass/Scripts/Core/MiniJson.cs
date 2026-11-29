// Tiny JSON parser that keeps numbers as double (JsonUtility only gives float, which would break
// bit-for-bit parity with the three.js build). Objects -> Dictionary<string, object>, arrays -> List<object>.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace StoneGrass
{
    public static class MiniJson
    {
        public static object Parse(string text)
        {
            int i = 0;
            var v = ReadValue(text, ref i);
            return v;
        }

        private static void Skip(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        private static object ReadValue(string s, ref int i)
        {
            Skip(s, ref i);
            char c = s[i];
            if (c == '{') return ReadObject(s, ref i);
            if (c == '[') return ReadArray(s, ref i);
            if (c == '"') return ReadString(s, ref i);
            if (s.Substring(i, Math.Min(4, s.Length - i)) == "true") { i += 4; return true; }
            if (s.Substring(i, Math.Min(5, s.Length - i)) == "false") { i += 5; return false; }
            if (s.Substring(i, Math.Min(4, s.Length - i)) == "null") { i += 4; return null; }
            int start = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            return double.Parse(s.Substring(start, i - start), CultureInfo.InvariantCulture);
        }

        private static Dictionary<string, object> ReadObject(string s, ref int i)
        {
            var d = new Dictionary<string, object>();
            i++; Skip(s, ref i);
            if (s[i] == '}') { i++; return d; }
            while (true)
            {
                Skip(s, ref i);
                string key = ReadString(s, ref i);
                Skip(s, ref i); i++; // ':'
                d[key] = ReadValue(s, ref i);
                Skip(s, ref i);
                if (s[i] == ',') { i++; continue; }
                i++; return d; // '}'
            }
        }

        private static List<object> ReadArray(string s, ref int i)
        {
            var l = new List<object>();
            i++; Skip(s, ref i);
            if (s[i] == ']') { i++; return l; }
            while (true)
            {
                l.Add(ReadValue(s, ref i));
                Skip(s, ref i);
                if (s[i] == ',') { i++; continue; }
                i++; return l; // ']'
            }
        }

        private static string ReadString(string s, ref int i)
        {
            var sb = new StringBuilder();
            i++; // opening quote
            while (s[i] != '"')
            {
                if (s[i] == '\\')
                {
                    i++;
                    char e = s[i];
                    if (e == 'n') sb.Append('\n'); else if (e == 't') sb.Append('\t');
                    else if (e == 'u') { sb.Append((char)Convert.ToInt32(s.Substring(i + 1, 4), 16)); i += 4; }
                    else sb.Append(e);
                }
                else sb.Append(s[i]);
                i++;
            }
            i++; return sb.ToString();
        }

        // helpers
        public static Dictionary<string, object> Obj(object o) { return o as Dictionary<string, object>; }
        public static List<object> Arr(object o) { return o as List<object>; }
        public static double Num(Dictionary<string, object> d, string k, double def = 0) { return d != null && d.TryGetValue(k, out var v) && v is double x ? x : def; }
        public static string Str(Dictionary<string, object> d, string k, string def = "") { return d != null && d.TryGetValue(k, out var v) && v is string x ? x : def; }
        public static bool Bool(Dictionary<string, object> d, string k, bool def = false) { return d != null && d.TryGetValue(k, out var v) && v is bool x ? x : def; }
    }
}
