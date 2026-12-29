using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace RuFFyUniversal.Tests;

/// <summary>
/// HttpMessageHandler simulado para probar GitHubService y SyncService
/// sin llamadas reales a la API.
/// </summary>
public class FakeHttpHandler : HttpMessageHandler
{
    /// <summary>Peticiones recibidas, en orden.</summary>
    public List<HttpRequestMessage> Peticiones { get; } = new();

    /// <summary>Cuerpos de las peticiones (para inspeccionar PUT/POST).</summary>
    public List<string> Cuerpos { get; } = new();

    /// <summary>Función que decide la respuesta según la petición.</summary>
    public Func<HttpRequestMessage, HttpResponseMessage> Responder { get; set; } =
        _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json")
        };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Peticiones.Add(request);
        if (request.Content is not null)
        {
            Cuerpos.Add(await request.Content.ReadAsStringAsync());
        }
        return Responder(request);
    }

    public static HttpResponseMessage Json(string contenido) =>
        new(HttpStatusCode.OK) { Content = new StringContent(contenido, Encoding.UTF8, "application/json") };

    public static HttpResponseMessage Error(HttpStatusCode codigo, string mensaje = "error") =>
        new(codigo) { Content = new StringContent($"{{\"message\":\"{mensaje}\"}}", Encoding.UTF8, "application/json") };
}