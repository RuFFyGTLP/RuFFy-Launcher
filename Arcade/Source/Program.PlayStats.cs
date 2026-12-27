using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

internal sealed class PlayStats
{
    internal long TotalMilliseconds { get; set; }
    internal DateTimeOffset LastPlayed { get; set; }
}

internal partial class Program
{
    private static Dictionary<string, PlayStats> ReadPlayStats(IEnumerable<Entry> games)
    {
        IReadOnlyList<SessionHistoryRow> sessions;
        Dictionary<string, SessionDurationStore.Adjustment> adjustments = null;
        try { sessions = SessionHistoryReader.Read(Path.Combine(Home, "Historial-arranques.tsv"), null); }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
        {
            return new Dictionary<string, PlayStats>(StringComparer.OrdinalIgnoreCase);
        }
        try { adjustments = new SessionDurationStore(Path.Combine(Home, "Duraciones-sesiones.json")).Read(); }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
            error is ArgumentException || error is InvalidOperationException) { }
        return SummarizePlay(sessions, adjustments, games, GameGroupId);
    }

    private static Dictionary<string, PlayStats> SummarizePlay(IEnumerable<SessionHistoryRow> sessions,
        IReadOnlyDictionary<string, SessionDurationStore.Adjustment> adjustments, IEnumerable<Entry> games,
        Func<Entry, string> groupIdentity)
    {
        var groups = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Entry game in games) groups[game.id] = groupIdentity(game);
        var result = new Dictionary<string, PlayStats>(StringComparer.OrdinalIgnoreCase);
        foreach (SessionHistoryRow session in sessions)
        {
            if (session.EditionId == null || !groups.TryGetValue(session.EditionId, out string group)) continue;
            SessionDurationValue duration = SessionDurationStore.Effective(session, adjustments);
            if (duration == null && (!session.Observed || session.Failed)) continue;
            if (!result.TryGetValue(group, out PlayStats stats)) result[group] = stats = new PlayStats();
            long added = duration?.Milliseconds ?? 0;
            stats.TotalMilliseconds = Math.Min(SessionDurationStore.MaximumMilliseconds - added, stats.TotalMilliseconds) + added;
            DateTimeOffset started = session.ProcessStarted ?? session.Started;
            if (started > stats.LastPlayed) stats.LastPlayed = started;
        }
        return result;
    }

    private static string DescribePlay(PlayStats stats, DateTime today)
    {
        if (stats == null) return "";
        DateTime last = stats.LastPlayed.LocalDateTime.Date;
        string when = last == today.Date ? "hoy" : last == today.Date.AddDays(-1) ? "ayer" : last.ToString("d", CultureInfo.CurrentCulture);
        long minutes = stats.TotalMilliseconds / 60000;
        string time = stats.TotalMilliseconds <= 0 ? "" : minutes < 1 ? "Menos de 1 min jugado"
            : minutes < 60 ? minutes + " min jugados"
            : (minutes / 60).ToString("N0", CultureInfo.CurrentCulture) + " h" + (minutes % 60 == 0 ? "" : " " + minutes % 60 + " min") + " jugados";
        return (time.Length == 0 ? "Última vez " : time + "   ·   última vez ") + when;
    }

    private static void VerifyPlayStats()
    {
        var games = new[]
        {
            new Entry { id = "a", title = "A" }, new Entry { id = "a-variante", title = "A" }, new Entry { id = "b", title = "B" }
        };
        DateTimeOffset day = new DateTimeOffset(new DateTime(2026, 5, 10, 12, 0, 0, DateTimeKind.Local));
        Guid adjusted = Guid.NewGuid();
        var sessions = new[]
        {
            new SessionHistoryRow { Id = Guid.NewGuid(), EditionId = "a", Started = day.AddDays(-1), Observed = true, Outcome = LaunchOutcome.Closed, DurationMilliseconds = 3600000 },
            new SessionHistoryRow { Id = adjusted, EditionId = "a-variante", Started = day, Observed = true, Outcome = LaunchOutcome.Closed, DurationMilliseconds = 1 },
            new SessionHistoryRow { Id = Guid.NewGuid(), EditionId = "b", Started = day, Outcome = LaunchOutcome.Failed },
            new SessionHistoryRow { Id = Guid.NewGuid(), EditionId = "retirado", Started = day, Observed = true, Outcome = LaunchOutcome.Closed, DurationMilliseconds = 5 }
        };
        var manual = new Dictionary<string, SessionDurationStore.Adjustment>(StringComparer.OrdinalIgnoreCase)
        {
            [adjusted.ToString("N")] = new SessionDurationStore.Adjustment { ManualMs = 1440000 }
        };
        var stats = SummarizePlay(sessions, manual, games, entry => entry.id.StartsWith("a", StringComparison.Ordinal) ? "a" : entry.id);
        if (stats.Count != 1 || stats["a"].TotalMilliseconds != 5040000 || stats["a"].LastPlayed != day ||
            DescribePlay(stats["a"], day.LocalDateTime) != "1 h 24 min jugados   ·   última vez hoy" ||
            !DescribePlay(stats["a"], day.LocalDateTime.AddDays(1)).EndsWith("ayer", StringComparison.Ordinal) ||
            DescribePlay(null, day.LocalDateTime) != "")
            throw new InvalidOperationException("El tiempo jugado no suma las ediciones o cuenta un arranque fallido.");
    }
}
