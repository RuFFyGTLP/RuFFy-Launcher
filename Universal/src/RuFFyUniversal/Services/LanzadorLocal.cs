using System.Diagnostics;
using System.IO;
using RuFFyUniversal.Models;

namespace RuFFyUniversal.Services;

/// <summary>
/// Resultado de validar una entrada antes de lanzarla.
/// </summary>
public class ResultadoValidacion
{
    public bool PodeLanzarse { get; init; }
    public List<string> Problemas { get; init; } = new();

    public static ResultadoValidacion Ok() => new() { PodeLanzarse = true };
    public static ResultadoValidacion Error(params string[] problemas)
        => new() { PodeLanzarse = false, Problemas = problemas.ToList() };
}

/// <summary>
/// Lanza juegos locales con validación previa (Fase 2).
/// Valida que el exe exista y que los ficheros requeridos estén presentes.
/// </summary>
public class LanzadorLocal
{
    /// <summary>
    /// Valida una entrada del catálogo. Comprueba:
    /// - que el exe está configurado y existe;
    /// - que todos los ficheros "required" existen.
    /// </summary>
    public ResultadoValidacion Validar(EntradaCatalogo entrada)
    {
        var problemas = new List<string>();

        if (string.IsNullOrWhiteSpace(entrada.Exe))
        {
            problemas.Add("La entrada no tiene ejecutable configurado.");
        }
        else if (!File.Exists(entrada.Exe))
        {
            problemas.Add($"No existe el ejecutable: {entrada.Exe}");
        }

        foreach (var requerido in entrada.Requeridos)
        {
            if (!File.Exists(requerido))
            {
                problemas.Add($"Falta el fichero requerido: {requerido}");
            }
        }

        if (problemas.Count > 0)
        {
            return new ResultadoValidacion { PodeLanzarse = false, Problemas = problemas };
        }
        return ResultadoValidacion.Ok();
    }

    /// <summary>
    /// Lanza el juego si la validación pasa. Devuelve el proceso iniciado
    /// o null si la validación falla (el llamador muestra los problemas).
    /// </summary>
    public Process? Lanzar(EntradaCatalogo entrada)
    {
        var validacion = Validar(entrada);
        if (!validacion.PodeLanzarse)
        {
            return null;
        }

        var psi = new ProcessStartInfo
        {
            FileName = entrada.Exe,
            WorkingDirectory = Path.GetDirectoryName(entrada.Exe) ?? "",
            UseShellExecute = false
        };
        foreach (var arg in entrada.Args)
        {
            psi.ArgumentList.Add(arg);
        }
        return Process.Start(psi);
    }
}