using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RuFFyUniversal.Models;
using RuFFyUniversal.Services;

namespace RuFFyUniversal.ViewModels;

/// <summary>
/// ViewModel principal del shell (Fase 2: catálogo multi-tipo,
/// búsqueda, filtros por sección y lanzamiento local).
/// </summary>
public partial class MainViewModel : ObservableObject
{
    private readonly CatalogoService _catalogoService;
    private readonly LanzadorLocal _lanzador;

    [ObservableProperty]
    private string _seccionActual = "Inicio";

    [ObservableProperty]
    private string _busqueda = "";

    [ObservableProperty]
    private string _mensajeEstado = "";

    /// <summary>Título de la sección actual traducido (refresca al cambiar idioma).</summary>
    [ObservableProperty]
    private string _seccionTraducida = Localizador.T("NavInicio");

    /// <summary>Secciones de la navegación lateral (plan v5).</summary>
    public IReadOnlyList<string> Secciones { get; } = new[]
    {
        "Inicio", "Biblioteca", "Ports", "Remakes", "Comunidad", "Ajustes"
    };

    /// <summary>Entradas visibles tras aplicar sección + búsqueda.</summary>
    public ObservableCollection<EntradaCatalogo> EntradasFiltradas { get; } = new();

    /// <summary>Total de entradas del catálogo (para el contador).</summary>
    public int TotalEntradas => _catalogoService.Actual.Entries.Count;

    public MainViewModel(CatalogoService catalogoService, LanzadorLocal lanzador,
                         SyncService syncService, ConfigApp config)
    {
        _catalogoService = catalogoService;
        _lanzador = lanzador;
        // Panel de trabajo conjunto (Fase 5, plan v6): Home = colaboración
        Inicio = new InicioViewModel(catalogoService, syncService, config);
        // Refrescar el título traducido de la cabecera al cambiar el idioma
        Localizador.IdiomaCambiado += () =>
            SeccionTraducida = Localizador.T("Nav" + SeccionActual);
        CargarCatalogo();
    }

    /// <summary>ViewModel del panel de trabajo (proyectos, tareas, sync).</summary>
    public InicioViewModel Inicio { get; }

    /// <summary>True cuando la sección actual es el panel de trabajo (Inicio).</summary>
    public bool EsInicio => SeccionActual == "Inicio";

    /// <summary>True cuando se muestra la cuadrícula de juegos (resto de secciones).</summary>
    public bool EsJuegos => SeccionActual != "Inicio";

    /// <summary>Carga el catálogo desde Data\ y refresca la cuadrícula.</summary>
    public void CargarCatalogo()
    {
        var errores = _catalogoService.Cargar();
        if (errores.Count > 0)
        {
            MensajeEstado = "Avisos del catálogo: " + string.Join(" · ", errores);
        }
        Refiltrar();
    }

    partial void OnSeccionActualChanged(string value)
    {
        Refiltrar();
        SeccionTraducida = Localizador.T("Nav" + value);
        OnPropertyChanged(nameof(EsInicio));
        OnPropertyChanged(nameof(EsJuegos));
    }
    partial void OnBusquedaChanged(string value) => Refiltrar();

    /// <summary>Aplica el filtro de sección y búsqueda sobre las entradas.</summary>
    private void Refiltrar()
    {
        EntradasFiltradas.Clear();
        foreach (var e in _catalogoService.Actual.Entries)
        {
            if (!PasaFiltroSeccion(e)) continue;
            if (!PasaBusqueda(e)) continue;
            EntradasFiltradas.Add(e);
        }
    }

    private bool PasaFiltroSeccion(EntradaCatalogo e) => SeccionActual switch
    {
        "Ports" => e.Tipo == "port",
        "Remakes" => e.Tipo is "remake" or "remaster" or "decomp",
        "Biblioteca" => true,
        _ => true // Inicio y Comunidad muestran todo por ahora
    };

    private bool PasaBusqueda(EntradaCatalogo e)
    {
        if (string.IsNullOrWhiteSpace(Busqueda)) return true;
        return e.Titulo.Contains(Busqueda, StringComparison.OrdinalIgnoreCase)
            || e.Id.Contains(Busqueda, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Etiqueta visible del tipo (para badges).</summary>
    public static string EtiquetaTipo(string tipo) => tipo switch
    {
        "port" => "Port",
        "remake" => "Remake",
        "remaster" => "Remaster",
        "decomp" => "Decomp",
        "mod" => "Mod",
        _ => tipo
    };

    /// <summary>Etiqueta visible del estado.</summary>
    public static string EtiquetaEstado(string estado) => estado switch
    {
        "idea" => "Idea",
        "developing" => "En desarrollo",
        "playable" => "Jugable",
        "complete" => "Completo",
        "abandoned" => "Abandonado",
        _ => estado
    };

    /// <summary>Lanza la entrada indicada; si falla, muestra el motivo.</summary>
    [RelayCommand]
    private void Lanzar(EntradaCatalogo? entrada)
    {
        if (entrada is null) return;
        var proceso = _lanzador.Lanzar(entrada);
        if (proceso is null)
        {
            var validacion = _lanzador.Validar(entrada);
            MensajeEstado = $"No se puede lanzar '{entrada.Titulo}': "
                + string.Join(" · ", validacion.Problemas);
        }
        else
        {
            MensajeEstado = $"Lanzando '{entrada.Titulo}'…";
        }
    }

    /// <summary>Importa el catálogo de Arcade al catálogo actual (fusiona por id).</summary>
    [RelayCommand]
    private void ImportarArcade()
    {
        // Busca el catálogo de Arcade junto al proyecto (repo RuFFy-Launcher)
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        string? rutaArcade = null;
        while (dir != null)
        {
            var candidato = Path.Combine(dir.FullName, "Arcade", "Catalogo.json");
            if (File.Exists(candidato)) { rutaArcade = candidato; break; }
            dir = dir.Parent;
        }
        if (rutaArcade is null)
        {
            MensajeEstado = "No se encontró Arcade\\Catalogo.json.";
            return;
        }

        var importador = new ImportadorArcade();
        var (entradas, avisos) = importador.Importar(rutaArcade);
        int nuevas = 0, actualizadas = 0;
        foreach (var e in entradas)
        {
            var existente = _catalogoService.Actual.Entries
                .Find(x => x.Id == e.Id);
            if (existente is null)
            {
                _catalogoService.Actual.Entries.Add(e);
                nuevas++;
            }
            else
            {
                existente.Titulo = e.Titulo;
                existente.Origen = e.Origen;
                existente.Motor = e.Motor;
                existente.Exe = e.Exe;
                existente.Args = e.Args;
                existente.Requeridos = e.Requeridos;
                existente.Procesos = e.Procesos;
                existente.Notas = e.Notas;
                actualizadas++;
            }
        }
        _catalogoService.Guardar();
        Refiltrar();
        MensajeEstado = $"Importación Arcade: {nuevas} nuevas, {actualizadas} actualizadas."
            + (avisos.Count > 0 ? " Avisos: " + string.Join(" · ", avisos) : "");
    }
}