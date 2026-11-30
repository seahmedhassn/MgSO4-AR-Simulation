#if MGSO4_READY
using System.Collections.Generic;
using System.Text;

namespace MgSO4AR
{
    /// <summary>
    /// Minimal parser for flat JSON objects of strings: {"English": "Arabic", ...}.
    /// Handles the escapes \" \\ \/ \b \f \n \r \t and \uXXXX (including surrogate pairs).
    /// Non-string values are skipped. Used by L10n at runtime and by the editor table importer.
    /// </summary>
    public static class FlatJson
    {
        public static Dictionary<string, string> Parse(string json, List<string> errors = null)
        {
            var map = new Dictionary<string, string>();
            if (string.IsNullOrEmpty(json)) return map;
            int i = 0, n = json.Length;
            if (n > 0 && json[0] == '\uFEFF') i = 1;   // byte order mark
            SkipWs(json, ref i);
            if (i >= n || json[i] != '{') { errors?.Add("not a JSON object"); return map; }
            i++;
            while (true)
            {
                SkipWs(json, ref i);
                if (i >= n) { errors?.Add("unexpected end of file"); break; }
                if (json[i] == '}') break;
                if (json[i] == ',') { i++; continue; }
                if (json[i] != '"') { errors?.Add("expected a key at " + i); break; }
                string key = ReadString(json, ref i, errors);
                SkipWs(json, ref i);
                if (i >= n || json[i] != ':') { errors?.Add("expected ':' at " + i); break; }
                i++;
                SkipWs(json, ref i);
                if (i < n && json[i] == '"')
                {
                    string val = ReadString(json, ref i, errors);
                    if (key != null && val != null) map[key] = val;
                }
                else SkipValue(json, ref i);
            }
            return map;
        }

        static void SkipWs(string s, ref int i)
        {
            while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\n' || s[i] == '\r')) i++;
        }

        static void SkipValue(string s, ref int i)
        {
            int depth = 0;
            while (i < s.Length)
            {
                char c = s[i];
                if (c == '"') { ReadString(s, ref i, null); continue; }
                if (c == '{' || c == '[') depth++;
                else if (c == '}' || c == ']') { if (depth == 0) return; depth--; }
                else if (c == ',' && depth == 0) return;
                i++;
            }
        }

        /// <summary>Reads a quoted string starting at s[i] == '"'; leaves i after the closing quote.</summary>
        static string ReadString(string s, ref int i, List<string> errors)
        {
            var sb = new StringBuilder();
            i++; // opening quote
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= s.Length) break;
                char e = s[i++];
                switch (e)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (i + 4 <= s.Length && TryHex(s, i, out int code)) { sb.Append((char)code); i += 4; }
                        else errors?.Add("bad \\u escape at " + i);
                        break;
                    default: sb.Append(e); break;
                }
            }
            errors?.Add("unterminated string");
            return sb.ToString();
        }

        static bool TryHex(string s, int at, out int code)
        {
            code = 0;
            for (int k = 0; k < 4; k++)
            {
                char c = s[at + k];
                int v = c >= '0' && c <= '9' ? c - '0' : c >= 'a' && c <= 'f' ? c - 'a' + 10 : c >= 'A' && c <= 'F' ? c - 'A' + 10 : -1;
                if (v < 0) return false;
                code = code * 16 + v;
            }
            return true;
        }
    }
}
#endif
