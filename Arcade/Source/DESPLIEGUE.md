# Copia portátil, instalación local y recibo de versión

Desde la carpeta `Arcade`, prepara una copia en una carpeta nueva. La carpeta superior debe existir.

```powershell
.\Preparar-ArcadePortatil.ps1 -Destination 'D:\Arcade-portatil'
```

La copia incluye el ejecutable, el catálogo y los ajustes de la biblioteca. Las rutas que apuntaban al interior de la carpeta de origen se resuelven desde la nueva carpeta y pueden expresarse con `.\Games\...`. Los juegos contenidos en `Games` viajan si se añade `-IncludeBundledGames`. Las rutas a otras carpetas y unidades requieren que esas ubicaciones sigan accesibles o se reubiquen desde Arcade.

La copia portátil usa una carpeta `Partidas` junto al ejecutable. Para trasladar copias de partidas entre perfiles, utiliza su exportación portátil. La opción `-IncludeAccountCache` incluye las últimas fichas de cuenta de Steam y Galaxy en el destino. Los juegos y las cachés se copian localmente.

## Instalador local opcional

El instalador crea una copia independiente en una carpeta nueva y registra un acceso en Inicio para el usuario actual. Si existe un acceso de Arcade que apunta a otro destino, la instalación se detiene y conserva ese acceso.

```powershell
.\Instalar-ArcadeLocal.ps1 -Install -Destination 'D:\Arcade-local'
.\Instalar-ArcadeLocal.ps1 -Update -Destination 'D:\Arcade-local' -PackagePath 'D:\Paquete-Arcade'
.\Instalar-ArcadeLocal.ps1 -Uninstall -Destination 'D:\Arcade-local'
.\Instalar-ArcadeLocal.ps1 -Restore -Destination 'D:\Arcade-local'
```

La actualización cambia el binario y guarda el ejecutable anterior. La desinstalación retira el acceso de Inicio y conserva los datos y el binario desactivado para restaurarlos en la misma carpeta.

## Comprobar la versión instalada

**Gestionar plataformas → Acerca de Arcade** muestra la versión del ejecutable, el modo y el estado de los archivos de biblioteca. La fecha de compilación procede de un recibo que incorpora la huella SHA-256 del binario. Cuando el recibo falta o no corresponde al ejecutable activo, Arcade muestra la versión real y explica el estado del recibo.

## Revisar un paquete antes de actualizar

En **Gestionar plataformas → Actualizar Arcade**, selecciona la carpeta del paquete y aporta una huella SHA-256 obtenida por separado o una lista de certificados de confianza. La vista previa muestra la versión, las notas del recibo y los cambios de configuración. Tras la confirmación, el ayudante espera a que se cierre Arcade y comprueba que siguen siendo el paquete y el plan revisados.

```powershell
.\Compilar-Arcade.ps1 -ReleaseNotesFile '.\Cambios.txt'
.\Compilar-Arcade.ps1 -Inspect -PackagePath 'D:\Paquete-Arcade' -ExpectedSha256 'HUELLA_DE_64_HEX'
```

La verificación por certificado utiliza la firma CMS separada `Release.json.p7s`. La lista que se pasa con `-TrustFile` contiene una huella SHA-256 por línea del certificado DER del firmante. Arcade verifica la firma y la vigencia sin conexión y acepta el certificado únicamente si aparece en esa lista. El proyecto no distribuye una lista de confianza predeterminada.

Si una interrupción deja una migración pendiente, Arcade recupera la configuración cuando vuelve a abrirse. También se puede ejecutar `.\Compilar-Arcade.ps1 -RecoverMigration` con Arcade cerrado. Se conserva un respaldo de los archivos migrados y el resultado del último intento queda en `Actualizacion-resultado.json`.
