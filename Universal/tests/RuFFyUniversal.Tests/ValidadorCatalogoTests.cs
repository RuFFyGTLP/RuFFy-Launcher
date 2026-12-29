using RuFFyUniversal.Models;
using RuFFyUniversal.Services;
using Xunit;

namespace RuFFyUniversal.Tests;

/// <summary>
/// Tests del validador del catálogo (Fase 2): esquema, ids únicos,
/// tipos y estados válidos.
/// </summary>
public class ValidadorCatalogoTests
{
    private static Catalogo CatalogoValido() => new()
    {
        SchemaVersion = 1,
        Entries = new()
        {
            new EntradaCatalogo { Id = "j1", Titulo = "Juego 1", Tipo = "port", Estado = "playable" }
        }
    };

    [Fact]
    public void Catalogo_valido_no_produce_errores()
    {
        var errores = ValidadorCatalogo.Validar(CatalogoValido());
        Assert.Empty(errores);
    }

    [Fact]
    public void Catalogo_nulo_produce_error()
    {
        var errores = ValidadorCatalogo.Validar(null);
        Assert.Contains("nulo", errores[0]);
    }

    [Fact]
    public void Esquema_mas_nuevo_que_soportado_produce_error()
    {
        var c = CatalogoValido();
        c.SchemaVersion = ValidadorCatalogo.VersionEsquemaActual + 1;
        var errores = ValidadorCatalogo.Validar(c);
        Assert.Contains(errores, e => e.Contains("más nuevo"));
    }

    [Fact]
    public void Id_duplicado_produce_error()
    {
        var c = CatalogoValido();
        c.Entries.Add(new EntradaCatalogo { Id = "j1", Titulo = "Otro", Tipo = "mod", Estado = "idea" });
        var errores = ValidadorCatalogo.Validar(c);
        Assert.Contains(errores, e => e.Contains("duplicado"));
    }

    [Fact]
    public void Tipo_invalido_produce_error()
    {
        var c = CatalogoValido();
        c.Entries[0].Tipo = "galaxy";
        var errores = ValidadorCatalogo.Validar(c);
        Assert.Contains(errores, e => e.Contains("tipo inválido"));
    }

    [Fact]
    public void Estado_invalido_produce_error()
    {
        var c = CatalogoValido();
        c.Entries[0].Estado = "casi";
        var errores = ValidadorCatalogo.Validar(c);
        Assert.Contains(errores, e => e.Contains("estado inválido"));
    }

    [Fact]
    public void Migrar_asigna_version_cuando_ausente()
    {
        var c = new Catalogo { SchemaVersion = 0 };
        ValidadorCatalogo.Migrar(c);
        Assert.Equal(ValidadorCatalogo.VersionEsquemaActual, c.SchemaVersion);
    }
}