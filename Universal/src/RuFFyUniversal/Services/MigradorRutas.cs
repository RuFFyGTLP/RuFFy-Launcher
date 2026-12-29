using System.IO;
using System.Text.RegularExpressions;
using RuFFyUniversal.Models;

namespace RuFFyUniversal.Services;

/// <summary>
/// Migración de rutas al mover la carpeta de juegos (D: ↔ E:, plan v5).
/// Reescribe exe/args/required cuando la raíz antigua deja de existir
/// y la nueva contiene la misma estructura.
/// </summary>
public class MigradorRutas
{
    /// <summary>
    /// Reemplaza la raíz antigua por la nueva en una ruta.
    /// Solo actúa si la ruta empieza por la raíz antigua.
    /// </summary>
    public static string MigrarRuta(string ruta, string raizAntigua, string raizNueva)
    {
        if (string.IsNullOrEmpty(ruta) || string.IsNullOrEmpty(raizAntigua)) return ruta;
        if (ruta.StartsWith(raizAntigua, StringComparison.OrdinalIgnoreCase))
        {
            return raizNueva + ruta[raizAntigua.Length..];
        }
        return ruta;
    }

    /// <summary>
    /// Migra todas las rutas de una entrada (exe, args, requeridos).
    /// </summary>
    public static void MigrarEntrada(EntradaCatalogo entrada, string raizAntigua, string raizNueva)
    {
        entrada.Exe = MigrarRuta(entrada.Exe, raizAntigua, raizNueva);
        for (int i = 0; i < entrada.Args.Count; i++)
        {
            entrada.Args[i] = MigrarRuta(entrada.Args[i], raizAntigua, raizNueva);
        }
        for (int i = 0; i < entrada.Requeridos.Count; i++)
        {
            entrada.Requeridos[i] = MigrarRuta(entrada.Requeridos[i], raizAntigua, raizNueva);
        }
    }

    /// <summary>
    /// Detecta si una ruta usa una raíz que ya no existe pero cuya
    /// equivalente en la raíz nueva sí. Devuelve la raíz antigua detectada
    /// o null si no hay nada que migrar.
    /// </summary>
    public static string? DetectarRaizMuerta(string ruta, string raizNueva)
    {
        if (string.IsNullOrEmpty(ruta)) return null;
        // Extrae la raíz (unidad + primera carpeta): "D:\Games\Juego\..." → "D:\Games"
        var match = Regex.Match(ruta, @"^([A-Za-z]:\\[^\\]+)");
        if (!match.Success) return null;
        var raiz = match.Groups[1].Value;
        if (Directory.Exists(raiz)) return null; // la raíz existe: no hay que migrar
        var equivalente = raizNueva + raiz[2..]; // misma estructura en la raíz nueva
        return Directory.Exists(equivalente) ? raiz : null;
    }
}