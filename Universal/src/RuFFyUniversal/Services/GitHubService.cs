using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace RuFFyUniversal.Services;

/// <summary>
/// Error de la API de GitHub con el código HTTP asociado.
/// </summary>
public class GitHubApiException : Exception
{
    /// <summary>Código HTTP de la respuesta (401, 404, 409, …).</summary>
    public int Codigo { get; }

    public GitHubApiException(int codigo, string mensaje) : base(mensaje) => Codigo = codigo;
}

/// <summary>Fichero remoto leído de GitHub (sha para updates y contenido).</summary>
public record ArchivoRemoto(string Sha, string Contenido);

/// <summary>Resumen de un pull request para el panel de trabajo.</summary>
public record PullRequestInfo(int Numero, string Titulo, string Estado);

/// <summary>
/// Cliente REST de GitHub para el flujo fork + rama por persona (plan v6).
/// No usa git local: todo vía API (forks, ramas, contents, pull requests).
/// </summary>
public class GitHubService
{
    private const string ApiBase = "https://api.github.com";

    private static readonly JsonSerializerOptions Opciones = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _http;

    public GitHubService(HttpClient http, string? token = null)
    {
        _http = http;
        if (!string.IsNullOrWhiteSpace(token))
        {
            _http.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", token);
        }
        _http.DefaultRequestHeaders.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("RuFFyUniversal/0.1");
    }

    /// <summary>
    /// Crea un fork del repo original hacia la cuenta del usuario.
    /// Si el fork ya existe (409), se considera éxito.
    /// </summary>
    public async Task<string> CrearForkAsync(string repoOrigen)
    {
        using var respuesta = await _http.PostAsync($"{ApiBase}/repos/{repoOrigen}/forks", EmptyContent());
        if (respuesta.StatusCode == HttpStatusCode.Conflict)
        {
            // Fork ya existente: no es un error
            return repoOrigen;
        }
        await AsegurarExitoAsync(respuesta, "crear fork");
        using var doc = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        return doc.RootElement.TryGetProperty("full_name", out var nombre) ? nombre.GetString()! : repoOrigen;
    }

    /// <summary>
    /// Devuelve el sha de una rama, o null si la rama no existe.
    /// </summary>
    public async Task<string?> ObtenerShaRamaAsync(string repo, string rama)
    {
        using var respuesta = await _http.GetAsync($"{ApiBase}/repos/{repo}/git/ref/heads/{Uri.EscapeDataString(rama)}");
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
        await AsegurarExitoAsync(respuesta, $"leer rama '{rama}'");
        using var doc = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        return doc.RootElement.TryGetProperty("object", out var obj) &&
               obj.TryGetProperty("sha", out var sha) ? sha.GetString() : null;
    }

    /// <summary>
    /// Crea una rama nueva a partir de un sha base.
    /// Si ya existe (422), se considera éxito.
    /// </summary>
    public async Task CrearRamaAsync(string repo, string rama, string shaBase)
    {
        var cuerpo = new { @ref = $"refs/heads/{rama}", sha = shaBase };
        using var respuesta = await _http.PostAsync(
            $"{ApiBase}/repos/{repo}/git/refs", JsonContent(cuerpo));
        if (respuesta.StatusCode == HttpStatusCode.UnprocessableEntity)
        {
            // Rama ya existente: no es un error
            return;
        }
        await AsegurarExitoAsync(respuesta, $"crear rama '{rama}'");
    }

    /// <summary>
    /// Lee un fichero de una rama. Devuelve null si no existe.
    /// </summary>
    public async Task<ArchivoRemoto?> ObtenerArchivoAsync(string repo, string ruta, string rama)
    {
        using var respuesta = await _http.GetAsync(
            $"{ApiBase}/repos/{repo}/contents/{ruta}?ref={Uri.EscapeDataString(rama)}");
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
        await AsegurarExitoAsync(respuesta, $"leer '{ruta}'");
        using var doc = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        var raiz = doc.RootElement;
        var sha = raiz.TryGetProperty("sha", out var s) ? s.GetString() ?? "" : "";
        string contenido = "";
        if (raiz.TryGetProperty("content", out var c) && c.ValueKind == JsonValueKind.String)
        {
            var base64 = c.GetString() ?? "";
            contenido = Encoding.UTF8.GetString(Convert.FromBase64String(base64));
        }
        return new ArchivoRemoto(sha, contenido);
    }

    /// <summary>
    /// Sube (crea o actualiza) un fichero en una rama vía contents API.
    /// 'sha' es el sha del fichero remoto (null para crear).
    /// </summary>
    public async Task SubirArchivoAsync(string repo, string ruta, string rama,
        string contenido, string mensaje, string? sha = null)
    {
        var cuerpo = new Dictionary<string, string>
        {
            ["message"] = mensaje,
            ["content"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(contenido)),
            ["branch"] = rama
        };
        if (!string.IsNullOrEmpty(sha))
        {
            cuerpo["sha"] = sha;
        }
        using var respuesta = await _http.PutAsync(
            $"{ApiBase}/repos/{repo}/contents/{ruta}", JsonContent(cuerpo));
        await AsegurarExitoAsync(respuesta, $"subir '{ruta}'");
    }

    /// <summary>
    /// Abre un pull request de la rama de trabajo hacia main.
    /// Devuelve el número del PR.
    /// </summary>
    public async Task<int> CrearPRAsync(string repo, string titulo, string cuerpo,
        string cabecera, string baseRama = "main")
    {
        var datos = new { title = titulo, body = cuerpo, head = cabecera, @base = baseRama };
        using var respuesta = await _http.PostAsync($"{ApiBase}/repos/{repo}/pulls", JsonContent(datos));
        await AsegurarExitoAsync(respuesta, "abrir PR");
        using var doc = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        return doc.RootElement.TryGetProperty("number", out var n) ? n.GetInt32() : 0;
    }

    /// <summary>
    /// Lista pull requests del repo filtrados por estado ("open", "closed", "all").
    /// </summary>
    public async Task<List<PullRequestInfo>> ListarPRsAsync(string repo, string estado = "open")
    {
        using var respuesta = await _http.GetAsync(
            $"{ApiBase}/repos/{repo}/pulls?state={estado}&per_page=50");
        await AsegurarExitoAsync(respuesta, "listar PRs");
        var lista = new List<PullRequestInfo>();
        using var doc = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        foreach (var pr in doc.RootElement.EnumerateArray())
        {
            var numero = pr.TryGetProperty("number", out var n) ? n.GetInt32() : 0;
            var titulo = pr.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";
            lista.Add(new PullRequestInfo(numero, titulo, estado));
        }
        return lista;
    }

    private static HttpContent EmptyContent() => new StringContent("", Encoding.UTF8, "application/json");

    private static HttpContent JsonContent(object datos) =>
        new StringContent(JsonSerializer.Serialize(datos, Opciones), Encoding.UTF8, "application/json");

    private static async Task AsegurarExitoAsync(HttpResponseMessage respuesta, string operacion)
    {
        if (respuesta.IsSuccessStatusCode) return;
        var detalle = await respuesta.Content.ReadAsStringAsync();
        throw new GitHubApiException((int)respuesta.StatusCode,
            $"GitHub: fallo al {operacion} ({(int)respuesta.StatusCode}): {Recortar(detalle)}");
    }

    private static string Recortar(string texto) =>
        texto.Length <= 200 ? texto : texto[..200] + "…";
}