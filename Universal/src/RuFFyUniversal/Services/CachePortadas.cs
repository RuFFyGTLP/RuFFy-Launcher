using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;

namespace RuFFyUniversal.Services;

/// <summary>
/// Caché local de portadas (Fase 2). Descarga URLs a Data\cache\portadas
/// con nombre derivado del hash de la URL, para uso offline y para no
/// repetir descargas.
/// </summary>
public class CachePortadas
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(15)
    };

    private readonly string _carpeta;

    public CachePortadas(string carpeta)
    {
        _carpeta = carpeta;
        Directory.CreateDirectory(carpeta);
    }

    /// <summary>Devuelve la ruta local cacheada para una URL (la crea si hace falta).</summary>
    public async Task<string?> ObtenerOCachear(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;

        // Si ya es una ruta local, se usa directamente
        if (File.Exists(url)) return url;

        var nombre = Hash(url) + ".img";
        var destino = Path.Combine(_carpeta, nombre);
        if (File.Exists(destino)) return destino;

        try
        {
            var bytes = await Http.GetByteArrayAsync(url);
            await File.WriteAllBytesAsync(destino, bytes);
            return destino;
        }
        catch (HttpRequestException)
        {
            return null; // sin red o URL inválida: la tarjeta muestra placeholder
        }
        catch (TaskCanceledException)
        {
            return null;
        }
    }

    private static string Hash(string url)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(url));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}