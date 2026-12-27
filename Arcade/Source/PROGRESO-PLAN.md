# Aplicación del plan de RuFFy Arcade

## Entrega 1.1.0 · 11 de diciembre de 2026

El objetivo conserva los 100 puntos del plan. «Prueba aislada» significa que se usaron archivos, volúmenes o procesos controlados según el caso.

| Puntos | Implementación y evidencia | Por comprobar o completar |
|---|---|---|
| 1–2 | Comprobación del catálogo en este PC. Crash, Spyro y Rayman tienen enlace a Steam y requieren el manifiesto. Xbox carece del AppID de Absolum. Epic detecta los archivos de Fortnite y ofrece abrir su cliente. Se revalida la ruta al pulsar. | Arranque de estos juegos después de recuperarlos desde sus clientes. |
| 3–5 | Captura por edición con exclusión de duplicados, sesión correlacionada y un proceso delegado detectado a los 30,2 segundos. La prueba cubre arranque, cierre temprano, duración y ediciones simultáneas. | Medición con un cliente frío real. |
| 6–8, 10 | Diagnóstico con el requisito faltante, previsualización, acción de reparación, reintento y exportación de un intento con campos saneados. Se prueba el modelo y la recarga de la ficha. | Ejercicio visual de reparación desde un juego real. |
| 9 | Preferencia de volver a Arcade tras un cierre observado. | Validar el foco de Windows con otra ventana activa y la preferencia tanto activa como desactivada. |
| 11–14 | Raíces locales gestionables, previsualización y deshacer del traslado, identidad del volumen y estado de conexión. Pasan 16 casos con cambios de letra y detección real del GUID del volumen del sistema. | Desconexión física de una unidad de prueba. |
| 15–17 | Adaptadores de Epic, GOG y Xbox con cruces por identidad. Pasan 16 casos positivos y negativos, incluida la exclusión de homónimos. Lectura real de Fortnite, Cyberpunk en GOG y Patagonia en Xbox. | Lanzamiento real de una edición de cada adaptador y comprobación con un acceso Epic creado desde el cliente. |
| 19–20 | Editor de fichas locales y borradores. Recarga del catálogo al cerrar el panel, con selección, filtro y texto conservados en la prueba de interfaz. | Ejercicio visual del asistente con un acceso de Windows. |
| 21–30 | Inventario de motores, perfiles de copia, sugerencia de carpetas, copias incrementales verificadas, conservación, comparación, paquetes portátiles y registro de compatibilidad. Fixture de 14 casos con recuperación de copias antiguas y rechazo de archivos alterados. | Alcance parcial en 21, 22 y 29. Cambiar binarios desde el inventario, probar un perfil Dolphin real y ampliar configuración propia a otros motores. |
| 31, 34–35 | El editor conserva el ID y el título de origen al guardar un título, alias o género manual. La búsqueda comprueba los alias. | En 34 quedan procedencia detallada por campo, metadatos externos y procedencia de la portada. |
| 41–45 | Ranking y sugerencias comprobados con consultas de referencia. Se añaden filtros combinables y colecciones manuales e inteligentes. | Prueba visual de filtros y colecciones. |
| 61–65 | Preferencia de inicio, Recientes con edición observada exacta, historial filtrable y proceso activo vinculado por PID y hora. Fixture valida la selección por edición y el descarte de PID incorrecto. | 64 solo cubre duración observada. Quedan importación y ajustes manuales. Validar el botón de retorno con una ventana real. |
| 81 | Transferencia de configuración por categorías, con validación de integridad, vista previa y respaldo de archivos afectados. | Verificar migración a otro PC como parte de 92. |

La próxima entrega debe continuar con **18, 32–33 y 36–40**, además de cerrar las comprobaciones físicas y los casos parciales. Los puntos que no se mencionan aquí siguen abiertos.

## Entrega 1.2.0 · 11 de diciembre de 2026

