# Guía rápida y compatibilidad de RuFFy Arcade

Revisión del 11 de diciembre de 2026. La matriz cruza la versión instalada 1.4.1, las pruebas aisladas registradas en el plan y la validación del catálogo de demostración compilado desde el código de trabajo. Consulta **Gestionar plataformas → Estado y ayuda → Versión e integridad** para identificar el binario que vas a probar. [Cambios y evidencia por entrega](PROGRESO-PLAN.md)

## Uso rápido

1. Abre RuFFy Arcade. El primer inicio ofrece elegir bibliotecas, comprobar rutas y abrir la primera ficha. Puedes repetirlo desde la configuración.
2. Usa **Ctrl+F** para buscar y **F11** para el modo sofá, con las asignaciones de fábrica. En **Configuración → Accesibilidad y atajos** puedes consultar o cambiar los atajos. En la biblioteca, las flechas mueven la selección y **Entrar** activa el botón de la ficha.
3. Usa **Diagnóstico** para distinguir una ficha de catálogo, una instalación comprobada y una ruta pendiente. Repara solo rutas de archivos que reconozcas, o abre el cliente que indica la ficha.
4. Consulta **Gestionar plataformas → Historial de arranques** para ver si Arcade solicitó el intento, detectó un proceso y registró su cierre. Una solicitud sin proceso observado sigue siendo una solicitud.
5. En una ficha de emulación, abre **Diagnóstico → Perfiles y partidas** para gestionar la carpeta configurada, comparar copias y restaurar una copia verificada. Prueba la restauración en una carpeta descartable antes de emplearla con partidas personales.

## Matriz de compatibilidad

| Plataforma o entrada | Verificado | Pendiente |
|---|---|---|
| PC local y accesos configurados | La demostración creó tres fichas y distinguió una ruta comprobada, otra pendiente y una ficha sin instalación. En una copia, **Estación de Niebla** leyó su ruta reparada y dejó solicitud, proceso, cierre con código cero y duración en el mismo intento. | Repetir el recorrido visual y contrastarlo en otro PC. |
| Steam | Pruebas de importación y validación de manifiestos. El catálogo del PC ofrece diagnóstico concreto para Crash, Spyro y Rayman cuando sus manifiestos faltan. | Ver un lanzamiento real autorizado y la detección del proceso con el cliente frío. |
| Xbox y Microsoft Store | Prueba del enlace entre identidad y AppID registrado. Lectura comprobada en este PC para Patagonia. Absolum requiere revisar la instalación en Xbox. | Lanzamiento real autorizado de una ficha por AppID. |
| Epic Games | Lectura real del manifiesto de Fortnite. Pruebas aisladas del enlace por identidad y rechazo de coincidencias incorrectas. Al faltar acceso directo de juego, la ficha ofrece abrir Epic. | Validar un acceso generado por Epic para ese juego y observar un inicio real. |
| GOG | Lectura del registro local de Cyberpunk y vinculación de identidad con datos de catálogo comprobada. | Lanzamiento real autorizado desde la instalación detectada. |
| EA app y Ubisoft Connect | Resolución de cliente y pruebas aisladas de cliente ausente y acceso de juego con identidad incorrecta. | Lanzamientos reales autorizados en ambos clientes. |
| GOG Galaxy y fichas de cuenta | Importación local por plataforma y conservación de la caché en pruebas aisladas. Los datos de cuenta por sí solos describen la biblioteca. | Comprobar la actualización in situ con una cuenta elegida para la prueba. |
| Emulación | Copia, comparación, restauración y verificación de integridad con carpetas sintéticas. Aplicación de un directorio de usuario propio al plan de inicio de Dolphin comprobada en pruebas aisladas. | Sesión real con Dolphin y comprobación del directorio efectivo de guardado. Validar también otros motores con perfiles independientes. |
| Teclado, accesibilidad y escala | Navegación, nombres accesibles de fichas recicladas, atajos configurables y protección de combinaciones reservadas comprobados en pruebas aisladas. Pruebas de disposición y recorrido virtual entre 96 y 288 DPI. | Recorrido de extremo a extremo con Narrador en Windows y contraste en pantalla física. |
| Sofá, XInput y WinMM | Asignación por dispositivo, selección persistente y cambio sin pulsaciones heredadas comprobados con controles sintéticos. | Conectar un mando XInput y otro WinMM y repetir selección, diálogo, lanzamiento y salida. |

**Cómo leer la evidencia.** Una verificación de archivos o de un plan de lanzamiento prueba que Arcade conoce la ruta. La observación del proceso de prueba y su cierre prueban el seguimiento de esa sesión. La prueba física exige el dispositivo, cliente o narrador correspondiente y su anotación en la matriz. [Guiones de prueba](GUIONES-PRUEBA.md) · [Material de demostración](DEMO-ARCADE.md)

## Mantener la matriz en cada entrega

Añade la fecha, la versión mostrada en **Versión e integridad**, el tipo de dispositivo o cliente, la ficha usada y el resultado observable. Indica si se usó una copia sintética, una comprobación local sin lanzar el juego, o una sesión física observada. Conserva los casos pendientes con su motivo y enlaza informes que puedan compartirse tras revisar sus datos.
