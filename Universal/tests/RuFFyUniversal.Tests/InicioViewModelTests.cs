using System.Net;
using System.Net.Http;
using System.Text.Json;
using RuFFyUniversal.Models;
using RuFFyUniversal.Services;
using RuFFyUniversal.ViewModels;
using Xunit;

namespace RuFFyUniversal.Tests;

/// <summary>
/// Tests del InicioViewModel (Fase 5): el panel de trabajo conjunto
/// se alimenta del catálogo local y del fork vía GitHub (fake HTTP).
/// </summary>
public class InicioViewModelTests : IDisposable
{
    private readonly string _rutaCatalogo = Path.GetTempFileName();
    private readonly string _rutaCache = Path.Combine(
        Path.GetTempPath(), $"cache-test-{Guid.NewGuid():N}.json");

    public void Dispose()
    {
        File.Delete(_rutaCatalogo);
        File.Delete(_rutaCache);
    }

    private static Catalogo CatalogoConTrabajo() => new()
    {
        SchemaVersion = 2,
        Entries = new()
        {
            new EntradaCatalogo { Id = "j1", Titulo = "Juego uno", Estado = "playable" },
            new EntradaCatalogo { Id = "j2", Titulo = "Juego dos", Estado = "idea" },
            new EntradaCatalogo { Id = "j3", Titulo = "Juego tres", Estado = "developing" },
        },
        Tareas = new()
        {
            new Tarea { Id = "t1", Titulo = "Tarea pendiente", Estado = "pendiente", AsignadoA = "germa" },
            new Tarea { Id = "t2", Titulo = "Tarea hecha", Estado = "hecha", AsignadoA = "otro" },
        },
        Contribuciones = new()
        {
            new Contribucion { Autor = "a", Fecha = "2026-01-01", Descripcion = "c1", Rama = "trabajo/a" },
            new Contribucion { Autor = "b", Fecha = "2026-02-01", Descripcion = "c2", Rama = "trabajo/b" },
            new Contribucion { Autor = "c", Fecha = "2026-03-01", Descripcion = "c3", Rama = "trabajo/c" },
            new Contribucion { Autor = "d", Fecha = "2026-04-01", Descripcion = "c4", Rama = "trabajo/d" },
            new Contribucion { Autor = "e", Fecha = "2026-05-01", Descripcion = "c5", Rama = "trabajo/e" },
            new Contribucion { Autor = "f", Fecha = "2026-06-01", Descripcion = "c6", Rama = "trabajo/f" },
        }
    };

    private static ConfigApp ConfigConToken() => new()
    {
        GithubUsuario = "germa",
        RepoOrigen = "RuFFyGTLP/RuFFy-Launcher",
        Token = "tok-prueba"
    };

    private (InicioViewModel, FakeHttpHandler) CrearPanel(Catalogo catalogo, ConfigApp config)
    {
        File.WriteAllText(_rutaCatalogo, JsonSerializer.Serialize(catalogo));
        var catalogoService = new CatalogoService(_rutaCatalogo);
        catalogoService.Cargar();

        var handler = new FakeHttpHandler();
        // Caché temporal aislada: evita leer la caché real de la app
        var sync = new SyncService(new GitHubService(new HttpClient(handler), config.Token), _rutaCache);
        return (new InicioViewModel(catalogoService, sync, config), handler);
    }

    [Fact]
    public void Refrescar_llena_los_bloques_desde_el_catalogo_local()
    {
        var (vm, _) = CrearPanel(CatalogoConTrabajo(), ConfigConToken());

        // Los 3 estados activos aparecen como proyectos activos
        Assert.Equal(3, vm.ProyectosActivos.Count);
        // Solo la tarea no-hecha queda pendiente
        Assert.Single(vm.TareasPendientes);
        Assert.Equal("t1", vm.TareasPendientes[0].Id);
        // Máximo 5 contribuciones, ordenadas por fecha descendente
        Assert.Equal(5, vm.ContribucionesRecientes.Count);
        Assert.Equal("c6", vm.ContribucionesRecientes[0].Descripcion);
        // Sin caché de sync previa: estado por defecto
        Assert.Contains("Sin sincronizar", vm.EstadoSync);
    }

