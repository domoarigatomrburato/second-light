using SecondLight.ViewModels;

namespace SecondLight.App;

internal static class CompositionRoot
{
    public static MainWindow CreateMainWindow() => new() { DataContext = new MainWindowViewModel() };
}
