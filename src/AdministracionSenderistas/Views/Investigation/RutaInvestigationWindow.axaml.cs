using Avalonia.Controls;
using Avalonia.Interactivity;
using AdministracionSenderistas.ViewModels.Investigation;

namespace AdministracionSenderistas.Views.Investigation;

public partial class RutaInvestigationWindow : Window
{
    public RutaInvestigationWindow()
    {
        InitializeComponent();

        AttachedToVisualTree += (_, _) => WireMap();
        DataContextChanged += (_, _) => WireMap();
    }

    private void WireMap()
    {
        var map = this.FindControl<RouteMapControl>("InvestigationRouteMap");
        if (map != null && DataContext is RutaInvestigationViewModel vm)
        {
            map.OnPuntoSelected = punto => vm.OnMapPointSelected(punto);
            vm.RequestCenterMapOnPunto = punto => map.CenterOnPunto(punto);
        }
    }

    public void OnZoomInClick(object? sender, RoutedEventArgs e) =>
        this.FindControl<RouteMapControl>("InvestigationRouteMap")?.ZoomIn();

    public void OnZoomOutClick(object? sender, RoutedEventArgs e) =>
        this.FindControl<RouteMapControl>("InvestigationRouteMap")?.ZoomOut();

    public void OnResetMapClick(object? sender, RoutedEventArgs e) =>
        this.FindControl<RouteMapControl>("InvestigationRouteMap")?.ResetView();

    public void OnSetOsmLayer(object? sender, RoutedEventArgs e) =>
        this.FindControl<RouteMapControl>("InvestigationRouteMap")?.SetLayer(MapLayerType.OpenStreetMap);

    public void OnSetCartoLayer(object? sender, RoutedEventArgs e) =>
        this.FindControl<RouteMapControl>("InvestigationRouteMap")?.SetLayer(MapLayerType.CartoVoyager);

    public void OnSetTopoLayer(object? sender, RoutedEventArgs e) =>
        this.FindControl<RouteMapControl>("InvestigationRouteMap")?.SetLayer(MapLayerType.OpenTopoMap);

    public void OnSetVectorLayer(object? sender, RoutedEventArgs e) =>
        this.FindControl<RouteMapControl>("InvestigationRouteMap")?.SetLayer(MapLayerType.VectorOscuro);

    public void OnCloseWindowClick(object? sender, RoutedEventArgs e) => Close();
}
