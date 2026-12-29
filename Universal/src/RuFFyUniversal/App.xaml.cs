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
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _lock?.Dispose();
        base.OnExit(e);
    }
}