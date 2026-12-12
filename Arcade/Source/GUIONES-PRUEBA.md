# Guiones de prueba de RuFFy Arcade

Ejecuta cada caso por separado. Para cada prueba registra fecha, versión, perfil, inicio, resultado, duración y referencia a la evidencia. Marca **correcto**, **fallo** o **pendiente**. Añade el punto en que hizo falta ayuda. La matriz distingue las comprobaciones sintéticas de las pruebas físicas. [Matriz de compatibilidad](GUIA-COMPATIBILIDAD.md)

## Preparación común

- Usa una copia nueva de la biblioteca de demostración para escritorio y sofá. Para Steam y emulación usa una copia aislada con solo los datos de prueba necesarios y un juego que el operador pueda iniciar. Cierra Arcade entre preparaciones.
- Conserva la ruta de la copia en tus notas locales. Al compartir evidencia, sustituye rutas personales, nombres de usuario, correos y nombres de cuentas. Revisa las capturas antes de compartirlas.
- Mide con el mismo cronómetro. Empieza al mostrar la acción acordada y termina en el primer resultado verificable. En una comparación de recorridos usa los mismos títulos, dispositivo y estado inicial. Haz tres repeticiones cuando sea posible y anota la mediana, incidencias y variación. Las mediciones reales con participantes siguen abiertas.

## Comprobación automatizada de la interfaz

Desde la raíz, ejecuta `& .\Arcade\Source\Comprobar-Interfaz-Aislada.ps1`. Requiere el mismo SDK y las mismas referencias .NET que la compilación del launcher. Construye una copia con un punto de entrada de verificación y deja `Interfaz-aislada.txt` en la carpeta temporal que muestra al final. Las pruebas ejercitan colecciones, grupos, acciones rápidas, modo sofá, un monitor guardado ausente, accesos directos de Windows y el asistente de inicio. También comprueban la importación de un LNK real, la reparación de un borrador y la edición en lote ante cambios concurrentes o un fallo de escritura. No abre juegos ni muestra ventanas.

Para comprobar accesibilidad, ejecuta `powershell.exe -NoProfile -File .\Arcade\Source\Comprobar-Arbol-Accesible.ps1`. Usa un escritorio alternativo de Windows y una biblioteca sintética. El informe `Arbol-accesible.txt` recoge el nombre, estado y acción de las fichas antes y después de reciclarlas. La activación de la acción por MSAA selecciona una ficha y actualiza sus detalles. El recorrido con Narrador se verifica en E1.

