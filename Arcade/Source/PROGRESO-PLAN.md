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