| Puntos | Implementación y evidencia | Por comprobar o completar |
|---|---|---|
| 18 | Acción para EA y Ubisoft. Verifica el cliente local, distingue acceso de juego exacto y registra observación solo con carpeta asociada al mismo ID. Se probaron cliente ausente y accesos con ID incorrecto. | Lanzamiento real desde ambos clientes. |
| 32–33 | Cola de coincidencias con explicación y confianza. Relaciones de edición, demo, complemento y variante. Pasan descarte persistente, edición de tipo y desvinculación individual. El índice dio 204 propuestas sobre una copia de la biblioteca. | Los vínculos heredados siguen gestionándose en su editor anterior. Revisar visualmente un caso real de cada tipo. |
| 34, 36, 38–40 | Origen de título y portada visible. Orden de saga o año, portada 600×900 con encuadre y reversión al origen, panel de campos faltantes, edición masiva con vista previa y deshacer condicionado al estado revisado. El recorte pasa una prueba sintética de desplazamiento de encuadre. | Ampliar la procedencia a todos los campos y hacer una prueba visual completa del lote y del panel de calidad. |
| 37 | Vista propia de DLC, bandas sonoras, servidores y herramientas. Se preservan en las importaciones. Una lectura de Galaxy sobre copia temporal recuperó 26 DLC explícitos sin tocar la caché activa. | Probar el acceso visual a la vista después de una sincronización elegida por el usuario. |
| 49–50 | Progreso personal con fecha, regla de colección por progreso y exportación CSV/JSON con campos seleccionables. | Probar el recorrido visual combinado con una colección del usuario. |
| 82–84 | Modo portátil, instalador opcional y Acerca de con recibo verificado. Pasan dos traslados sucesivos, ciclo de instalación y reversión de ejecutable y recibo. | Instalación opcional fuera del entorno de prueba, cuando corresponda. |

Siguiente bloque de código propuesto · **46–48, 51–60, 66–70 y 71–80**. Los puntos parciales y los que aún no figuran en este registro siguen abiertos. La validación en otro PC, con mando físico y con usuarios permanece pendiente.

## Entrega 1.3.0 · 11 de diciembre de 2026

| Puntos | Implementación y evidencia | Por comprobar o completar |
|---|---|---|
| 46–48 | Vista por colección recordada, agrupación por plataforma/saga/estado y acciones de búsqueda con F3. La agrupación se abre con F4. | Recorrido visual con dos colecciones y varios grupos abiertos. |
| 51–55 | Modo sofá con F11, navegación de diálogos propios, mapeo y selección persistente de mando, detección XInput y WinMM. Pasan fixtures de controles y cambio de dispositivo sin pulsaciones heredadas. | El sondeo no encontró mando. Falta prueba física, incluido un modelo WinMM. |
| 59 | Tamaño y monitor guardados, con recolocación dentro del área utilizable. Pasan dos casos de monitor ausente o ventana fuera de pantalla. | Prueba visual desconectando un monitor físico. |
| 67–68 | Accesos locales por ID y cola de juegos con arrastre o teclado. El fixture verifica orden y persistencia de la cola. | Probar el acceso creado desde la interfaz tras cambiar el nombre del juego. |
| 71–74, 78 | Medición WinForms fuera de pantalla, índice incremental, miniaturas limitadas en disco y cancelación de lecturas al cambiar de vista. Pruebas independientes de frío/caliente, reindexación de una sola ficha y estrés con 10.000. | Medición visual de apertura con la app visible y revisión de discos lentos. |
| 75 | Cancelación de la previsualización del escaneo y de la sincronización de Galaxy antes de guardar. La cancelación de Galaxy conserva caché e informe. | El progreso por plataforma se muestra después de importar. Falta actualización en directo por fuente. |
| 77 | Apertura con la última copia legible. Restauración ignora copias dañadas y conserva el catálogo corrupto como evidencia. Verificado por hashes en una copia aislada. | Extender recuperación a los demás archivos de datos. |
| 85–87 | Inspección por SHA-256 o firma CMS con lista de confianza explícita, actualización asistida y migraciones recuperables. Pasan rechazo de paquete alterado, migraciones de dos esquemas previos y reversión tras una interrupción. | La firma positiva necesita un firmante real de confianza. |

