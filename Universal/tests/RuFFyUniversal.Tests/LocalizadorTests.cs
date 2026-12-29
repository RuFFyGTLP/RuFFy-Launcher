using RuFFyUniversal.Services;
using Xunit;

namespace RuFFyUniversal.Tests;

/// <summary>
/// Tests del servicio i18n (Fase 5): cambio de idioma, validación de
/// culturas y notificación a los suscritos (refresco de la UI).
/// </summary>
public class LocalizadorTests : IDisposable
{
    public void Dispose()
    {
        // Restaurar el idioma por defecto para no afectar a otros tests
        if (Localizador.Idioma != "es")
            Localizador.CambiarIdioma("es");
    }

    [Fact]
    public void CambiarIdioma_a_en_traduce_las_claves()
    {
        Localizador.CambiarIdioma("en");

        Assert.Equal("en", Localizador.Idioma);
        Assert.Equal("Home", Localizador.T("NavInicio"));
        Assert.Equal("Synced with GitHub.", Localizador.T("EstadoSincronizado"));
    }

    [Fact]
    public void CambiarIdioma_a_es_restaura_los_textos_en_espanol()
    {
        Localizador.CambiarIdioma("en");
        Localizador.CambiarIdioma("es");

        Assert.Equal("Inicio", Localizador.T("NavInicio"));
        Assert.Equal("Sincronizado con GitHub.", Localizador.T("EstadoSincronizado"));
    }

    [Fact]
    public void CambiarIdioma_con_cultura_no_soportada_lanza_ArgumentException()
    {
        Assert.Throws<ArgumentException>(() => Localizador.CambiarIdioma("fr"));
        // El idioma activo no cambia cuando la cultura es inválida
        Assert.Equal("es", Localizador.Idioma);
    }

    [Fact]
    public void CambiarIdioma_notifica_a_los_suscritos()
    {
        int notificaciones = 0;
        Action suscriptor = () => notificaciones++;
        Localizador.IdiomaCambiado += suscriptor;
        try
        {
            Localizador.CambiarIdioma("en");
            Localizador.CambiarIdioma("es");
        }
        finally
        {
            Localizador.IdiomaCambiado -= suscriptor;
        }

        Assert.Equal(2, notificaciones);
    }

    [Fact]
    public void FuenteIdioma_notifica_PropertyChanged_al_cambiar_el_idioma()
    {
        string? propiedadNotificada = null;
        Localizador.Fuente.PropertyChanged += (_, e) => propiedadNotificada = e.PropertyName;

        Localizador.CambiarIdioma("en");

        Assert.Equal(nameof(FuenteIdioma.Idioma), propiedadNotificada);
    }
}
