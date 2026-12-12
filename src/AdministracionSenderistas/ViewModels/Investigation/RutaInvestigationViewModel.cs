using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AdministracionSenderistas.Models;
using AdministracionSenderistas.Services;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AdministracionSenderistas.ViewModels.Investigation;

public class RutaInvestigationListItem
{
    public Ruta Ruta { get; set; } = new();
    public string CreadorNombre { get; set; } = string.Empty;
    public string CreadorEmail { get; set; } = string.Empty;
    public string CreadorTelefono { get; set; } = string.Empty;
    public string AgrupacionTexto { get; set; } = string.Empty;
    public int PuntosCount { get; set; }

    public string CreadorDisplay => !string.IsNullOrWhiteSpace(CreadorNombre)
        ? $"{CreadorNombre} • {CreadorEmail}"
        : (!string.IsNullOrWhiteSpace(CreadorEmail) ? CreadorEmail : "Sin creador");

    public string PublicoBadge => Ruta.Publico ? "🌐 Pública" : "🔒 Privada";
}

public partial class RutaInvestigationViewModel : ViewModelBase
{
    private readonly IDataRepository _repository;
    private readonly ICloudinaryService _cloudinaryService;
    private readonly ReporteInvestigationService _investigationService;
    private readonly Action<InvestigationEvent> _onInvestigationEvent;
    private readonly Action<string?>? _onOpenSenderistaWindow;
    private readonly Func<Task>? _onDataMutated;
    public bool IsOwnerRole { get; }

    private List<Ruta> _allRutas;
    private List<Senderista> _allSenderistas;
    private List<Agrupacion> _allAgrupaciones;

    [ObservableProperty]
    private ReporteFalta _reporteContext;

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    public ObservableCollection<RutaInvestigationListItem> FilteredRutas { get; } = new();

    [ObservableProperty]
    private RutaInvestigationListItem? _selectedItem;

    [ObservableProperty]
    private DetallesRuta _currentRouteDetails = new();

    public ObservableCollection<PuntoRutaItem> CurrentPuntoItems { get; } = new();

    [ObservableProperty]
    private int _detailTabIndex; // 0: Faros, 1: Mapa

    [ObservableProperty]
    private string _statusMessage = "Busque por nombre, ID, creador, agrupación o descripción de algún faro.";

    [ObservableProperty]
    private bool _isBusy;

    // Visor de foto ampliada
    [ObservableProperty]
    private bool _isPhotoViewerOpen;

    [ObservableProperty]
    private PuntoRutaItem? _currentViewingPhotoPoint;

    // Modal de moderación de punto / foto (eliminar punto o sustituir foto con aviso amarillo)
    [ObservableProperty]
    private bool _isPointActionDialogVisible;

    [ObservableProperty]
    private PuntoRutaItem? _targetPointItem;

    [ObservableProperty]
    private bool _isMotiveInputVisible;

    [ObservableProperty]
    private string _removalMotiveText = string.Empty;

    [ObservableProperty]
    private string _pointActionDialogTitle = string.Empty;

    [ObservableProperty]
    private string _pointActionDialogSubtitle = string.Empty;

    // Modal de confirmación para eliminar ruta completa
    [ObservableProperty]
    private bool _isConfirmDeleteRouteVisible;

    public Action<PuntoRuta>? RequestCenterMapOnPunto { get; set; }

    public bool HasSelectedRuta => SelectedItem != null;
    public string TogglePublicoButtonText => SelectedItem?.Ruta.Publico == true ? "🔒 Ocultar Ruta (Privada)" : "🌐 Hacer Pública";

    public string ReporteHeaderSummary =>
        $"Caso {ReporteContext.Folio} | Pista Ruta: \"{ReporteContext.RutaReferencia ?? "—"}\" | Pista Punto: \"{ReporteContext.PuntoReferencia ?? "—"}\"";

