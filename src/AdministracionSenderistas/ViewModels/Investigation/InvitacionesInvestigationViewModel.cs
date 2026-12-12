using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using AdministracionSenderistas.Models;
using AdministracionSenderistas.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AdministracionSenderistas.ViewModels.Investigation;

public class InvitacionParticipantDisplay
{
    public ParticipanteInvitacion Participante { get; set; } = new();
    public string NombreSenderista { get; set; } = string.Empty;
    public string RolSenderista { get; set; } = string.Empty;
    public bool EstaBloqueado { get; set; }

    public string NombreDisplay => !string.IsNullOrWhiteSpace(NombreSenderista)
        ? NombreSenderista
        : Participante.EmailSenderista;

    public string EstadoBadge => EstaBloqueado ? "🚫 Bloqueado" : (Participante.Estado ?? "Inscrito");
}

public class InvitacionInvestigationItem
{
    public InvitacionRuta Invitacion { get; set; } = new();
    public string RutaNombre { get; set; } = string.Empty;
    public string OrganizadorNombre { get; set; } = string.Empty;
    public string OrganizadorEmail { get; set; } = string.Empty;
    public int ParticipantesCount { get; set; }
    public bool CercanaAFechaReporte { get; set; }

    public string RutaDisplay => !string.IsNullOrWhiteSpace(RutaNombre)
        ? $"{RutaNombre} ({Invitacion.IdRuta})"
        : (Invitacion.IdRuta ?? "Sin ruta");

    public string OrganizadorDisplay => !string.IsNullOrWhiteSpace(OrganizadorNombre)
        ? $"{OrganizadorNombre} ({OrganizadorEmail})"
        : (!string.IsNullOrWhiteSpace(OrganizadorEmail) ? OrganizadorEmail : (Invitacion.Telefono ?? "—"));

    public string FechaBadge => CercanaAFechaReporte
        ? $"⭐ {Invitacion.FechaSalida}"
        : (Invitacion.FechaSalida ?? "—");
}

public partial class InvitacionesInvestigationViewModel : ViewModelBase
{
    private readonly List<InvitacionRuta> _allInvitaciones;
    private readonly List<ParticipanteInvitacion> _allParticipantes;
    private readonly List<Ruta> _allRutas;
    private readonly List<Senderista> _allSenderistas;
    private readonly List<Agrupacion> _allAgrupaciones;
    private readonly Action<InvestigationEvent> _onInvestigationEvent;
    private readonly Action<string?>? _onOpenRutaWindow;
    private readonly Action<string?>? _onOpenSenderistaWindow;

    [ObservableProperty]
    private ReporteFalta _reporteContext;

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    private bool _filterNearReportDate;

    public ObservableCollection<InvitacionInvestigationItem> FilteredInvitaciones { get; } = new();

    [ObservableProperty]
    private InvitacionInvestigationItem? _selectedInvitacion;

    public ObservableCollection<InvitacionParticipantDisplay> SelectedParticipantes { get; } = new();

    [ObservableProperty]
    private string _statusMessage = "Seleccione una invitación para inspeccionar su ruta, organizador y lista de participantes.";

    public bool HasSelectedInvitacion => SelectedInvitacion != null;
    public bool HasFechaDescubrimiento => ReporteInvestigationService.TryParseDate(ReporteContext?.FechaDescubrimiento).HasValue;

    public string ReporteHeaderSummary =>
        $"Caso {ReporteContext.Folio} | Fecha Descubrimiento: {ReporteContext.FechaDescubrimiento ?? "—"} | Pista Ruta: \"{ReporteContext.RutaReferencia ?? "—"}\"";

    public InvitacionesInvestigationViewModel(
        ReporteFalta reporteContext,
        List<InvitacionRuta> allInvitaciones,
        List<ParticipanteInvitacion> allParticipantes,
        List<Ruta> allRutas,
        List<Senderista> allSenderistas,
        List<Agrupacion> allAgrupaciones,
        Action<InvestigationEvent> onInvestigationEvent,
        Action<string?>? onOpenRutaWindow = null,
        Action<string?>? onOpenSenderistaWindow = null)
    {
        _reporteContext = reporteContext;
        _allInvitaciones = allInvitaciones;
        _allParticipantes = allParticipantes;
        _allRutas = allRutas;
        _allSenderistas = allSenderistas;
        _allAgrupaciones = allAgrupaciones;
        _onInvestigationEvent = onInvestigationEvent;
        _onOpenRutaWindow = onOpenRutaWindow;
        _onOpenSenderistaWindow = onOpenSenderistaWindow;

        ApplyFilter();
        if (FilteredInvitaciones.Count > 0)
        {
            SelectedInvitacion = FilteredInvitaciones[0];
        }
    }

