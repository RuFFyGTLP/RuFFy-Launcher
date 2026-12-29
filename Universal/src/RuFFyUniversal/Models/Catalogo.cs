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
/// Raíz del catálogo con versionado de esquema (migración automática en Fase 2).
/// </summary>
public class Catalogo
{
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; } = 1;

    [JsonPropertyName("entries")]
    public List<EntradaCatalogo> Entries { get; set; } = new();
}
