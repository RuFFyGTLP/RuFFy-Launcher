using System;
using System.Collections.Generic;
using System.Linq;

internal sealed class ArcadeSearch
{
    private readonly Dictionary<string, Document> documents;

    private sealed class Document
    {
        public string Title;
        public string[] Aliases;
        public string Other;
    }

    public ArcadeSearch(IEnumerable<Entry> entries, Func<string, string> normalize, Func<Entry, string> extras)
    {
        documents = entries.ToDictionary(entry => entry.id, entry => new Document
        {
            Title = normalize(entry.title),
            Aliases = (entry.aliases ?? Array.Empty<string>()).Select(normalize).Where(alias => alias.Length != 0).ToArray(),
            Other = normalize(extras(entry))
        }, StringComparer.OrdinalIgnoreCase);
    }

    public int Rank(Entry entry, string query, string[] words)
    {
        if (words.Length == 0) return 0;
        Document doc = documents[entry.id];
        if (doc.Title == query) return 0;
        if (doc.Title.StartsWith(query + " ", StringComparison.Ordinal)) return 1;
        if (doc.Aliases.Contains(query, StringComparer.Ordinal)) return 2;
        if (doc.Aliases.Any(alias => alias.StartsWith(query + " ", StringComparison.Ordinal))) return 3;
        if (doc.Title.StartsWith(query, StringComparison.Ordinal)) return 4;
        if (words.All(word => doc.Title.Contains(word))) return 5;
        if (doc.Aliases.Any(alias => words.All(word => alias.Contains(word)))) return 6;
        return words.All(word => doc.Title.Contains(word) || doc.Other.Contains(word) ||
            doc.Aliases.Any(alias => alias.Contains(word))) ? 7 : Int32.MaxValue;
    }

    public int SuggestionRank(Entry entry, string[] words)
    {
        if (words.Length == 0 || !words.Any(word => word.Length >= 4))
            return Int32.MaxValue;

        Document doc = documents[entry.id];
        return new[] { doc.Title }.Concat(doc.Aliases)
            .Select(name => DistanceToWords(name, words)).DefaultIfEmpty(Int32.MaxValue).Min();
    }

    private static int DistanceToWords(string text, string[] words)
    {
        string[] parts = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        int score = 0;
        foreach (string word in words)
        {
            if (parts.Any(part => part.StartsWith(word, StringComparison.Ordinal)))
                continue;
            if (word.Length < 4 || !parts.Any(part => OneEdit(part, word)))
                return Int32.MaxValue;
            if (++score > 2)
                return Int32.MaxValue;
        }
        return score > 0 ? score : Int32.MaxValue;
    }

    private static bool OneEdit(string left, string right)
    {
        if (Math.Abs(left.Length - right.Length) > 1)
            return false;
        if (left.Length > right.Length)
            return OneEdit(right, left);

        int mismatch = 0;
        while (mismatch < left.Length && left[mismatch] == right[mismatch]) mismatch++;
        if (mismatch == left.Length)
            return true;
        if (left.Length != right.Length)
            return String.CompareOrdinal(left, mismatch, right, mismatch + 1, left.Length - mismatch) == 0;
        if (String.CompareOrdinal(left, mismatch + 1, right, mismatch + 1, left.Length - mismatch - 1) == 0)
            return true;
        return mismatch + 1 < left.Length && left[mismatch] == right[mismatch + 1] &&
            left[mismatch + 1] == right[mismatch] &&
            String.CompareOrdinal(left, mismatch + 2, right, mismatch + 2, left.Length - mismatch - 2) == 0;
    }

    public static void Verify()
    {
        var complete = new Entry { id = "exact", title = "zelda" };
        var prefix = new Entry { id = "prefix", title = "zelda adventure" };
        var alias = new Entry { id = "alias", title = "ocarina of time", aliases = new[] { "zelda" } };
        var extra = new Entry { id = "extra", title = "retro", system = "zelda" };
        var index = new ArcadeSearch(new[] { complete, prefix, alias, extra }, text => text, entry => entry.system ?? "");
        string[] direct = { "zelda" };
        int exactRank = index.Rank(complete, direct[0], direct);
        int prefixRank = index.Rank(prefix, direct[0], direct);
        int aliasRank = index.Rank(alias, direct[0], direct);
        int extraRank = index.Rank(extra, direct[0], direct);
        if (!(exactRank < prefixRank && prefixRank < aliasRank && aliasRank < extraRank) ||
            index.SuggestionRank(complete, new[] { "zedla" }) != 1 ||
            index.SuggestionRank(complete, new[] { "zzzzzz" }) != Int32.MaxValue)
            throw new InvalidOperationException("La prueba de relevancia, alias o sugerencias ha fallado.");
    }
}