    public RutaInvestigationViewModel(
        ReporteFalta reporteContext,
        List<Ruta> allRutas,
        List<Senderista> allSenderistas,
        List<Agrupacion> allAgrupaciones,
        IDataRepository repository,
        ICloudinaryService cloudinaryService,
        ReporteInvestigationService investigationService,
        Action<InvestigationEvent> onInvestigationEvent,
        Action<string?>? onOpenSenderistaWindow = null,
        Func<Task>? onDataMutated = null,
        string? initialRutaId = null,
        string? initialSearch = null,
        bool isOwnerRole = false)
    {
        _reporteContext = reporteContext;
        _allRutas = allRutas;
        _allSenderistas = allSenderistas;
        _allAgrupaciones = allAgrupaciones;
        _repository = repository;
        _cloudinaryService = cloudinaryService;
        _investigationService = investigationService;
        _onInvestigationEvent = onInvestigationEvent;
        _onOpenSenderistaWindow = onOpenSenderistaWindow;
        _onDataMutated = onDataMutated;
        IsOwnerRole = isOwnerRole;

        if (!string.IsNullOrWhiteSpace(initialSearch))
        {
            _searchQuery = initialSearch;
        }

        ApplyFilter();

        if (!string.IsNullOrWhiteSpace(initialRutaId))
        {
            FocusRutaById(initialRutaId);
        }
        else if (FilteredRutas.Count > 0)
        {
            SelectedItem = FilteredRutas[0];
        }
    }

    public void UpdateReporteContext(ReporteFalta reporte)
    {
        ReporteContext = reporte;
        OnPropertyChanged(nameof(ReporteHeaderSummary));
    }

    public void FocusRutaById(string? rutaId)
    {
        if (string.IsNullOrWhiteSpace(rutaId)) return;
        var match = FilteredRutas.FirstOrDefault(x => string.Equals(x.Ruta.Id, rutaId, StringComparison.OrdinalIgnoreCase));
        if (match == null && !string.IsNullOrWhiteSpace(SearchQuery))
        {
            SearchQuery = string.Empty;
            match = FilteredRutas.FirstOrDefault(x => string.Equals(x.Ruta.Id, rutaId, StringComparison.OrdinalIgnoreCase));
        }
        if (match != null)
        {
            SelectedItem = match;
        }
    }

    partial void OnSearchQueryChanged(string value)
    {
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        string? previousId = SelectedItem?.Ruta.Id;
        FilteredRutas.Clear();

        foreach (var r in _allRutas)
        {
            if (!_investigationService.MatchesRutaDeepQuery(r, SearchQuery, _allSenderistas, _allAgrupaciones))
                continue;

            var creador = _investigationService.FindCreador(r, _allSenderistas);
            var details = _investigationService.GetRouteDetailsCached(r);
            FilteredRutas.Add(new RutaInvestigationListItem
            {
                Ruta = r,
                CreadorNombre = creador?.Nombre ?? string.Empty,
                CreadorEmail = r.EmailCreador ?? creador?.Email ?? string.Empty,
                CreadorTelefono = r.TelefonoCreador ?? creador?.Telefono ?? string.Empty,
                AgrupacionTexto = _investigationService.ResolveAgrupacionNombre(r.Agrupacion, _allAgrupaciones),
                PuntosCount = details.Puntos.Count
            });
        }

        if (!string.IsNullOrWhiteSpace(previousId))
        {
            SelectedItem = FilteredRutas.FirstOrDefault(x => string.Equals(x.Ruta.Id, previousId, StringComparison.OrdinalIgnoreCase));
        }
    }

    partial void OnSelectedItemChanged(RutaInvestigationListItem? value)
    {
        OnPropertyChanged(nameof(HasSelectedRuta));
        OnPropertyChanged(nameof(TogglePublicoButtonText));
        LoadSelectedRouteDetails(value?.Ruta);
    }

    private void LoadSelectedRouteDetails(Ruta? ruta)
    {
        CurrentPuntoItems.Clear();
        if (ruta == null)
        {
            CurrentRouteDetails = new DetallesRuta();
            return;
        }

        var details = _investigationService.GetRouteDetailsCached(ruta);
        CurrentRouteDetails = details;

        for (int i = 0; i < details.Puntos.Count; i++)
        {
            CurrentPuntoItems.Add(new PuntoRutaItem(
                details.Puntos[i],
                i + 1,
                OpenPhotoViewer,
                RequestPointAction,
                FocusMapOnPunto,
                RequestDeletePunto,
                canEditAsOwner: IsOwnerRole,
                onSavePuntoToCloud: SavePuntoChangesToCloudAsync));
        }
    }

