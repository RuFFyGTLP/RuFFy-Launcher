using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

internal enum SessionDurationSource
{
    None, Observed, Imported, Manual
}

internal sealed class SessionDurationValue
{
    internal long Milliseconds { get; set; }
    internal SessionDurationSource Source { get; set; }

    internal string Label
    {
        get
        {
            switch (Source)
            {
                case SessionDurationSource.Observed: return "Observada por Arcade";
                case SessionDurationSource.Imported: return "Importada";
                case SessionDurationSource.Manual: return "Ajuste manual";
                default: return "Sin dato";
            }
        }
    }

    internal string Display => TimeSpan.FromTicks(Milliseconds * TimeSpan.TicksPerMillisecond)
        .ToString("g", CultureInfo.CurrentCulture);
}

internal sealed class SessionDurationStore
{
    internal static readonly long MaximumMilliseconds = TimeSpan.MaxValue.Ticks / TimeSpan.TicksPerMillisecond;
    private readonly string path;

    internal sealed class Adjustment
    {
        public long? ManualMs { get; set; }
        public long? ImportedMs { get; set; }
    }

    internal sealed class Import
    {
        public int Version { get; set; }
        public ImportRow[] Sessions { get; set; }
    }

    internal sealed class ImportRow
    {
        public string Session { get; set; }
        public long? DurationMs { get; set; }
    }

    internal SessionDurationStore(string path) { this.path = path; }

    internal Dictionary<string, Adjustment> Read() => Parse(LibraryUserState.Read(path));

    private static JavaScriptSerializer Serializer() => new JavaScriptSerializer
    {
        MaxJsonLength = 4000000,
        RecursionLimit = 12
    };

    private static Dictionary<string, Adjustment> Parse(string json)
    {
        if (String.IsNullOrWhiteSpace(json))
            return new Dictionary<string, Adjustment>(StringComparer.OrdinalIgnoreCase);
        return new Dictionary<string, Adjustment>(
            Serializer().Deserialize<Dictionary<string, Adjustment>>(json) ?? new Dictionary<string, Adjustment>(),
            StringComparer.OrdinalIgnoreCase);
    }

    internal static bool IsValid(long? milliseconds) =>
        milliseconds.HasValue && milliseconds.Value >= 0 && milliseconds.Value <= MaximumMilliseconds;

    internal static SessionDurationValue Effective(SessionHistoryRow session, IReadOnlyDictionary<string, Adjustment> adjustments)
    {
        Adjustment adjustment = null;
        if (session?.Id is Guid id)
            adjustments?.TryGetValue(id.ToString("N"), out adjustment);

        if (IsValid(adjustment?.ManualMs))
            return new SessionDurationValue { Milliseconds = adjustment.ManualMs.Value, Source = SessionDurationSource.Manual };
        if (session?.Observed == true && IsValid(session.DurationMilliseconds))
            return new SessionDurationValue { Milliseconds = session.DurationMilliseconds.Value, Source = SessionDurationSource.Observed };
        if (IsValid(adjustment?.ImportedMs))
            return new SessionDurationValue { Milliseconds = adjustment.ImportedMs.Value, Source = SessionDurationSource.Imported };
        return null;
    }

    internal static Dictionary<Guid, long> ReadImport(string json, ISet<Guid> known)
    {
        if (!(Serializer().DeserializeObject(json) is Dictionary<string, object> file) ||
            !file.TryGetValue("Version", out object version) || !(version is int current) || current != 1 ||
            !file.TryGetValue("Sessions", out object items) || !(items is object[] sessions) || sessions.Length == 0)
            throw new InvalidDataException("El archivo necesita Version 1 y una lista Sessions con Session y DurationMs.");
        var result = new Dictionary<Guid, long>();
        foreach (object item in sessions)
        {
            if (!(item is Dictionary<string, object> row) || !row.TryGetValue("Session", out object key) ||
                !(key is string session) || !Guid.TryParse(session, out Guid id) || !known.Contains(id))
                throw new InvalidDataException("El archivo contiene una sesión que Arcade no encuentra en el historial.");
            if (!row.TryGetValue("DurationMs", out object raw))
                throw new InvalidDataException("El archivo contiene una duración no válida.");
            long? milliseconds = raw is int shortValue ? shortValue : raw is long longValue ? longValue : (long?)null;
            if (!IsValid(milliseconds))
                throw new InvalidDataException("El archivo contiene una duración no válida.");
            if (result.TryGetValue(id, out long duration) && duration != milliseconds.Value)
                throw new InvalidDataException("Una sesión tiene dos duraciones importadas distintas en el mismo archivo.");
            result[id] = milliseconds.Value;
        }
        return result;
    }

    internal void UpdateManual(Guid id, long? duration, ISet<Guid> known)
    {
        if (!known.Contains(id) || (duration.HasValue && !IsValid(duration)))
            throw new InvalidDataException("La sesión o la duración ya no es válida.");
        LibraryUserState.Update(path, current =>
        {
            var values = Parse(current);
            string key = id.ToString("N");
            if (!values.TryGetValue(key, out Adjustment item) || item == null) item = new Adjustment();
            item.ManualMs = duration;
            if (item.ManualMs.HasValue || item.ImportedMs.HasValue) values[key] = item;
            else values.Remove(key);
            return Serializer().Serialize(values);
        });
    }

    internal void ApplyImport(IReadOnlyDictionary<Guid, long> import, ISet<Guid> known)
    {
        foreach (var row in import)
            if (!known.Contains(row.Key) || !IsValid(row.Value))
                throw new InvalidDataException("El historial cambió desde la revisión. Abre otra vez el archivo.");
        LibraryUserState.Update(path, current =>
        {
            var values = Parse(current);
            foreach (var row in import)
            {
                string key = row.Key.ToString("N");
                if (!values.TryGetValue(key, out Adjustment item) || item == null) item = new Adjustment();
                item.ImportedMs = row.Value;
                values[key] = item;
            }
            return Serializer().Serialize(values);
        });
    }
}
