using Avalonia.Controls;
using Avalonia.Interactivity;

namespace AdministracionSenderistas.Views.Investigation;

public partial class InvitacionesInvestigationWindow : Window
{
    public InvitacionesInvestigationWindow()
    {
        InitializeComponent();
    }

    public void OnCloseWindowClick(object? sender, RoutedEventArgs e) => Close();
}
