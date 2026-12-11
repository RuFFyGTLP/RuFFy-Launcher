# RuFFy Arcade · Plan de 100 mejoras

**Punto de partida · 11 de diciembre de 2026.** La versión 1.0.1 incorpora reescaneo reversible, validación e historial de arranques, copias de partidas por perfil, importación local de Galaxy, vinculación de ediciones, galería virtualizada, vista compacta, navegación XInput e icono propio. La última comprobación del catálogo local obtuvo 20 rutas validadas y 5 pendientes. Las pruebas de juegos y mando físico siguen abiertas.

**Orden propuesto.** La prioridad inmediata es completar el ciclo detectar → reparar → jugar → volver a Arcade. Después van portabilidad, biblioteca, organización y uso desde el sofá. El plan puede ejecutarse por entregas pequeñas. Cada mejora describe la condición mínima para darla por hecha. Las prioridades son una propuesta de trabajo.

## Fase 1 · Fiabilidad del arranque — prioridad inmediata

1. **Resolver las cinco fichas pendientes de este PC.** Revisar Crash, Spyro y Rayman en Steam, y Absolum y Fortnite por su fuente correspondiente. Cada ficha debe quedar lista, enlazada a su cliente o con un diagnóstico pendiente que especifique la acción necesaria.
2. **Validación inmediata al pulsar Jugar.** Releer el estado del juego antes de iniciar. Si se retira el dispositivo o se desinstala entre la selección y el clic, mostrar el cambio y su solución.
3. **Bloqueo de duplicados por título y edición.** Vincular cada intento a un identificador de sesión. Dos clics rápidos generan una petición, y dos juegos compatibles pueden abrirse de forma independiente.
4. **Ciclo de sesión completo.** Registrar petición, detección, cierre y duración cuando se observe el proceso. Una sesión sintética con salida normal debe producir los cuatro eventos en orden.
5. **Seguimiento de arranques tardíos.** Permitir que un cliente en frío confirme el inicio después del primer plazo de espera. Un proceso de prueba que tarde treinta segundos debe actualizar el estado sin bloquear la galería.
6. **Diagnóstico de dependencias locales.** Permitir declarar requisitos concretos por perfil, como binarios auxiliares o archivos de configuración. Una prueba con un requisito ausente identifica el elemento exacto.
7. **Previsualización del plan de arranque.** Mostrar ejecutable, carpeta de trabajo, argumentos y dependencias desde la ficha. Abrir la previsualización no inicia procesos.
8. **Reintento desde el diagnóstico.** Tras corregir una ruta, repetir la validación del mismo juego con un clic. La ficha mantiene la edición elegida y actualiza el estado.
9. **Recuperar el foco al terminar.** Añadir retorno opcional a Arcade con la ficha seleccionada. Probar un cierre normal con otra ventana activa y respetar la preferencia del usuario.
10. **Informe local por intento.** Copiar un diagnóstico sin rutas personales, con versión, fuente, causa y hora. La prueba incluye nombres de usuario y rutas ficticias que deben quedar ocultos.

## Fase 2 · Plataformas e instalaciones — prioridad alta

11. **Registrar y gestionar varias raíces de juegos locales.** Listarlas, editarlas y retirarlas desde ajustes. Retirar una raíz conserva las fichas y las marca para revisión.
12. **Reubicar una biblioteca completa.** Proponer un mapa de ruta vieja a nueva, con simulación y deshacer. Un traslado en un fixture actualiza todas las fichas afectadas y conserva las restantes.
13. **Identificar unidades por volumen.** Guardar una identidad local para unidades externas. Una unidad de prueba que cambia de letra mantiene el vínculo con sus juegos.
14. **Detectar desconexiones y reconexiones de discos.** Distinguir disco ausente de juego desinstalado. Al reconectar el mismo volumen, Arcade vuelve a comprobar sus rutas.
15. **Adaptador de Epic con acceso verificable.** Asociar una instalación con su identificador de origen y un acceso del cliente probado. Cuando falte ese acceso, ofrecer abrir el cliente y explicar la limitación.
16. **Detectar instalaciones directas de GOG.** Importar rutas autenticadas por el instalador local y conservar su ficha de cuenta. Probar un juego de Galaxy y otro instalado fuera del cliente.
17. **Asociar instalaciones Xbox y Microsoft Store.** Cruzar fichas con AppID registrados y separar entradas de consola. Dos títulos con nombre parecido conservan estados independientes.
18. **Resolver accesos para EA y Ubisoft.** Permitir abrir el cliente y verificar el inicio cuando haya un identificador utilizable. Un cliente ausente produce una acción específica.
19. **Añadir accesos de juego por asistente.** Crear una ficha a partir de un ejecutable o acceso elegido, con revisión de los argumentos y carpeta de trabajo. Un acceso inválido queda como borrador.
20. **Recargar cambios desde la propia biblioteca.** Actualizar catálogo y cachés tras aplicar un escaneo o sincronizar. Conservar selección, búsqueda, posición y favoritos durante la recarga.

