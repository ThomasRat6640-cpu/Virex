using Microsoft.UI.Xaml;

namespace Virex.Windows;

public partial class App : Application
{
    Window? window;
    public App() { InitializeComponent(); }
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        // `Virex.exe --essai-donnees <dossier>` : récupération des données (V-01) sur des données d'essai, puis sortie
        if (EssaiDonnees.Demande() is { } dossierEssai) { Environment.Exit(EssaiDonnees.Lancer(dossierEssai)); return; }
        window = new MainWindow();
        window.Activate();
    }
}
