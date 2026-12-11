# Procedencia de los metadatos

En **Gestionar plataformas → Metadatos de juegos**, selecciona una ficha y abre **Origen por campo**. El cuadro muestra los datos cargados de título, plataforma, lanzador, género, saga, año, alias, etiquetas, visibilidad y portada. La plataforma derivada al importar se identifica como tal. Las ediciones manuales conservan su indicación incluso cuando coinciden con el valor anterior. La portada se atribuye al primer archivo legible que usaría Arcade.

Un archivo de metadatos locales puede completar género, saga, orden, año, alias y etiquetas de IDs ya conocidos. Elige **Importar datos locales…**, revisa el origen declarado y confirma. Arcade aplica el paquete al volver a la biblioteca. Las fichas mantienen los campos del catálogo y las tiendas y sus sobrescrituras manuales.

```json
{
  "Version": 1,
  "Source": "Catálogo propio",
  "Games": [
    {
      "Id": "demo-orbita",
      "Genre": "Aventura",
      "Series": "Arcade Demo",
      "SeriesOrder": 1,
      "ReleaseYear": 2026,
      "Aliases": ["Órbita"],
      "Tags": ["demostración"]
    }
  ]
}
```

El paquete es un JSON local de hasta 4 MiB. `Id` debe coincidir con una ficha de Arcade. El nombre de la fuente es declarativo y se muestra junto al valor. La importación de estos datos funciona sin conexión. Para retirar los datos complementarios, importa un paquete con el mismo formato y `Games` como lista vacía. Puedes recuperar el paquete anterior desde `Metadatos-externos-locales.json.bak`.

Prueba automatizada sobre una copia aislada de la compilación.

```powershell
.\Arcade\Source\Comprobar-Metadatos.ps1 -Executable '.\Arcade\RuFFy Arcade.exe'
```
