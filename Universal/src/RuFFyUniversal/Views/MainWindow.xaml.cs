using System.Windows;
using System.Windows.Controls;
using RuFFyUniversal.Models;
using RuFFyUniversal.Services;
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
            App.CatalogoService, App.Lanzador,
            App.SyncService, App.Config);
        DataContext = _vm;
    }

    private void NavInicio_Checked(object sender, RoutedEventArgs e)
    {
        // El IsChecked="True" del XAML dispara este handler durante
        // InitializeComponent(), antes de asignar _vm: se ignora.
        if (_vm is null) return;
        _vm.SeccionActual = "Inicio";
        // Al entrar en el panel, refrescar los PRs abiertos del fork
        _ = _vm.Inicio.RefrescarPRsAsync();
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

    private void Idioma_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // Se dispara durante InitializeComponent() con la selección inicial (ES):
        // CambiarIdioma("es") es inocuo; el Tag aporta la cultura elegida.
        if (CmbIdioma?.SelectedItem is ComboBoxItem { Tag: string cultura })
        {
            Localizador.CambiarIdioma(cultura);
        }
    }
}