## Fase 3 · Emulación y partidas — prioridad alta

21. **Catálogo de motores configurados.** Mostrar binario, versión detectada, perfiles vinculados y juegos que lo usan. Cambiar una ruta debe mostrar las fichas afectadas antes de guardar.
22. **Perfiles múltiples para un mismo motor.** Identificar perfiles por configuración y directorio de guardado, además del ejecutable. Dos perfiles del mismo motor escriben en carpetas separadas.
23. **Detección asistida de carpetas de guardado.** Proponer ubicaciones a partir de la configuración local conocida y pedir selección cuando haya varias. Abrir el asistente solo realiza lecturas.
24. **Copias incrementales verificadas.** Reutilizar archivos idénticos entre instantáneas y comprobar su integridad al restaurar. Dos copias con un archivo cambiado deben conservar ambas versiones.
25. **Política de conservación configurable.** Mostrar espacio ocupado y copias candidatas antes de liberar espacio. Una copia marcada para conservar queda fuera de la limpieza.
26. **Comparar partidas antes de restaurar.** Mostrar archivos añadidos, modificados y eliminados entre la copia y el estado actual. La vista previa se contrasta con un árbol de prueba.
27. **Exportar e importar una copia portátil.** Incluir manifiesto y suma de comprobación en un paquete de usuario. Una copia exportada se restaura en otra carpeta de prueba.
28. **Marcar versiones conocidas de un emulador.** Guardar la combinación motor, versión y perfil que funcionó. Si el binario cambia, mostrar qué combinación se había verificado.
29. **Configurar controles y vídeo por juego cuando el motor lo permita.** Seleccionar un perfil de ajustes por título desde Arcade. Dos juegos del mismo motor cargan configuraciones distintas en un entorno de prueba.
30. **Ficha de compatibilidad personal.** Registrar por perfil estados como arrancado, controles comprobados y guardado reabierto. Cada estado lleva fecha y evidencia de la sesión o confirmación del usuario.

## Fase 4 · Catálogo y metadatos — prioridad alta

31. **Identidad estable ante cambios de título.** Separar identificador, nombre de origen y título visible. Renombrar una ficha conserva sus favoritos, historial y vínculos.
32. **Cola de posibles duplicados.** Proponer coincidencias con explicación y grado de certeza. Una demo y una edición completa pueden revisarse por separado y descartarse como equivalentes.
33. **Editor de relaciones entre fichas.** Diferenciar edición, demo, complemento y variante de emulación. Desvincular una sola relación conserva el resto del grupo.
34. **Origen de cada dato visible.** Indicar si el título, plataforma, género o portada provienen de una tienda, del catálogo local o de una edición manual. Un reescaneo conserva las preferencias manuales.
35. **Alias de búsqueda por juego.** Permitir abreviaturas y títulos alternativos. Una ficha de Zelda aparece al buscar su alias sin cambiar su nombre visible.
36. **Campos de serie y orden de saga.** Mantener títulos ordenados por entrega o lanzamiento. Una saga con numeración romana y títulos derivados se ordena de forma coherente.
37. **Separar contenido auxiliar.** Identificar DLC, bandas sonoras, servidores y herramientas en una vista propia. Un usuario puede incluirlos en una búsqueda sin que llenen la vista principal.
38. **Editar portadas desde la ficha.** Elegir una imagen local y ajustar el recorte. Revertir la portada manual recupera la anterior y conserva las fichas que usan otras imágenes.
39. **Informe de metadatos faltantes.** Mostrar cuántas fichas carecen de portada, plataforma o identificador por fuente. Se puede abrir directamente la siguiente ficha que necesite revisión.
40. **Edición masiva con vista previa.** Aplicar etiquetas, plataforma o visibilidad a un conjunto seleccionado. Las operaciones de prueba permiten aplicar y deshacer el lote completo.

