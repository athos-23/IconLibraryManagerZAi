using System.Windows;
using IconLibraryManager.ViewModels;

namespace IconLibraryManager;

/// <summary>Avvio dell'applicazione: crea il ViewModel principale e la finestra.</summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var vm = new MainViewModel();
        ThemeManager.Apply(vm.Settings.Theme);

        var window = new Views.MainWindow { DataContext = vm };
        MainWindow = window;
        window.Show();
    }
}

/// <summary>
/// Gestione dei temi chiaro/scuro: sostituisce il primo dizionario risorse
/// dell'applicazione (Dark.xaml o Light.xaml) così che tutti i controlli
/// aggiorneranno i colori immediatamente.
/// </summary>
public static class ThemeManager
{
    public static void Apply(string tema)
    {
        if (Application.Current is not App app)
            return;
        string file = tema == "Chiaro" ? "Light.xaml" : "Dark.xaml";
        var dict = new ResourceDictionary { Source = new Uri($"Themes/{file}", UriKind.Relative) };
        app.Resources.MergedDictionaries[0] = dict;
    }
}
