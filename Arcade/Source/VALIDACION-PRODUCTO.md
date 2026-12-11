# RuFFy Arcade · Público y validación

Comparación consultada el 11 de diciembre de 2026.

- GOG Galaxy ya combina bibliotecas y organiza títulos, incluso los que no están instalados. Su página indica que siguen haciendo falta los clientes de cada plataforma para tareas específicas. [GOG Galaxy](https://www.gog.com/galaxy)
- Playnite ofrece importación, emulación, pantalla completa con mando y distribución gratuita. Una biblioteca unificada o un modo de salón por sí solos ofrecen poca base para diferenciar Arcade. [Playnite](https://playnite.link/)
- LaunchBox comercializa una experiencia de salón con Big Box dentro de sus planes para Windows. Esto demuestra que existe un producto de pago en el segmento, sin establecer la demanda de Arcade. [LaunchBox Premium](https://go.launchbox-app.com/premium?t=windows)

## Primer público que probaría

Personas que ya gestionan un PC Windows con **varios clientes, más de una unidad y alguna instalación manual o de emulación**. El problema que interesa medir es recuperar la ruta y el perfil correcto después de mover, reparar o reinstalar. Los jugadores de una sola tienda y quienes buscan exclusivamente un modo salón quedan como grupos de comparación.

La propuesta para el piloto es diagnosticar y reparar una ficha con un recorrido que conserve el catálogo y, cuando corresponda, las partidas. Germà puede mostrar esa capacidad con una biblioteca sintética y un proceso observable. La comparación de productos orienta la hipótesis. Aún faltan pruebas voluntarias que confirmen el problema y la disposición a cambiar.

## Medición con participantes voluntarios

- Reclutar tres a cinco personas con la situación descrita, con autorización previa. Usar sus herramientas habituales como referencia cuando lo acepten.
- Medir desde el mismo punto de partida tres tareas: localizar un título concreto, reparar la ruta de Estación de Niebla y volver a la edición de la última sesión.
- Alternar el orden de las herramientas. Registrar segundos, errores, ayuda solicitada y si la persona pudo completar la tarea. Separar tiempos de arranque de cliente, tiempo de búsqueda y tiempo de resolución.
- Usar un identificador de prueba y guardar tiempos y resultados. La hoja de incidencias queda local para que la persona revise los datos antes de compartirlos.
- Exigir una señal consistente en al menos dos tareas antes de dar por validado el público. Si la mayoría necesita ayuda para entender la reparación, corregir el flujo y repetir antes de plantear contratación.

### Piloto acompañado con biblioteca sintética

Desde una copia recién extraída de la demo, ejecutar `.Piloto-Arcade.ps1 -DemoPath .`. El script prepara dos carpetas temporales con los mismos tres títulos y alterna el orden entre el Explorador de Windows y Arcade. El acompañante abre ambas vistas antes de iniciar el cronómetro y devuelve cada vista a su posición inicial entre tareas.

En Windows se repara el destino desde las propiedades del acceso directo y se consulta `Sesiones.txt` para resolver la última sesión. En Arcade se usa el diagnóstico de la ficha y Recientes. En ambas vistas, se verifica el destino sin lanzar el proceso. El informe local guarda el tiempo total de cada tarea, finalización declarada, ayuda y errores. Un valor vacío representa una respuesta sin registrar. El acompañante contrasta el resultado en pantalla y registra aparte incidencias cualitativas, con acuerdo de la persona. Este piloto usa una línea base normalizada de Windows. Si procede, se repite con la herramienta habitual de cada participante.

### Perfil y ayuda durante la sesión

Con el consentimiento de la persona, añade `-Entrevista` al comando del piloto. Antes de empezar, el script pregunta por varias tiendas, emulación, PC de salón y dificultades de los últimos 30 días. Después pregunta por interés en uso propio, ayuda para instalar o un piloto de equipo. Cada pregunta se puede omitir con Entrar. La persona puede revisar el informe local antes de compartirlo.

El acompañante puede cronometrar el tiempo que dedicó a ayudar durante el recorrido de Arcade y anotarlo en segundos. Escribe cero si mediste y no hubo ayuda. Deja vacío si no lo mediste. El resumen admite informes anteriores y muestra cuántas personas respondieron en cada perfil y vía. El interés declarado y el tiempo de ayuda en el piloto se registran como señales de prueba. La contratación, la carga mensual de mantenimiento y el soporte posterior se comprueban por separado cuando existan sesiones y uso real.

### Comparar los informes

Desde la carpeta de la demo, pasa los informes que hayan sido revisados por los participantes al resumen local.

```powershell
.Resumen-Piloto-Arcade.ps1 -Resultados .Piloto-01.json, .Piloto-02.json -Informe .Resumen.json
```

Por tarea, el resumen indica cuántas personas intentaron ambas variantes y cuántas completaron cada una. Los tiempos se comparan solo cuando la misma persona completó ambas variantes. Una diferencia mediana negativa indica que Arcade fue más rápido en la comparación emparejada. Ayuda y errores llevan sus propios recuentos de pares con datos. Los intentos incompletos conservan su resultado y el resumen muestra cuántos recorridos empezaron en cada herramienta. El resumen omite identificadores y rutas.

### Línea base sintética

Tres ejecuciones de `Arcade\Probar-Demo-Arcade.ps1` sobre 1.4.0, en el mismo PC y con una carpeta nueva en cada ejecución. El primer filtro incluye dibujo de controles. La reparación incluye escritura de la ruta y recarga del catálogo. La selección de Recientes se mide después de registrar el cierre.

| Ejecución | Primer filtro | Reparación y recarga | Resolver edición reciente |
|---|---:|---:|---:|
| 1 | 28,14 ms | 13,15 ms | 10,59 ms |
| 2 | 37,54 ms | 13,29 ms | 10,10 ms |
| 3 | 28,21 ms | 12,81 ms | 10,12 ms |

Estos tiempos miden operaciones del programa. La comparación de tiempo, errores y necesidad de ayuda entre personas sigue pendiente.

## Vías de sostenibilidad

| Vía | Qué se puede demostrar | Qué hay que validar |
|---|---|---|
| Proyecto personal | Demo independiente y uso propio con catálogo grande. | Horas mensuales de mantenimiento y cuántos cambios de tiendas requieren atención manual. |
| Soporte por instalación | Diagnóstico de rutas, traslado de biblioteca y recuperación con comprobación acordada. El canal comercial existente es contacto@ruffy.es. | Interés real, alcance asumible en solitario y cuántas instalaciones requieren soporte posterior. |
| Acuerdo con un equipo pequeño | Un procedimiento reproducible para configurar y mantener varias máquinas con bibliotecas autorizadas. | Volumen de equipos, necesidades comunes, soporte por versión y persona responsable de contratar. |

**Decisión provisional.** Mantener el núcleo como proyecto personal mientras se valida soporte por instalación. Considerar acuerdos de equipo solo después de comprobar repetibilidad en otro PC. Estas elecciones no presuponen una oferta publicada ni una tarifa definida.
