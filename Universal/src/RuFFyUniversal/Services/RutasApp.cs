using System.IO;

namespace RuFFyUniversal.Services;

/// <summary>
/// Localiza las carpetas de datos de la app portable (Data\).
/// Sube desde el directorio de ejecución hasta encontrar la carpeta
/// "Universal" que contiene Data\, para funcionar sin instalación.
/// </summary>
public static class RutasApp
{
    /// <summary>Devuelve la carpeta Data\ de la app (la crea si no existe).</summary>
    public static string CarpetaDatos()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (dir.Name.Equals("Universal", StringComparison.OrdinalIgnoreCase)
                && Directory.Exists(Path.Combine(dir.FullName, "Data")))
            {
                return Path.Combine(dir.FullName, "Data");
            }
            dir = dir.Parent;
        }
        // Respaldo: Data junto al ejecutable
        var respaldo = Path.Combine(AppContext.BaseDirectory, "Data");
        Directory.CreateDirectory(respaldo);
        return respaldo;
    }

    /// <summary>Ruta del catálogo local.</summary>
    public static string RutaCatalogo() => Path.Combine(CarpetaDatos(), "catalogo.json");

    /// <summary>Ruta de la caché de portadas.</summary>
    public static string CarpetaPortadas()
    {
        var ruta = Path.Combine(CarpetaDatos(), "cache", "portadas");
        Directory.CreateDirectory(ruta);
        return ruta;
    }
}
