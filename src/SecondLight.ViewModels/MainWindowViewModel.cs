using CommunityToolkit.Mvvm.ComponentModel;

namespace SecondLight.ViewModels;

public sealed class MainWindowViewModel : ObservableObject
{
    public string Title { get; } = "Second Light";
}
