# Informe: crash de RuFFy Universal al cargar MainWindow.xaml

**Fecha:** 29/12/2026 · **Proyecto:** RuFFy Universal (.NET 8 + WPF) · **Estado:** causa raíz confirmada y corregida

---

## 1. Síntoma

Al arrancar la app tras el cableado i18n, el proceso moría con código **0xE0434352** (excepción gestionada) al cargar `MainWindow.xaml`:

```
System.Windows.Markup.XamlParseException: ... (línea 103, posición 44)
 ---> System.ArgumentException: "System.Windows.Data.Binding" no es un valor
      válido para la propiedad "Text".
   en DependencyObject.SetValueCommon(...)
   en ClrObjectRuntime.SetValue(...)
```

La línea 103 era `Text="{loc:Traducir PanelTitulo}"`, el primer uso de la markup extension `Traducir` (20 usos en total, más uno en un `Style.Setter` en la línea 117).

## 2. Repro mínimo (Tests A/B/C)

Se creó un proyecto WPF mínimo (`repro/`, incluido en esta carpeta) con la misma markup extension y tres rutas de carga:

| Test | Ruta | Resultado ANTES del fix | Resultado DESPUÉS del fix |
|------|------|------------------------|---------------------------|
| A | `XamlReader.Parse` (ruta System.Xaml) | Fallo por tipo desconocido (`clr-namespace` sin ensamblado) — **causa distinta, no afecta a la app** | igual (esperado) |
| B | **BAML compilado** (`InitializeComponent`) — la ruta que usa la app | **Falla con el mismo `ArgumentException` de la app** | **OK**: `Directo='hola-ClaveA' Estilo='hola-ClaveB'` |
| C | `SetValue` directo en código con `Binding` crudo | Falla idéntico; `binding is Expression` = **False** (warning CS0184) | igual (esperado, confirma la causa) |

**Test B reproduce exactamente el crash de la app** y confirma que el caso `Style.Setter` (línea 117 de la app) también queda resuelto con el fix.

## 3. Causa raíz (verificada en el fuente de dotnet/wpf)

### 3.1 La validación que lanza la excepción

`WindowsBase/System/Windows/DependencyObject.cs`, método `SetValueCommon` (líneas ~645-687): cuando el valor **no es válido** para la propiedad (`isValidValue == false`) y **además** el valor **no es** un `Expression` ni un `DeferredReferenceValue`, se lanza:

```
ArgumentException: "{tipo}" no es un valor válido para la propiedad "{nombre}".
```

### 3.2 Por qué `{Binding}` estándar sí funciona

`PresentationFramework/System/Windows/Data/BindingBase.cs`, `ProvideValue` (líneas 181-204, `sealed override`):

1. Llama a `Helper.CheckCanReceiveMarkupExtension` para obtener el `DependencyObject` y el `DependencyProperty` destino.
2. Si hay destino DP → devuelve **`CreateBindingExpression(...)`**, es decir un `BindingExpression`, que **sí es** `System.Windows.Expression` → `SetValueCommon` lo acepta. ✅
3. Solo devuelve el `Binding` crudo (`return this`) cuando no hay destino DP (props CLR, etc.).

### 3.3 Por qué `Traducir` crasheaba

La markup extension `Traducir.ProvideValue` devolvía el **`Binding` crudo** directamente, saltándose la conversión a `BindingExpression`. Al llegar a `SetValueCommon` con un `Binding` que no es `Expression`, la validación lo rechaza → `ArgumentException` → `XamlParseException` al cargar la línea 103.

El Test C lo demuestra sin ambigüedad: `binding is System.Windows.Expression` = **False** (el compilador lo sabe estáticamente, warning CS0184), y `SetValue` con ese `Binding` falla con el mismo error.

### 3.4 Pistas descartadas durante la investigación

- `WpfXamlLoader.cs:292` (referencia a `BindingBase`): es lógica de `skipJournaledProperties` (propiedades journalizadas + `DynamicResourceExtension`), **no** el mecanismo de aceptación de bindings.
- La ruta `PresentationCore/System/Windows/Data` no existe (404): las clases de binding (`Binding.cs`, `BindingBase.cs`, `BindingExpression.cs`) están en **PresentationFramework**.
- El `MarkupCompiler.cs` de PresentationBuildTasks es del build, no del runtime.

## 4. Fix aplicado

`Traducir.ProvideValue` ahora delega en `BindingBase.ProvideValue`:

```csharp
public override object ProvideValue(IServiceProvider serviceProvider)
{
    var binding = new Binding
    {
        Source = Localizador.Fuente,
        Path = new PropertyPath(nameof(FuenteIdioma.Idioma)),
        Converter = new TraducirConvertidor(),
        ConverterParameter = Clave,
    };
    // Delegar en BindingBase.ProvideValue convierte el Binding en un
    // BindingExpression (que sí es Expression) cuando hay target DP.
    return binding.ProvideValue(serviceProvider);
}
```

Archivos corregidos:
- `src/RuFFyUniversal/Views/L.cs` (app real)
- `repro/L.cs` (repro mínimo)

Verificación posterior al fix:
- Build: **0 errores / 0 advertencias**.
- Tests: **49/49 correctos**.
- Repro Test B: OK en propiedad DP directa **y** en `Style.Setter`.
- App: arranca estable, ventana principal correcta; la segunda instancia muestra el diálogo de instancia única como esperado.

## 5. Lecciones de sintaxis XAML (SDK actual)

- En markup extensions del ensamblado propio, los **argumentos posicionales con paréntesis** (`{loc:Traducir(Clave)}`) fallan con MC3048/MC3074.
- Funcionan: **sintaxis de contenido** `{loc:Traducir Clave}` y **sintaxis de propiedad** `{loc:Traducir Texto='Hola'}`.
- Comillas dobles dentro de un atributo → MC3000.
- Regla general: una markup extension que devuelve un `Binding` **debe delegar en `binding.ProvideValue(serviceProvider)`**, nunca devolver el `Binding` crudo, si el destino es una `DependencyProperty`.

## 6. Contenido de esta carpeta

- `informe-crash-wpf.md` — este informe.
- `repro/` — proyecto de repro mínimo (Tests A/B/C). Ejecutar: `dotnet run --project repro`.
- `fuentes-wpf/` — ficheros fuente de dotnet/wpf descargados (jsdelivr, rama `main`) citados en el informe: `DependencyObject.cs` (validación), `BindingBase.cs` (ProvideValue), `Binding.cs`, `BindingExpression.cs`, `ClrObjectRuntime.cs`, `WpfXamlLoader.cs`, `Baml2006Reader.cs`, `Expression.cs`, `PropertyMetadata.cs`, `MarkupExtensionParser.cs`, `ParserExtension.cs`, `Strings.resx` y ficheros del build (`MarkupCompilePass1.cs`, `GenerateTemporaryTargetAssembly.cs`, `MarkupCompiler.cs`).
