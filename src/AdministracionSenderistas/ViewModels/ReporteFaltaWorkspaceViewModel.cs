using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AdministracionSenderistas.Models;
using AdministracionSenderistas.Services;
using AdministracionSenderistas.ViewModels.Investigation;
using AdministracionSenderistas.Views.Investigation;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AdministracionSenderistas.ViewModels;

public class ReporteOptionItem
{
    public string Key { get; set; } = string.Empty;
    public string Display { get; set; } = string.Empty;
    public override string ToString() => Display;
}

public partial class ReporteFaltaWorkspaceViewModel : ViewModelBase
{
    private readonly IDataRepository _repository;
    private readonly IAuthService _authService;
    private readonly ICloudinaryService _cloudinaryService;
    private readonly ReporteInvestigationService _investigationService = new();
    private readonly Func<Senderista, Task<(int, int)>> _cleanupFutureActivities;
    private readonly Action<string> _notifyBanner;
    private readonly Func<Task> _onRefreshMainDashboard;

    // Datasets compartidos para investigación omnicanal
    private List<Ruta> _rutas = new();
    private List<Senderista> _senderistas = new();
    private List<Agrupacion> _agrupaciones = new();
    private List<InvitacionRuta> _invitaciones = new();
    private List<ParticipanteInvitacion> _participantes = new();
    private List<ReporteFalta> _reportes = new();
    private bool _investigationDataLoaded;

    // Ventanas independientes despegables (no modales)
    private RutaInvestigationWindow? _rutaWindow;
    private RutaInvestigationViewModel? _rutaVm;

    private InvitacionesInvestigationWindow? _invitacionesWindow;
    private InvitacionesInvestigationViewModel? _invitacionesVm;

    private SenderistasInvestigationWindow? _senderistasWindow;
    private SenderistasInvestigationViewModel? _senderistasVm;

    private EvidenciaWindow? _evidenciaWindow;

