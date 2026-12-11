# Compilar y actualizar RuFFy Arcade

[Plan y comprobación de los 100 puntos](ESTADO-100.md) · [Guía rápida y compatibilidad](GUIA-COMPATIBILIDAD.md) · [Demostración reproducible](DEMO-ARCADE.md)

La aplicación de Windows usa WinForms y .NET Framework 4.8.1. La compilación requiere el SDK de .NET 10.0.301 y el Developer Pack de .NET Framework 4.8.1. La compilación parte de una copia de las fuentes y deja el paquete en una carpeta nueva de `%TEMP%\RuFFyArcade-Releases`. Usa referencias locales y fija el SDK y las opciones de compilación determinista.

Desde la carpeta `Arcade`, compila sin actualizar la instalación activa.

```powershell
.\Compilar-Arcade.ps1
```

La salida muestra `PackagePath`, `Version` y `Sha256`. El paquete contiene el ejecutable y `Release.json`, con su identidad, versión, huella y las huellas de las fuentes usadas. Para comprobar la reproducibilidad, compila dos veces con las mismas fuentes y herramientas y compara los campos `Sha256`.

Prueba el paquete en una copia de la biblioteca antes de instalarlo.

```powershell
$release = .\Compilar-Arcade.ps1
.\Comprobar-Arcade.ps1 -Executable (Join-Path $release.PackagePath 'RuFFy Arcade.exe')
```

La comprobación construye el formulario en segundo plano, prueba búsqueda, filtros, agrupación y favoritos, y valida los planes de arranque sin iniciar juegos. Los informes quedan en la carpeta temporal que muestra el comando.

Cierra el launcher antes de actualizar. Usa la ruta y la huella de la salida de compilación.

```powershell
.\Compilar-Arcade.ps1 -Install -PackagePath 'RUTA DEL PAQUETE' -ExpectedSha256 'HUELLA DEL PAQUETE'
```

La actualización verifica la versión y la huella, reemplaza el ejecutable de forma atómica y conserva una copia del anterior. El catálogo, los favoritos, las rutas y las preferencias permanecen en la misma carpeta.

Para volver al último ejecutable respaldado, cierra el launcher y ejecuta el comando de restauración.

```powershell
.\Compilar-Arcade.ps1 -RestoreLast
```

## Usar las mejoras

- **Gestionar plataformas** permite buscar instalaciones y revisar las altas y reparaciones antes de aplicarlas. Aquí también se añaden carpetas Steam, se consulta el estado de sincronización de Galaxy y se abre el historial de arranques.
- **Vincular ediciones** agrupa fichas concretas. Arcade precarga las equivalencias verificadas de Twilight Princess y Rayman Legends. Cada ficha agrupada conserva su plataforma y su ruta.
- **Perfiles y partidas** permite elegir la carpeta de guardado de un emulador y probar su copia y restauración. El perfil se comparte con los juegos que usan el mismo ejecutable.
- La vista **Lista** reduce la altura de cada ficha. Usa las flechas y Entrar con el teclado, o cruceta y A con un mando compatible con XInput. X marca favorito y LB/RB cambian de sección.