    [Fact]
    public async Task RefrescarPRs_sin_token_no_hace_peticiones()
    {
        var config = ConfigConToken();
        config.Token = "";
        var (vm, handler) = CrearPanel(CatalogoConTrabajo(), config);

        await vm.RefrescarPRsAsync();

        Assert.Empty(vm.PRsAbiertos);
        Assert.Empty(handler.Peticiones);
    }

    [Fact]
    public async Task RefrescarPRs_con_token_lista_los_PRs_del_fork()
    {
        var (vm, handler) = CrearPanel(CatalogoConTrabajo(), ConfigConToken());
        handler.Responder = peticion =>
        {
            var ruta = peticion.RequestUri!.AbsolutePath;
            if (peticion.Method == HttpMethod.Get && ruta.Contains("/pulls"))
                return FakeHttpHandler.Json("[{\"number\":3,\"title\":\"PR de prueba\"}]");
            return FakeHttpHandler.Json("{}");
        };

        await vm.RefrescarPRsAsync();

        Assert.Single(vm.PRsAbiertos);
        Assert.Equal(3, vm.PRsAbiertos[0].Numero);
        Assert.Equal("PR de prueba", vm.PRsAbiertos[0].Titulo);
        // La petición va dirigida al fork del usuario
        Assert.Contains(handler.Peticiones, p => p.RequestUri!.AbsolutePath.Contains("germa/RuFFy-Launcher"));
    }

    [Fact]
    public async Task RefrescarPRs_ignora_errores_de_api_sin_romper_el_panel()
    {
        var (vm, handler) = CrearPanel(CatalogoConTrabajo(), ConfigConToken());
        handler.Responder = _ => FakeHttpHandler.Error(HttpStatusCode.InternalServerError, "fallo");

        // No debe lanzar excepción: el panel sigue funcionando
        await vm.RefrescarPRsAsync();

        Assert.Empty(vm.PRsAbiertos);
    }

    [Fact]
    public async Task SincronizarCommand_refresca_el_panel_con_el_resultado()
    {
        var (vm, handler) = CrearPanel(CatalogoConTrabajo(), ConfigConToken());
        handler.Responder = peticion =>
        {
            var ruta = peticion.RequestUri!.AbsolutePath;
            if (peticion.Method == HttpMethod.Post && ruta.Contains("/forks"))
                return FakeHttpHandler.Json("{\"full_name\":\"germa/RuFFy-Launcher\"}");
            if (peticion.Method == HttpMethod.Get && ruta.Contains("/git/ref/heads/main"))
                return FakeHttpHandler.Json("{\"object\":{\"sha\":\"sha-main\"}}");
            if (peticion.Method == HttpMethod.Get && ruta.Contains("/git/ref/heads/trabajo"))
                return FakeHttpHandler.Error(HttpStatusCode.NotFound, "no existe");
            if (peticion.Method == HttpMethod.Post && ruta.Contains("/git/refs"))
                return FakeHttpHandler.Json("{}");
            if (peticion.Method == HttpMethod.Get && ruta.Contains("/contents/"))
                return FakeHttpHandler.Error(HttpStatusCode.NotFound, "no existe");
            if (peticion.Method == HttpMethod.Put && ruta.Contains("/contents/"))
                return FakeHttpHandler.Json("{\"content\":{\"sha\":\"sha-nuevo\"}}");
            if (peticion.Method == HttpMethod.Get && ruta.Contains("/pulls"))
                return FakeHttpHandler.Json("[]");
            if (peticion.Method == HttpMethod.Post && ruta.Contains("/pulls"))
                return FakeHttpHandler.Json("{\"number\":9}");
            return FakeHttpHandler.Json("{}");
        };

        await vm.SincronizarCommand.ExecuteAsync(null);

        Assert.False(vm.Sincronizando);
        Assert.Equal("Sincronizado con GitHub.", vm.EstadoSync);
        Assert.Contains("PR abierto: #9", vm.Mensaje);
    }
}
