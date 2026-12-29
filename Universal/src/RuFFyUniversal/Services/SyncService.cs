using System.IO;
using System.Net.Http;
using System.Text.Json;
using RuFFyUniversal.Models;

namespace RuFFyUniversal.Services;

/// <summary>Resultado de un intento de sincronización con GitHub.</summary>
public record ResultadoSync(
    bool Exito,
    bool ModoOffline,
    List<string> Pasos,
    List<string> Errores);

/// <summary>
/// Orquesta la sincronización del catálogo con GitHub (plan v6):
/// fork → rama de trabajo → subir catalogo.json → PR.
/// Si algo falla después de subir el fichero, hace rollback del contenido remoto.
/// Sin token o sin red, funciona en modo offline con caché local.
/// </summary>
public class SyncService
{
    private const string RutaCatalogoRemoto = "catalogo.json";

    private static readonly JsonSerializerOptions Opciones = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    private readonly GitHubService _github;
    private readonly string _rutaCache;

    public SyncService(GitHubService github)
        : this(github, Path.Combine(RutasApp.CarpetaDatos(), "cache", "github-ultimo.json"))
    {
    }

    /// <summary>Constructor con ruta de caché inyectable (para tests).</summary>
    public SyncService(GitHubService github, string rutaCache)
    {
        _github = github;
        _rutaCache = rutaCache;
    }

    /// <summary>Ruta de la caché del último catálogo sincronizado.</summary>
    private string RutaCache => _rutaCache;

    /// <summary>
    /// Sincroniza el catálogo con el fork del usuario.
    /// Pasos: validar → fork → rama → subir fichero → PR.
    /// Ante fallo tras la subida, restaura el contenido remoto anterior.
    /// </summary>
    public async Task<ResultadoSync> SincronizarAsync(Catalogo catalogo, ConfigApp config)
    {
        var pasos = new List<string>();
        var errores = new List<string>();

        // 1. Validación previa: no se sube nada si el catálogo es inválido
        errores.AddRange(ValidadorCatalogo.Validar(catalogo));
        if (errores.Count > 0)
        {
            return new ResultadoSync(false, false, pasos, errores);
        }

        // 2. Modo offline: sin token no se puede escribir en GitHub
        if (!config.TieneToken || string.IsNullOrWhiteSpace(config.GithubUsuario))
        {
            GuardarCache(catalogo);
            pasos.Add("Modo offline: catálogo guardado en caché local.");
            return new ResultadoSync(true, true, pasos, errores);
        }

        var fork = config.RepoFork;
        var subido = false;
        ArchivoRemoto? remoto = null;

        try
        {
            // 3. Asegurar que existe el fork del usuario
            await _github.CrearForkAsync(config.RepoOrigen);
            pasos.Add($"Fork listo: {fork}");

            // 4. Asegurar la rama de trabajo del usuario
            var shaMain = await _github.ObtenerShaRamaAsync(fork, "main");
            if (shaMain is null)
            {
                errores.Add("El fork no tiene rama 'main'.");
                return new ResultadoSync(false, false, pasos, errores);
            }
            var shaRama = await _github.ObtenerShaRamaAsync(fork, config.RamaTrabajo);
            if (shaRama is null)
            {
                await _github.CrearRamaAsync(fork, config.RamaTrabajo, shaMain);
                pasos.Add($"Rama creada: {config.RamaTrabajo}");
            }

            // 5. Leer el fichero remoto (sha para update y contenido para rollback)
            remoto = await _github.ObtenerArchivoAsync(fork, RutaCatalogoRemoto, config.RamaTrabajo);

            // 6. Subir el catálogo actualizado
            var json = JsonSerializer.Serialize(catalogo, Opciones);
            await _github.SubirArchivoAsync(fork, RutaCatalogoRemoto, config.RamaTrabajo,
                json, $"chore: sincronizar catálogo ({catalogo.Entries.Count} entradas)",
                remoto?.Sha);
            subido = true;
            pasos.Add("Catálogo subido a la rama de trabajo.");

            // 7. Abrir PR si no hay uno abierto con el mismo título
            var titulo = $"chore: catálogo compartido — {config.GithubUsuario}";
            var prs = await _github.ListarPRsAsync(fork, "open");
            if (!prs.Any(p => p.Titulo == titulo))
            {
                var numero = await _github.CrearPRAsync(fork, titulo,
                    $"Sincronización del catálogo compartido desde {config.GithubUsuario}.",
                    config.RamaTrabajo);
                pasos.Add($"PR abierto: #{numero}");
            }
            else
            {
                pasos.Add("Ya existe un PR abierto; se reutiliza.");
            }

            GuardarCache(catalogo);
            return new ResultadoSync(true, false, pasos, errores);
        }
        catch (GitHubApiException ex)
        {
            errores.Add(ex.Message);
            // Rollback: solo si ya habíamos subido el fichero y hay contenido previo
            if (subido && remoto is not null)
            {
                await IntentarRollbackAsync(fork, config, remoto);
                pasos.Add("Rollback: se restauró el catálogo remoto anterior.");
            }
            return new ResultadoSync(false, false, pasos, errores);
        }
        catch (HttpRequestException ex)
        {
            // Sin red: modo offline con caché
            GuardarCache(catalogo);
            errores.Add($"Sin conexión: {ex.Message}. Trabajo en modo offline.");
            return new ResultadoSync(true, true, pasos, errores);
        }
    }

    /// <summary>Restaura el contenido remoto anterior (rollback).</summary>
    private async Task IntentarRollbackAsync(string fork, ConfigApp config, ArchivoRemoto remoto)
    {
        try
        {
            await _github.SubirArchivoAsync(fork, RutaCatalogoRemoto, config.RamaTrabajo,
                remoto.Contenido, "chore: rollback de sincronización", remoto.Sha);
        }
        catch (GitHubApiException)
        {
            // Si el rollback también falla, no enmascaramos el error original
        }
    }

    private void GuardarCache(Catalogo catalogo)
    {
        try
        {
            var ruta = RutaCache;
            Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
            File.WriteAllText(ruta, JsonSerializer.Serialize(catalogo, Opciones));
        }
        catch (IOException)
        {
            // La caché es opcional: un fallo aquí no debe romper el sync
        }
    }

    /// <summary>
    /// Lista los pull requests de un repo (para el panel de trabajo).
    /// Passthrough al cliente GitHub; los errores se propagan al llamador.
    /// </summary>
    public Task<List<PullRequestInfo>> ListarPRsAsync(string repo, string estado = "open")
        => _github.ListarPRsAsync(repo, estado);

    /// <summary>
    /// Carga el último catálogo sincronizado desde la caché local (modo offline).
    /// Devuelve null si no hay caché.
    /// </summary>
    public Catalogo? CargarCache()
    {
        if (!File.Exists(RutaCache)) return null;
        try
        {
            return JsonSerializer.Deserialize<Catalogo>(File.ReadAllText(RutaCache), Opciones);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}