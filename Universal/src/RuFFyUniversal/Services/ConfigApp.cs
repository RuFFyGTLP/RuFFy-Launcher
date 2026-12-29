using System.IO;
using System.Text.Json;

namespace RuFFyUniversal.Services;

/// <summary>
/// Configuración portable de la app (Data\config.json, NO versionado).
/// El token se resuelve en este orden:
/// 1) variable de entorno GITHUB_TOKEN,
/// 2) Data\config.json.
/// Nunca se hardcodean credenciales en el código fuente.
/// </summary>
public class ConfigApp
{
    private static readonly JsonSerializerOptions Opciones = new() { WriteIndented = true };

    /// <summary>Usuario de GitHub (dueño del fork de trabajo).</summary>
    public string GithubUsuario { get; set; } = "";

    /// <summary>Repo original en formato "owner/nombre" (ej. "RuFFyGTLP/RuFFy-Launcher").</summary>
    public string RepoOrigen { get; set; } = "";

    /// <summary>Token de GitHub (PAT). Vacío = modo solo lectura/caché.</summary>
    public string Token { get; set; } = "";

    /// <summary>Nombre de la rama de trabajo del usuario dentro del fork.</summary>
    public string RamaTrabajo => $"trabajo/{GithubUsuario}";

    /// <summary>Repo del fork del usuario ("usuario/nombre").</summary>
    public string RepoFork
    {
        get
        {
            var nombre = RepoOrigen.Contains('/') ? RepoOrigen.Split('/')[1] : RepoOrigen;
            return $"{GithubUsuario}/{nombre}";
        }
    }

    /// <summary>True si hay token configurado (modo colaborativo activo).</summary>
    public bool TieneToken => !string.IsNullOrWhiteSpace(Token);

    /// <summary>Ruta del fichero de configuración (Data\config.json).</summary>
    public static string RutaConfig => Path.Combine(RutasApp.CarpetaDatos(), "config.json");

    /// <summary>
    /// Carga la configuración. El token tiene prioridad de la variable de
    /// entorno GITHUB_TOKEN sobre el fichero (útil para CI y pruebas).
    /// </summary>
    public static ConfigApp Cargar()
    {
        var config = new ConfigApp();
        if (File.Exists(RutaConfig))
        {
            try
            {
                var cargado = JsonSerializer.Deserialize<ConfigApp>(File.ReadAllText(RutaConfig), Opciones);
                if (cargado is not null) config = cargado;
            }
            catch (JsonException)
            {
                // Config corrupta: seguimos con valores por defecto
            }
        }
        var tokenEntorno = Environment.GetEnvironmentVariable("GITHUB_TOKEN");
        if (!string.IsNullOrWhiteSpace(tokenEntorno))
        {
            config.Token = tokenEntorno;
        }
        return config;
    }

    /// <summary>Guarda la configuración en Data\config.json.</summary>
    public void Guardar()
    {
        File.WriteAllText(RutaConfig, JsonSerializer.Serialize(this, Opciones));
    }
}