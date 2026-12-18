using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

internal partial class Program
{
    private static string Searchable(string value)
    {
        string clean = new string(value.Normalize(NormalizationForm.FormD)
            .Where(ch => CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark).ToArray());
        return Regex.Replace(clean.ToLowerInvariant(), @"[^\p{L}\p{N}]+", " ").Trim();
    }

    private static string LibraryHomePreference(string text)
    {
        if (text.Trim() == "instalados") return "instalados";
        string line = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault(x => x.StartsWith("inicio=", StringComparison.Ordinal));
        return line?.Substring("inicio=".Length) ?? "todos";
    }

    private static void SaveLibraryPreferences(string path, string initialHome, bool? compact, bool? returnFocus = null)
    {
        LibraryUserState.Update(path, current =>
        {
            string home = initialHome ?? LibraryHomePreference(current);
            bool list = compact ?? current.Contains("vista=lista");
            bool returnAfterPlay = returnFocus ?? current.Contains("volverAlCerrar=si");
            return "inicio=" + home + Environment.NewLine
                + "vista=" + (list ? "lista" : "portadas") + Environment.NewLine
                + "volverAlCerrar=" + (returnAfterPlay ? "si" : "no") + Environment.NewLine;
        });
    }
}
