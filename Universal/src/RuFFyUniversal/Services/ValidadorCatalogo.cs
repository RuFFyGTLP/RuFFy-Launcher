using RuFFyUniversal.Models;

namespace RuFFyUniversal.Services;

/// <summary>
/// Validación del esquema del catálogo (Fase 2).
/// Reglas: versionado de esquema, ids únicos, campos obligatorios
/// y valores válidos de tipo/estado. Se usa al cargar, al sincronizar
/// y en los tests.
/// </summary>
public static class ValidadorCatalogo
{
    /// <summary>Versión de esquema que entiende esta build.</summary>
    public const int VersionEsquemaActual = 1;

    private static readonly string[] TiposValidos = { "port", "remake", "remaster", "decomp", "mod" };
    private static readonly string[] EstadosValidos = { "idea", "developing", "playable", "complete", "abandoned" };

    /// <summary>
    /// Valida un catálogo completo. Devuelve la lista de errores
    /// (vacía si el catálogo es válido).
    /// </summary>
    public static List<string> Validar(Catalogo? catalogo)
    {
        var errores = new List<string>();
        if (catalogo is null)
        {
            errores.Add("El catálogo es nulo.");
            return errores;
        }
        if (catalogo.SchemaVersion > VersionEsquemaActual)
        {
            errores.Add($"El esquema v{catalogo.SchemaVersion} es más nuevo que el soportado (v{VersionEsquemaActual}). Actualiza el launcher.");
        }
        if (catalogo.SchemaVersion < 1)
        {
            errores.Add("schemaVersion ausente o inválido.");
        }
        if (catalogo.Entries.Count == 0)
        {
            errores.Add("El catálogo no tiene entradas.");
            return errores;
        }

        var idsVistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in catalogo.Entries)
        {
            if (string.IsNullOrWhiteSpace(e.Id))
            {
                errores.Add("Hay una entrada sin 'id'.");
                continue;
            }
            if (!idsVistos.Add(e.Id))
            {
                errores.Add($"Id duplicado: '{e.Id}'.");
            }
            if (string.IsNullOrWhiteSpace(e.Titulo))
            {
                errores.Add($"La entrada '{e.Id}' no tiene 'title'.");
            }
            if (!TiposValidos.Contains(e.Tipo))
            {
                errores.Add($"La entrada '{e.Id}' tiene un tipo inválido: '{e.Tipo}'.");
            }
            if (!EstadosValidos.Contains(e.Estado))
            {
                errores.Add($"La entrada '{e.Id}' tiene un estado inválido: '{e.Estado}'.");
            }
        }
        return errores;
    }

    /// <summary>
    /// Migra un catálogo a la versión de esquema actual.
    /// Solo existe la v1, así que la migración es accepting.
    /// </summary>
    public static void Migrar(Catalogo catalogo)
    {
        if (catalogo.SchemaVersion < 1)
        {
            catalogo.SchemaVersion = VersionEsquemaActual;
        }
        // Futuras migraciones (v1→v2, …) se añadirán aquí con su paso.
    }
}
