using System.ComponentModel;
using System.Globalization;
using System.Resources;

namespace RuFFyUniversal.Services;

/// <summary>
/// Fuente de notificación del idioma activo (INotifyPropertyChanged).
/// Permite que los bindings de la UI (markup extension Traducir)
/// se refresquen en vivo al cambiar el idioma.
/// </summary>
public sealed class FuenteIdioma : INotifyPropertyChanged
{
    /// <summary>Idioma activo ("es" o "en"); se refresca al cambiarlo.</summary>
    public string Idioma => Localizador.Idioma;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Notifica a los bindings que el idioma ha cambiado.</summary>
    public void Notificar() =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Idioma)));
}

/// <summary>
/// Acceso centralizado a los recursos de idioma (ES/EN).
/// Idioma por defecto: español. Cambiable en tiempo de ejecución.
/// Los .resx se emiten como satélites "RuFFyUniversal.Resources.Strings.{cultura}".
/// </summary>
public static class Localizador
{
    /// <summary>Culturas soportadas.</summary>
    private static readonly string[] CulturasSoportadas = { "es", "en" };

    // ResourceManager único; la cultura se pasa explícitamente en cada GetString.
    private static readonly ResourceManager Manager =
        new("RuFFyUniversal.Resources.Strings", typeof(Localizador).Assembly);

    /// <summary>Cultura activa ("es" o "en"). Por defecto español.</summary>
    public static string Idioma { get; private set; } = "es";

    /// <summary>Se dispara cuando cambia el idioma (para refrescar vistas).</summary>
    public static event Action? IdiomaCambiado;

    /// <summary>Fuente estática para bindings; se notifica al cambiar idioma.</summary>
    public static FuenteIdioma Fuente { get; } = new();

    /// <summary>Cambia el idioma activo y notifica a los suscritos.</summary>
    public static void CambiarIdioma(string cultura)
    {
        if (Array.IndexOf(CulturasSoportadas, cultura) < 0)
            throw new ArgumentException($"Cultura no soportada: {cultura}");
        Idioma = cultura;
        // Mantener CurrentUICulture alineada para componentes que la usen
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultura);
        // Refresca los bindings de la UI (Traducir) y avisa a los suscritos
        Fuente.Notificar();
        IdiomaCambiado?.Invoke();
    }

    /// <summary>Devuelve el texto de una clave en el idioma activo.</summary>
    public static string T(string clave)
    {
        var cultura = CultureInfo.GetCultureInfo(Idioma);
        return Manager.GetString(clave, cultura) ?? clave;
    }
}