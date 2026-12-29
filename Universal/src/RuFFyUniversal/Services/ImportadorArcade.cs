using System.IO;
using System.Text.Json;
using RuFFyUniversal.Models;

namespace RuFFyUniversal.Services;

/// <summary>
/// Importador del catálogo de Arcade al esquema Universal v1 (Fase 2).
/// Lee Arcade\Catalogo.json (lista de entradas con id/title/system/engine/
/// exe/args/required/process/note) y produce entradas Universal con
/// type=port y status=playable por defecto.
/// </summary>
public class ImportadorArcade
{
    private static readonly JsonSerializerOptions Opciones = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Entrada cruda del catálogo de Arcade (formato histórico).
    /// </summary>
    private class EntradaArcade
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public string System { get; set; } = "";
        public string Engine { get; set; } = "";
        public string Exe { get; set; } = "";
        public List<string> Args { get; set; } = new();
        public List<string> Required { get; set; } = new();
        public List<string> Process { get; set; } = new();
        public string Note { get; set; } = "";
    }

    /// <summary>
    /// Importa un fichero Catalogo.json de Arcade. Devuelve las entradas
    /// convertidas y la lista de avisos (ids duplicados, campos vacíos…).
    /// No modifica el catálogo destino; el llamador decide qué fusionar.
    /// </summary>
    public (List<EntradaCatalogo> Entradas, List<string> Avisos) Importar(string rutaArcade)
    {
        var avisos = new List<string>();
        var entradas = new List<EntradaCatalogo>();

        if (!File.Exists(rutaArcade))
        {
            avisos.Add($"No existe el catálogo de Arcade: {rutaArcade}");
            return (entradas, avisos);
        }

        List<EntradaArcade>? crudo;
        try
        {
            crudo = JsonSerializer.Deserialize<List<EntradaArcade>>(
                File.ReadAllText(rutaArcade), Opciones);
        }
        catch (JsonException ex)
        {
            avisos.Add($"JSON inválido en el catálogo de Arcade: {ex.Message}");
            return (entradas, avisos);
        }

        if (crudo is null || crudo.Count == 0)
        {
            avisos.Add("El catálogo de Arcade está vacío.");
            return (entradas, avisos);
        }

        var idsVistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var a in crudo)
        {
            if (string.IsNullOrWhiteSpace(a.Id))
            {
                avisos.Add($"Entrada de Arcade sin id (título: '{a.Title}'): ignorada.");
                continue;
            }
            if (!idsVistos.Add(a.Id))
            {
                avisos.Add($"Id duplicado en Arcade: '{a.Id}': se conserva la primera.");
                continue;
            }
            if (string.IsNullOrWhiteSpace(a.Title))
            {
                avisos.Add($"La entrada '{a.Id}' de Arcade no tiene título.");
            }

            entradas.Add(new EntradaCatalogo
            {
                Id = $"arcade-{a.Id}",
                Titulo = a.Title,
                Tipo = "port",
                Origen = a.System,
                Sistema = "PC",
                Motor = a.Engine,
                Exe = a.Exe,
                Args = a.Args,
                Requeridos = a.Required,
                Procesos = a.Process,
                Estado = "playable",
                Notas = a.Note
            });
        }

        return (entradas, avisos);
    }
}