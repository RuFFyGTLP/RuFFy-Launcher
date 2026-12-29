using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;

namespace Repro;

public class Program
{
    [STAThread]
    public static void Main()
    {
        // Test A: ruta System.Xaml (XamlReader.Parse) - la que usa ClrObjectRuntime
        try
        {
            const string xaml =
                "<TextBlock xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
                "xmlns:loc=\"clr-namespace:Repro.Views\" Text=\"{loc:Traducir ClaveA}\" />";
            var tb = (TextBlock)XamlReader.Parse(xaml);
            Console.WriteLine($"Test A OK (XamlReader.Parse): Texto='{tb.Text}'");
        }
        catch (Exception ex)
        {
            Console.WriteLine("Test A FALLO (XamlReader.Parse):");
            Console.WriteLine(ex.ToString());
        }

        // Test B: ruta BAML compilada (InitializeComponent) - la que usa la app real
        try
        {
            var win = new MainWindow();
            Console.WriteLine($"Test B OK (BAML): Directo='{win.TextoDirecto.Text}' Estilo='{win.TextoEstilo.Text}'");
        }
        catch (Exception ex)
        {
            Console.WriteLine("Test B FALLO (BAML):");
            Console.WriteLine(ex.ToString());
        }

        // Test C: SetValue con un Binding directamente en codigo
        try
        {
            var tb = new TextBlock();
            var binding = new System.Windows.Data.Binding("Idioma")
            {
                Source = new Repro.Views.FuentePrueba(),
                Converter = new Repro.Views.TraducirConvertidor(),
                ConverterParameter = "ClaveC",
            };
            Console.WriteLine($"Test C: binding es Expression? {binding is System.Windows.Expression}");
            tb.SetValue(System.Windows.Controls.TextBlock.TextProperty, binding);
            Console.WriteLine($"Test C OK (SetValue codigo): Texto='{tb.Text}'");
        }
        catch (Exception ex)
        {
            Console.WriteLine("Test C FALLO (SetValue codigo):");
            Console.WriteLine(ex.ToString());
        }
    }
}