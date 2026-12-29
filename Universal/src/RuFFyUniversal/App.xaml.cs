using System.Net.Http;
using System.Windows;
using RuFFyUniversal.Services;

namespace RuFFyUniversal;

/// <summary>
/// Punto de entrada de la aplicación RuFFy Universal Launcher.
/// Aplica el lock de instancia única y comparte los servicios.
/// </summary>
public partial class App : Application
{
    /// <summary>Servicio de catálogo compartido (cargado en Fase 2).</summary>
    public static CatalogoService CatalogoService { get; private set; } = null!;

    /// <summary>Lanzador local compartido.</summary>
    public static LanzadorLocal Lanzador { get; } = new();

    /// <summary>Configuración portable (Data\config.json + GITHUB_TOKEN).</summary>
    public static ConfigApp Config { get; private set; } = null!;

    /// <summary>Sincronización con GitHub (fork → rama → subida → PR).</summary>
    public static SyncService SyncService { get; private set; } = null!;

    private LockInstanciaUnica? _lock;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Lock de instancia única: si ya hay una abierta, salir limpiamente
        _lock = new LockInstanciaUnica();
        if (!_lock.IntentarTomar())
        {
            MessageBox.Show(
                "RuFFy Universal ya está abierto.",
                "Instancia única",
                MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        // Catálogo local con validación y migración automática
        CatalogoService = new CatalogoService(RutasApp.RutaCatalogo());
        CatalogoService.Cargar();

        // Configuración y sincronización con GitHub (Fase 4-5)
        Config = ConfigApp.Cargar();
        SyncService = new SyncService(new GitHubService(new HttpClient(), Config.Token));
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _lock?.Dispose();
        base.OnExit(e);
    }
}