    [ObservableProperty]
    private ReporteFalta _formReporte = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEvidenciaBitmap))]
    private Bitmap? _evidenciaBitmap;

    public bool HasEvidenciaBitmap => EvidenciaBitmap != null;

    [ObservableProperty]
    private bool _isLoadingSuggestions;

    [ObservableProperty]
    private string _suggestionsSummary = "Pulsa 'Analizar Pistas' para localizar rutas y faros probables.";

    public ObservableCollection<RutaCandidateMatch> SuggestedCandidates { get; } = new();

    [ObservableProperty]
    private string _reincidenciaResumen = string.Empty;

    [ObservableProperty]
    private bool _hasReincidencia;

    public ObservableCollection<ReporteOptionItem> AvailableEstados { get; } = new()
    {
        new() { Key = "R", Display = "R - Recibido (Pendiente)" },
        new() { Key = "A", Display = "A - En Atención / Investigación" },
        new() { Key = "S", Display = "S - Solucionado / Aplicado" },
        new() { Key = "D", Display = "D - Descartado" }
    };

    public ObservableCollection<string> AvailablePrioridades { get; } = new()
    {
        "URGENTE",
        "ALTA",
        "NORMAL",
        "BAJA"
    };

    public ObservableCollection<string> QuickAcciones { get; } = new()
    {
        "ELIMINAR_PUNTO",
        "SUSTITUIR_FOTO_AVISO",
        "RUTA_OCULTADA",
        "ELIMINAR_RUTA",
        "BLOQUEAR_SENDERISTA",
        "DEGRADAR_ROL_SENDERISTA",
        "ELIMINAR_SENDERISTA",
        "AMONESTACION_REGISTRADA",
        "DESCARTADO_SIN_FALTA",
        "DESCARTADO_DATOS_INSUFICIENTES"
    };

    public ReporteOptionItem? SelectedEstadoOption
    {
        get => AvailableEstados.FirstOrDefault(e => string.Equals(e.Key, FormReporte?.Estado, StringComparison.OrdinalIgnoreCase))
               ?? AvailableEstados[0];
        set
        {
            if (value != null && FormReporte != null && !string.Equals(FormReporte.Estado, value.Key, StringComparison.OrdinalIgnoreCase))
            {
                FormReporte.Estado = value.Key;
                OnPropertyChanged();
            }
        }
    }

    public ReporteFaltaWorkspaceViewModel(
        IDataRepository repository,
        IAuthService authService,
        ICloudinaryService cloudinaryService,
        Func<Senderista, Task<(int, int)>> cleanupFutureActivities,
        Action<string> notifyBanner,
        Func<Task> onRefreshMainDashboard)
    {
        _repository = repository;
        _authService = authService;
        _cloudinaryService = cloudinaryService;
        _cleanupFutureActivities = cleanupFutureActivities;
        _notifyBanner = notifyBanner;
        _onRefreshMainDashboard = onRefreshMainDashboard;
    }

    public void LoadReporte(ReporteFalta? reporte, List<ReporteFalta> allReportes)
    {
        _reportes = allReportes;
        FormReporte = reporte != null ? reporte.Clone() : new ReporteFalta();
        UpdateEvidenciaBitmap();
        OnPropertyChanged(nameof(SelectedEstadoOption));
        UpdateReincidenciaInfo();

        // Actualizar contexto en ventanas independientes que ya estén abiertas
        _rutaVm?.UpdateReporteContext(FormReporte);
        _invitacionesVm?.UpdateReporteContext(FormReporte);
        _senderistasVm?.UpdateReporteContext(FormReporte);

        if (reporte != null)
        {
            _ = RefreshSuggestionsAsync();
        }
        else
        {
            SuggestedCandidates.Clear();
        }
    }

    private void UpdateEvidenciaBitmap()
    {
        if (FormReporte?.EvidenciaImagen != null && FormReporte.EvidenciaImagen.Length > 0)
        {
            try
            {
                using var ms = new MemoryStream(FormReporte.EvidenciaImagen);
                EvidenciaBitmap = new Bitmap(ms);
            }
            catch
            {
                EvidenciaBitmap = null;
            }
        }
        else
        {
            EvidenciaBitmap = null;
        }
        OnPropertyChanged(nameof(HasEvidenciaBitmap));
    }

    private void UpdateReincidenciaInfo()
    {
        if (string.IsNullOrWhiteSpace(FormReporte?.EmailInfractor))
        {
            HasReincidencia = false;
            ReincidenciaResumen = string.Empty;
            return;
        }

        int prevCount = ReporteInvestigationService.CountReincidencias(FormReporte.EmailInfractor, FormReporte.IdReporte, _reportes);
        HasReincidencia = prevCount > 0;
        ReincidenciaResumen = prevCount > 0
            ? $"⚠ Atención: {FormReporte.EmailInfractor} acumula {prevCount} reporte(s) previo(s) no descartado(s)."
            : $"ℹ Sin faltas previas registradas para {FormReporte.EmailInfractor}.";
    }

    private async Task EnsureInvestigationDataLoadedAsync(bool forceReload = false)
    {
        if (_investigationDataLoaded && !forceReload) return;

        _rutas = await _repository.GetRutasAsync(false);
        _senderistas = await _repository.GetSenderistasAsync(false);
        _agrupaciones = await _repository.GetAgrupacionesAsync(false);
        _invitaciones = await _repository.GetInvitacionesAsync(false);
        _participantes = await _repository.GetParticipantesAsync(false);
        _investigationDataLoaded = true;
    }

    [RelayCommand]
    public async Task RefreshSuggestionsAsync()
    {
        if (FormReporte == null || FormReporte.IdReporte <= 0) return;

        IsLoadingSuggestions = true;
        try
        {
            await EnsureInvestigationDataLoadedAsync();
            var matches = await Task.Run(() => _investigationService.SuggestCandidates(
                FormReporte, _rutas, _senderistas, _agrupaciones, _invitaciones, _participantes, 12));

            SuggestedCandidates.Clear();
            foreach (var m in matches)
            {
                SuggestedCandidates.Add(m);
            }

            SuggestionsSummary = matches.Count > 0
                ? $"Se encontraron {matches.Count} ruta(s) candidata(s) cruzando nombre, faros desencriptados, creador, salidas y participantes."
                : "No hubo coincidencias automáticas exactas; abre las ventanas independientes para explorar Rutas, Invitaciones o Senderistas.";
        }
        catch (Exception ex)
        {
            SuggestionsSummary = $"Error analizando pistas: {ex.Message}";
        }
        finally
        {
            IsLoadingSuggestions = false;
        }
    }

    // --- APERTURA DE VENTANAS INDEPENDIENTES DESPEGABLES ---

    [RelayCommand]
    public async Task OpenRutasWindowAsync(string? focusRutaId = null)
    {
        await EnsureInvestigationDataLoadedAsync();

        if (_rutaWindow != null && _rutaVm != null)
        {
            _rutaVm.UpdateReporteContext(FormReporte);
            if (!string.IsNullOrWhiteSpace(focusRutaId))
            {
                _rutaVm.FocusRutaById(focusRutaId);
            }
            _rutaWindow.Activate();
            return;
        }

        string? initialId = !string.IsNullOrWhiteSpace(focusRutaId) ? focusRutaId : FormReporte.IdRutaInvestigada;

        bool isOwner = _authService.CurrentSession?.IsSuperUser == true ||
                       string.Equals(_authService.CurrentSession?.Role, "O", StringComparison.OrdinalIgnoreCase);

        _rutaVm = new RutaInvestigationViewModel(
            FormReporte,
            _rutas,
            _senderistas,
            _agrupaciones,
            _repository,
            _cloudinaryService,
            _investigationService,
            HandleInvestigationEvent,
            email => _ = OpenSenderistasWindowAsync(email),
            OnDetachedDataMutatedAsync,
            initialRutaId: initialId,
            isOwnerRole: isOwner);

        _rutaWindow = new RutaInvestigationWindow { DataContext = _rutaVm };
        _rutaWindow.Closed += (_, _) =>
        {
            _rutaWindow = null;
            _rutaVm = null;
        };
        _rutaWindow.Show();
    }

    [RelayCommand]
    public async Task OpenInvitacionesWindowAsync()
    {
        await EnsureInvestigationDataLoadedAsync();

        if (_invitacionesWindow != null && _invitacionesVm != null)
        {
            _invitacionesVm.UpdateReporteContext(FormReporte);
            _invitacionesWindow.Activate();
            return;
        }

        _invitacionesVm = new InvitacionesInvestigationViewModel(
            FormReporte,
            _invitaciones,
            _participantes,
            _rutas,
            _senderistas,
            _agrupaciones,
            HandleInvestigationEvent,
            rutaId => _ = OpenRutasWindowAsync(rutaId),
            email => _ = OpenSenderistasWindowAsync(email));

        _invitacionesWindow = new InvitacionesInvestigationWindow { DataContext = _invitacionesVm };
        _invitacionesWindow.Closed += (_, _) =>
        {
            _invitacionesWindow = null;
            _invitacionesVm = null;
        };
        _invitacionesWindow.Show();
    }

    [RelayCommand]
    public async Task OpenSenderistasWindowAsync(string? initialQuery = null)
    {
        await EnsureInvestigationDataLoadedAsync();

        if (_senderistasWindow != null && _senderistasVm != null)
        {
            _senderistasVm.UpdateReporteContext(FormReporte);
            if (!string.IsNullOrWhiteSpace(initialQuery))
            {
                _senderistasVm.FocusByEmailOrQuery(initialQuery);
            }
            _senderistasWindow.Activate();
            return;
        }

        _senderistasVm = new SenderistasInvestigationViewModel(
            FormReporte,
            _senderistas,
            _rutas,
            _agrupaciones,
            _invitaciones,
            _participantes,
            _reportes,
            _repository,
            _authService,
            HandleInvestigationEvent,
            _cleanupFutureActivities,
            rutaId => _ = OpenRutasWindowAsync(rutaId),
            OnDetachedDataMutatedAsync,
            initialQuery: initialQuery ?? FormReporte.EmailInfractor);

        _senderistasWindow = new SenderistasInvestigationWindow { DataContext = _senderistasVm };
        _senderistasWindow.Closed += (_, _) =>
        {
            _senderistasWindow = null;
            _senderistasVm = null;
        };
        _senderistasWindow.Show();
    }

    [RelayCommand]
    public void OpenEvidenciaWindow()
    {
        if (!HasEvidenciaBitmap)
        {
            _notifyBanner("Este reporte no contiene imagen de evidencia.");
            return;
        }

        if (_evidenciaWindow != null)
        {
            _evidenciaWindow.LoadReporte(FormReporte);
            _evidenciaWindow.Activate();
            return;
        }

        _evidenciaWindow = new EvidenciaWindow();
        _evidenciaWindow.LoadReporte(FormReporte);
        _evidenciaWindow.Closed += (_, _) => _evidenciaWindow = null;
        _evidenciaWindow.Show();
    }

    // --- ACCIONES RÁPIDAS DESDE SUGERENCIAS ---

    [RelayCommand]
    public async Task OpenSuggestedCandidateAsync(RutaCandidateMatch? candidate)
    {
        if (candidate == null) return;
        await OpenRutasWindowAsync(candidate.Ruta.Id);
    }

    [RelayCommand]
    public void LinkSuggestedCandidate(RutaCandidateMatch? candidate)
    {
        if (candidate == null) return;

        string? validAg = _agrupaciones.FirstOrDefault(a =>
            string.Equals(a.IdAgrupacion, candidate.Ruta.Agrupacion, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(a.Nombre, candidate.Ruta.Agrupacion, StringComparison.OrdinalIgnoreCase))?.IdAgrupacion;

        string? validEmail = _senderistas.FirstOrDefault(s =>
            string.Equals(s.Email, candidate.CreadorEmail, StringComparison.OrdinalIgnoreCase))?.Email;

        HandleInvestigationEvent(new InvestigationEvent
        {
            Kind = candidate.PuntoSugeridoIndice.HasValue ? InvestigationEventKind.LinkPunto : InvestigationEventKind.LinkRuta,
            IdRuta = candidate.Ruta.Id,
            IdAgrupacion = validAg,
            EmailInfractor = validEmail,
            PuntoIndice = candidate.PuntoSugeridoIndice,
            NotaBitacora = $"Candidato vinculado desde sugerencias: Ruta '{candidate.Ruta.Nombre}' (ID: {candidate.Ruta.Id}), Creador: {candidate.CreadorResumen}."
        });
    }

    [RelayCommand]
    public void SelectQuickAccion(string? accion)
    {
        if (!string.IsNullOrWhiteSpace(accion))
        {
            FormReporte.AccionAplicada = accion;
        }
    }

    [RelayCommand]
    public void ClearLinkedRuta()
    {
        FormReporte.IdRutaInvestigada = null;
        FormReporte.PuntoIndiceInvestigado = null;
    }

    [RelayCommand]
    public void ClearLinkedInfractor()
    {
        FormReporte.EmailInfractor = null;
        UpdateReincidenciaInfo();
    }

    // --- RECEPCIÓN DE EVENTOS DESDE LAS VENTANAS INDEPENDIENTES ---

    private void HandleInvestigationEvent(InvestigationEvent evt)
    {
        if (FormReporte == null) return;

        if (evt.ClearRutaFk)
        {
            FormReporte.IdRutaInvestigada = null;
            FormReporte.PuntoIndiceInvestigado = null;
        }
        else if (!string.IsNullOrWhiteSpace(evt.IdRuta))
        {
            FormReporte.IdRutaInvestigada = evt.IdRuta;
        }

        if (!string.IsNullOrWhiteSpace(evt.IdAgrupacion))
        {
            FormReporte.IdAgrupacionInvestigada = evt.IdAgrupacion;
        }

        if (evt.PuntoIndice.HasValue && !evt.ClearRutaFk)
        {
            FormReporte.PuntoIndiceInvestigado = evt.PuntoIndice;
        }

        if (evt.ClearInfractorFk)
        {
            FormReporte.EmailInfractor = null;
        }
        else if (!string.IsNullOrWhiteSpace(evt.EmailInfractor))
        {
            FormReporte.EmailInfractor = evt.EmailInfractor;
        }

        if (!string.IsNullOrWhiteSpace(evt.AccionAplicada))
        {
            FormReporte.AccionAplicada = evt.AccionAplicada;
        }

        if (!string.IsNullOrWhiteSpace(evt.NotaBitacora))
        {
            string stamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            string line = $"[{stamp}] {evt.NotaBitacora}";
            FormReporte.NotasInvestigacion = string.IsNullOrWhiteSpace(FormReporte.NotasInvestigacion)
                ? line
                : $"{FormReporte.NotasInvestigacion.TrimEnd()}\n{line}";
        }

        // Pasar automáticamente de Recibido ('R') a En Atención ('A') al comenzar acciones
        if (string.Equals(FormReporte.Estado, "R", StringComparison.OrdinalIgnoreCase))
        {
            FormReporte.Estado = "A";
            OnPropertyChanged(nameof(SelectedEstadoOption));
        }

        if (string.IsNullOrWhiteSpace(FormReporte.FechaAtencion))
        {
            FormReporte.FechaAtencion = DateTimeOffset.UtcNow.ToString("o");
        }

        FormReporte.AtendidoPor = ResolveCurrentOperator();
        UpdateReincidenciaInfo();
        _notifyBanner($"Reporte {FormReporte.Folio} actualizado: {evt.NotaBitacora} (Recuerda pulsar 'Guardar' o 'Solucionar').");
    }

    private async Task OnDetachedDataMutatedAsync()
    {
        await EnsureInvestigationDataLoadedAsync(forceReload: true);
        await RefreshSuggestionsAsync();
        await _onRefreshMainDashboard();
    }

    // --- BOTONES DE GUARDADO Y CIERRE DEL REPORTE ---

    [RelayCommand]
    public async Task SaveInProgressAsync()
    {
        if (string.Equals(FormReporte.Estado, "R", StringComparison.OrdinalIgnoreCase))
        {
            FormReporte.Estado = "A";
            OnPropertyChanged(nameof(SelectedEstadoOption));
        }
        if (string.IsNullOrWhiteSpace(FormReporte.FechaAtencion))
        {
            FormReporte.FechaAtencion = DateTimeOffset.UtcNow.ToString("o");
        }
        FormReporte.AtendidoPor = ResolveCurrentOperator();

        await SaveCurrentReporteAsync();
    }

    [RelayCommand]
    public async Task ApplyAndResolveAsync()
    {
        if (string.IsNullOrWhiteSpace(FormReporte.NotasInvestigacion) && string.IsNullOrWhiteSpace(FormReporte.AccionAplicada))
        {
            _notifyBanner("Indica al menos la Acción Aplicada o Notas de Investigación antes de marcar como Solucionado.");
            return;
        }

        string nowIso = DateTimeOffset.UtcNow.ToString("o");
        FormReporte.Estado = "S";
        if (string.IsNullOrWhiteSpace(FormReporte.FechaAtencion)) FormReporte.FechaAtencion = nowIso;
        FormReporte.FechaSolucion = nowIso;
        FormReporte.AtendidoPor = ResolveCurrentOperator();
        OnPropertyChanged(nameof(SelectedEstadoOption));

        await SaveCurrentReporteAsync();
    }

    [RelayCommand]
    public async Task DiscardReporteAsync()
    {
        string nowIso = DateTimeOffset.UtcNow.ToString("o");
        FormReporte.Estado = "D";
        if (string.IsNullOrWhiteSpace(FormReporte.AccionAplicada))
        {
            FormReporte.AccionAplicada = "DESCARTADO_SIN_FALTA";
        }
        if (string.IsNullOrWhiteSpace(FormReporte.NotasInvestigacion))
        {
            FormReporte.NotasInvestigacion = $"[{DateTime.Now:yyyy-MM-dd HH:mm}] Reporte descartado tras revisión administrativa.";
        }
        if (string.IsNullOrWhiteSpace(FormReporte.FechaAtencion)) FormReporte.FechaAtencion = nowIso;
        FormReporte.FechaSolucion = nowIso;
        FormReporte.AtendidoPor = ResolveCurrentOperator();
        OnPropertyChanged(nameof(SelectedEstadoOption));

        await SaveCurrentReporteAsync();
    }

    public async Task<bool> SaveCurrentReporteAsync()
    {
        if (FormReporte == null || FormReporte.IdReporte <= 0)
        {
            _notifyBanner("No hay un reporte válido seleccionado para guardar.");
            return false;
        }

        await EnsureInvestigationDataLoadedAsync();

        // Validar integridad referencial antes de mandar PATCH a PostgREST
        if (!string.IsNullOrWhiteSpace(FormReporte.IdRutaInvestigada) &&
            !_rutas.Any(r => string.Equals(r.Id, FormReporte.IdRutaInvestigada.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            _notifyBanner($"La ruta '{FormReporte.IdRutaInvestigada}' no existe (o fue eliminada). Límpiala del campo ID Ruta Investigada; la referencia queda en Notas.");
            return false;
        }

        if (!string.IsNullOrWhiteSpace(FormReporte.IdAgrupacionInvestigada) &&
            !_agrupaciones.Any(a => string.Equals(a.IdAgrupacion, FormReporte.IdAgrupacionInvestigada.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            _notifyBanner($"La agrupación '{FormReporte.IdAgrupacionInvestigada}' no existe en el catálogo de Agrupaciones.");
            return false;
        }

        if (!string.IsNullOrWhiteSpace(FormReporte.EmailInfractor) &&
            !_senderistas.Any(s => string.Equals(s.Email, FormReporte.EmailInfractor.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            _notifyBanner($"El senderista '{FormReporte.EmailInfractor}' no existe (o fue expulsado). Límpialo del campo Email Infractor; su registro queda en Notas.");
            return false;
        }

        FormReporte.AtendidoPor ??= ResolveCurrentOperator();
        bool ok = await _repository.SaveReporteFaltaAsync(FormReporte);
        await _onRefreshMainDashboard();
        return ok;
    }

    public void CloseAllDetachedWindows()
    {
        _rutaWindow?.Close();
        _invitacionesWindow?.Close();
        _senderistasWindow?.Close();
        _evidenciaWindow?.Close();
    }

    private string ResolveCurrentOperator()
    {
        var session = _authService.CurrentSession;
        if (!string.IsNullOrWhiteSpace(session?.Email)) return session.Email;
        if (!string.IsNullOrWhiteSpace(session?.Username)) return session.Username;
        return "Administrador";
    }
}
