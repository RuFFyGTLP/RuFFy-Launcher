# Demostración compartible de RuFFy Arcade

Un recorrido reproducible de aproximadamente dos minutos muestra cómo Arcade reúne fichas de distintos orígenes, diagnostica una ruta pendiente y recupera una sesión reciente. El escenario usa portadas originales generadas por el script y un proceso WinForms sintético. Se puede mostrar sin iniciar sesión en tiendas y sin copiar una biblioteca personal. [Guiones de prueba](GUIONES-PRUEBA.md)

## Preparar el escenario

Desde la raíz del proyecto, en Windows, con el lanzador compilado en `Arcade\RuFFy Arcade.exe`.

```powershell
$demo = & .\Arcade\Crear-Demo-Arcade.ps1
$demo | Format-List Destination, Executable, SyntheticGame, Games
& $demo.Executable
```

El comando crea una carpeta nueva en el directorio temporal y la devuelve en `Destination`. También admite `-Destination` para indicar una carpeta nueva. Para usar un binario Release específico, pasa su ruta a `-Executable`. El script compila el proceso de prueba con el compilador de .NET Framework disponible en Windows. El destinatario del paquete ya preparado usa el ejecutable de Arcade de esa carpeta.

Comprueba qué copia abres antes de grabar. El paquete recién generado contiene **Órbita Violeta**, **Estación de Niebla** y **Archivo de las Nubes**, tres portadas originales y la colección **Recorrido de prueba**. Si se ha usado previamente, vuelve a generar una carpeta nueva para recuperar el mismo punto de partida.

## Guion de presentación

| Tiempo orientativo | Mostrar en pantalla | Locución |
|---|---|---|
| 0–25 s | Biblioteca de demostración. Seleccionar **Órbita Violeta** y después **Archivo de las Nubes** para contrastar sus estados. | «Arcade reúne en una vista los juegos listos para abrir y las fichas que forman parte de la biblioteca.» |
| 25–65 s | Buscar **Estación de Niebla**. Abrir **Diagnóstico → Localizar archivos…**. Elegir `Games\Escenario.exe` de la demostración y mostrar el cambio del diagnóstico. | «Si falta la ruta, la ficha explica qué necesita. Aquí lo resolvemos eligiendo el ejecutable del escenario.» |
| 65–100 s | Abrir **Estación de Niebla** con **Jugar** y cerrar la ventana del escenario. Mostrar la entrada del historial. | «Arcade registra la solicitud. Cuando observa el proceso, asocia el cierre y la duración a esa misma sesión.» |
| 100–120 s | Volver a **Recientes**, seleccionar **Estación de Niebla** y mostrar **Continuar**. | «Al volver a la biblioteca, puedes recuperar la edición concreta desde Recientes.» |

**Texto breve para acompañar el vídeo.** RuFFy Arcade organiza tu biblioteca, muestra por qué una ficha necesita revisión y permite retomar la edición que jugaste. La demostración usa datos y programas sintéticos para enseñar esas funciones sin emplear una cuenta real.

## Comprobar y preparar para compartir

```powershell
$demo = & .\Arcade\Crear-Demo-Arcade.ps1
$test = Start-Process -FilePath $demo.Executable -ArgumentList '--check' -WorkingDirectory $demo.Destination -WindowStyle Hidden -Wait -PassThru
if ($test.ExitCode -ne 0) { throw 'La demostración no pasó la comprobación.' }
Get-Content -LiteralPath (Join-Path $demo.Destination 'COMPROBACION.txt')
```

El informe esperado muestra tres fichas, una ruta lista y dos pendientes en el punto de partida. En una copia separada, la resolución de la ruta de **Estación de Niebla** y su variante sin ventana dejaron solicitud, proceso confirmado, cierre con código cero y duración, conservando el catálogo original. La grabación de los pasos visuales y su repetición en otro PC siguen pendientes.

Para preparar material de distribución, genera otra carpeta nueva para evitar incluir la ruta que guardaste al reparar una ficha, historiales o preferencias de una sesión anterior. Revisa qué binario estás empaquetando y graba con la interfaz y títulos de la demostración. Si quieres mostrar diagnósticos de tiendas o compatibilidad de un mando real, añade una escena verificada aparte antes de anunciarla. [Matriz de compatibilidad](GUIA-COMPATIBILIDAD.md)

El marcador de esta demo usa `C:\RuFFy-Arcade-Demo` como origen neutro. Conserva rutas relativas y no incluye la ubicación de la carpeta que lo generó. Distribuye solo una carpeta recién generada, antes de añadir rutas o sesiones.

Para obtener una captura local sin mostrar una ventana, usa el argumento `--captura-demo` con un PNG nuevo y el identificador de ficha. Solo se admite en la biblioteca sintética.

```powershell
& $demo.Executable --captura-demo (Join-Path $demo.Destination 'diagnostico.png') --entry demo-estacion
```

## Comprobación en otro PC Windows

El ZIP generado incluye el ejecutable sintético y el script de comprobación. Tras extraerlo, abre PowerShell desde su carpeta y usa:

```powershell
.\Probar-Demo-Arcade.ps1 -DemoPath . -Informe .\Informe-demo.json
```

La prueba usa una copia temporal y no necesita compilar otro ejecutable. El informe indica versión de Arcade, compilación de Windows, eventos de la sesión y tiempos de la prueba. Puedes revisarlo antes de entregar el resultado. Una vez comprobado este recorrido sintético, el guion de otro PC contempla además un juego que su propietario pueda autorizar.