## Fase 5 · Buscar y organizar — prioridad media

41. **Orden por relevancia.** Priorizar coincidencia exacta, prefijo y alias antes de coincidencias de metadatos. Un conjunto de búsquedas de referencia comprueba las primeras posiciones.
42. **Tolerancia a errores tipográficos.** Mostrar sugerencias para consultas sin resultados. Una errata corta localiza el título esperado y muestra la consulta sugerida.
43. **Filtros combinables.** Cruzar plataforma, instalación, género, favoritos y estado del juego. La interfaz indica los filtros activos y permite quitarlos individualmente.
44. **Colecciones manuales.** Crear, renombrar y ordenar listas propias. Un título puede pertenecer a varias listas y se puede retirar de una sin perder sus otros vínculos.
45. **Colecciones inteligentes.** Guardar reglas como «emulación instalada y pendiente». Una instalación nueva que cumpla las reglas aparece al actualizar la colección.
46. **Perfiles de vista por colección.** Recordar orden, filtros y densidad de forma independiente. Volver a una colección recupera su estado anterior.
47. **Vista agrupada por plataforma, saga o estado.** Plegar y desplegar secciones con teclado y ratón. El plegado de una sección mantiene visibles las demás.
48. **Menú de acciones rápidas en búsqueda.** Abrir una ficha, lanzar su edición preferida o alternar favorito con teclas. La búsqueda conserva el texto cuando se cierra el menú.
49. **Marcadores personales de progreso.** Añadir estados como «quiero jugar», «jugando» y «terminado». Cambiar el estado de un título actualiza sus colecciones y conserva la fecha.
50. **Exportar una colección.** Generar CSV o JSON con los campos que elija el usuario. La exportación de una colección de prueba reproduce exactamente su conjunto de fichas.

## Fase 6 · Experiencia de escritorio y sofá — prioridad media

51. **Vista de sofá dedicada.** Mostrar secciones y acciones grandes a pantalla completa con salida visible. Probar el recorrido de inicio a ficha y vuelta al escritorio a 1080p.
52. **Navegación por mando en diálogos.** Extender el foco direccional a plataformas, edición, partidas y ajustes. Un recorrido de prueba completa la selección de una edición con mando.
53. **Asignaciones de mando configurables.** Permitir cambiar las acciones de A, X y gatillos laterales, con restauración de valores. Un perfil de prueba se conserva tras reiniciar.
54. **Gestionar varios mandos.** Mostrar el mando activo y permitir cambiarlo. Al desconectar el primero, el segundo toma el control sin ejecutar pulsaciones antiguas.
55. **Soporte para mandos adicionales.** Evaluar una entrada adicional a XInput y verificarla con un modelo representativo. Evitar dobles pulsaciones cuando el mismo mando viene expuesto por dos interfaces.
56. **Atajos configurables de teclado.** Incluir búsqueda, favoritos, vista y lanzamiento. Detectar conflictos y mostrar el atajo efectivo junto a la acción.
57. **Recorrido con lector de pantalla.** Anunciar título, plataforma, estado y acciones de fichas virtuales. Probar búsqueda, selección y activación solo con teclado y Narrador.
58. **Contraste y preferencias de movimiento.** Añadir modo de contraste alto y respetar la preferencia de animaciones. Estados, foco y selección deben distinguirse también sin color.
59. **Recordar ventana y monitor.** Restaurar tamaño y ubicación cuando la pantalla siga disponible. Al retirar un monitor, la ventana reaparece dentro del área utilizable.
60. **Primer inicio guiado.** Ofrecer elegir bibliotecas, comprobar rutas y abrir la primera ficha. El asistente se puede omitir, repetir desde ajustes y completar con un catálogo vacío.

