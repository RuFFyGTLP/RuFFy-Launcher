using System.Collections.ObjectModel;
using System.Net.Http;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RuFFyUniversal.Models;
using RuFFyUniversal.Services;

namespace RuFFyUniversal.ViewModels;

/// <summary>
/// ViewModel del panel de trabajo conjunto (Fase 5, plan v6):
/// proyectos activos, tareas pendientes, estado de sincronización
/// y últimas contribuciones. Es el núcleo colaborativo del launcher.
/// </summary>
public partial class InicioViewModel : ObservableObject
{
    private readonly CatalogoService _catalogoService;
    private readonly SyncService _syncService;
    private readonly ConfigApp _config;

    [ObservableProperty]
    private bool _sincronizando;

    [ObservableProperty]
    private string _estadoSync = Localizador.T("EstadoSinSincronizar");

    [ObservableProperty]
    private string _mensaje = "";

    /// <summary>Clave del recurso del estado de sync actual (para re-traducir al cambiar idioma).</summary>
    private string _claveEstadoSync = "EstadoSinSincronizar";

    /// <summary>Proyectos con trabajo por delante (idea/en-desarrollo/jugable).</summary>
    public ObservableCollection<EntradaCatalogo> ProyectosActivos { get; } = new();

    /// <summary>Tareas del roadmap que aún no están hechas.</summary>
    public ObservableCollection<Tarea> TareasPendientes { get; } = new();

    /// <summary>Las 5 contribuciones más recientes del catálogo.</summary>
    public ObservableCollection<Contribucion> ContribucionesRecientes { get; } = new();

    /// <summary>PRs abiertos del fork del usuario (vacío sin token o sin red).</summary>
    public ObservableCollection<PullRequestInfo> PRsAbiertos { get; } = new();

    public InicioViewModel(CatalogoService catalogoService, SyncService syncService, ConfigApp config)
    {
        _catalogoService = catalogoService;
        _syncService = syncService;
        _config = config;
        // Al cambiar el idioma, re-traducir el estado de sync visible
        Localizador.IdiomaCambiado += () => EstadoSync = Localizador.T(_claveEstadoSync);
        Refrescar();
    }

    /// <summary>
    /// Refresca los bloques del panel desde el catálogo local
    /// (no hace llamadas de red: es rápido y funciona offline).
    /// </summary>
    public void Refrescar()
    {
        var catalogo = _catalogoService.Actual;

        ProyectosActivos.Clear();
        foreach (var e in catalogo.Entries)
        {
            if (e.Estado is "idea" or "developing" or "playable")
            {
                ProyectosActivos.Add(e);
            }
        }

        TareasPendientes.Clear();
        foreach (var t in catalogo.Tareas)
        {
            if (t.Estado != "hecha")
            {
                TareasPendientes.Add(t);
            }
        }

        ContribucionesRecientes.Clear();
        foreach (var c in catalogo.Contribuciones
                     .OrderByDescending(c => c.Fecha)
                     .Take(5))
        {
            ContribucionesRecientes.Add(c);
        }

        // Estado de sync a partir de la caché local del último sync
        _claveEstadoSync = _syncService.CargarCache() is not null
            ? "EstadoCache"
            : "EstadoSinSincronizar";
        EstadoSync = Localizador.T(_claveEstadoSync);
    }

    /// <summary>
    /// Carga los PRs abiertos del fork. Solo con token configurado;
    /// los errores de red no se propagan (el panel sigue funcionando).
    /// </summary>
    public async Task RefrescarPRsAsync()
    {
        PRsAbiertos.Clear();
        if (!_config.TieneToken) return;
        try
        {
            foreach (var pr in await _syncService.ListarPRsAsync(_config.RepoFork, "open"))
            {
                PRsAbiertos.Add(pr);
            }
        }
        catch (GitHubApiException)
        {
            // Sin PRs visibles: no bloqueamos el panel
        }
        catch (HttpRequestException)
        {
            // Sin red: el panel funciona con los datos locales
        }
    }

    /// <summary>
    /// Ejecuta la sincronización completa (fork → rama → subida → PR)
    /// y refresca el panel con el resultado.
    /// </summary>
    [RelayCommand]
    private async Task SincronizarAsync()
    {
        if (Sincronizando) return;
        Sincronizando = true;
        Mensaje = Localizador.T("MensajeSincronizando");
        try
        {
            var resultado = await _syncService.SincronizarAsync(_catalogoService.Actual, _config);
            Refrescar();
            await RefrescarPRsAsync();

            if (resultado.Exito)
            {
                _claveEstadoSync = resultado.ModoOffline ? "EstadoOffline" : "EstadoSincronizado";
                EstadoSync = Localizador.T(_claveEstadoSync);
                Mensaje = string.Join(" · ", resultado.Pasos);
            }
            else
            {
                _claveEstadoSync = "EstadoFallo";
                EstadoSync = Localizador.T(_claveEstadoSync);
                Mensaje = string.Join(" · ", resultado.Errores);
            }
        }
        finally
        {
            Sincronizando = false;
        }
    }
}