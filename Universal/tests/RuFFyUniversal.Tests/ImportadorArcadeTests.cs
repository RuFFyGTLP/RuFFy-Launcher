using System.Text.Json;
using RuFFyUniversal.Models;
using RuFFyUniversal.Services;
using Xunit;

namespace RuFFyUniversal.Tests;

/// <summary>
/// Tests del importador de Arcade (Fase 2) y del lanzador local.
/// </summary>
public class ImportadorArcadeTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(),
        "ruffy-arcade-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    [Fact]
    public void Importa_entradas_de_Arcade_con_prefijo()
    {
        Directory.CreateDirectory(_tmp);
        var ruta = Path.Combine(_tmp, "Catalogo.json");
        File.WriteAllText(ruta, """
        [
          {
            "id": "oot",
            "title": "Zelda: Ocarina of Time",
            "system": "Switch 2",
            "engine": "Fritchii",
            "exe": "D:\\Games\\oot\\lichii.exe",
            "args": ["-g", "game.nup"],
            "required": ["D:\\Games\\oot\\game.nup"],
            "process": ["lichii"],
            "note": "perfil"
          }
        ]
        """);

        var (entradas, avisos) = new ImportadorArcade().Importar(ruta);

        Assert.Empty(avisos);
        var e = Assert.Single(entradas);
        Assert.Equal("arcade-oot", e.Id);
        Assert.Equal("Zelda: Ocarina of Time", e.Titulo);
        Assert.Equal("port", e.Tipo);
        Assert.Equal("playable", e.Estado);
        Assert.Equal("Switch 2", e.Origen);
        Assert.Equal(new[] { "-g", "game.nup" }, e.Args);
    }

    [Fact]
    public void Fichero_inexistente_produce_aviso()
    {
        var (entradas, avisos) = new ImportadorArcade()
            .Importar(Path.Combine(_tmp, "no-existe.json"));
        Assert.Empty(entradas);
        Assert.Single(avisos);
    }

    [Fact]
    public void Id_duplicado_en_Arcade_se_conserva_la_primera()
    {
        Directory.CreateDirectory(_tmp);
        var ruta = Path.Combine(_tmp, "Catalogo.json");
        File.WriteAllText(ruta, """
        [
          { "id": "x", "title": "Uno", "exe": "a.exe" },
          { "id": "x", "title": "Dos", "exe": "b.exe" }
        ]
        """);

        var (entradas, avisos) = new ImportadorArcade().Importar(ruta);

        Assert.Single(entradas);
        Assert.Equal("Uno", entradas[0].Titulo);
        Assert.Contains(avisos, a => a.Contains("duplicado"));
    }
}

/// <summary>
/// Tests del lanzador local con validación de ficheros.
/// </summary>
public class LanzadorLocalTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(),
        "ruffy-lanzador-tests-" + Guid.NewGuid().ToString("N"));

    public LanzadorLocalTests() => Directory.CreateDirectory(_tmp);

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    [Fact]
    public void Sin_exe_no_se_puede_lanzar()
    {
        var entrada = new EntradaCatalogo { Id = "t", Titulo = "T", Exe = "" };
        var resultado = new LanzadorLocal().Validar(entrada);
        Assert.False(resultado.PodeLanzarse);
        Assert.Contains(resultado.Problemas, p => p.Contains("ejecutable"));
    }

    [Fact]
    public void Exe_inexistente_produce_error()
    {
        var entrada = new EntradaCatalogo
        {
            Id = "t", Titulo = "T",
            Exe = Path.Combine(_tmp, "no-existe.exe")
        };
        var resultado = new LanzadorLocal().Validar(entrada);
        Assert.False(resultado.PodeLanzarse);
    }

    [Fact]
    public void Fichero_requerido_faltante_bloquea_lanzamiento()
    {
        var exe = Path.Combine(_tmp, "juego.exe");
        File.WriteAllText(exe, "MZ");
        var entrada = new EntradaCatalogo
        {
            Id = "t", Titulo = "T", Exe = exe,
            Requeridos = new() { Path.Combine(_tmp, "data.pak") }
        };
        var resultado = new LanzadorLocal().Validar(entrada);
        Assert.False(resultado.PodeLanzarse);
        Assert.Contains(resultado.Problemas, p => p.Contains("data.pak"));
    }

    [Fact]
    public void Entrada_completa_se_valida()
    {
        var exe = Path.Combine(_tmp, "juego.exe");
        File.WriteAllText(exe, "MZ");
        var pak = Path.Combine(_tmp, "data.pak");
        File.WriteAllText(pak, "PAK");
        var entrada = new EntradaCatalogo
        {
            Id = "t", Titulo = "T", Exe = exe,
            Requeridos = new() { pak }
        };
        var resultado = new LanzadorLocal().Validar(entrada);
        Assert.True(resultado.PodeLanzarse);
    }
}

/// <summary>
/// Tests de la migración de rutas (D: ↔ E:).
/// </summary>
public class MigradorRutasTests
{
    [Fact]
    public void MigrarRuta_reemplaza_raiz_antigua()
    {
        var resultado = MigradorRutas.MigrarRuta(
            @"D:\Games\Juego\juego.exe", @"D:\Games", @"E:\Games");
        Assert.Equal(@"E:\Games\Juego\juego.exe", resultado);
    }

    [Fact]
    public void MigrarRuta_no_toca_rutas_que_no_empiezan_por_la_raiz()
    {
        var resultado = MigradorRutas.MigrarRuta(
            @"C:\Otro\juego.exe", @"D:\Games", @"E:\Games");
        Assert.Equal(@"C:\Otro\juego.exe", resultado);
    }

    [Fact]
    public void MigrarEntrada_reescribe_exe_args_y_requeridos()
    {
        var entrada = new EntradaCatalogo
        {
            Exe = @"D:\Games\Juego\juego.exe",
            Args = new() { @"D:\Games\Juego\data.pak" },
            Requeridos = new() { @"D:\Games\Juego\save.dat" }
        };
        MigradorRutas.MigrarEntrada(entrada, @"D:\Games", @"E:\Games");
        Assert.Equal(@"E:\Games\Juego\juego.exe", entrada.Exe);
        Assert.Equal(@"E:\Games\Juego\data.pak", entrada.Args[0]);
        Assert.Equal(@"E:\Games\Juego\save.dat", entrada.Requeridos[0]);
    }
}