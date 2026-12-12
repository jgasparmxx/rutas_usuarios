using Avalonia.Controls;
using Avalonia.Interactivity;

namespace AdministracionSenderistas.Views.Investigation;

public partial class SenderistasInvestigationWindow : Window
{
    public SenderistasInvestigationWindow()
    {
        InitializeComponent();
    }

    public void OnCloseWindowClick(object? sender, RoutedEventArgs e) => Close();
}
