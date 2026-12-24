using Avalonia.Controls;

namespace AdministracionSenderistas.Views;

public partial class LoginView : UserControl
{
    public LoginView()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) => IdentifierTextBox?.Focus();
    }
}
