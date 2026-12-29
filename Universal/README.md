# RuFFy Universal

Centro de trabajo conjunto para la comunidad: catálogo compartido de ports, remakes, remasters, decomp y mods de juegos a PC, con tareas y contribuciones gestionadas vía GitHub (fork + rama por persona, sin git local).

## Características

- Catálogo compartido con esquema versionado y migración automática.
- Tareas por proyecto: quién hace qué y en qué estado.
- Sincronización vía API de GitHub (fork → rama → PR → merge).
- Lanzamiento de juegos (función secundaria) con validación de exe y ficheros requeridos.
- Importador de catálogos de RuFFy Arcade.
- Interfaz dark gaming moderna (.NET 8 + WPF, MVVM).
- Español e inglés desde el día 1.

## Requisitos

- Windows 10/11
- Runtime .NET 8 o superior (con RollForward Major puede usar .NET 10+)

## Desarrollo

```powershell
dotnet build Universal/src/RuFFyUniversal/RuFFyUniversal.csproj
dotnet test Universal/tests/RuFFyUniversal.Tests/RuFFyUniversal.Tests.csproj
dotnet run --project Universal/src/RuFFyUniversal/RuFFyUniversal.csproj
```

## Licencia

GPL-3.0-only. Véase [LICENSE](LICENSE).