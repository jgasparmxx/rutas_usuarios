using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using AdministracionSenderistas.Models;
using AdministracionSenderistas.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AdministracionSenderistas.ViewModels.Investigation;

public class SenderistaInvestigationItem
{
    public Senderista Senderista { get; set; } = new();
    public int RutasCreadasCount { get; set; }
    public int ParticipacionesCount { get; set; }
    public int ReincidenciasCount { get; set; }

    public string EstadoBadge => Senderista.Bloqueado ? "🚫 Bloqueado" : "✅ Activo";
    public string ActividadResumen => $"🗺 {RutasCreadasCount} rutas • 🎒 {ParticipacionesCount} salidas";
    public string ReincidenciaBadge => ReincidenciasCount > 0 ? $"⚠ {ReincidenciasCount} falta(s) prev." : "Sin faltas prev.";
}

public class SenderistaParticipacionSummary
{
    public string IdInvitacion { get; set; } = string.Empty;
    public string TituloInvitacion { get; set; } = string.Empty;
    public string FechaSalida { get; set; } = string.Empty;
    public string? IdRuta { get; set; }
    public string RutaNombre { get; set; } = string.Empty;
    public string Estado { get; set; } = string.Empty;
}

public partial class SenderistasInvestigationViewModel : ViewModelBase
{
    private readonly IDataRepository _repository;
    private readonly IAuthService _authService;
    private readonly List<Senderista> _allSenderistas;
    private readonly List<Ruta> _allRutas;
    private readonly List<Agrupacion> _allAgrupaciones;
    private readonly List<InvitacionRuta> _allInvitaciones;
    private readonly List<ParticipanteInvitacion> _allParticipantes;
    private readonly List<ReporteFalta> _allReportes;
    private readonly Action<InvestigationEvent> _onInvestigationEvent;
    private readonly Action<string?>? _onOpenRutaWindow;
    private readonly Func<Senderista, Task<(int DeletedParticipaciones, int DeletedInvitaciones)>> _cleanupFutureActivities;
    private readonly Func<Task>? _onDataMutated;

    [ObservableProperty]
    private ReporteFalta _reporteContext;

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    private string _filterMode = "Todos"; // Todos, Participantes, Creadores, Bloqueados

    public ObservableCollection<SenderistaInvestigationItem> FilteredSenderistas { get; } = new();

    [ObservableProperty]
    private SenderistaInvestigationItem? _selectedItem;

    public ObservableCollection<Ruta> SelectedRutasCreadas { get; } = new();
    public ObservableCollection<SenderistaParticipacionSummary> SelectedParticipaciones { get; } = new();

    [ObservableProperty]
    private string _statusMessage = "Busque senderistas o participantes para señalar al infractor o aplicar sanciones.";

    [ObservableProperty]
    private bool _isBusy;

    // Modal de confirmación para acciones disciplinarias
    [ObservableProperty]
    private bool _isConfirmActionVisible;

    [ObservableProperty]
    private string _confirmTitle = string.Empty;

    [ObservableProperty]
    private string _confirmMessage = string.Empty;

    [ObservableProperty]
    private string _confirmButtonText = "Confirmar";

    private Func<Task>? _pendingAction;

    public bool HasSelectedSenderista => SelectedItem != null;
    public bool IsCurrentUserMaster => _authService.CurrentSession?.IsMasterUser == true;
    public string CurrentUserEmail => _authService.CurrentSession?.Email ?? string.Empty;

    public bool CanSanctionSelected
    {
        get
        {
            if (SelectedItem == null) return false;
            var s = SelectedItem.Senderista;
            if (!IsCurrentUserMaster && string.Equals(s.Rol, "O", StringComparison.OrdinalIgnoreCase))
                return false;
            if (!string.IsNullOrWhiteSpace(CurrentUserEmail) &&
                string.Equals(s.Email, CurrentUserEmail, StringComparison.OrdinalIgnoreCase))
                return false;
            return true;
        }
    }

    public bool CanDegradeSelected =>
        CanSanctionSelected && SelectedItem != null &&
        (string.Equals(SelectedItem.Senderista.Rol, "A", StringComparison.OrdinalIgnoreCase) ||
         string.Equals(SelectedItem.Senderista.Rol, "G", StringComparison.OrdinalIgnoreCase));

    public string BlockButtonText => SelectedItem?.Senderista.Bloqueado == true ? "✅ Desbloquear Senderista" : "🚫 Bloquear Senderista";

    public string ReporteHeaderSummary =>
        $"Caso {ReporteContext.Folio} | Pista: \"{ReporteContext.RutaReferencia ?? "—"}\" | Infractor actual: {ReporteContext.EmailInfractor ?? "Sin asignar"}";