Siguiente bloque · **56–58, 60, 66, 69–70, 76, 79–80 y 88–100**. También permanecen los casos parciales de las tres entregas.

## Entrega 1.4.0 · 11 de diciembre de 2026

| Puntos | Implementación y evidencia | Por comprobar o completar |
|---|---|---|
| 56–58 | Atajos editables con detección de conflictos. Fichas virtuales con nombre accesible, estado, acción y selección. Alto contraste y preferencia de movimiento reducido. Fixture STA prueba reasignación, teclas reservadas, fichas recicladas y paleta. | Recorrido con Narrador operativo y control de aspecto en monitor físico. |
| 60 | Asistente de primer inicio repetible desde Configuración. Una biblioteca vacía abre y no activa la acción Jugar. | Recorrido visual del asistente y apertura de primera ficha. |
| 64 | Historial distingue duración observada, importada y manual. Valida GUID conocido y no suma importaciones que corresponden a la misma sesión. Pasan 17 casos aislados. | Validación visual de importación y ajustes en una sesión real. |
| 66, 69–70 | Actividad y última copia verificada por perfil, sugerencias por filtros con exclusiones y comparador de instalaciones con preferencia. Fixtures de actividad, exclusiones y preferencia por edición. | Contrastar uso físico de una carpeta de partidas y dos instalaciones verificadas. |
| 75–76, 79–80 | Progreso por fuente, cancelación, reutilización incremental y observación agrupada. Una ráfaga de tres escrituras causó una recarga. Probados WAL, segunda importación sin cambios, cortes alrededor de reemplazos y bloqueo concurrente de copias de partidas. | Aplicar guiones con cliente de tienda real y una biblioteca físicamente desconectada. |
| 77 | Las preferencias JSON versionadas pueden abrir una copia legible si la activa está dañada. El ajuste previo y el archivo dañado se conservan al guardar. Estado y ayuda identifica las recuperaciones. | Validar casos reales de corrupción sin respaldo y datos externos con estructura incoherente. |
| 88–90 | Redacción y bloqueo de credenciales etiquetadas en diagnósticos y exportaciones, panel de estado con acciones y guía de compatibilidad. Verificadas exportaciones sintéticas y rechazo de paquetes con argumentos sensibles. | Actualizar la matriz tras los ensayos físicos y de otra máquina. |
| 91–92, 95, 99 | Comparación de alternativas, hipótesis de público, vías de sostenibilidad y procedimiento de ensayo. El recorrido automatizado mide búsqueda, arreglo de ruta y selección de la edición reciente. | La medición es local y sintética. Otro PC y sesiones voluntarias siguen pendientes, igual que la validación del público y el interés comercial. |
| 93–94, 96–98 | Demo con tres fichas y portadas sintéticas, generador y prueba reproducible, guiones, formato local de incidencias con vista previa y captura de biblioteca. | Grabación con interacción real y revisión de una copia limpia antes de distribuir. |
| 100 | Cada entrega instalada actualiza este registro con comprobaciones y pendientes. | Mantenerlo al cerrar los casos físicos y los puntos parciales. |

Siguiente revisión · prueba cruzada en Windows, sesión sobre mando y Narrador, y seguimiento de los tres manifiestos Steam, Absolum y Fortnite desde sus clientes. Siguen abiertos los alcances parciales de emulación y metadatos de la 1.1.0 y de validación técnica de las entregas 1.2.0 y 1.3.0. El registro no sustituye los cien criterios originales.

## Entrega 1.4.1 · 11 de diciembre de 2026

