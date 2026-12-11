using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

internal sealed class ArcadeSearch
{
    private readonly Dictionary<string, Document> documents;
    private const int CacheVersion = 1;
    private const int MaximumIndexBytes = 24 * 1024 * 1024;
    public int ReindexedDocuments { get; }
    public int ReusedDocuments { get; }

    private sealed class Document
    {
        public string Stamp { get; set; }
        public string Title { get; set; }
        public string[] Aliases { get; set; }
        public string Other { get; set; }
    }

    private sealed class IndexSnapshot
    {
        public int Version { get; set; }
        public Dictionary<string, Document> Documents { get; set; }
    }

    public ArcadeSearch(IEnumerable<Entry> entries, Func<string, string> normalize,
        Func<Entry, string> extras, string cachePath = null)
    {
        Dictionary<string, Document> previous = ReadIndex(cachePath);
        documents = new Dictionary<string, Document>(StringComparer.OrdinalIgnoreCase);
        foreach (Entry entry in entries)
        {
            string title = entry.title ?? "";
            string other = extras(entry) ?? "";
            string[] aliases = entry.aliases ?? Array.Empty<string>();
            string stamp = cachePath == null ? null : ContentStamp(title, other, aliases);
            if (previous.TryGetValue(entry.id, out Document cached) && cached?.Stamp == stamp &&
                cached.Title != null && cached.Other != null && cached.Aliases != null && cached.Aliases.All(alias => alias != null))
            {
                documents.Add(entry.id, cached);
                ReusedDocuments++;
                continue;
            }

            documents.Add(entry.id, new Document
            {
                Stamp = stamp,
                Title = normalize(title),
                Aliases = aliases.Select(alias => normalize(alias ?? "")).Where(alias => alias.Length != 0).ToArray(),
                Other = normalize(other)
            });
            ReindexedDocuments++;
        }

        if (cachePath != null && (ReindexedDocuments != 0 || previous.Count != documents.Count))
            SaveIndex(cachePath);
    }

    private static string ContentStamp(string title, string other, string[] aliases)
    {
        var buffer = new StringBuilder();
        void Write(string text)
        {
            text ??= "";
            buffer.Append(text.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(text);
        }
        Write(title);
        Write(other);
        foreach (string alias in aliases) Write(alias);
        return ThumbnailCache.Hash(buffer.ToString());
    }

    private static JavaScriptSerializer IndexJson()
    {
        return new JavaScriptSerializer { MaxJsonLength = MaximumIndexBytes };
    }

    private static Dictionary<string, Document> ReadIndex(string path)
    {
        try
        {
            if (path != null && File.Exists(path) && new FileInfo(path).Length <= MaximumIndexBytes)
            {
                IndexSnapshot snapshot = IndexJson().Deserialize<IndexSnapshot>(File.ReadAllText(path));
                if (snapshot?.Version == CacheVersion && snapshot.Documents != null)
                    return new Dictionary<string, Document>(snapshot.Documents, StringComparer.OrdinalIgnoreCase);
            }
        }
        catch (Exception error) when (error is IOException || error is ArgumentException ||
            error is InvalidOperationException || error is UnauthorizedAccessException) { }
        return new Dictionary<string, Document>(StringComparer.OrdinalIgnoreCase);
    }

    private void SaveIndex(string path)
    {
        try
        {
            string content = IndexJson().Serialize(new IndexSnapshot { Version = CacheVersion, Documents = documents });
            if (Encoding.UTF8.GetByteCount(content) <= MaximumIndexBytes)
                LibraryUserState.Update(path, _ => content);
        }
        catch (Exception error) when (error is IOException || error is ArgumentException ||
            error is InvalidOperationException || error is UnauthorizedAccessException) { }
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