    public async Task SavePuntoChangesToCloudAsync(PuntoRutaItem? item)
    {
        if (item == null || SelectedItem == null || CurrentRouteDetails == null) return;
        if (!IsOwnerRole)
        {
            StatusMessage = "Solo usuarios con rol Owner ('O') pueden modificar descripciones o girar fotografías.";
            return;
        }

        IsBusy = true;
        try
        {
            var r = SelectedItem.Ruta;
            bool hadRotation = item.HasPendingPhotoRotation;
            bool hadDesc = item.HasPendingDescriptionChange;

            if (hadRotation && item.WorkingPhotoBytes != null)
            {
                StatusMessage = $"Subiendo foto girada del Faro #{item.Indice} a Cloudinary...";
                byte[] rotatedBytes = item.WorkingPhotoBytes;
                string cleanRouteId = (r.Id ?? "RUTA").Trim();
                int pointId = item.Punto.Id > 0 ? item.Punto.Id : item.Indice;
                long ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                string publicId = $"{cleanRouteId}_{pointId}_rot_{ts}";

                string? cloudUrl = await _cloudinaryService.UploadImageAsync(rotatedBytes, publicId, "rutas_senderismo");
                if (string.IsNullOrWhiteSpace(cloudUrl))
                {
                    StatusMessage = "Error: No se pudo subir la foto girada a Cloudinary. Verifica tu conexión.";
                    return;
                }

                item.MarkCloudSynced(cloudUrl, item.FotoBitmap, rotatedBytes);
            }
            else
            {
                item.MarkCloudSynced();
            }

            string json = CryptoService.SerializeRouteDetails(CurrentRouteDetails, r);
            r.DatosEncriptados = CryptoService.EncryptString(json);
            _investigationService.InvalidateRouteCache(r.Id);

            await _repository.SaveRutaAsync(r);
            if (_onDataMutated != null) await _onDataMutated();

            StatusMessage = (hadRotation, hadDesc) switch
            {
                (true, true) => $"Faro #{item.Indice}: foto girada y descripción actualizadas en la nube.",
                (true, false) => $"Faro #{item.Indice}: foto girada actualizada en Cloudinary y BD.",
                _ => $"Faro #{item.Indice}: descripción actualizada en la nube."
            };
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error al actualizar faro en la nube: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public void ClearSearch()
    {
        SearchQuery = string.Empty;
    }

    [RelayCommand]
    public void LinkSelectedRutaToReport()
    {
        if (SelectedItem == null) return;
        var r = SelectedItem.Ruta;
        string? agId = ResolveValidAgrupacionId(r.Agrupacion);
        string? creatorEmail = ResolveValidSenderistaEmail(SelectedItem.CreadorEmail);

        _onInvestigationEvent(new InvestigationEvent
        {
            Kind = InvestigationEventKind.LinkRuta,
            IdRuta = r.Id,
            IdAgrupacion = agId,
            EmailInfractor = creatorEmail,
            NotaBitacora = $"Ruta vinculada: '{r.Nombre}' (ID: {r.Id}), Creador: {SelectedItem.CreadorDisplay}."
        });
        StatusMessage = $"Ruta '{r.Nombre}' ({r.Id}) vinculada al reporte {ReporteContext.Folio}.";
    }

    [RelayCommand]
    public void LinkPuntoToReport(PuntoRutaItem? item)
    {
        if (SelectedItem == null || item == null) return;
        var r = SelectedItem.Ruta;
        string? agId = ResolveValidAgrupacionId(r.Agrupacion);
        string? creatorEmail = ResolveValidSenderistaEmail(SelectedItem.CreadorEmail);

        _onInvestigationEvent(new InvestigationEvent
        {
            Kind = InvestigationEventKind.LinkPunto,
            IdRuta = r.Id,
            IdAgrupacion = agId,
            EmailInfractor = creatorEmail,
            PuntoIndice = item.Indice,
            NotaBitacora = $"Faro #{item.Indice} vinculado en ruta '{r.Nombre}' (ID: {r.Id}): \"{item.Descripcion}\" ({item.CoordenadasTexto})."
        });
        StatusMessage = $"Faro #{item.Indice} de '{r.Nombre}' vinculado al reporte {ReporteContext.Folio}.";
    }

    [RelayCommand]
    public void OpenCreatorInSenderistas()
    {
        if (SelectedItem == null) return;
        _onOpenSenderistaWindow?.Invoke(SelectedItem.CreadorEmail);
    }

    [RelayCommand]
    public async Task ToggleRutaPublicoAsync()
    {
        if (SelectedItem == null) return;
        IsBusy = true;
        try
        {
            var r = SelectedItem.Ruta;
            r.Publico = !r.Publico;
            await _repository.SaveRutaAsync(r);
            OnPropertyChanged(nameof(TogglePublicoButtonText));

            string actionLabel = r.Publico ? "RUTA_PUBLICADA" : "RUTA_OCULTADA";
            string desc = r.Publico
                ? $"Ruta '{r.Nombre}' (ID: {r.Id}) restaurada a pública."
                : $"Ruta '{r.Nombre}' (ID: {r.Id}) marcada como PRIVADA (oculta al público).";

            _onInvestigationEvent(new InvestigationEvent
            {
                Kind = InvestigationEventKind.HideRuta,
                IdRuta = r.Id,
                IdAgrupacion = ResolveValidAgrupacionId(r.Agrupacion),
                EmailInfractor = ResolveValidSenderistaEmail(SelectedItem.CreadorEmail),
                AccionAplicada = actionLabel,
                NotaBitacora = desc,
                DataMutated = true
            });

            if (_onDataMutated != null) await _onDataMutated();
            StatusMessage = desc;
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error al actualizar visibilidad de ruta: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public void RequestDeleteRoute()
    {
        if (SelectedItem == null) return;
        IsConfirmDeleteRouteVisible = true;
    }

    [RelayCommand]
    public void CancelDeleteRoute()
    {
        IsConfirmDeleteRouteVisible = false;
    }

    [RelayCommand]
    public async Task ConfirmDeleteRouteAsync()
    {
        if (SelectedItem == null)
        {
            IsConfirmDeleteRouteVisible = false;
            return;
        }

        IsBusy = true;
        IsConfirmDeleteRouteVisible = false;
        try
        {
            var item = SelectedItem;
            var r = item.Ruta;
            string deletedId = r.Id;
            string deletedName = r.Nombre;
            string creator = item.CreadorDisplay;
            string? agId = ResolveValidAgrupacionId(r.Agrupacion);
            string? creatorEmail = ResolveValidSenderistaEmail(item.CreadorEmail);

            await _repository.DeleteRutaAsync(deletedId);
            _investigationService.InvalidateRouteCache(deletedId);
            _allRutas.RemoveAll(x => string.Equals(x.Id, deletedId, StringComparison.OrdinalIgnoreCase));
            FilteredRutas.Remove(item);
            SelectedItem = FilteredRutas.FirstOrDefault();

            _onInvestigationEvent(new InvestigationEvent
            {
                Kind = InvestigationEventKind.DeleteRuta,
                IdRuta = null,
                IdAgrupacion = agId,
                EmailInfractor = creatorEmail,
                AccionAplicada = "ELIMINAR_RUTA",
                ClearRutaFk = true,
                NotaBitacora = $"RUTA ELIMINADA definitivamente: '{deletedName}' (ID: {deletedId}, Creador: {creator}).",
                DataMutated = true
            });

            if (_onDataMutated != null) await _onDataMutated();
            StatusMessage = $"Ruta '{deletedName}' ({deletedId}) eliminada definitivamente y registrada en el reporte.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error al eliminar ruta: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    // --- Acciones sobre Faros y Fotos ---

    [RelayCommand]
    public void FocusMapOnPunto(PuntoRutaItem? item)
    {
        if (item == null) return;
        DetailTabIndex = 1;
        RequestCenterMapOnPunto?.Invoke(item.Punto);
    }

    [RelayCommand]
    public void OpenPhotoViewer(PuntoRutaItem? item)
    {
        if (item != null && item.TieneFoto)
        {
            CurrentViewingPhotoPoint = item;
            IsPhotoViewerOpen = true;
        }
    }

    [RelayCommand]
    public void ClosePhotoViewer()
    {
        IsPhotoViewerOpen = false;
        CurrentViewingPhotoPoint = null;
    }

    public void OnMapPointSelected(PuntoRuta punto)
    {
        var item = CurrentPuntoItems.FirstOrDefault(p => p.Punto == punto ||
            (Math.Abs(p.Latitud - punto.Latitud) < 0.00001 && Math.Abs(p.Longitud - punto.Longitud) < 0.00001));
        if (item != null && item.TieneFoto)
        {
            OpenPhotoViewer(item);
        }
    }

    [RelayCommand]
    public void RequestPointAction(PuntoRutaItem? item)
    {
        if (item == null) return;
        TargetPointItem = item;
        IsMotiveInputVisible = false;
        RemovalMotiveText = $"Se quitó fotografía por reporte {ReporteContext.Folio}: {ReporteContext.TipoFalta ?? "Incumplimiento de reglas"}";
        PointActionDialogTitle = $"Moderar Faro #{item.Indice}";
        PointActionDialogSubtitle = $"{item.Descripcion} ({item.CoordenadasTexto})";
        IsPointActionDialogVisible = true;
    }

    [RelayCommand]
    public void RequestDeletePunto(PuntoRutaItem? item)
    {
        RequestPointAction(item);
    }

    [RelayCommand]
    public void OpenMotiveInput()
    {
        IsMotiveInputVisible = true;
        if (string.IsNullOrWhiteSpace(RemovalMotiveText))
        {
            RemovalMotiveText = "Se quitó por reporte de falta en reglas de senderismo";
        }
    }

    [RelayCommand]
    public void BackToPointActionOptions()
    {
        IsMotiveInputVisible = false;
    }

    [RelayCommand]
    public void SelectSuggestedMotive(string? motivo)
    {
        if (!string.IsNullOrWhiteSpace(motivo))
        {
            RemovalMotiveText = motivo;
        }
    }

    [RelayCommand]
    public void ClosePointActionDialog()
    {
        IsPointActionDialogVisible = false;
        IsMotiveInputVisible = false;
        TargetPointItem = null;
    }

    [RelayCommand]
    public async Task ConfirmDeletePointKeepTrazaAsync()
    {
        var item = TargetPointItem;
        if (item == null || SelectedItem == null || CurrentRouteDetails == null)
        {
            IsPointActionDialogVisible = false;
            return;
        }

        IsBusy = true;
        try
        {
            var r = SelectedItem.Ruta;
            int oldIndex = item.Indice;
            string oldDesc = item.Descripcion;

            CurrentRouteDetails.Puntos.Remove(item.Punto);
            CurrentRouteDetails.Puntos = new List<PuntoRuta>(CurrentRouteDetails.Puntos);

            string json = CryptoService.SerializeRouteDetails(CurrentRouteDetails, r);
            r.DatosEncriptados = CryptoService.EncryptString(json);
            _investigationService.InvalidateRouteCache(r.Id);

            await _repository.SaveRutaAsync(r);

            if (IsPhotoViewerOpen && CurrentViewingPhotoPoint == item)
            {
                ClosePhotoViewer();
            }

            IsPointActionDialogVisible = false;
            LoadSelectedRouteDetails(r);

            _onInvestigationEvent(new InvestigationEvent
            {
                Kind = InvestigationEventKind.DeletePunto,
                IdRuta = r.Id,
                IdAgrupacion = ResolveValidAgrupacionId(r.Agrupacion),
                EmailInfractor = ResolveValidSenderistaEmail(SelectedItem.CreadorEmail),
                PuntoIndice = oldIndex,
                AccionAplicada = "ELIMINAR_PUNTO",
                NotaBitacora = $"Faro #{oldIndex} ('{oldDesc}') ELIMINADO en ruta '{r.Nombre}' ({r.Id}); traza GPS conservada.",
                DataMutated = true
            });

            if (_onDataMutated != null) await _onDataMutated();
            StatusMessage = $"Faro #{oldIndex} eliminado (traza GPS conservada) y registrado en el reporte.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error al eliminar faro: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public async Task ConfirmReplacePhotoWithMotiveAsync()
    {
        var item = TargetPointItem;
        if (item == null || SelectedItem == null || CurrentRouteDetails == null)
        {
            IsPointActionDialogVisible = false;
            return;
        }

        IsBusy = true;
        try
        {
            var r = SelectedItem.Ruta;
            string motivo = string.IsNullOrWhiteSpace(RemovalMotiveText)
                ? "Se quitó fotografía por moderación"
                : RemovalMotiveText.Trim();

            string puntoInfo = $"Faro #{item.Indice} ({item.CoordenadasTexto})";
            byte[] jpgBytes = ImageGeneratorService.GenerateMotiveJpgBytes(motivo, puntoInfo);

            StatusMessage = "Subiendo imagen de aviso ('Se quitó') a Cloudinary...";

            string cleanRouteId = (r.Id ?? "RUTA").Trim();
            int pointId = item.Punto.Id > 0 ? item.Punto.Id : item.Indice;
            long ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            string publicId = $"{cleanRouteId}_{pointId}_motivo_{ts}";

            string? cloudUrl = await _cloudinaryService.UploadImageAsync(jpgBytes, publicId, "rutas_senderismo");
            if (string.IsNullOrWhiteSpace(cloudUrl))
            {
                StatusMessage = "Error: No se pudo subir el aviso JPG a Cloudinary. Verifica tu conexión a internet.";
                return;
            }

            item.Punto.FotoPath = cloudUrl;
            using (var ms = new MemoryStream(jpgBytes))
            {
                item.FotoBitmap = new Bitmap(ms);
            }
            item.NotifyFotoChanged();

            if (CurrentViewingPhotoPoint == item)
            {
                CurrentViewingPhotoPoint.FotoBitmap = item.FotoBitmap;
            }

            string json = CryptoService.SerializeRouteDetails(CurrentRouteDetails, r);
            r.DatosEncriptados = CryptoService.EncryptString(json);
            _investigationService.InvalidateRouteCache(r.Id);

            await _repository.SaveRutaAsync(r);

            IsPointActionDialogVisible = false;
            IsMotiveInputVisible = false;

            _onInvestigationEvent(new InvestigationEvent
            {
                Kind = InvestigationEventKind.ReplacePhoto,
                IdRuta = r.Id,
                IdAgrupacion = ResolveValidAgrupacionId(r.Agrupacion),
                EmailInfractor = ResolveValidSenderistaEmail(SelectedItem.CreadorEmail),
                PuntoIndice = item.Indice,
                AccionAplicada = "SUSTITUIR_FOTO_AVISO",
                NotaBitacora = $"Foto del Faro #{item.Indice} en ruta '{r.Nombre}' ({r.Id}) sustituida por aviso: \"{motivo}\".",
                DataMutated = true
            });

            if (_onDataMutated != null) await _onDataMutated();
            StatusMessage = $"Fotografía del Faro #{item.Indice} sustituida por aviso en Cloudinary y registrada en el reporte.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error al sustituir foto: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private string? ResolveValidAgrupacionId(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var ag = _allAgrupaciones.FirstOrDefault(a =>
            string.Equals(a.IdAgrupacion, raw, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(a.Nombre, raw, StringComparison.OrdinalIgnoreCase));
        return ag?.IdAgrupacion;
    }

    private string? ResolveValidSenderistaEmail(string? rawEmail)
    {
        if (string.IsNullOrWhiteSpace(rawEmail)) return null;
        var s = _allSenderistas.FirstOrDefault(x =>
            string.Equals(x.Email, rawEmail, StringComparison.OrdinalIgnoreCase));
        return s?.Email;
    }
}
