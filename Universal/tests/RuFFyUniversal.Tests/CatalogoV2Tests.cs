using RuFFyUniversal.Models;
using RuFFyUniversal.Services;
using Xunit;

namespace RuFFyUniversal.Tests;

/// <summary>
/// Tests del esquema v2 (plan v6): migración v1→v2, tareas por proyecto
/// y registro de contribuciones.
/// </summary>
public class CatalogoV2Tests
{
    private static Catalogo CatalogoV1() => new()
    {
        SchemaVersion = 1,
        Entries = new()
        {
            new EntradaCatalogo { Id = "j1", Titulo = "Juego 1", Tipo = "port", Estado = "playable" }
        }
    };

    [Fact]
    public void Migrar_v1_a_v2_activa_tareas_y_contribuciones()
    {
        var c = CatalogoV1();
        ValidadorCatalogo.Migrar(c);
        Assert.Equal(2, c.SchemaVersion);
        Assert.NotNull(c.Tareas);
        Assert.NotNull(c.Contribuciones);
        Assert.Empty(erroresEsperados(c));
    }

    [Fact]
    public void Catalogo_v1_sin_migrar_sigue_siendo_valido()
    {
        // Compatibilidad hacia atrás: un v1 se valida sin errores
        var errores = ValidadorCatalogo.Validar(CatalogoV1());
        Assert.Empty(errores);
    }

    [Fact]
    public void Tarea_con_estado_invalido_produce_error()
    {
        var c = CatalogoV1();
        ValidadorCatalogo.Migrar(c);
        c.Tareas.Add(new Tarea { Id = "t1", EntradaId = "j1", Titulo = "T", Estado = "casi" });
        var errores = ValidadorCatalogo.Validar(c);
        Assert.Contains(errores, e => e.Contains("estado inválido"));
    }

    [Fact]
    public void Tarea_con_entrada_inexistente_produce_error()
    {
        var c = CatalogoV1();
        ValidadorCatalogo.Migrar(c);
        c.Tareas.Add(new Tarea { Id = "t1", EntradaId = "fantasma", Titulo = "T", Estado = "pendiente" });
        var errores = ValidadorCatalogo.Validar(c);
        Assert.Contains(errores, e => e.Contains("entrada inexistente"));
    }

    [Fact]
    public void Tarea_valida_no_produce_errores()
    {
        var c = CatalogoV1();
        ValidadorCatalogo.Migrar(c);
        c.Tareas.Add(new Tarea
        {
            Id = "t1", EntradaId = "j1", Titulo = "T",
            Estado = "en-curso", Tipo = "portada", AsignadoA = "germa"
        });
        Assert.Empty(ValidadorCatalogo.Validar(c));
    }

    [Fact]
    public void Contribucion_sin_autor_produce_error()
    {
        var c = CatalogoV1();
        ValidadorCatalogo.Migrar(c);
        c.Contribuciones.Add(new Contribucion { Descripcion = "cambió X" });
        var errores = ValidadorCatalogo.Validar(c);
        Assert.Contains(errores, e => e.Contains("sin 'autor'"));
    }

    [Fact]
    public void Contribucion_valida_no_produce_errores()
    {
        var c = CatalogoV1();
        ValidadorCatalogo.Migrar(c);
        c.Contribuciones.Add(new Contribucion
        {
            Autor = "germa", Descripcion = "cambió X", Rama = "feature", Tipo = "catalogo"
        });
        Assert.Empty(ValidadorCatalogo.Validar(c));
    }

    private static List<string> erroresEsperados(Catalogo c) => ValidadorCatalogo.Validar(c);
}