    public void UpdateReporteContext(ReporteFalta reporte)
    {
        ReporteContext = reporte;
        OnPropertyChanged(nameof(ReporteHeaderSummary));
        OnPropertyChanged(nameof(HasFechaDescubrimiento));
        ApplyFilter();
    }

    partial void OnSearchQueryChanged(string value) => ApplyFilter();
    partial void OnFilterNearReportDateChanged(bool value) => ApplyFilter();

    private void ApplyFilter()
    {
        string? prevId = SelectedInvitacion?.Invitacion.IdInvitacion;
        FilteredInvitaciones.Clear();

        var fechaDesc = ReporteInvestigationService.TryParseDate(ReporteContext?.FechaDescubrimiento);
        string q = ReporteInvestigationService.Normalize(SearchQuery);
        var tokens = q.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        var rutaById = _allRutas
            .GroupBy(r => r.Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var items = new List<InvitacionInvestigationItem>();

        foreach (var inv in _allInvitaciones)
        {
            var invDate = ReporteInvestigationService.TryParseDate(inv.FechaSalida);
            bool isNear = fechaDesc.HasValue && invDate.HasValue && Math.Abs((invDate.Value - fechaDesc.Value).TotalDays) <= 14;

            if (FilterNearReportDate && !isNear) continue;

            Ruta? ruta = !string.IsNullOrWhiteSpace(inv.IdRuta) && rutaById.TryGetValue(inv.IdRuta, out var rFound) ? rFound : null;
            var org = FindSenderista(inv.EmailOrganizador, inv.Telefono);
            var parts = _allParticipantes
                .Where(p => string.Equals(p.IdInvitacion, inv.IdInvitacion, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (tokens.Length > 0)
            {
                string partNames = string.Join(" ", parts.Select(p =>
                {
                    var s = FindSenderista(p.EmailSenderista, p.TelefonoSenderista);
                    return $"{p.EmailSenderista} {p.TelefonoSenderista} {s?.Nombre}";
                }));

                string haystack = ReporteInvestigationService.Normalize(
                    $"{inv.IdInvitacion} {inv.Titulo} {inv.IdRuta} {ruta?.Nombre} {inv.PuntoEncuentro} {inv.IdAgrupacion} {inv.EmailOrganizador} {inv.Telefono} {org?.Nombre} {org?.Email} {inv.FechaSalida} {partNames}");

                if (!tokens.All(t => haystack.Contains(t))) continue;
            }

            items.Add(new InvitacionInvestigationItem
            {
                Invitacion = inv,
                RutaNombre = ruta?.Nombre ?? string.Empty,
                OrganizadorNombre = org?.Nombre ?? string.Empty,
                OrganizadorEmail = org?.Email ?? inv.EmailOrganizador ?? string.Empty,
                ParticipantesCount = parts.Count,
                CercanaAFechaReporte = isNear
            });
        }

        foreach (var item in items.OrderByDescending(i => i.CercanaAFechaReporte).ThenByDescending(i => i.Invitacion.FechaSalida))
        {
            FilteredInvitaciones.Add(item);
        }

        if (!string.IsNullOrWhiteSpace(prevId))
        {
            SelectedInvitacion = FilteredInvitaciones.FirstOrDefault(x => string.Equals(x.Invitacion.IdInvitacion, prevId, StringComparison.OrdinalIgnoreCase));
        }
    }

    partial void OnSelectedInvitacionChanged(InvitacionInvestigationItem? value)
    {
        OnPropertyChanged(nameof(HasSelectedInvitacion));
        SelectedParticipantes.Clear();
        if (value == null) return;

        var parts = _allParticipantes
            .Where(p => string.Equals(p.IdInvitacion, value.Invitacion.IdInvitacion, StringComparison.OrdinalIgnoreCase))
            .ToList();

        foreach (var p in parts)
        {
            var s = FindSenderista(p.EmailSenderista, p.TelefonoSenderista);
            SelectedParticipantes.Add(new InvitacionParticipantDisplay
            {
                Participante = p,
                NombreSenderista = s?.Nombre ?? string.Empty,
                RolSenderista = s?.Rol ?? string.Empty,
                EstaBloqueado = s?.Bloqueado ?? false
            });
        }
    }

    [RelayCommand]
    public void ClearSearch()
    {
        SearchQuery = string.Empty;
        FilterNearReportDate = false;
    }

    [RelayCommand]
    public void OpenRutaFromSelected()
    {
        if (SelectedInvitacion == null || string.IsNullOrWhiteSpace(SelectedInvitacion.Invitacion.IdRuta))
        {
            StatusMessage = "Esta invitación no tiene un ID de ruta asociado.";
            return;
        }
        _onOpenRutaWindow?.Invoke(SelectedInvitacion.Invitacion.IdRuta);
    }

    [RelayCommand]
    public void LinkRutaFromSelected()
    {
        if (SelectedInvitacion == null || string.IsNullOrWhiteSpace(SelectedInvitacion.Invitacion.IdRuta))
        {
            StatusMessage = "Esta invitación no tiene una ruta válida para vincular.";
            return;
        }

        var inv = SelectedInvitacion.Invitacion;
        var ruta = _allRutas.FirstOrDefault(r => string.Equals(r.Id, inv.IdRuta, StringComparison.OrdinalIgnoreCase));
        string? agId = ResolveValidAgrupacionId(ruta?.Agrupacion ?? inv.IdAgrupacion);

        _onInvestigationEvent(new InvestigationEvent
        {
            Kind = InvestigationEventKind.LinkRuta,
            IdRuta = ruta?.Id ?? inv.IdRuta,
            IdAgrupacion = agId,
            NotaBitacora = $"Ruta localizada vía Invitación #{inv.IdInvitacion} ('{inv.Titulo}', fecha {inv.FechaSalida}): Ruta '{SelectedInvitacion.RutaDisplay}'."
        });

        StatusMessage = $"Ruta '{SelectedInvitacion.RutaDisplay}' vinculada al reporte {ReporteContext.Folio}.";
    }

    [RelayCommand]
    public void InvestigateOrganizer()
    {
        if (SelectedInvitacion == null) return;
        string? query = !string.IsNullOrWhiteSpace(SelectedInvitacion.OrganizadorEmail)
            ? SelectedInvitacion.OrganizadorEmail
            : SelectedInvitacion.Invitacion.Telefono;
        _onOpenSenderistaWindow?.Invoke(query);
    }

    [RelayCommand]
    public void FlagOrganizerAsInfractor()
    {
        if (SelectedInvitacion == null) return;
        var s = FindSenderista(SelectedInvitacion.OrganizadorEmail, SelectedInvitacion.Invitacion.Telefono);
        if (s == null)
        {
            StatusMessage = "No se encontró el correo registrado del organizador en la tabla Senderistas.";
            return;
        }

        _onInvestigationEvent(new InvestigationEvent
        {
            Kind = InvestigationEventKind.LinkInfractor,
            EmailInfractor = s.Email,
            IdAgrupacion = ResolveValidAgrupacionId(s.IdAgrupacion),
            NotaBitacora = $"Organizador de salida #{SelectedInvitacion.Invitacion.IdInvitacion} señalado como infractor: {s.Nombre} ({s.Email})."
        });
        StatusMessage = $"Organizador '{s.Nombre}' señalado como infractor en el reporte.";
    }

    [RelayCommand]
    public void InvestigateParticipant(InvitacionParticipantDisplay? item)
    {
        if (item == null) return;
        _onOpenSenderistaWindow?.Invoke(item.Participante.EmailSenderista);
    }

    [RelayCommand]
    public void FlagParticipantAsInfractor(InvitacionParticipantDisplay? item)
    {
        if (item == null) return;
        var s = FindSenderista(item.Participante.EmailSenderista, item.Participante.TelefonoSenderista);
        if (s == null)
        {
            StatusMessage = $"No se encontró al participante '{item.Participante.EmailSenderista}' en la tabla Senderistas.";
            return;
        }

        _onInvestigationEvent(new InvestigationEvent
        {
            Kind = InvestigationEventKind.LinkInfractor,
            EmailInfractor = s.Email,
            IdAgrupacion = ResolveValidAgrupacionId(s.IdAgrupacion),
            NotaBitacora = $"Participante de salida #{SelectedInvitacion?.Invitacion.IdInvitacion} señalado como infractor: {s.Nombre} ({s.Email})."
        });
        StatusMessage = $"Participante '{s.Nombre}' señalado como infractor en el reporte.";
    }

    private Senderista? FindSenderista(string? email, string? telefono)
    {
        if (!string.IsNullOrWhiteSpace(email))
        {
            var byEmail = _allSenderistas.FirstOrDefault(s => string.Equals(s.Email, email, StringComparison.OrdinalIgnoreCase));
            if (byEmail != null) return byEmail;
        }
        if (!string.IsNullOrWhiteSpace(telefono))
        {
            var byTel = _allSenderistas.FirstOrDefault(s => DashboardViewModel.PhonesMatch(s.Telefono, telefono));
            if (byTel != null) return byTel;
        }
        return null;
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
