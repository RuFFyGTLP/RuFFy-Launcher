using System.Text.Json.Serialization;

namespace RuFFyUniversal.Models;

/// <summary>
/// Tipos de proyecto soportados por el catálogo (plan v5, sección 3).
/// </summary>
public enum TipoProyecto
{
    /// <summary>Juego de consola traído a PC.</summary>
    Port,
    /// <summary>Juego reconstruido desde cero.</summary>
    Remake,
    /// <summary>Versión mejorada de un juego existente.</summary>
    Remaster,
    /// <summary>Código fuente reconstruido (decompilación/recompilación).</summary>
    Decomp,
    /// <summary>Mod grande o conversión total.</summary>
    Mod
}

/// <summary>
/// Estado de progreso de un proyecto (idea → abandonado).
/// </summary>
public enum EstadoProyecto
{
    Idea,
    EnDesarrollo,
    Jugable,
    Completo,
    Abandonado
}

/// <summary>
/// Miembro del proyecto con su rol en la comunidad.
/// </summary>
public class Contribuyente
{
    [JsonPropertyName("github")]
    public string GitHub { get; set; } = "";

    /// <summary>Rol: "maintainer" o "contributor".</summary>
    [JsonPropertyName("role")]
    public string Rol { get; set; } = "contributor";
}

/// <summary>
/// Estado de una tarea del centro de trabajo (plan v6).
/// </summary>
public enum EstadoTarea
{
    Pendiente,
    EnCurso,
    Bloqueada,
    Hecha
}

/// <summary>
/// Tarea del roadmap de un proyecto: quién hace qué y en qué estado.
/// </summary>
public class Tarea
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    /// <summary>Id de la entrada del catálogo a la que pertenece.</summary>
    [JsonPropertyName("entradaId")]
    public string EntradaId { get; set; } = "";

    [JsonPropertyName("titulo")]
    public string Titulo { get; set; } = "";

    [JsonPropertyName("descripcion")]
    public string Descripcion { get; set; } = "";

    /// <summary>Usuario de GitHub asignado a la tarea (vacío = libre).</summary>
    [JsonPropertyName("asignadoA")]
    public string AsignadoA { get; set; } = "";

    /// <summary>Estado: pendiente, en-curso, bloqueada, hecha.</summary>
    [JsonPropertyName("estado")]
    public string Estado { get; set; } = "pendiente";

    /// <summary>Tipo de trabajo: portada, metadata, test, lanzador, otro.</summary>
    [JsonPropertyName("tipo")]
    public string Tipo { get; set; } = "otro";

    /// <summary>Quien creó la tarea (usuario GitHub).</summary>
    [JsonPropertyName("creadaPor")]
    public string CreadaPor { get; set; } = "";

    /// <summary>Fecha de creación (ISO 8601).</summary>
    [JsonPropertyName("creadaEl")]
    public string CreadaEl { get; set; } = "";
}

/// <summary>
/// Registro de una contribución al catálogo compartido (quién hizo qué y en qué rama).
/// </summary>
public class Contribucion
{
    /// <summary>Autor de la contribución (usuario GitHub).</summary>
    [JsonPropertyName("autor")]
    public string Autor { get; set; } = "";

    /// <summary>Fecha de la contribución (ISO 8601).</summary>
    [JsonPropertyName("fecha")]
    public string Fecha { get; set; } = "";

    /// <summary>Descripción breve de lo cambiado.</summary>
    [JsonPropertyName("descripcion")]
    public string Descripcion { get; set; } = "";

    /// <summary>Rama de GitHub desde la que se contribuyó.</summary>
    [JsonPropertyName("rama")]
    public string Rama { get; set; } = "";

    /// <summary>Qué tocó: catalogo, tarea, portada.</summary>
    [JsonPropertyName("tipo")]
    public string Tipo { get; set; } = "catalogo";
}

/// <summary>
/// Entrada del catálogo comunitario (esquema v1 del plan).
/// </summary>
public class EntradaCatalogo
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("title")]
    public string Titulo { get; set; } = "";

    [JsonPropertyName("type")]
    public string Tipo { get; set; } = "port";

    /// <summary>Origen del proyecto (consola, juego base, etc.).</summary>
    [JsonPropertyName("source")]
    public string Origen { get; set; } = "";

    [JsonPropertyName("system")]
    public string Sistema { get; set; } = "PC";

    [JsonPropertyName("engine")]
    public string Motor { get; set; } = "";

    [JsonPropertyName("exe")]
    public string Exe { get; set; } = "";

    [JsonPropertyName("args")]
    public List<string> Args { get; set; } = new();

    /// <summary>Ficheros que deben existir para poder lanzar.</summary>
    [JsonPropertyName("required")]
    public List<string> Requeridos { get; set; } = new();

    /// <summary>Procesos que se consideran parte del juego al cerrar.</summary>
    [JsonPropertyName("process")]
    public List<string> Procesos { get; set; } = new();

    /// <summary>Estado: idea, developing, playable, complete, abandoned.</summary>
    [JsonPropertyName("status")]
    public string Estado { get; set; } = "idea";

    [JsonPropertyName("contributors")]
    public List<Contribuyente> Contribuyentes { get; set; } = new();

    [JsonPropertyName("notes")]
    public string Notas { get; set; } = "";

    /// <summary>URL o ruta local de la portada.</summary>
    [JsonPropertyName("cover")]
    public string Portada { get; set; } = "";
}

/// <summary>
/// Raíz del catálogo con versionado de esquema (migración automática).
/// v2 (plan v6): añade tareas por proyecto y registro de contribuciones
/// para el trabajo conjunto.
/// </summary>
public class Catalogo
{
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; } = 2;

    [JsonPropertyName("entries")]
    public List<EntradaCatalogo> Entries { get; set; } = new();

    /// <summary>Tareas del roadmap por proyecto (v2).</summary>
    [JsonPropertyName("tareas")]
    public List<Tarea> Tareas { get; set; } = new();

    /// <summary>Registro de contribuciones al catálogo (v2).</summary>
    [JsonPropertyName("contribuciones")]
    public List<Contribucion> Contribuciones { get; set; } = new();
}
