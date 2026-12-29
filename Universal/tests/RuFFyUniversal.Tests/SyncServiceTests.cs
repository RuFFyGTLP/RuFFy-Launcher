using System.Net;
using System.Net.Http;
using RuFFyUniversal.Models;
using RuFFyUniversal.Services;
using Xunit;

namespace RuFFyUniversal.Tests;

/// <summary>
/// Tests del SyncService (Fase 3): flujo completo fork→rama→subida→PR,
/// rollback ante fallo y modo offline.
/// </summary>
public class SyncServiceTests
{
    private static Catalogo CatalogoValido() => new()
    {
        SchemaVersion = 2,
        Entries = new()
        {
            new EntradaCatalogo { Id = "j1", Titulo = "Juego 1", Tipo = "port", Estado = "playable" }
        }
    };

    private static ConfigApp ConfigConToken() => new()
    {
        GithubUsuario = "germa",
        RepoOrigen = "RuFFyGTLP/RuFFy-Launcher",
        Token = "tok-prueba"
    };

    private static (SyncService, FakeHttpHandler) CrearSync()
    {
        var handler = new FakeHttpHandler();
        var http = new HttpClient(handler);
        return (new SyncService(new GitHubService(http, "tok-prueba")), handler);
    }

    [Fact]
    public async Task Catalogo_invalido_no_hace_ninguna_peticion()
    {
        var (sync, handler) = CrearSync();
        var catalogo = CatalogoValido();
        catalogo.Entries.Add(new EntradaCatalogo { Id = "", Titulo = "Sin id" });

        var resultado = await sync.SincronizarAsync(catalogo, ConfigConToken());

        Assert.False(resultado.Exito);
        Assert.Empty(handler.Peticiones);
        Assert.Contains(resultado.Errores, e => e.Contains("'id'"));
    }

    [Fact]
    public async Task Sin_token_funciona_en_modo_offline()
    {
        var (sync, handler) = CrearSync();
        var config = ConfigConToken();
        config.Token = "";

        var resultado = await sync.SincronizarAsync(CatalogoValido(), config);

        Assert.True(resultado.Exito);
        Assert.True(resultado.ModoOffline);
        Assert.Empty(handler.Peticiones);
        // La caché local queda disponible para el panel de trabajo
        Assert.NotNull(sync.CargarCache());
    }

    [Fact]
    public async Task Flujo_completo_crea_fork_rama_subida_y_PR()
    {
        var (sync, handler) = CrearSync();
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
                return FakeHttpHandler.Json("{\"number\":7}");
            return FakeHttpHandler.Json("{}");
        };

        var resultado = await sync.SincronizarAsync(CatalogoValido(), ConfigConToken());

        Assert.True(resultado.Exito);
        Assert.False(resultado.ModoOffline);
        Assert.Contains(resultado.Pasos, p => p.Contains("Fork listo"));
        Assert.Contains(resultado.Pasos, p => p.Contains("Rama creada"));
        Assert.Contains(resultado.Pasos, p => p.Contains("Catálogo subido"));
        Assert.Contains(resultado.Pasos, p => p.Contains("PR abierto: #7"));
    }

    [Fact]
    public async Task Fallo_tras_la_subida_hace_rollback_del_contenido_anterior()
    {
        var (sync, handler) = CrearSync();
        var contenidoViejo = "{\"schemaVersion\":2,\"entries\":[]}";
        var base64Viejo = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(contenidoViejo));
        handler.Responder = peticion =>
        {
            var ruta = peticion.RequestUri!.AbsolutePath;
            if (peticion.Method == HttpMethod.Post && ruta.Contains("/forks"))
                return FakeHttpHandler.Json("{\"full_name\":\"germa/RuFFy-Launcher\"}");
            if (peticion.Method == HttpMethod.Get && ruta.Contains("/git/ref/heads/main"))
                return FakeHttpHandler.Json("{\"object\":{\"sha\":\"sha-main\"}}");
            if (peticion.Method == HttpMethod.Get && ruta.Contains("/git/ref/heads/trabajo"))
                return FakeHttpHandler.Json("{\"object\":{\"sha\":\"sha-rama\"}}");
            if (peticion.Method == HttpMethod.Get && ruta.Contains("/contents/"))
                return FakeHttpHandler.Json($"{{\"sha\":\"sha-viejo\",\"content\":\"{base64Viejo}\"}}");
            if (peticion.Method == HttpMethod.Put && ruta.Contains("/contents/"))
            {
                // Primera subida OK; la del PR (listado) falla con 500
                if (handler.Peticiones.Count(x => x.Method == HttpMethod.Put) == 1)
                    return FakeHttpHandler.Json("{\"content\":{\"sha\":\"sha-nuevo\"}}");
                return FakeHttpHandler.Error(HttpStatusCode.InternalServerError, "fallo al listar PRs");
            }
            if (peticion.Method == HttpMethod.Get && ruta.Contains("/pulls"))
                return FakeHttpHandler.Error(HttpStatusCode.InternalServerError, "fallo al listar PRs");
            return FakeHttpHandler.Json("{}");
        };

        var resultado = await sync.SincronizarAsync(CatalogoValido(), ConfigConToken());

        Assert.False(resultado.Exito);
        Assert.Contains(resultado.Pasos, p => p.Contains("Rollback"));
        // La última petición PUT debe restaurar el contenido viejo con su sha
        var ultimoPut = handler.Cuerpos.Last();
        Assert.Contains("sha-viejo", ultimoPut);
        Assert.Contains(Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(contenidoViejo)), ultimoPut);
    }

    [Fact]
    public async Task Sin_red_cae_a_modo_offline_con_caché()
    {
        var (sync, handler) = CrearSync();
        handler.Responder = _ => throw new HttpRequestException("sin conexión");

        var resultado = await sync.SincronizarAsync(CatalogoValido(), ConfigConToken());

        Assert.True(resultado.Exito);
        Assert.True(resultado.ModoOffline);
        Assert.Contains(resultado.Errores, e => e.Contains("Sin conexión"));
        Assert.NotNull(sync.CargarCache());
    }
}