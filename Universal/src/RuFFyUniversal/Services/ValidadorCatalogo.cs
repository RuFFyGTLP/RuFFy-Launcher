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
    public const int VersionEsquemaActual = 2;

    private static readonly string[] TiposValidos = { "port", "remake", "remaster", "decomp", "mod" };
    private static readonly string[] EstadosValidos = { "idea", "developing", "playable", "complete", "abandoned" };
    private static readonly string[] EstadosTareaValidos = { "pendiente", "en-curso", "bloqueada", "hecha" };
    private static readonly string[] TiposTareaValidos = { "portada", "metadata", "test", "lanzador", "otro" };
    private static readonly string[] TiposContribucionValidos = { "catalogo", "tarea", "portada" };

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

        // Validación de tareas (v2)
        var idsTarea = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var t in catalogo.Tareas)
        {
            if (string.IsNullOrWhiteSpace(t.Id))
            {
                errores.Add("Hay una tarea sin 'id'.");
                continue;
            }
            if (!idsTarea.Add(t.Id))
            {
                errores.Add($"Id de tarea duplicado: '{t.Id}'.");
            }
            if (string.IsNullOrWhiteSpace(t.Titulo))
            {
                errores.Add($"La tarea '{t.Id}' no tiene 'titulo'.");
            }
            if (!string.IsNullOrWhiteSpace(t.EntradaId) &&
                !catalogo.Entries.Any(e => e.Id == t.EntradaId))
            {
                errores.Add($"La tarea '{t.Id}' referencia una entrada inexistente: '{t.EntradaId}'.");
            }
            if (!EstadosTareaValidos.Contains(t.Estado))
            {
                errores.Add($"La tarea '{t.Id}' tiene un estado inválido: '{t.Estado}'.");
            }
            if (!TiposTareaValidos.Contains(t.Tipo))
            {
                errores.Add($"La tarea '{t.Id}' tiene un tipo inválido: '{t.Tipo}'.");
            }
        }

        // Validación de contribuciones (v2)
        foreach (var c in catalogo.Contribuciones)
        {
            if (string.IsNullOrWhiteSpace(c.Autor))
            {
                errores.Add("Hay una contribución sin 'autor'.");
            }
            if (string.IsNullOrWhiteSpace(c.Descripcion))
            {
                errores.Add($"La contribución de '{c.Autor}' no tiene 'descripcion'.");
            }
            if (!TiposContribucionValidos.Contains(c.Tipo))
            {
                errores.Add($"La contribución de '{c.Autor}' tiene un tipo inválido: '{c.Tipo}'.");
            }
        }
        return errores;
    }

    /// <summary>
    /// Migra un catálogo a la versión de esquema actual.
    /// v1→v2: activa tareas y contribuciones (listas vacías).
    /// </summary>
    public static void Migrar(Catalogo catalogo)
    {
        if (catalogo.SchemaVersion < 1)
        {
            catalogo.SchemaVersion = 1;
        }
        if (catalogo.SchemaVersion < 2)
        {
            // v2: el centro de trabajo añade tareas y contribuciones
            catalogo.Tareas ??= new List<Tarea>();
            catalogo.Contribuciones ??= new List<Contribucion>();
            catalogo.SchemaVersion = 2;
        }
        // Futuras migraciones (v2→v3, …) se añadirán aquí con su paso.
    }
}
