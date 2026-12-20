using System;
using System.Text;
using System.Web.Script.Serialization;

namespace TsSuite.Shared
{
    public static class JsonHelper
    {
        private static JavaScriptSerializer CreateSerializer()
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            serializer.RecursionLimit = 100;
            return serializer;
        }

        public static string SerializePretty(object obj)
        {
            JavaScriptSerializer serializer = CreateSerializer();
            string raw = serializer.Serialize(obj);
            return FormatJson(raw);
        }

        public static T Deserialize<T>(string json)
        {
            JavaScriptSerializer serializer = CreateSerializer();
            return serializer.Deserialize<T>(json);
        }

        public static string FormatJson(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                return "";
            }

            StringBuilder sb = new StringBuilder(json.Length * 2);
            int indent = 0;
            bool inString = false;
            bool escaped = false;

            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];

                if (inString)
                {
                    sb.Append(ch);
                    if (escaped)
                    {
                        escaped = false;
                    }
                    else if (ch == '\\')
                    {
                        escaped = true;
                    }
                    else if (ch == '"')
                    {
                        inString = false;
                    }
                    continue;
                }

                if (char.IsWhiteSpace(ch))
                {
                    continue;
                }

                switch (ch)
                {
                    case '"':
                        inString = true;
                        sb.Append(ch);
                        break;
                    case '{':
                    case '[':
                        sb.Append(ch);
                        char nextNonWs = PeekNextNonWhitespace(json, i + 1);
                        if ((ch == '{' && nextNonWs == '}') || (ch == '[' && nextNonWs == ']'))
                        {
                            // Keep empty objects/arrays compact on one line
                        }
                        else
                        {
                            sb.Append(Environment.NewLine);
                            indent++;
                            AppendIndent(sb, indent);
                        }
                        break;
                    case '}':
                    case ']':
                        char prevNonWs = PeekPrevNonWhitespace(json, i - 1);
                        if ((ch == '}' && prevNonWs == '{') || (ch == ']' && prevNonWs == '['))
                        {
                            sb.Append(ch);
                        }
                        else
                        {
                            sb.Append(Environment.NewLine);
                            if (indent > 0)
                            {
                                indent--;
                            }
                            AppendIndent(sb, indent);
                            sb.Append(ch);
                        }
                        break;
                    case ',':
                        sb.Append(ch);
                        sb.Append(Environment.NewLine);
                        AppendIndent(sb, indent);
                        break;
                    case ':':
                        sb.Append(": ");
                        break;
                    default:
                        sb.Append(ch);
                        break;
                }
            }

            return sb.ToString();
        }

        private static char PeekNextNonWhitespace(string s, int start)
        {
            for (int i = start; i < s.Length; i++)
            {
                if (!char.IsWhiteSpace(s[i]))
                {
                    return s[i];
                }
            }
            return '\0';
        }

        private static char PeekPrevNonWhitespace(string s, int start)
        {
            for (int i = start; i >= 0; i--)
            {
                if (!char.IsWhiteSpace(s[i]))
                {
                    return s[i];
                }
            }
            return '\0';
        }

        private static void AppendIndent(StringBuilder sb, int indent)
        {
            for (int i = 0; i < indent; i++)
            {
                sb.Append("  ");
            }
        }
    }
}
