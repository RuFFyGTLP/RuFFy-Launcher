using System.Net;
using System.Net.Http;
using System.Text.Json;
using RuFFyUniversal.Services;
using Xunit;

namespace RuFFyUniversal.Tests;

/// <summary>
/// Tests del cliente GitHub (Fase 3): fork, ramas, contents y PRs
/// con HttpMessageHandler simulado (sin llamadas reales).
/// </summary>
public class GitHubServiceTests
{
    private static (GitHubService, FakeHttpHandler) CrearServicio(string token = "tok-prueba")
    {
        var handler = new FakeHttpHandler();
        var http = new HttpClient(handler);
        return (new GitHubService(http, token), handler);
    }

    [Fact]
    public async Task CrearFork_envia_POST_con_autorizacion()
    {
        var (svc, handler) = CrearServicio();
        handler.Responder = _ => FakeHttpHandler.Json("{\"full_name\":\"germa/RuFFy-Launcher\"}");

        var resultado = await svc.CrearForkAsync("RuFFyGTLP/RuFFy-Launcher");

        Assert.Equal("germa/RuFFy-Launcher", resultado);
        var peticion = handler.Peticiones.Single();
        Assert.Equal(HttpMethod.Post, peticion.Method);
        Assert.Contains("/repos/RuFFyGTLP/RuFFy-Launcher/forks", peticion.RequestUri!.AbsolutePath);
        Assert.Equal("Bearer", peticion.Headers.Authorization!.Scheme);
        Assert.Equal("tok-prueba", peticion.Headers.Authorization.Parameter);
    }

    [Fact]
    public async Task CrearFork_ya_existente_no_es_error()
    {
        var (svc, handler) = CrearServicio();
        handler.Responder = _ => FakeHttpHandler.Error(HttpStatusCode.Conflict, "fork ya existe");

        var resultado = await svc.CrearForkAsync("owner/repo");

        Assert.Equal("owner/repo", resultado);
    }

    [Fact]
    public async Task ObtenerShaRama_devuelve_sha_de_la_ref()
    {
        var (svc, handler) = CrearServicio();
        handler.Responder = _ => FakeHttpHandler.Json(
            "{\"object\":{\"sha\":\"abc123\"}}");

        var sha = await svc.ObtenerShaRamaAsync("owner/repo", "main");

        Assert.Equal("abc123", sha);
    }

    [Fact]
    public async Task ObtenerShaRama_inexistente_devuelve_null()
    {
        var (svc, handler) = CrearServicio();
        handler.Responder = _ => FakeHttpHandler.Error(HttpStatusCode.NotFound, "not found");

        var sha = await svc.ObtenerShaRamaAsync("owner/repo", "rama-fantasma");

        Assert.Null(sha);
    }

    [Fact]
    public async Task SubirArchivo_sin_sha_usa_PUT_para_crear()
    {
        var (svc, handler) = CrearServicio();
        handler.Responder = _ => FakeHttpHandler.Json("{\"content\":{\"sha\":\"nuevo\"}}");

        await svc.SubirArchivoAsync("owner/repo", "catalogo.json", "trabajo/germa", "{}", "mensaje");

        var peticion = handler.Peticiones.Single();
        Assert.Equal(HttpMethod.Put, peticion.Method);
        Assert.DoesNotContain("\"sha\"", handler.Cuerpos.Single());
        Assert.Contains("\"branch\":\"trabajo/germa\"", handler.Cuerpos.Single());
    }

    [Fact]
    public async Task SubirArchivo_con_sha_incluye_sha_en_el_cuerpo()
    {
        var (svc, handler) = CrearServicio();
        handler.Responder = _ => FakeHttpHandler.Json("{\"content\":{\"sha\":\"nuevo\"}}");

        await svc.SubirArchivoAsync("owner/repo", "catalogo.json", "trabajo/germa", "{}", "mensaje", "sha-viejo");

        Assert.Contains("\"sha\":\"sha-viejo\"", handler.Cuerpos.Single());
    }

    [Fact]
    public async Task ObtenerArchivo_decodifica_contenido_base64()
    {
        var (svc, handler) = CrearServicio();
        var base64 = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("{\"schemaVersion\":2}"));
        handler.Responder = _ => FakeHttpHandler.Json(
            $"{{\"sha\":\"abc\",\"content\":\"{base64}\"}}");

        var archivo = await svc.ObtenerArchivoAsync("owner/repo", "catalogo.json", "main");

        Assert.NotNull(archivo);
        Assert.Equal("abc", archivo!.Sha);
        Assert.Equal("{\"schemaVersion\":2}", archivo.Contenido);
    }

    [Fact]
    public async Task CrearPR_devuelve_el_numero_del_PR()
    {
        var (svc, handler) = CrearServicio();
        handler.Responder = _ => FakeHttpHandler.Json("{\"number\":42}");

        var numero = await svc.CrearPRAsync("owner/repo", "titulo", "cuerpo", "trabajo/germa");

        Assert.Equal(42, numero);
        Assert.Equal(HttpMethod.Post, handler.Peticiones.Single().Method);
        Assert.Contains("/pulls", handler.Peticiones.Single().RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task Error_HTTP_lanza_GitHubApiException_con_codigo()
    {
        var (svc, handler) = CrearServicio("token-malo");
        handler.Responder = _ => FakeHttpHandler.Error(HttpStatusCode.Unauthorized, "Bad credentials");

        var ex = await Assert.ThrowsAsync<GitHubApiException>(
            () => svc.CrearForkAsync("owner/repo"));

        Assert.Equal(401, ex.Codigo);
    }

    [Fact]
    public async Task ListarPRs_parsea_la_lista_de_PRs()
    {
        var (svc, handler) = CrearServicio();
        handler.Responder = _ => FakeHttpHandler.Json(
            "[{\"number\":1,\"title\":\"PR uno\"},{\"number\":2,\"title\":\"PR dos\"}]");

        var prs = await svc.ListarPRsAsync("owner/repo", "open");

        Assert.Equal(2, prs.Count);
        Assert.Equal(1, prs[0].Numero);
        Assert.Equal("PR dos", prs[1].Titulo);
    }
}