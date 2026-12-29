using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Markup;

namespace Repro.Views;

/// <summary>Fuente de prueba que notifica cambio de idioma.</summary>
public class FuentePrueba
{
    public string Idioma { get; set; } = "es";
}

/// <summary>Convertidor de prueba.</summary>
public class TraducirConvertidor : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => "hola-" + parameter;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => Binding.DoNothing;
}

/// <summary>Markup extension que devuelve un Binding (igual que Traducir de la app).</summary>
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
            Source = new FuentePrueba(),
            Path = new PropertyPath(nameof(FuentePrueba.Idioma)),
            Converter = new TraducirConvertidor(),
            ConverterParameter = Clave,
        };
        // FIX: delegar en BindingBase.ProvideValue, que convierte el Binding en
        // un BindingExpression (que sí es Expression) cuando hay target DP.
        // Devolver el Binding crudo hace que SetValueCommon lo rechace.
        return binding.ProvideValue(serviceProvider);
    }
}