## Fase 7 · Uso diario y continuidad — prioridad media

61. **Inicio configurable.** Permitir elegir entre recientes, instalados y una colección propia. La elección se conserva tras reiniciar.
62. **Continuar jugando por edición.** Priorizar sesiones confirmadas e identificar qué motor o tienda se utilizó. Abrir desde Continuar recupera esa edición.
63. **Historial de juego navegable.** Filtrar por título, fecha, fuente y resultado. Los intentos fallidos y las sesiones confirmadas aparecen separados.
64. **Tiempo jugado con procedencia.** Distinguir duración observada por Arcade, dato importado y ajuste manual. Dos fuentes para la misma sesión se reconcilian sin duplicar la duración.
65. **Sesión activa visible.** Mostrar juego, edición, duración y opción de volver a su ventana cuando sea localizable. Una sesión simulada pasa de activa a cerrada.
66. **Última partida por perfil.** Mostrar la fecha de cambio del guardado configurado y su última copia verificada. Un cambio de partida de prueba actualiza solo su perfil.
67. **Acceso directo a una ficha o colección.** Crear un acceso de Windows usando un identificador estable. Abrirlo tras renombrar la ficha sigue seleccionando el juego correcto.
68. **Cola personal de próximos juegos.** Ordenar títulos pendientes por arrastre, teclado o mando. Cambiar el orden persiste después de reiniciar.
69. **Sugerencia local para elegir juego.** Proponer un título a partir de filtros elegidos, como duración aproximada o instalados. Las fichas excluidas por el usuario quedan fuera de las sugerencias.
70. **Comparador de instalaciones duplicadas.** Mostrar unidades, tamaños y última ejecución de distintas instalaciones. La vista permite elegir la ruta preferida y evita operaciones de borrado.

## Fase 8 · Rendimiento y fiabilidad interna — prioridad media

71. **Presupuesto medible para la apertura.** Cronometrar inicio, primera vista y primer filtro en el PC objetivo con carga fría y caliente. Guardar una línea base comparable por versión.
72. **Índice persistente de búsqueda.** Reindexar solo fichas modificadas y reconstruir el índice si falla. Cambiar una ficha actualiza sus resultados sin un reescaneo total.
73. **Caché de miniaturas en disco.** Generar tamaños adecuados por vista con límite configurable. Reabrir una biblioteca de prueba reutiliza miniaturas y respeta el límite.
74. **Cancelar cargas de arte fuera de pantalla.** Al desplazarse deprisa, priorizar las fichas visibles. Una prueba de desplazamiento evita lecturas de miniaturas de filas ya descartadas.
75. **Escaneos y sincronizaciones cancelables.** Mostrar progreso por fuente y permitir cancelar antes de aplicar cambios. Cancelar un escaneo conserva los datos y libera el bloqueo.
76. **Importación incremental por fuente.** Comparar sello y contenido para procesar solo cambios conocidos. En dos importaciones idénticas la segunda reutiliza el estado y registra cero cambios.
77. **Recuperación ante archivos corruptos.** Abrir con la última copia legible y mostrar el archivo afectado. Un catálogo corrupto conserva su evidencia y puede recuperarse desde el respaldo.
78. **Prueba de estrés de 10.000 fichas.** Medir memoria, búsqueda y cantidad de controles durante desplazamientos y filtros repetidos. Definir límites locales y detectar regresiones.
79. **Observación de cambios mientras Arcade está abierto.** Detectar instalaciones y cambios de rutas con refresco agrupado. Una ráfaga de escrituras dispara una sola revisión.
80. **Simulación de cortes y concurrencia.** Interrumpir copias e importaciones en puntos críticos, con varias instancias. Los fixtures terminan con el estado anterior o con el nuevo completo.

## Fase 9 · Distribución, privacidad y soporte — prioridad media