    public SenderistasInvestigationViewModel(
        ReporteFalta reporteContext,
        List<Senderista> allSenderistas,
        List<Ruta> allRutas,
        List<Agrupacion> allAgrupaciones,
        List<InvitacionRuta> allInvitaciones,
        List<ParticipanteInvitacion> allParticipantes,
        List<ReporteFalta> allReportes,
        IDataRepository repository,
        IAuthService authService,
        Action<InvestigationEvent> onInvestigationEvent,
        Func<Senderista, Task<(int, int)>> cleanupFutureActivities,
        Action<string?>? onOpenRutaWindow = null,
        Func<Task>? onDataMutated = null,
        string? initialQuery = null)
    {
        _reporteContext = reporteContext;
        _allSenderistas = allSenderistas;
        _allRutas = allRutas;
        _allAgrupaciones = allAgrupaciones;
        _allInvitaciones = allInvitaciones;
        _allParticipantes = allParticipantes;
        _allReportes = allReportes;
        _repository = repository;
        _authService = authService;
        _onInvestigationEvent = onInvestigationEvent;
        _cleanupFutureActivities = cleanupFutureActivities;
        _onOpenRutaWindow = onOpenRutaWindow;
        _onDataMutated = onDataMutated;

        if (!string.IsNullOrWhiteSpace(initialQuery))
        {
            _searchQuery = initialQuery;
        }

        ApplyFilter();
        if (FilteredSenderistas.Count > 0)
        {
            SelectedItem = FilteredSenderistas[0];
        }
    }

    public void UpdateReporteContext(ReporteFalta reporte)
    {
        ReporteContext = reporte;
        OnPropertyChanged(nameof(ReporteHeaderSummary));
    }

    public void FocusByEmailOrQuery(string? query)
    {
        if (string.IsNullOrWhiteSpace(query)) return;
        SearchQuery = query;
        if (FilteredSenderistas.Count > 0)
        {
            SelectedItem = FilteredSenderistas[0];
        }
    }

    partial void OnSearchQueryChanged(string value) => ApplyFilter();
    partial void OnFilterModeChanged(string value) => ApplyFilter();

    [RelayCommand]
    public void SetFilterMode(string mode)
    {
        FilterMode = mode;
    }

    [RelayCommand]
    public void ClearSearch()
    {
        SearchQuery = string.Empty;
        FilterMode = "Todos";
    }

    private void ApplyFilter()
    {
        string? prevEmail = SelectedItem?.Senderista.Email;
        FilteredSenderistas.Clear();

        var tokens = ReporteInvestigationService.Normalize(SearchQuery).Split(' ', StringSplitOptions.RemoveEmptyEntries);

        foreach (var s in _allSenderistas)
        {
            int rutasCount = _allRutas.Count(r =>
                string.Equals(r.EmailCreador, s.Email, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(s.Telefono) && DashboardViewModel.PhonesMatch(r.TelefonoCreador, s.Telefono)));

            int partCount = _allParticipantes.Count(p =>
                string.Equals(p.EmailSenderista, s.Email, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(s.Telefono) && DashboardViewModel.PhonesMatch(p.TelefonoSenderista, s.Telefono)));

            if (FilterMode == "Participantes" && partCount == 0) continue;
            if (FilterMode == "Creadores" && rutasCount == 0) continue;
            if (FilterMode == "Bloqueados" && !s.Bloqueado) continue;

            if (tokens.Length > 0)
            {
                string haystack = ReporteInvestigationService.Normalize(
                    $"{s.Nombre} {s.Email} {s.Telefono} {s.Rol} {s.IdAgrupacion} {s.NivelSenderista}");
                if (!tokens.All(t => haystack.Contains(t))) continue;
            }

            int reinc = ReporteInvestigationService.CountReincidencias(s.Email, ReporteContext.IdReporte, _allReportes);

            FilteredSenderistas.Add(new SenderistaInvestigationItem
            {
                Senderista = s,
                RutasCreadasCount = rutasCount,
                ParticipacionesCount = partCount,
                ReincidenciasCount = reinc
            });
        }

        if (!string.IsNullOrWhiteSpace(prevEmail))
        {
            SelectedItem = FilteredSenderistas.FirstOrDefault(x => string.Equals(x.Senderista.Email, prevEmail, StringComparison.OrdinalIgnoreCase));
        }
    }

