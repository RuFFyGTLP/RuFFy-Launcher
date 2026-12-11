using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

internal static class DiagnosticCredentialText
{
    private const string Names = @"(?:api[-_ ]?key|x[-_ ]?webapi[-_ ]?key|authorization|password|contrase(?:ñ|n)a|(?:access[-_ ]?|refresh[-_ ]?|session[-_ ]?)?token|client[-_ ]?secret|secret|(?:set[-_ ]?)?cookie)";
    private const string Value = @"(?:""(?:\\.|[^""\\])*""|'(?:\\.|[^'\\])*'|[^\s,;&""']+)";
    private const RegexOptions Flags = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private static readonly Regex Assignment = new Regex(@"(?<![\w-])(?<key>" + Names + @")\b[""']?\s*[:=]\s*(?:bearer\s+|basic\s+)?" + Value, Flags);
    private static readonly Regex Option = new Regex(@"(?<![\w-])--(?<key>" + Names + @")\b[""']?(?:[:=]|\s+)\s*(?:bearer\s+|basic\s+)?" + Value, Flags);
    private static readonly Regex CredentialsInHeader = new Regex(@"\b(?:bearer|basic)\s+[A-Za-z0-9._~+/-]{8,}=*", Flags);
    private static readonly Regex CookieHeader = new Regex(@"\b(?<key>(?:set[-_ ]?)?cookie)\s*:[^\r\n]+", Flags);
    private static readonly Regex UriCredentials = new Regex(@"\b(?<scheme>https?://)[^/@\s:]+:[^/@\s]+@", Flags);
    private static readonly Regex Name = new Regex(@"\A(?:--)?(?:" + Names + @")\z", Flags);

    internal static string Redact(string value)
    {
        if (value == null) return null;
        static string Replace(string text)
        {
            text = CookieHeader.Replace(text, "${key}=[omitido]");
            text = UriCredentials.Replace(text, "${scheme}[credencial omitida]@");
            text = Option.Replace(text, "${key}=[omitido]");
            text = Assignment.Replace(text, "${key}=[omitido]");
            return CredentialsInHeader.Replace(text, "[credencial omitida]");
        }

        string result = Replace(value);
        if (result.IndexOf('%') < 0)
            return result;

        string decoded = Uri.UnescapeDataString(result);
        string decodedResult = Replace(decoded);
        return decodedResult == decoded ? result : decodedResult;
    }

    internal static bool Contains(string value) => Redact(value) != value;

    internal static bool ContainsStructure(object node)
    {
        if (node is IDictionary<string, object> fields)
            return fields.Any(pair => Name.IsMatch(pair.Key.Trim()) || ContainsStructure(pair.Value));
        if (node is object[] items)
        {
            for (int i = 0; i < items.Length; i++)
            {
                if (ContainsStructure(items[i]))
                    return true;
                if (i + 1 < items.Length && items[i] is string option && option.StartsWith("--", StringComparison.Ordinal) &&
                    Name.IsMatch(option.Trim()) && items[i + 1] is string)
                    return true;
            }
        }
        return node is string text && Contains(text);
    }
}