La prueba del motor real se ejecuta con `.ArcadeSourceComprobar-Dolphin-Real.ps1 -Dolphin <ruta a Dolphin.exe>`. Usa una copia temporal del motor y dos programas PowerPC generados por el script. Un escritorio alternativo contiene ambos arranques y sus cierres. El resultado verifica registros, configuración y SRAM en carpetas separadas. Añade `-Ajustes` para comprobar los backends Null y Software Renderer y la respuesta del puerto de mando emulado. Este modo necesita una compilación de Dolphin con ambos backends. [Opciones de Dolphin](https://github.com/dolphin-emu/dolphin#command-line-usage)

## E1 · Escritorio y teclado

**Punto de partida.** Una demostración nueva, con los atajos de fábrica. Arranca la copia y elige **Terminar ahora** si aparece el primer inicio.

1. Pulsa **Ctrl+F**, escribe **Órbita Violeta** y comprueba que la ficha aparece. Marca favorito y comprueba que aparece en **Favoritos**.
2. Desde la ficha abre **Diagnóstico**. Anota el estado y comprueba que el ejecutable corresponde a la carpeta de la demostración.
3. Activa **Jugar**. Cuando aparezca la ventana de escenario sintético, ciérrala. Abre **Gestionar plataformas → Historial de arranques**. Comprueba ficha, solicitud, proceso detectado, cierre y duración.
4. Busca **Estación de Niebla**. En **Diagnóstico → Localizar archivos…** elige `Games\Escenario.exe` de la misma copia. Verifica que la ruta queda comprobada antes de jugar. Inicia el proceso y ciérralo como en el paso anterior.
5. Desde **Recientes**, selecciona **Estación de Niebla**. Comprueba la edición y usa **Continuar** para abrir nuevamente ese escenario.
6. Con Narrador activo, repite el recorrido con el teclado. Busca Órbita Violeta con Ctrl+F, selecciona su ficha con Tab y las flechas y activa Jugar desde su botón. Registra lo que se anuncia para título, plataforma, disponibilidad, selección y acción. Cierra el escenario con el teclado y confirma la edición en Recientes.

**Evidencia.** Secuencia del historial, estado de reparación, edición que muestra Recientes y tiempo entre abrir búsqueda y seleccionar ficha. Para el paso 6, anota los anuncios en orden. La prueba aislada ya observó la sesión de **Estación de Niebla** y el catálogo original conservó su huella. Los pasos de interfaz requieren verificación visual.

## S1 · PC de salón y mando

**Punto de partida.** Demostración nueva, televisor o monitor disponible y mando reconocido por Windows. Anota resolución, escala, modelo, conexión y proveedor.

1. Entra al modo sofá con **F11**. Comprueba que queda visible **Salir del modo sofá**. Usa la configuración de mando para identificar el dispositivo activo.
2. Recorre las fichas y secciones sin ratón. Con los valores de fábrica de un mando XInput, usa la cruceta para elegir ficha y **A** para la acción principal. Si hay una asignación distinta, utiliza la que indica la configuración.
3. Marca **Órbita Violeta** como favorito con el botón configurado. Abre un diálogo propio de Arcade y mueve la selección entre controles. Comprueba que **A** activa el control elegido y que cancelar deja la ficha seleccionada.
4. Activa el escenario de **Órbita Violeta**. Cierra la ventana de demostración con teclado si el escenario carece de controles de juego. Verifica el historial al volver a Arcade.
5. Con un segundo mando disponible, cambia de dispositivo, prueba que una pulsación mantenida en el mando anterior queda descartada y prueba un nuevo movimiento después de soltar los botones. Repite con WinMM si hay hardware de ese proveedor.
6. Sal del modo sofá y comprueba que se recupera el estado de la ventana.

**Evidencia.** Modelo y proveedor, selección alcanzada, diálogo probado, respuesta al cambio, sesión registrada y recuperación de ventana. El escenario sintético no incluye manejo del juego con mando. La prueba física de navegación y cambio de mando sigue abierta.

## T1 · Steam

**Punto de partida.** Copia aislada, cliente oficial instalado, un juego autorizado instalado y otro sin instalación para contraste. La demostración por sí sola no contiene instalaciones de Steam.

1. En **Gestionar plataformas**, registra la biblioteca de prueba si aún no aparece. Pulsa **Buscar instalaciones** y revisa la previsualización, incluidos el título y el estado. Comprueba que abandonar la previsualización conserva el catálogo.
2. Aplica en la copia solo el cambio previsto e identifica el manifiesto local del título. Haz la prueba de fallo con una ficha de prueba o una carpeta aislada. Conserva la instalación real intacta.
3. En una ficha con ruta pendiente, comprueba que el diagnóstico recomienda revisar o abrir el cliente y que Arcade mantiene el estado pendiente hasta tener evidencia.
4. Con el título autorizado y su ruta comprobada, pulsa **Jugar**. Distingue la solicitud de la detección de proceso. Cierra el juego desde el cliente o desde el juego y verifica el desenlace en el historial.
5. Si se puede repetir con cliente frío sin interrumpir una sesión personal, regístralo como ensayo separado.

**Evidencia.** Si la ruta valida, el manifiesto comprobado, el diagnóstico de la otra ficha, el estado observado del proceso y el tiempo para reparar la ruta de prueba. En cualquier salida, anota la causa mostrada y si hubo que usar el cliente. No incluyas identificadores de cuenta ni claves.

## M1 · Emulación y recuperación de partida

**Punto de partida.** Copia aislada con emulador y juego autorizados, dos carpetas de perfil distintas y un guardado descartable. El escenario de demostración no simula un emulador.

1. Abre la ficha en **Emulación** y entra en **Diagnóstico → Perfiles y partidas**. Selecciona la carpeta de prueba en **Elegir carpeta…**. En Dolphin, activa **Usar un directorio de usuario propio al iniciar Dolphin** si ese es el perfil sometido a prueba.
2. Crea una copia desde **Crear copia verificada**. Después, modifica únicamente el guardado descartable mediante el proceso previsto. En **Comparar…**, confirma los cambios esperados. Revisa **Última partida y copia** en este perfil y en el que debe seguir intacto.
3. Cierra el juego o emulador, selecciona la copia inicial y pulsa **Restaurar selección…**. En el directorio de prueba compara el contenido restaurado con el estado inicial. Comprueba si se conserva el estado anterior en una copia de seguridad.
4. Prueba **Exportar…** e **Importar…** en el entorno de prueba si la entrega incluye portabilidad de guardados. La importación debe añadir una copia verificable. Revisa el archivo antes de restaurar.
5. Abre de nuevo el juego autorizado con el mismo perfil y comprueba qué partida carga. Repite la comprobación en el segundo perfil para descartar mezcla. Anota qué motor, versión y perfil se usaron.

**Evidencia.** Ruta redactada, identificador y hora de copia, comparación, estado de restauración, resultado al reabrir el juego y tiempo para recuperar la partida. Los ensayos de copia y restauración en carpetas sintéticas no sustituyen los pasos físicos de arranque y reapertura.

## Plantilla de registro

| Caso y dispositivo | Versión y hora | Estado inicial | Tiempo | Resultado observado | Evidencia y pasos pendientes |
|---|---|---|---|---|---|
| E1, S1, T1 o M1 | Versión del binario y fecha | Copia, tipo de cliente o perfil | Segundos | Correcto, fallo o pendiente | Informe o captura revisada |