    partial void OnSelectedItemChanged(SenderistaInvestigationItem? value)
    {
        OnPropertyChanged(nameof(HasSelectedSenderista));
        OnPropertyChanged(nameof(CanSanctionSelected));
        OnPropertyChanged(nameof(CanDegradeSelected));
        OnPropertyChanged(nameof(BlockButtonText));

        SelectedRutasCreadas.Clear();
        SelectedParticipaciones.Clear();
        if (value == null) return;

        var s = value.Senderista;

        var createdRoutes = _allRutas.Where(r =>
            string.Equals(r.EmailCreador, s.Email, StringComparison.OrdinalIgnoreCase) ||
            (!string.IsNullOrWhiteSpace(s.Telefono) && DashboardViewModel.PhonesMatch(r.TelefonoCreador, s.Telefono)));
        foreach (var r in createdRoutes)
        {
            SelectedRutasCreadas.Add(r);
        }

        var parts = _allParticipantes.Where(p =>
            string.Equals(p.EmailSenderista, s.Email, StringComparison.OrdinalIgnoreCase) ||
            (!string.IsNullOrWhiteSpace(s.Telefono) && DashboardViewModel.PhonesMatch(p.TelefonoSenderista, s.Telefono)));

        foreach (var p in parts)
        {
            var inv = _allInvitaciones.FirstOrDefault(i => string.Equals(i.IdInvitacion, p.IdInvitacion, StringComparison.OrdinalIgnoreCase));
            var ruta = inv != null && !string.IsNullOrWhiteSpace(inv.IdRuta)
                ? _allRutas.FirstOrDefault(r => string.Equals(r.Id, inv.IdRuta, StringComparison.OrdinalIgnoreCase))
                : null;

            SelectedParticipaciones.Add(new SenderistaParticipacionSummary
            {
                IdInvitacion = p.IdInvitacion,
                TituloInvitacion = inv?.Titulo ?? "Convocatoria",
                FechaSalida = inv?.FechaSalida ?? p.FechaRegistro ?? "—",
                IdRuta = inv?.IdRuta,
                RutaNombre = ruta?.Nombre ?? inv?.IdRuta ?? "—",
                Estado = p.Estado ?? "Inscrito"
            });
        }
    }

    [RelayCommand]
    public void FlagSelectedAsInfractor()
    {
        if (SelectedItem == null) return;
        var s = SelectedItem.Senderista;
        string? agId = ResolveValidAgrupacionId(s.IdAgrupacion);

        _onInvestigationEvent(new InvestigationEvent
        {
            Kind = InvestigationEventKind.LinkInfractor,
            EmailInfractor = s.Email,
            IdAgrupacion = agId,
            NotaBitacora = $"Infractor identificado y vinculado: {s.Nombre} ({s.Email}, Rol '{s.Rol}')."
        });
        StatusMessage = $"'{s.Nombre}' ({s.Email}) señalado como infractor en el reporte {ReporteContext.Folio}.";
    }

