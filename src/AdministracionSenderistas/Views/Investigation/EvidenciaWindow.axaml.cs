using System.IO;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using AdministracionSenderistas.Models;

namespace AdministracionSenderistas.Views.Investigation;

public partial class EvidenciaWindow : Window
{
    public EvidenciaWindow()
    {
        InitializeComponent();
    }

    public void LoadReporte(ReporteFalta reporte)
    {
        Title = $"📷 Evidencia — {reporte.Folio}";
        var txtHeader = this.FindControl<TextBlock>("TxtHeader");
        var txtSub = this.FindControl<TextBlock>("TxtSubheader");
        var img = this.FindControl<Image>("ImgEvidencia");

        if (txtHeader != null)
            txtHeader.Text = $"📷 Evidencia del Reporte {reporte.Folio} ({reporte.EvidenciaSizeText})";

        if (txtSub != null)
            txtSub.Text = $"Pista Ruta: \"{reporte.RutaReferencia ?? "—"}\" | Pista Punto: \"{reporte.PuntoReferencia ?? "—"}\" | {reporte.DescripcionFalta ?? ""}";

        if (img != null && reporte.EvidenciaImagen != null && reporte.EvidenciaImagen.Length > 0)
        {
            using var ms = new MemoryStream(reporte.EvidenciaImagen);
            img.Source = new Bitmap(ms);
        }
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
