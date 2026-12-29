# RuFFy Universal Launcher

Launcher comunitario **multi-tipo** (ports, remakes, remasters, decomp, mods) para mejorar juegos a PC entre varias personas, con GitHub como backend.

## Estado
- **Fase 1 en curso:** shell WPF dark gaming + esqueleto del proyecto.
- Plan v5 cerrado (9/10). Ver hitos en la conversación del proyecto.

## Stack
- .NET 8 + WPF + CommunityToolkit.Mvvm (MVVM).
- App **portable**: todo en esta carpeta; datos en `Data\`.
- Licencia GPL-3.0.
- Idiomas: español + inglés (recursos en `src/RuFFyUniversal/Resources/`).

## Estructura
```
Universal\
├── Data\                  # catálogo.json (semilla), cache\ (portadas, Fase 2)
├── docs\                  # mockup de la Home
└── src\RuFFyUniversal\    # proyecto WPF
    ├── Models\            # esquema del catálogo v1
    ├── ViewModels\        # MVVM (CommunityToolkit)
    ├── Views\             # MainWindow (shell)
    ├── Themes\            # DarkGaming.xaml (paleta aurora)
    └── Resources\         # Strings.es.resx / Strings.en.resx
```

## Compilar
```powershell
dotnet build src\RuFFyUniversal\RuFFyUniversal.csproj
dotnet run --project src\RuFFyUniversal\RuFFyUniversal.csproj
```

## Relación con Arcade
Arcade queda **intacto**; Universal convive con él. Solo se reutiliza código de Arcade si su licencia lo permite (pendiente de verificar).
