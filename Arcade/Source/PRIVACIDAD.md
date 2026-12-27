# RuFFy Arcade · Persistencia y privacidad

Revisión de los flujos locales de importación, lanzamiento y soporte. Fecha de comprobación · 11 de diciembre de 2026.

| Fuente o flujo | Qué guarda Arcade | Protección en archivos que salen de la app |
|---|---|---|
| Steam | AppID y título en `Steam-biblioteca-local.json`. La solicitud usa el SteamID y la clave en memoria y transmite la clave en una cabecera a Steam. | Los errores de consulta se presentan con un estado HTTP o «sin respuesta». La clave y el SteamID carecen de campos en la caché y el paquete de configuración excluye la caché. |
| GOG Galaxy | Identidad, grupo, título, clasificación de complemento, copias del mismo juego en otras tiendas, juego base de cada DLC, año de salida, fechas de comprobación y contadores por plataforma. | Solo consulta la base local. El paquete de configuración excluye la base y la caché. El paquete portátil incluye cachés únicamente con la opción explícita correspondiente. |
| Detección de software | Nombre, categoría, versión y ruta de los emuladores y herramientas encontrados en `Software-detectado.json`. Busca por nombre de archivo en las carpetas de juegos y de programas; no abre ni ejecuta lo que encuentra. | El paquete de configuración y el paquete portátil no incluyen esta lista. No se envía a ningún servicio. |
| Epic, Microsoft Store y Xbox, GOG local, EA y Ubisoft | Los adaptadores leen manifiestos, registro y accesos locales. Las identificaciones verificadas se incorporan a la biblioteca en memoria. Una corrección manual puede guardar la ruta y los argumentos locales. | La exportación de una colección omite ejecutables y argumentos. La transferencia de configuración advierte que contiene rutas locales y rechaza campos y parámetros reconocidos como credenciales. |
| Lanzamientos y diagnóstico | Fecha, juego, fuente, ID de edición, estado y datos de proceso cuando se observaron. Las duraciones importadas o ajustadas guardan únicamente el GUID de una sesión y un número de milisegundos. | El historial sanea texto diagnóstico. «Copiar resumen» y el diagnóstico de sesión usan campos permitidos. El plan visible conserva rutas útiles para reparar la ficha y oculta asignaciones de credenciales. |
| Colecciones | Identificadores, títulos, etiquetas privadas de estado y fechas elegidas para exportar. | CSV y JSON ocultan credenciales etiquetadas. CSV neutraliza además celdas que un editor de hojas de cálculo podría interpretar como fórmulas. |
| Paquetes de partidas | Los paquetes contienen el manifiesto y archivos de partida verificados. El manifiesto portátil elimina la ruta de origen. | El contenido binario de una partida se copia con su integridad intacta. Revisa antes de compartir cualquier archivo producido por el propio juego. |
| Errores inesperados | `Errores-arcade.log`, con fecha, versión y detalle técnico del fallo. Al pasar de 256 KiB se conserva solo el archivo anterior. | Rutas, correos y credenciales reconocibles se omiten antes de escribir. El archivo no sale del equipo. |
| Soporte e incidencias | Los datos se redactan y se previsualizan en el equipo antes de preparar un informe. | El informe local puede revisarse antes de enviarlo por el canal que decida el usuario. |

## Comprobaciones

- Fixture con una credencial sintética en asignaciones, argumentos separados, cabeceras, cookies, URL con credencial y parámetros URL codificados.
- Exportación real de CSV y JSON con títulos que contienen una credencial sintética. Se conserva el título útil y el literal sintético queda fuera del archivo.
- Transferencia de configuración rechazada si los argumentos contienen un interruptor de credencial seguido de su valor. El rechazo no deja un paquete exportado. Una configuración normal se empaqueta y se vuelve a leer.
- Los filtros reconocen formatos habituales y campos tipados. Las exportaciones siguen requiriendo revisión si el usuario pegó información privada como texto libre sin marcas reconocibles.