- **19–21, 22 y 29.** Prueba real de archivos .lnk, incluidos argumentos y carpeta de trabajo. Cambio de ejecutable con vista previa y conservación de los perfiles. Cemu añade mlc01 por perfil. La prueba física de controles, vídeo y guardados en dos perfiles reales sigue abierta. [Cemu LaunchSettings](https://github.com/cemu-project/Cemu/blob/main/src/config/LaunchSettings.cpp)
- **34 y 40.** Origen visible por campo y paquete local validado por ID. Pruebas de prioridad manual, metadatos externos, vista previa y reversión del lote. Un fallo de reemplazo conserva la posibilidad de deshacer el lote anterior.
- **46–48, 51, 59–60 y 67.** Prueba WinForms fuera de pantalla de preferencias independientes, agrupaciones, selección y favorito en F3, modo sofá, colocación, asistente y accesos tras renombrar. Quedan la activación del juego desde F3, el mando, Narrador y la retirada física de un monitor.
- **77 y 85.** Recuperación de preferencias aunque el JSON tenga un tipo incorrecto o falte el respaldo. Inspección CMS positiva con un certificado efímero, sin instalar confianza. Las pruebas rechazan una lista ajena, el recibo alterado y el binario modificado.
- **95 y 100.** Tres mediciones comparables sobre el escenario sintético y una matriz que distingue la evidencia técnica, los puntos parciales y los que dependen de verificación externa.

[Revisión de los 100 puntos](ESTADO-100.md) · [Mediciones y validación de producto](VALIDACION-PRODUCTO.md)

## Entrega 1.4.2 · 11 de diciembre de 2026

**48.** El botón Jugar y la acción rápida para la edición preferida usan el mismo recorrido. El ensayo WinForms abrió la edición preferida aunque la ficha mostraba la alternativa, verificó su cierre y conservó la consulta. La prueba completa pasó 33 comprobaciones aisladas. [Guiones reproducibles](GUIONES-PRUEBA.md)

## Entrega 1.4.3 · 11 de diciembre de 2026

- **1 y 8.** Validación local de las cinco rutas y de la acción que ofrece cada ficha. La prueba WinForms confirma que Reintentar inicia la edición que se acaba de reparar incluso si existe otra preferida.
- **9 y 65.** El retorno tras el cierre conserva la edición. El historial muestra edición, duración y estado activo, y valida la propiedad de la ventana antes de activar. Si Windows rechaza la petición, Arcade usa el aviso de la barra de tareas. Falta la comprobación con ventanas visibles. [Restricciones de foco en Windows](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setforegroundwindow)
- **22 y 29.** Cuatro procesos sintéticos prueban dos perfiles por motor. Para Cemu se utiliza el argumento que coincide con el binario local y con la configuración del analizador de argumentos de Cemu 2.0. [Código de opciones de Cemu 2.0](https://github.com/cemu-project/Cemu/blob/v2.0/src/config/LaunchSettings.cpp)
- **51–55 y 58.** La selección de navegación se reconoce sin depender del color, el contraste del botón principal se corrige y el mando simulado navega por agrupaciones visibles. Sin mando conectado durante el sondeo XInput y WinMM.
- **92.** El ZIP de demostración incluye una comprobación que usa los ejecutables ya empaquetados en una copia temporal. La prueba genera un informe local sin cuentas ni rutas de usuario. La ejecución en otra máquina sigue pendiente.

## Entrega 1.4.4 · 11 de diciembre de 2026

- **9 y 65.** Arcade restaura su ventana si Windows ya la tiene en primer plano pero sigue minimizada. Prueba Win32 con dos ventanas ocultas para identificación, minimización y cierre. Falta comprobar el traspaso en una sesión interactiva.
- **14.** La biblioteca se actualiza al detectar una unidad cuyo volumen está accesible aunque todavía falte la carpeta registrada. Prueba de cinco transiciones, incluido el cambio de letra. Falta la prueba con un dispositivo físico.
- **57.** MSAA recibe el estado seleccionado de la ficha y su restablecimiento al reciclarla. Falta la prueba de Narrador.
- **91, 92, 95 y 99.** La demo extraída pasa el flujo automatizado. El piloto crea dos recorridos sintéticos y guarda su informe incremental. Se verificaron seis registros con respuestas simuladas. Quedan la prueba en otro PC, las sesiones con voluntarios y la medición del soporte.

## Entrega 1.4.5 · 11 de diciembre de 2026

- **53.** Las cuatro asignaciones de mando y el dispositivo preferido sobreviven a un reinicio. Tres procesos independientes comprueban guardado, lectura y restauración.
- **58.** En alto contraste, la portada ausente tiene fondo uniforme y la insignia de favorito conserva su fondo opaco sobre el arte. Ensayo WinForms comprueba el dibujo real, el texto de selección en gris y el movimiento reducido sin abrir una ventana visible.
- **59.** Arcade ajusta el tamaño mínimo al restaurar la ventana y comprueba su posición al conocer el DPI. Un formulario aislado verifica el borde del área útil y el retorno a la pantalla principal cuando falta la guardada.
- **65.** El monitor observa un proceso sintético con una ventana Win32, confirma la identidad a partir del historial y lee el cierre normal con la misma edición y duración. El traspaso de foco interactivo sigue abierto en el punto 9.

## Entrega 1.4.6 · 11 de diciembre de 2026

- **17.** Se conserva la ficha de consola de la cuenta cuando Windows registra una edición jugable del mismo título. El AppID exacto permite reconocer una edición de PC existente y evita duplicarla. Se verificaron un homónimo, un TitleId compartido y el catálogo local.
- **22 y 29.** Se elige una carpeta válida antes de activar un perfil propio. Cancelar conserva el plan activo y reactivar recupera el directorio individual anterior. Cuatro procesos sintéticos verifican escrituras separadas y ajustes distintos en los perfiles de Dolphin.
- **51.** El modo sofá ocupa exactamente 1920×1080 a escala del 300 por cien. Prueba aislada verifica la selección de una ficha y la vuelta a la ventana normal. Sigue pendiente el recorrido físico con mando.

## Entrega 1.4.7 · 11 de diciembre de 2026

- **14.** El plan de arranque renueva los datos del volumen y construye el proceso con la misma ficha que acaba de validar. Ensayo con Windows y archivos temporales verifica renombrado, aviso del temporizador, retorno de carpeta y rechazo de un volumen que solo estaba en caché.
- **16.** Una ruta de Galaxy deja disponible la ruta directa del mismo producto, que se vuelve a verificar antes del arranque. La comprobación de Windows confirmó un plan directo y otro de Galaxy para Cyberpunk 2077. Quedan por ejecutar los juegos.
- **52 y 54.** El mando puede cambiar de edición desde una ficha y cancelar sin alterar la selección. Ajustes muestra el mando que está en uso. El ensayo aislado confirma el selector modal y el cambio entre muestras XInput y WinMM sin arrastrar pulsaciones. Queda el ensayo con dos mandos físicos.

## Entrega 1.4.8 · 11 de diciembre de 2026

- **15.** Arcade detecta cambios en los accesos de Epic con la biblioteca abierta y exige el identificador completo cuando el nombre interno es ambiguo. Ensayo con manifiestos y accesos sintéticos verifica alta, sustitución y retirada.
- **18.** Una entrada antigua del registro ya no puede ocultar un cliente válido de EA o Ubisoft desde otra vista. El ensayo aislado cubre el ID exacto, la apertura del cliente como alternativa y el diagnóstico si el cliente falta.
- **57.** La biblioteca real expone búsqueda y fichas con nombre, estado y acción a UI Automation. La acción MSAA cambia la selección y se verifica el reciclado hasta la ficha 80 en un escritorio alternativo. Sigue pendiente Narrador con teclado.

## Entrega 1.4.9 · 11 de diciembre de 2026

- **59.** Arcade detecta cambios de monitores mientras está abierto y recoloca la ventana dentro del área utilizable. Un temporizador WinForms real probó la retirada simulada de un segundo monitor con la ventana normal y minimizada, siempre fuera del escritorio del usuario. Falta retirar físicamente un monitor.
- **95.** El resumen incluido en la demo compara tiempos de tareas emparejadas y muestra finalización, ayuda y errores. Pasaron casos sintéticos con informes completos, parciales y duplicados. Faltan las sesiones con voluntarios.

## Entrega 1.4.10 · 11 de diciembre de 2026

- **52, 54 y 55.** Confirmar tiene prioridad sobre las demás acciones de la misma muestra. Si la confirmación abre el selector de ediciones, al volver no se cambia el favorito ni la sección con botones de aquella pulsación. La prueba con muestras XInput y WinMM concurrentes falla con la versión anterior y pasa con la corrección. Quedan los ensayos con hardware.

## Verificador de la demo 1.4.10 · 11 de diciembre de 2026

- **92.** El verificador prepara un catálogo vacío, exporta e importa un paquete de biblioteca real de Arcade, guarda la reparación con la lógica de la aplicación y comprueba el filtro y la sesión sintética. Se verificó el ZIP extraído en el PC de desarrollo. Sigue pendiente la ejecución en un segundo PC con un juego autorizado y el registro de ayuda.

## Entrega 1.4.11 · 11 de diciembre de 2026

- **58.** El menú lateral distingue entre selección y foco. En la galería y la lista, un trazo discontinuo con fondo opaco mantiene visible el foco independientemente del color de la portada. Pruebas WinForms fuera de pantalla comparan la ficha seleccionada con y sin foco sobre arte del color de la tinta y el menú lateral en ambas paletas. Falta la revisión interactiva con teclado en el monitor.

## Entrega 1.4.12 · 11 de diciembre de 2026

- **9.** El cierre conserva la selección si ya se está usando Arcade, si Windows bloquea la ventana, si se deniega el foco o si cambió la ficha desde el arranque. Cuando se concede el retorno, Arcade recupera la edición si sigue disponible en la vista. Ensayo con HWND real en escritorio alternativo y respuestas de activación controladas. Falta el traspaso de foco interactivo.

## Piloto acompañado de la demo 1.4.12 · 11 de diciembre de 2026

- **91 y 99.** La entrevista opcional registra perfiles de juego, dificultades recientes, interés en cada vía y tiempo de ayuda medido por el acompañante. El resumen admite informes históricos, distingue respuestas omitidas y se probó con datos sintéticos. Falta recoger resultados de participantes y contrastar soporte y mantenimiento reales.

## Entrega 1.5.1 · 12 de diciembre de 2026

- **22.** Arcade antepone el perfil de Dolphin a los argumentos de la ficha para que el separador de opciones no lo anule. Los alias conflictivos reciben un diagnóstico antes de ejecutar. Dos arranques con Dolphin real en escritorio alternativo generaron configuración, registros y SRAM en perfiles separados, conservando el primero al probar el segundo.
- **29.** Se mantiene la comprobación sintética de controles y vídeo. El ensayo del motor real usó el backend sin render para verificar el arranque y la separación de perfiles. Falta observar ajustes distintos de controles y vídeo al jugar.

### Verificación de controles y vídeo · 12 de diciembre de 2026

**29.** Se ejecutaron dos programas propios con el Dolphin instalado y el plan de arranque de Arcade 1.5.1. El motor publicó Null en el perfil azul y Software Renderer en el verde. La misma consulta del programa al puerto emulado produjo respuesta sólo en el perfil configurado como siempre conectado. Los archivos originales del motor y los perfiles del usuario quedan fuera de la prueba. [Backend activo en Dolphin](https://github.com/dolphin-emu/dolphin/blob/master/Source/Core/Core/Core.cpp#L832) · [Respuesta del puerto](https://github.com/dolphin-emu/dolphin/blob/master/Source/Core/Core/HW/SI/SI_DeviceGCController.cpp#L35)

## Entrega 1.5.2 · 12 de diciembre de 2026

- **14.** Arcade agrupa las notificaciones de retirada y llegada de volúmenes y vuelve a comprobar las rutas, aunque ambas lleguen antes del próximo sondeo y el GUID y la letra sigan siendo iguales. El ensayo envió mensajes Win32 a una ventana oculta y observó una sola actualización. La reconexión física sigue pendiente. [Notificaciones de dispositivos de Windows](https://learn.microsoft.com/en-us/windows/win32/devio/device-event-types)
- **58.** La vista agrupada respeta la paleta de alto contraste de Arcade y dibuja un indicador de selección que se conserva al perder el foco. En el escritorio alternativo se comprobó el foco WinForms real y su render en grises en menú, portada clara, portada oscura, lista y árbol agrupado.

## Entrega 1.5.3 · 12 de diciembre de 2026

- **9.** Al lanzar dos juegos seguidos, el cierre del primero ya no solicita el foco de Arcade. Una prueba inicia dos procesos sintéticos desde la biblioteca, registra ambos en el historial y los cierra en orden para verificar una única solicitud de retorno. Sigue pendiente el traspaso visible de foco.
- **Interfaz.** Botones redondeados con estados de interacción, iconos vectoriales para biblioteca y acciones, y una ficha con mayor jerarquía para Jugar. La vista estrecha conserva las acciones en formato de icono con nombres accesibles.

## Entrega 1.5.4 · 12 de diciembre de 2026

- **15.** Epic revalida el identificador corto en la ficha y al preparar el arranque. Si otro manifiesto reclama el mismo nombre interno, el acceso corto se rechaza; el identificador completo sigue siendo válido para su producto. El ensayo cambia los archivos sin volver a detectar la biblioteca. Queda probar un acceso generado por el cliente real.
- **18.** Verificación de solo lectura con el ejecutable instalado. Con una ficha de prueba para el ID 8005 y un acceso Ubisoft existente, el adaptador resolvió UbisoftConnect.exe y el URI exacto. Para una ficha de EA sin coincidencia local, resolvió EADesktop.exe sin argumentos de juego y mostró el motivo. Los procesos no se iniciaron.

## Entrega 1.5.5 · 12 de diciembre de 2026

- **9.** Se comprobó el cierre a través de la biblioteca con procesos sintéticos. Con el retorno desactivado se recibe el estado de cierre sin solicitar foco. Con el retorno activado se conserva la ficha seleccionada durante el juego. Falta comprobar el traspaso entre ventanas visibles.
- **18.** Diagnóstico muestra el plan de EA y Ubisoft que usaría la acción de la biblioteca. Distingue acceso exacto, cliente localizado sin acceso y cliente ausente. El diálogo aislado se comprobó con el acceso existente de Ubisoft y una ficha de prueba de EA. Queda abrir ambos clientes.

## Entrega 1.5.6 · 12 de diciembre de 2026

- **59.** Arcade guarda el origen del área de trabajo del monitor. Si Windows cambia la posición del monitor en la disposición, al reabrir conserva el desplazamiento dentro de ese monitor. Se comprobó con el monitor primario y un origen guardado simulado, además de la lectura de la configuración anterior y el caso de monitor ausente. Queda probar con dos monitores físicos.

## Entrega 1.5.7 · 12 de diciembre de 2026

- **Galería.** La plataforma y la estrella de favorito se muestran en el pie de la tarjeta. La portada conserva su tamaño y queda libre de esas etiquetas. La prueba de render compara los píxeles antes y después de mostrar los dos indicadores.

## Entrega 1.5.8 · 12 de diciembre de 2026

- **14.** Una ruta que coincide por igual con dos bibliotecas tras reasignar una letra queda pendiente de revisión. La prueba simula dos volúmenes y verifica que se recupera la ruta original al retirar la coincidencia. La reconexión física sigue pendiente.

## Entrega 1.5.9 · 12 de diciembre de 2026

- **52 y 54.** Confirmar activa o desactiva un filtro de fecha del historial y la cruceta cambia el día. En un escritorio aislado se comprobó el diálogo de historial y se cambió y guardó el mando preferido en Ajustes usando entradas simuladas. Quedan los ensayos físicos.
- Se repararon caracteres dañados en los textos de bibliotecas locales y de la comprobación de ventanas.

- **57.** Con el binario instalado 1.5.9 se escribió una consulta mediante mensajes de teclado en un escritorio aislado. Flecha abajo aplicó el filtro y enfocó la ficha. UIA expuso el recuento filtrado, la ficha seleccionada con plataforma y disponibilidad, y la acción Jugar. Intro inició un ejecutable sintético que escribió un marcador. Pendiente el recorrido escuchado con Narrador.

## Entrega 1.5.10 · 12 de diciembre de 2026

- **Interfaz.** La ventana Gestión separa Detección, Bibliotecas, Catálogo y Arcade, con vista previa e informe en Detección y un botón Cerrar fijo. Se verificaron la navegación de las cuatro secciones y el ancho de sus controles en una ventana estrecha al 300 %.
- **52.** El recorrido aislado abre Gestión, mueve el foco de Detección a Catálogo con la cruceta, abre la sección con Confirmar y cierra el diálogo con Atrás. Se usaron entradas simuladas.
- **92 y 97.** El ZIP de demostración 1.5.10 contiene 15 archivos del escenario y su SHA-256 es 461E56EFD99EF36481066A3D9B9D8860EBE2729A972752B21C0D858AFB8832CC. Tras extraerlo en otra carpeta del mismo PC, el verificador importó tres fichas y una colección, filtró a un resultado, reparó una ruta, observó el cierre del proceso sintético y recuperó su edición en Recientes. Falta repetir con un juego autorizado en otro PC y registrar si fue necesaria ayuda.

## Entrega 1.5.11 · 12 de diciembre de 2026

- **Interfaz.** Buscador redondeado con icono y texto de ayuda legible, desplegables oscuros y controles alineados. La barra lateral y la galería conservan el desplazamiento nativo de Windows con una presentación oscura. El marco de Gestión y de la ventana principal acompaña a la paleta en Windows compatible. La ficha reserva más sitio para la acción principal.
- La prueba de interfaz con dos sesiones detectó una carrera al recibir el cierre en un hilo de trabajo. Los avisos de arranque y cierre se entregan ahora en el hilo de la biblioteca. Pasó la prueba con cambios de ficha, retorno activado y retorno desactivado.

## Entrega 1.8.0 · 27 de diciembre de 2026

- **Favoritos.** La división de la ventana en módulos dejó el pintado con una copia antigua de los favoritos y la estrella no cambiaba en la tarjeta. Corregido, con prueba de regresión sobre el flujo real.
- **64.** La ficha muestra el tiempo jugado y la última sesión, sumando las ediciones de un mismo juego y respetando los ajustes manuales. Nuevos órdenes «Jugado hace poco» y «Más jugado».
- **Destacados.** Primero los juegos instalados, después favoritos, listos para jugar y jugados hace poco. Se retiró la prioridad fija de una ficha concreta.
- **Interfaz.** Contadores por sección que coinciden con lo que abre cada una, textos completos en los botones, títulos de dos líneas sin recortar y barra superior completa a 750 px. La lista antepone el estado a la plataforma.
- **Robustez.** Abrir Arcade por segunda vez muestra la ventana existente. Los errores inesperados quedan en un registro local sin rutas ni credenciales.
- **Rutas.** Además de `D:\Games`, se admite la carpeta `Games` de la unidad donde está Arcade.
- **Pruebas.** Se actualizó la vista previa, que rechazaba ediciones de Galaxy instaladas, y la prueba de foco, que heredaba una ventana oculta.

## Entrega 1.9.0 · 27 de diciembre de 2026

| Tema | Implementación y evidencia | Por comprobar o completar |
|---|---|---|
| Duplicados y ediciones | Una ficha por juego. Se unen las copias que GOG Galaxy relaciona en su base local, los títulos iguales y las ediciones GOTY, Definitive o similares; con más de tres años de diferencia se tratan como otro juego. Los vínculos y descartes manuales tienen prioridad. «Acciones > Separar esta edición de la ficha» deshace una unión. | Revisar en uso las uniones menos evidentes. |
| DLC y extras | Aparecen en el selector de edición de su juego base. Los que no tienen juego base en la biblioteca siguen en «Contenido adicional». | Arranque o instalación de un DLC desde su cliente. |
| Sagas | Se deducen del título cuando la ficha no tiene saga y hay al menos dos juegos. Sección «Sagas» y agrupación con portadas y cabeceras. | Las sagas sin título común dependen de una tabla incluida en el programa. |
| Software | Sección propia con emuladores, herramientas para portar a PC, programas de creación y utilidades de las tiendas. La búsqueda se repite en segundo plano al abrir Arcade. | Abrir cada programa detectado. |
