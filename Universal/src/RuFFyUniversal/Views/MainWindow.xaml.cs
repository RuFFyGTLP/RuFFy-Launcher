using System.Windows;
using System.Windows.Controls;
using RuFFyUniversal.Models;
using RuFFyUniversal.ViewModels;

namespace RuFFyUniversal.Views;

/// <summary>
/// Ventana principal del launcher (shell dark gaming + catálogo, Fase 2).
/// </summary>
public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;

    public MainWindow()
    {
        InitializeComponent();
        _vm = new MainViewModel(
            App.CatalogoService, App.Lanzador);
        DataContext = _vm;
    }

    private void NavInicio_Checked(object sender, RoutedEventArgs e)
    {
        // El IsChecked="True" del XAML dispara este handler durante
        // InitializeComponent(), antes de asignar _vm: se ignora.
        if (_vm is null) return;
        _vm.SeccionActual = "Inicio";
    }

    private void NavSeccion_Checked(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        if (sender is RadioButton rb && rb.Content is string seccion)
        {
            _vm.SeccionActual = seccion;
        }
    }

    private void Jugar_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: EntradaCatalogo entrada })
        {
            _vm.LanzarCommand.Execute(entrada);
        }
    }

    private void ImportarArcade_Click(object sender, RoutedEventArgs e)
        => _vm.ImportarArcadeCommand.Execute(null);
}