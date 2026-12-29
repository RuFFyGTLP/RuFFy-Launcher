using System.IO;
using System.Text.Json;
using RuFFyUniversal.Models;

namespace RuFFyUniversal.Services;

/// <summary>
/// Carga, valida, migra y guarda el catálogo local (Data\catalogo.json).
/// Hace copia de seguridad antes de cada guardado (retención de 5).
/// </summary>
public class CatalogoService
{
    private static readonly JsonSerializerOptions Opciones = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    private readonly string _ruta;

    /// <summary>Catálogo cargado en memoria.</summary>
    public Catalogo Actual { get; private set; } = new();

    /// <summary>Errores de la última carga/validación (vacío si todo OK).</summary>
    public List<string> Errores { get; private set; } = new();

    public CatalogoService(string ruta)
    {
        _ruta = ruta;
    }

    /// <summary>
    /// Carga el catálogo desde disco. Si el fichero no existe, crea uno vacío.
    /// Valida y migra; si la validación falla, deja Errores con el detalle.
    /// </summary>
    public List<string> Cargar()
    {
        Errores.Clear();
        if (!File.Exists(_ruta))
        {
            Actual = new Catalogo();
            Guardar();
            return Errores;
        }

        try
        {
            var json = File.ReadAllText(_ruta);
            var cargado = JsonSerializer.Deserialize<Catalogo>(json, Opciones);
            if (cargado is null)
            {
                Errores.Add("El catálogo está vacío o corrupto.");
                Actual = new Catalogo();
                return Errores;
            }
            ValidadorCatalogo.Migrar(cargado);
            Errores = ValidadorCatalogo.Validar(cargado);
            Actual = cargado;
        }
        catch (JsonException ex)
        {
            Errores.Add($"JSON inválido: {ex.Message}");
            Actual = new Catalogo();
        }
        return Errores;
    }

    /// <summary>
    /// Guarda el catálogo con copia de seguridad previa (retención de 5 copias).
    /// </summary>
    public void Guardar()
    {
        if (File.Exists(_ruta))
        {
            try
            {
                var carpetaBackups = Path.Combine(Path.GetDirectoryName(_ruta)!, "backups");
                Directory.CreateDirectory(carpetaBackups);
                var destino = Path.Combine(carpetaBackups,
                    $"catalogo-{DateTime.Now:yyyyMMddHHmmss}.json");
                File.Copy(_ruta, destino);

                // Retención: mantener solo las 5 copias más recientes
                var copias = Directory.GetFiles(carpetaBackups, "catalogo-*.json")
                    .OrderBy(f => f, StringComparer.Ordinal).ToList();
                foreach (var viejo in copias.Take(Math.Max(0, copias.Count - 5)))
                {
                    File.Delete(viejo);
                }
            }
            catch (IOException)
            {
                // Si el backup falla, no bloqueamos el guardado
            }
        }
        File.WriteAllText(_ruta, JsonSerializer.Serialize(Actual, Opciones));
    }
}
