using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Markup;
using RuFFyUniversal.Services;

namespace RuFFyUniversal.Views;

/// <summary>
/// Convertidor usado por la markup extension Traducir:
/// traduce la clave (ConverterParameter) en el idioma activo.
/// </summary>
public class TraducirConvertidor : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => Localizador.T(parameter as string ?? string.Empty);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => Binding.DoNothing;
}

/// <summary>
/// Markup extension para cablear textos de la UI con los recursos ES/EN.
/// Devuelve un Binding ligado a Localizador.Fuente, de modo que todos
/// los textos se refrescan en vivo al cambiar el idioma sin re-cargar la ventana.
/// Uso en XAML: <TextBlock Text="{loc:Traducir NavInicio}" />
/// (sintaxis de propiedad de contenido; los argumentos posicionales con parentesis
///  no se resuelven en el pase 2 del compilador XAML del SDK actual: MC3048/MC3074)
/// </summary>
[ContentProperty(nameof(Clave))]
public class Traducir : MarkupExtension
{
    public Traducir() { }

    public Traducir(string clave) => Clave = clave;

    /// <summary>Clave del recurso a traducir.</summary>
    public string Clave { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var binding = new Binding
        {
            Source = Localizador.Fuente,
            Path = new PropertyPath(nameof(FuenteIdioma.Idioma)),
            Converter = new TraducirConvertidor(),
            ConverterParameter = Clave,
        };
        // FIX (crash 0xE0434352): delegar en BindingBase.ProvideValue convierte el
        // Binding en un BindingExpression (que sí es Expression) cuando hay target
        // DependencyObject/DependencyProperty. Devolver el Binding crudo hacia
        // DependencyObject.SetValueCommon lo rechaza con ArgumentException
        // ("Binding" no es un valor válido para la propiedad "Text") y el parseo
        // BAML revienta con XamlParseException.
        return binding.ProvideValue(serviceProvider);
    }
}