81. **Exportación integral de configuración.** Incluir catálogo manual, favoritos, colecciones y preferencias. La importación selectiva restaura solo la categoría elegida.
82. **Modo portátil documentado.** Permitir mover Arcade y su configuración a otra carpeta con rutas relativas cuando sea posible. Probar apertura en un directorio diferente.
83. **Instalador local opcional.** Crear accesos en Inicio y detectar una instalación previa. Actualizar y desinstalar en una copia de prueba conserva los datos elegidos por el usuario.
84. **Informe de versión instalado.** Mostrar versión, fecha de compilación y estado de los datos en «Acerca de». El número coincide con el binario y el paquete.
85. **Verificación del origen de los paquetes.** Evaluar firma y canales de distribución antes de habilitar actualizaciones. El instalador de prueba rechaza un paquete modificado.
86. **Actualización asistida con reversión.** Mostrar qué cambia y comprobar la migración antes de cerrar Arcade. Una actualización interrumpida mantiene el binario anterior funcional.
87. **Migraciones versionadas de configuración.** Probar actualizaciones desde varias versiones previas. Una migración que falla recupera el esquema y los datos anteriores.
88. **Revisión local de datos sensibles.** Inventariar qué persiste cada fuente e impedir que sus credenciales entren en historiales, exportaciones o diagnósticos. Un secreto ficticio nunca aparece en los archivos producidos.
89. **Panel de estado y ayuda.** Reunir versiones, integridad, fuentes, copias y problemas pendientes. Cada indicador enlaza a su acción dentro del programa.
90. **Guía breve y matriz de compatibilidad.** Documentar qué se ha verificado por plataforma, tipo de lanzamiento y mando. Cada versión actualiza sus casos probados y fecha.

## Fase 10 · Validación de producto — después de estabilizar el núcleo

91. **Definir el primer público con evidencia.** Contrastar necesidades de usuarios con varias tiendas, colecciones de emulación o PC de salón. La elección se justifica con problemas observados y pruebas voluntarias.
92. **Probar el flujo completo en otro PC.** Desde una instalación limpia, importar una biblioteca, reparar una ficha y lanzar un juego autorizado. Registrar dependencias y puntos donde hizo falta ayuda.
93. **Preparar una biblioteca de demostración.** Usar títulos, portadas y procesos sintéticos. Cualquier persona puede recorrer la app sin iniciar sesión ni copiar una biblioteca personal.
94. **Crear guiones de prueba por perfil de usuario.** Preparar casos para escritorio, sofá, Steam y emulación. Cada caso incluye punto de partida, acciones y evidencia que se debe recoger.
95. **Medir el valor en sesiones de prueba.** Comparar tiempo para encontrar un juego, reparar una ruta y retomar una partida. Registrar mediciones comparables en vez de impresiones generales.
96. **Recoger incidencias con datos mínimos.** Preparar un formulario o formato local con versión, pasos y resultado. La revisión de datos personales ocurre antes de cualquier envío.
97. **Delimitar una edición compartible.** Definir el conjunto de funciones que se puede distribuir y qué arte se debe sustituir por recursos con permiso. El paquete se prueba sin contenido del PC de Germà.
98. **Preparar material de presentación verificable.** Mostrar biblioteca unificada, reparación y continuidad con un caso de prueba reproducible. Las funciones anunciadas coinciden con la edición disponible.
99. **Evaluar vías de sostenibilidad.** Comparar proyecto personal, soporte por instalación y acuerdo con un equipo pequeño a partir de interés observado, esfuerzo de mantenimiento y canal de contratación.
100. **Revisar el plan tras cada entrega.** Actualizar prioridad, evidencia y dependencias de las mejoras abiertas. Las decisiones quedan fechadas y la siguiente entrega tiene un criterio de aceptación verificable.

## Primera entrega propuesta

Aplicar **1, 2, 4, 8 y 20** como un solo recorrido. El resultado se acepta cuando una ficha pendiente puede diagnosticarse, corregirse, recargarse y pasar por una sesión de prueba con historial completo. Si una tienda o un juego sigue sin ruta, la ficha debe mostrar la causa y la vía de resolución.

Después aplicar **11–14** para probar un traslado de biblioteca y **21–26** para comprobar recuperación de partidas. Las fases restantes se pueden reducir a entregas de cinco a diez mejoras. La fase 10 incluye validación y preparación. Cualquier contacto externo o publicación se decide por separado.