    [RelayCommand]
    public void RequestToggleBlock()
    {
        if (SelectedItem == null || !CanSanctionSelected) return;
        var s = SelectedItem.Senderista;
        bool willBlock = !s.Bloqueado;

        ConfirmTitle = willBlock ? "Confirmar Bloqueo de Senderista" : "Confirmar Desbloqueo";
        ConfirmMessage = willBlock
            ? $"¿Deseas BLOQUEAR a '{s.Nombre}' ({s.Email})?\n\nSe cancelarán sus participaciones e invitaciones futuras (conservando su historial estadístico) y se registrará la sanción en el reporte {ReporteContext.Folio}."
            : $"¿Deseas desbloquear a '{s.Nombre}' ({s.Email})?";
        ConfirmButtonText = willBlock ? "Sí, Bloquear" : "Sí, Desbloquear";

        _pendingAction = async () =>
        {
            IsBusy = true;
            try
            {
                s.Bloqueado = willBlock;
                await _repository.SaveSenderistaAsync(s);

                string extra = string.Empty;
                if (willBlock)
                {
                    var (delParts, delInvs) = await _cleanupFutureActivities(s);
                    extra = $" (Limpieza: {delParts} participaciones y {delInvs} convocatorias futuras retiradas).";
                }

                _onInvestigationEvent(new InvestigationEvent
                {
                    Kind = InvestigationEventKind.BlockSenderista,
                    EmailInfractor = s.Email,
                    IdAgrupacion = ResolveValidAgrupacionId(s.IdAgrupacion),
                    AccionAplicada = willBlock ? "BLOQUEAR_SENDERISTA" : "DESBLOQUEAR_SENDERISTA",
                    NotaBitacora = willBlock
                        ? $"PENALIDAD APLICADA: Senderista '{s.Nombre}' ({s.Email}) BLOQUEADO.{extra}"
                        : $"Senderista '{s.Nombre}' ({s.Email}) desbloqueado.",
                    DataMutated = true
                });

                OnPropertyChanged(nameof(BlockButtonText));
                ApplyFilter();
                if (_onDataMutated != null) await _onDataMutated();
                StatusMessage = willBlock ? $"Senderista '{s.Nombre}' bloqueado y registrado en el reporte." : $"Senderista '{s.Nombre}' desbloqueado.";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error al actualizar estado de bloqueo: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        };

        IsConfirmActionVisible = true;
    }

    [RelayCommand]
    public void RequestDegradeRole()
    {
        if (SelectedItem == null || !CanDegradeSelected) return;
        var s = SelectedItem.Senderista;
        string oldRole = s.Rol;

        ConfirmTitle = "Confirmar Degradación de Rol";
        ConfirmMessage = $"¿Deseas degradar el rol de '{s.Nombre}' ({s.Email}) de '{oldRole}' a 'S' (Senderista estándar)?\n\nSi era administrador de agrupación ('A'), también se retirará su correo de las claves de agrupación.";
        ConfirmButtonText = "Sí, Degradar a 'S'";

        _pendingAction = async () =>
        {
            IsBusy = true;
            try
            {
                if (string.Equals(oldRole, "A", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (var ag in _allAgrupaciones)
                    {
                        if (string.IsNullOrWhiteSpace(ag.Clave)) continue;
                        var emails = ag.Clave.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
                        if (emails.RemoveAll(e => string.Equals(e, s.Email, StringComparison.OrdinalIgnoreCase)) > 0)
                        {
                            ag.Clave = string.Join(", ", emails);
                            await _repository.SaveAgrupacionAsync(ag);
                        }
                    }
                }

                s.Rol = "S";
                await _repository.SaveSenderistaAsync(s);

                _onInvestigationEvent(new InvestigationEvent
                {
                    Kind = InvestigationEventKind.DegradeSenderistaRole,
                    EmailInfractor = s.Email,
                    IdAgrupacion = ResolveValidAgrupacionId(s.IdAgrupacion),
                    AccionAplicada = "DEGRADAR_ROL_SENDERISTA",
                    NotaBitacora = $"PENALIDAD APLICADA: Rol de '{s.Nombre}' ({s.Email}) degradado de '{oldRole}' a 'S'.",
                    DataMutated = true
                });

                OnPropertyChanged(nameof(CanDegradeSelected));
                ApplyFilter();
                if (_onDataMutated != null) await _onDataMutated();
                StatusMessage = $"Rol de '{s.Nombre}' degradado a 'S' y registrado en el reporte.";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error al degradar rol: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        };

        IsConfirmActionVisible = true;
    }

    [RelayCommand]
    public void RequestDeleteSenderista()
    {
        if (SelectedItem == null || !CanSanctionSelected) return;
        var s = SelectedItem.Senderista;

        ConfirmTitle = "Confirmar Expulsión / Eliminación de Senderista";
        ConfirmMessage = $"¿Está seguro de SACAR / ELIMINAR permanentemente a '{s.Nombre}' ({s.Email}) de la tabla de Senderistas?\n\nSe limpiarán sus participaciones/convocatorias futuras, se eliminará de PostgreSQL y SQLite, y quedará documentado en las notas del reporte {ReporteContext.Folio}.";
        ConfirmButtonText = "Sí, Sacar de Senderistas";

        _pendingAction = async () =>
        {
            IsBusy = true;
            try
            {
                string deletedEmail = s.Email;
                string deletedName = s.Nombre;
                string deletedTel = s.Telefono;
                string? agId = ResolveValidAgrupacionId(s.IdAgrupacion);

                await _cleanupFutureActivities(s);
                await _repository.DeleteSenderistaAsync(deletedEmail);

                _allSenderistas.RemoveAll(x => string.Equals(x.Email, deletedEmail, StringComparison.OrdinalIgnoreCase));
                ApplyFilter();
                SelectedItem = FilteredSenderistas.FirstOrDefault();

                _onInvestigationEvent(new InvestigationEvent
                {
                    Kind = InvestigationEventKind.DeleteSenderista,
                    EmailInfractor = null,
                    IdAgrupacion = agId,
                    AccionAplicada = "ELIMINAR_SENDERISTA",
                    ClearInfractorFk = true,
                    NotaBitacora = $"EXPULSIÓN APLICADA: Senderista '{deletedName}' ({deletedEmail}, Tel: {deletedTel}) ELIMINADO del padrón de senderistas.",
                    DataMutated = true
                });

                if (_onDataMutated != null) await _onDataMutated();
                StatusMessage = $"Senderista '{deletedName}' ({deletedEmail}) eliminado del sistema y documentado en el reporte.";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error al eliminar senderista: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        };

        IsConfirmActionVisible = true;
    }

    [RelayCommand]
    public void CancelPendingAction()
    {
        IsConfirmActionVisible = false;
        _pendingAction = null;
    }

    [RelayCommand]
    public async Task ConfirmPendingActionAsync()
    {
        IsConfirmActionVisible = false;
        var action = _pendingAction;
        _pendingAction = null;
        if (action != null)
        {
            await action();
        }
    }

    [RelayCommand]
    public void OpenRutaById(string? rutaId)
    {
        if (!string.IsNullOrWhiteSpace(rutaId))
        {
            _onOpenRutaWindow?.Invoke(rutaId);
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
}
