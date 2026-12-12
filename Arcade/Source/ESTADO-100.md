# RuFFy Arcade · Matriz de los 100 puntos

Revisión del 11 de diciembre de 2026. Evidencia técnica identifica un criterio probado con código, binario o datos controlados. Parcial indica una parte de la condición de aceptación pendiente. Verificación externa exige equipo, periférico o participante. Los ensayos aislados no sustituyen las pruebas físicas que pide el plan.

[Plan original](PLAN-100-MEJORAS.md) · [Histórico y evidencias por entrega](PROGRESO-PLAN.md)

| N.º | Mejora | Estado | Evidencia y límite |
|---:|---|---|---|
| 1 | Resolver las cinco fichas pendientes de este PC. | Evidencia técnica | Validación local de las cinco fichas: tres muestran Ver en Steam, Absolum muestra Abrir Xbox y Fortnite muestra Abrir Epic. Cada ficha conserva el diagnóstico de su requisito. |
| 2 | Validación inmediata al pulsar Jugar. | Evidencia técnica | Reason y Plan releen requisitos al solicitar el arranque. Pruebas de accesos ausentes, cambios de rutas y unidades. |
| 3 | Bloqueo de duplicados por título y edición. | Evidencia técnica | Fixture de dos ediciones simultáneas y rechazo de un segundo intento para el mismo identificador. |
| 4 | Ciclo de sesión completo. | Evidencia técnica | Probar-Demo-Arcade verifica solicitud, detección, cierre y duración ordenados para el mismo proceso. |
| 5 | Seguimiento de arranques tardíos. | Evidencia técnica | Proceso sintético delegado detectado a los 30,2 segundos con seguimiento en segundo plano. |
| 6 | Diagnóstico de dependencias locales. | Evidencia técnica | El requisito ausente se identifica por nombre. Diagnóstico de lanzamiento y demo reproducible. |
| 7 | Previsualización del plan de arranque. | Evidencia técnica | Diagnóstico muestra una vista del mismo plan que se usa al lanzar. Construir el plan no crea procesos. |
| 8 | Reintento desde el diagnóstico. | Evidencia técnica | Fixture WinForms de dos ediciones agrupadas: cancelar conserva las rutas y reintentar arranca la edición reparada con un clic, aunque la otra sea la preferida. |
| 9 | Recuperar el foco al terminar. | Parcial | Solo el último arranque solicitado puede pedir retorno. Dos procesos de prueba confirman que el cierre anterior no solicita foco. Verificados foco previo, denegación, restauración y bloqueo en ensayos aislados. La biblioteca respeta la opción desactivada y conserva la ficha elegida durante el juego. Falta el traspaso de foco entre ventanas visibles. |
| 10 | Informe local por intento. | Evidencia técnica | Historial exporta intento con campos saneados. Fixture excluye rutas, nombres y credenciales ficticias. |
| 11 | Registrar y gestionar varias raíces de juegos locales. | Evidencia técnica | Alta, retirada y conservación de fichas en el fixture de bibliotecas portátiles. |
| 12 | Reubicar una biblioteca completa. | Evidencia técnica | Previsualización de reubicación y restauración byte a byte. Las fichas ajenas no cambian. |
| 13 | Identificar unidades por volumen. | Evidencia técnica | Detección Win32 y fixture de dos discos que intercambian letras. |
| 14 | Detectar desconexiones y reconexiones de discos. | Parcial | El temporizador distingue ruta, carpeta y volumen ausentes y revalida el GUID real. Dos notificaciones nativas inyectadas fuerzan un nuevo sondeo aunque el volumen reaparezca entre comprobaciones. Una prueba con dos referencias al mismo nombre de ruta confirma que Arcade bloquea la resolución ambigua tras reasignar una letra. Falta la reconexión de una unidad física. |
| 15 | Adaptador de Epic con acceso verificable. | Parcial | El sondeo detecta creación, sustitución y retirada de accesos. La ficha y el plan de arranque revalidan los accesos cortos contra los manifiestos actuales. Una prueba verifica colisión, retirada y acceso completo entre detecciones. Fortnite sigue pendiente de un acceso real del cliente. |
| 16 | Detectar instalaciones directas de GOG. | Parcial | La ficha conserva las opciones directa y Galaxy por ID exacto. Windows confirmó un plan de cada tipo en Cyberpunk 2077. Un caso aislado detectó además un producto sin cliente. Quedan los lanzamientos reales. |
| 17 | Asociar instalaciones Xbox y Microsoft Store. | Evidencia técnica | El AppID registrado identifica la edición de PC. Se conservan las fichas de consola, incluso con el mismo TitleId, y se evita duplicar una edición de PC ya registrada. Comprobados un registro homónimo y el catálogo local. |
| 18 | Resolver accesos para EA y Ubisoft. | Parcial | Se prueban ambas vistas del registro y se elige un ejecutable válido. La prueba aislada verifica el ID exacto y la apertura alternativa del cliente si el acceso no coincide. El binario instalado generó un plan Ubisoft para el ID 8005 a partir del acceso real y un plan alternativo hacia el ejecutable de EA para una ficha sin coincidencia. Diagnóstico muestra esos mismos planes en un diálogo aislado. Queda iniciar ambos clientes reales. |
| 19 | Añadir accesos de juego por asistente. | Evidencia técnica | Fixture WinForms con un .lnk real verifica argumentos, carpeta de trabajo, borrador si falta el destino y recuperación con el mismo ID. |
| 20 | Recargar cambios desde la propia biblioteca. | Evidencia técnica | Prueba de recarga conserva selección, consulta y filtro mientras incorpora la ficha nueva. |
| 21 | Catálogo de motores configurados. | Evidencia técnica | Cambio de binario con vista previa de dos fichas, comparación de versiones y conservación de copia. Verifica VerifyMotorReplacement. |
| 22 | Perfiles múltiples para un mismo motor. | Evidencia técnica | Dolphin real arrancó dos programas propios desde los planes de Arcade. Cada perfil escribió configuración, registro y SRAM en su carpeta y el segundo dejó intacto el primero. Cemu conserva la comprobación sintética. |
| 23 | Detección asistida de carpetas de guardado. | Evidencia técnica | Fixture de sugerencia Dolphin. El selector permite elegir cuando hay varios candidatos. |
| 24 | Copias incrementales verificadas. | Evidencia técnica | Tres instantáneas de dos archivos reutilizan objetos y preservan ambas versiones. |
| 25 | Política de conservación configurable. | Evidencia técnica | Simulación de conservación protege copias fijadas y conserva datos compartidos por otras copias. |
| 26 | Comparar partidas antes de restaurar. | Evidencia técnica | Fixture verifica diferencias de archivos añadidos, cambiados y retirados y restaura la copia. |
| 27 | Exportar e importar una copia portátil. | Evidencia técnica | Importación en otro perfil de prueba y de manifiesto verificado. El ZIP alterado se rechaza. |
| 28 | Marcar versiones conocidas de un emulador. | Evidencia técnica | Registro de versión y huella ligado a un perfil. Fixture detecta el cambio de binario. |
| 29 | Configurar controles y vídeo por juego cuando el motor lo permita. | Evidencia técnica | Dos programas propios arrancan con el Dolphin real. El título del motor confirma Null y Software Renderer según el perfil. Una consulta del puerto emulado recibe respuesta según Always Connected. Cemu conserva la comprobación sintética de mlc01. |
| 30 | Ficha de compatibilidad personal. | Evidencia técnica | Ficha de compatibilidad registra estado, fecha, huella y evidencia de sesión cuando existe. |
| 31 | Identidad estable ante cambios de título. | Evidencia técnica | Título de origen, ID y ajustes manuales separados. Material de prueba del acceso estable. |
| 32 | Cola de posibles duplicados. | Evidencia técnica | Cola con causa y confianza. Fixture incluye demo y edición, y conserva descartes independientes. |
| 33 | Editor de relaciones entre fichas. | Evidencia técnica | Relaciones tipadas y desvinculación individual conservando las demás. Los vínculos heredados tienen editor propio. |
| 34 | Origen de cada dato visible. | Evidencia técnica | Origen por campo para catálogo, tiendas, datos manuales y portadas. Importación de paquete local por ID exacto con precedencia manual. |
| 35 | Alias de búsqueda por juego. | Evidencia técnica | Alias manual visible por editor y fixture de búsqueda que conserva el título visible. |
| 36 | Campos de serie y orden de saga. | Evidencia técnica | Campos de saga, orden explícito y año. Ordenación admite numeraciones no triviales por posición registrada. |
| 37 | Separar contenido auxiliar. | Evidencia técnica | Vista auxiliar y fixtures de DLC, soundtrack, herramientas y demo. Lectura Galaxy real produjo 26 DLC explícitos en copia. |
| 38 | Editar portadas desde la ficha. | Evidencia técnica | Prueba de encuadre 600×900 y editor con restauración del arte de origen. |
| 39 | Informe de metadatos faltantes. | Evidencia técnica | Panel de fuentes, campos faltantes y acceso a la ficha afectada. |
| 40 | Edición masiva con vista previa. | Evidencia técnica | Fixture verifica vista previa sin escritura, cambios solo en fichas seleccionadas, reversión exacta y protección tras cambios o fallos concurrentes. |
| 41 | Orden por relevancia. | Evidencia técnica | Fixture comprueba prioridad exacta, prefijo y alias frente a metadatos. |
| 42 | Tolerancia a errores tipográficos. | Evidencia técnica | Fixture local encuentra una errata y rechaza una consulta demasiado distante. |
| 43 | Filtros combinables. | Evidencia técnica | Búsqueda, plataforma y estado combinables; panel añade género, favoritos y visibilidad. |
| 44 | Colecciones manuales. | Evidencia técnica | Colecciones manuales con vínculos independientes y orden editable. |
| 45 | Colecciones inteligentes. | Evidencia técnica | Colección por plataforma, género, favoritos, estado y progreso. La vista vuelve a aplicar reglas tras la recarga. |
| 46 | Perfiles de vista por colección. | Evidencia técnica | Dos colecciones independientes en fixture WinForms. Se guardan consulta, filtros, orden, densidad y agrupación por vista. |
| 47 | Vista agrupada por plataforma, saga o estado. | Evidencia técnica | Fixture WinForms expande y pliega la saga, mantiene los demás grupos y cambia agrupación. |
| 48 | Menú de acciones rápidas en búsqueda. | Evidencia técnica | Fixture WinForms verifica F3, selección y favorito, y abre la edición preferida de un proceso sintético. Se conserva la consulta y se registra el cierre. |
| 49 | Marcadores personales de progreso. | Evidencia técnica | Fecha UTC y estado personal. El fixture conserva la fecha en no-op y evita revivir estados previos. |
| 50 | Exportar una colección. | Evidencia técnica | Fixture compara orden exacto y campos elegidos en CSV y JSON. |
| 51 | Vista de sofá dedicada. | Evidencia técnica | WinForms aislado a 1920×1080 y escala del 300 por cien entra a pantalla completa, selecciona una ficha y vuelve a la ventana de escritorio. Las pruebas de mando físico siguen abiertas en los puntos 52 a 55. |
| 52 | Navegación por mando en diálogos. | Parcial | Una ficha con varias ediciones abre el selector con mando. WinForms en escritorio aislado verifica cambio, cancelación y descarte del botón mantenido. Confirmar descarta los cambios de favorito o sección de la misma muestra. Una prueba con los diálogos reales también verifica guardar Ajustes y cambiar fechas del historial. Queda mando físico. |
| 53 | Asignaciones de mando configurables. | Evidencia técnica | Tres procesos independientes guardan, recargan y restauran acciones y mando preferido. El enrutador utiliza las acciones reasignadas con entradas sintéticas. La comprobación física sigue en los puntos 52, 54 y 55. |
| 54 | Gestionar varios mandos. | Parcial | Ajustes muestra el mando activo. La prueba sintética retira XInput con un botón y cruceta de WinMM mantenidos, exige neutralidad completa y acepta una sola acción nueva. La cruceta y Confirmar cambian y guardan el preferido en el diálogo real. Queda prueba física con dos mandos. |
| 55 | Soporte para mandos adicionales. | Verificación externa | XInput y WinMM se probaron con muestras concurrentes. Arcade procesa una sola fuente activa y exige reposo al cambiar de proveedor. Falta un modelo físico representativo y comprobar si aparece por ambas interfaces. |
| 56 | Atajos configurables de teclado. | Evidencia técnica | Fixture STA verifica reasignación y rechaza conflictos y combinaciones reservadas. |
| 57 | Recorrido con lector de pantalla. | Verificación externa | Galaxy real en escritorio alternativo expone búsqueda, título, plataforma, estado y acción en el árbol UIA. La acción MSAA selecciona otra ficha y el árbol se actualiza al reutilizar controles. El teclado escrito en el buscador filtra la biblioteca, baja el foco a la ficha e inicia un ejecutable de prueba con Intro. Se comprobó el resultado en el árbol UIA. Falta oír el recorrido con Narrador. |
| 58 | Contraste y preferencias de movimiento. | Evidencia técnica | El Galaxy real en escritorio alternativo distingue en gris el foco, la selección y el estado en menú, portadas claras y oscuras, lista y agrupaciones. Comprobados alto contraste y movimiento reducido. |
| 59 | Recordar ventana y monitor. | Parcial | El temporizador real recoloca una ventana abierta al retirar el monitor de una topología simulada y espera al restaurar si estaba minimizada. Se conserva el ajuste al área útil y al tamaño mínimo. Al reabrir, conserva la posición relativa si el mismo monitor cambió de lugar en la disposición. Queda retirar un monitor real. |
| 60 | Primer inicio guiado. | Evidencia técnica | Fixture verifica asistente repetible, omisión y apertura del catálogo vacío. El botón de primera ficha solo se activa cuando corresponde. |
| 61 | Inicio configurable. | Evidencia técnica | Configuración guarda y recupera vista inicial, incluidas Recientes y colecciones. |
| 62 | Continuar jugando por edición. | Evidencia técnica | Probar-Demo-Arcade verifica que Recientes conserva la edición exacta tras una sesión. |
| 63 | Historial de juego navegable. | Evidencia técnica | Historial filtrable por estado, fecha, origen y título con compatibilidad TSV anterior. |
| 64 | Tiempo jugado con procedencia. | Evidencia técnica | Fixture de 17 casos verifica importación por GUID, corrección manual y precedencia sin duplicar tiempos. |
| 65 | Sesión activa visible. | Evidencia técnica | Una sesión sintética con HWND Win32 propio pasa de activa y localizable a cerrada, conserva juego y edición y persiste su duración. La activación interactiva del retorno se sigue en el punto 9. |
| 66 | Última partida por perfil. | Evidencia técnica | Fixture verifica modificación de una carpeta y copia reciente, con separación por perfil. |
| 67 | Acceso directo a una ficha o colección. | Evidencia técnica | Se creó un .lnk de Windows y se comprobó su apertura por ID después de cambiar el nombre de la ficha. También pasó el acceso a colección. |
| 68 | Cola personal de próximos juegos. | Evidencia técnica | Fixture comprueba deduplicación, orden, destino obsoleto y respaldo. |
| 69 | Sugerencia local para elegir juego. | Evidencia técnica | Sugerencia local considera alcance, disponibilidad, duración cuando se conoce y exclusiones. |
| 70 | Comparador de instalaciones duplicadas. | Evidencia técnica | Fixture compara dos instalaciones agrupadas, conserva fecha de sesión y guarda la ruta preferida. |
| 71 | Presupuesto medible para la apertura. | Evidencia técnica | Medición WinForms fuera de pantalla de caché fría y caliente, primera vista y primer filtro. |
| 72 | Índice persistente de búsqueda. | Evidencia técnica | Fixture reutiliza documentos intactos, recalcula uno al editar, elimina retirados y reconstruye índice dañado. |
| 73 | Caché de miniaturas en disco. | Evidencia técnica | Doce comprobaciones de miniaturas, límite, invalidación y concurrencia. Carga caliente reutiliza las visibles. |
| 74 | Cancelar cargas de arte fuera de pantalla. | Evidencia técnica | Fixture cancela lectura pendiente y descarta resultado de una tarjeta reciclada. |
| 75 | Escaneos y sincronizaciones cancelables. | Evidencia técnica | Progreso de escaneo y Galaxy por fuente. Pruebas de cancelación preservan catálogo y caché. |
| 76 | Importación incremental por fuente. | Evidencia técnica | Comprobar-Galaxy verifica segunda importación idéntica con cero cambios y WAL de una sola fuente. |
| 77 | Recuperación ante archivos corruptos. | Evidencia técnica | Se recuperan catálogos y preferencias. Se reconocen JSON mal formados y tipos incompatibles, y se conservan los originales incluso sin respaldo. |
| 78 | Prueba de estrés de 10.000 fichas. | Evidencia técnica | Comprobar-Arcade mide 10.000 fichas, memoria, filtro y controles activos. |
| 79 | Observación de cambios mientras Arcade está abierto. | Evidencia técnica | Tres escrituras en el observador integrado causan una recarga. Verificadas detección y retirada Steam. |
| 80 | Simulación de cortes y concurrencia. | Evidencia técnica | Comprobar-Galaxy y Comprobar-Partidas-Cortes cubren cortes alrededor de la promoción y concurrencia. |
| 81 | Exportación integral de configuración. | Evidencia técnica | Fixture de transferencia comprueba selección por categorías y rollback con archivos no elegidos intactos. |
| 82 | Modo portátil documentado. | Evidencia técnica | Fixture de dos traslados sucesivos, rutas relativas y apertura desde otro directorio de trabajo. |
| 83 | Instalador local opcional. | Evidencia técnica | Fixture verifica instalación, acceso en Inicio aislado, actualización, desinstalación reversible y los favoritos. |
| 84 | Informe de versión instalado. | Evidencia técnica | Acerca de verifica recibo y binario. Versión y fecha de recibo comprobadas. |
| 85 | Verificación del origen de los paquetes. | Evidencia técnica | PowerShell 5 y 7 aceptan un CMS válido con certificado efímero y pin del fixture. Rechazan pin ajeno, recibo modificado y binario alterado. |
| 86 | Actualización asistida con reversión. | Evidencia técnica | Fixture de actualizador asistido espera cierre, inspecciona el paquete y recupera una interrupción. |
| 87 | Migraciones versionadas de configuración. | Evidencia técnica | Pruebas de migración desde dos esquemas previos y restauración de ajustes, esquema y binario. |
| 88 | Revisión local de datos sensibles. | Evidencia técnica | Matriz de persistencia y pruebas con secretos ficticios, diagnóstico local, exportación y rechazo de paquete sensible. |
| 89 | Panel de estado y ayuda. | Evidencia técnica | Estado y ayuda reúne versión, fuentes, integridad, copias, rutas pendientes y acciones. |
| 90 | Guía breve y matriz de compatibilidad. | Evidencia técnica | Guía fechada con plataformas, tipo de lanzamiento y mando, y separación de ensayos pendientes. |
| 91 | Definir el primer público con evidencia. | Verificación externa | El piloto opcional compara perfiles de varias tiendas, emulación y salón con un problema reciente declarado. Falta contrastarlo con participantes voluntarios. |
| 92 | Probar el flujo completo en otro PC. | Verificación externa | El verificador del ZIP importa tres fichas y una colección en un catálogo vacío, guarda la reparación, prueba el filtro y registra una sesión sintética y Recientes. Emite un informe sin rutas ni cuentas. Falta ejecutar el flujo en un segundo PC con un juego autorizado y medir la ayuda. |
| 93 | Preparar una biblioteca de demostración. | Evidencia técnica | Crear-Demo-Arcade genera tres fichas, proceso y portadas propias. Prueba verifica aislamiento de tiendas. |
| 94 | Crear guiones de prueba por perfil de usuario. | Evidencia técnica | Cuatro guiones reproducibles para escritorio, sofá, Steam y emulación. |
| 95 | Medir el valor en sesiones de prueba. | Verificación externa | La demo incluye un piloto y un resumen que empareja tareas por participante y cuenta finalización, ayuda y errores. Se verificaron casos sintéticos con informes parciales. Falta medir con participantes. |
| 96 | Recoger incidencias con datos mínimos. | Evidencia técnica | Incidencia local con versión, pasos, resultado y vista previa antes de copiar. |
| 97 | Delimitar una edición compartible. | Evidencia técnica | Paquete de demo limpio con binarios, portadas originales y marcador neutro. Inventario revisado. |
| 98 | Preparar material de presentación verificable. | Evidencia técnica | Guion de presentación, captura reproducible y caso verificado de reparación y continuidad. |
| 99 | Evaluar vías de sostenibilidad. | Verificación externa | El piloto admite interés declarado por vía y tiempo de ayuda cronometrado. Faltan sesiones reales, seguimiento de mantenimiento y contraste de la vía de contratación. |
| 100 | Revisar el plan tras cada entrega. | Evidencia técnica | Plan, versiones y pruebas revisados por punto en este registro y el histórico. |
