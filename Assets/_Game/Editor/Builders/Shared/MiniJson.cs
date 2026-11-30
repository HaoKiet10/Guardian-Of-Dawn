using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GuardianOfDawn.Editor
{
    // A small JSON reader for the map layout files. Unity's JsonUtility cannot read their nested
    // arrays ([[x, y], ...]), and the project has no JSON package referenced by the editor assembly.
    // Objects become Dictionary<string, object>, arrays List<object>, numbers double.
    public static class MiniJson
    {
        public static object Parse(string json)
        {
            int index = 0;
            object value = ReadValue(json, ref index);
            SkipSpace(json, ref index);
            if (index != json.Length) throw Error(json, index, "unexpected text after the value");
            return value;
        }

        private static object ReadValue(string json, ref int index)
        {
            SkipSpace(json, ref index);
            if (index >= json.Length) throw Error(json, index, "unexpected end");
            char c = json[index];
            switch (c)
            {
                case '{': return ReadObject(json, ref index);
                case '[': return ReadArray(json, ref index);
                case '"': return ReadString(json, ref index);
                case 't': Expect(json, ref index, "true"); return true;
                case 'f': Expect(json, ref index, "false"); return false;
                case 'n': Expect(json, ref index, "null"); return null;
                default: return ReadNumber(json, ref index);
            }
        }

        private static Dictionary<string, object> ReadObject(string json, ref int index)
        {
            var result = new Dictionary<string, object>();
            index++;
            SkipSpace(json, ref index);
            if (json[index] == '}')
            {
                index++;
                return result;
            }
            while (true)
            {
                SkipSpace(json, ref index);
                string key = ReadString(json, ref index);
                SkipSpace(json, ref index);
                if (json[index] != ':') throw Error(json, index, "expected ':'");
                index++;
                result[key] = ReadValue(json, ref index);
                SkipSpace(json, ref index);
                char c = json[index++];
                if (c == '}') return result;
                if (c != ',') throw Error(json, index - 1, "expected ',' or '}'");
            }
        }

        private static List<object> ReadArray(string json, ref int index)
        {
            var result = new List<object>();
            index++;
            SkipSpace(json, ref index);
            if (json[index] == ']')
            {
                index++;
                return result;
            }
            while (true)
            {
                result.Add(ReadValue(json, ref index));
                SkipSpace(json, ref index);
                char c = json[index++];
                if (c == ']') return result;
                if (c != ',') throw Error(json, index - 1, "expected ',' or ']'");
            }
        }

        private static string ReadString(string json, ref int index)
        {
            if (json[index] != '"') throw Error(json, index, "expected a string");
            index++;
            var text = new StringBuilder();
            while (true)
            {
                char c = json[index++];
                if (c == '"') return text.ToString();
                if (c != '\\')
                {
                    text.Append(c);
                    continue;
                }
                char escaped = json[index++];
                switch (escaped)
                {
                    case 'n': text.Append('\n'); break;
                    case 't': text.Append('\t'); break;
                    case 'r': text.Append('\r'); break;
                    case 'b': text.Append('\b'); break;
                    case 'f': text.Append('\f'); break;
                    case 'u':
                        text.Append((char)int.Parse(json.Substring(index, 4), NumberStyles.HexNumber));
                        index += 4;
                        break;
                    default: text.Append(escaped); break;
                }
            }
        }

        private static double ReadNumber(string json, ref int index)
        {
            int start = index;
            while (index < json.Length && "+-0123456789.eE".IndexOf(json[index]) >= 0) index++;
            if (index == start) throw Error(json, index, "unexpected character");
            return double.Parse(json.Substring(start, index - start), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static void Expect(string json, ref int index, string word)
        {
            if (string.CompareOrdinal(json, index, word, 0, word.Length) != 0) throw Error(json, index, "expected " + word);
            index += word.Length;
        }

        private static void SkipSpace(string json, ref int index)
        {
            while (index < json.Length && char.IsWhiteSpace(json[index])) index++;
        }

        private static Exception Error(string json, int index, string message)
        {
            return new FormatException("JSON " + message + " at character " + index);
        }
    }
}
