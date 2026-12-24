using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using AdministracionSenderistas.Models;
using AdministracionSenderistas.Services;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AdministracionSenderistas.ViewModels;

public enum ActiveTable
{
    Senderistas,
    Rutas,
    Agrupaciones,
    Invitaciones,
    Participantes,
    FrasesDificultad,
    RequisitosSenderismo,
    ReportesFalta
}

public partial class DashboardViewModel : ViewModelBase
{
    private readonly IDataRepository _repository;
    private readonly IAuthService _authService;
    private readonly Action _onLogout;
    private readonly ICloudinaryService _cloudinaryService;

    // Full data lists
    private List<Senderista> _allSenderistas = new();
    private List<Ruta> _allRutas = new();
    private List<Agrupacion> _allAgrupaciones = new();
    private List<InvitacionRuta> _allInvitaciones = new();
    private List<ParticipanteInvitacion> _allParticipantes = new();
    private List<FraseDificultad> _allFrasesDificultad = new();
    private List<RequisitoSenderismo> _allRequisitosSenderismo = new();
    private List<ReporteFalta> _allReportesFalta = new();

    // Observable collections for Grid
    [ObservableProperty]
    private ObservableCollection<Senderista> _filteredSenderistas = new();

    [ObservableProperty]
    private ObservableCollection<SenderistaGroupSummary> _senderistaGroups = new();

    public ObservableCollection<string> AvailableSenderistaAgrupacionFilters { get; } = new() { "Todas" };
    public ObservableCollection<string> AvailableSenderistaNivelFilters { get; } = new() { "Todos" };
    public ObservableCollection<string> AvailableSenderistaSexoFilters { get; } = new() { "Todos", "M", "F" };
    public ObservableCollection<string> AvailableSenderistaRolFilters { get; } = new() { "Todos", "O", "A", "G", "S" };

    public IReadOnlyList<SenderistaGroupModeOption> SenderistaGroupModeOptions { get; } = new List<SenderistaGroupModeOption>
    {
        new() { Mode = SenderistaGroupMode.Ninguno, Label = "Sin agrupar" },
        new() { Mode = SenderistaGroupMode.Nivel, Label = "Nivel" },
        new() { Mode = SenderistaGroupMode.Sexo, Label = "Sexo" },
        new() { Mode = SenderistaGroupMode.NivelYSexo, Label = "Nivel → Sexo" },
        new() { Mode = SenderistaGroupMode.Agrupacion, Label = "Agrupación" },
        new() { Mode = SenderistaGroupMode.AgrupacionYNivel, Label = "Agrupación → Nivel" },
        new() { Mode = SenderistaGroupMode.Rol, Label = "Rol" }
    };

    private System.Threading.CancellationTokenSource? _senderistaSearchDebounceCts;
    private long _senderistaQuerySeq;
    private bool _isUpdatingSenderistaFilters;
    private string? _selectedSenderistaGroupPrimary;
    private string? _selectedSenderistaGroupSecondary;
    private string? _selectedSenderistaGroupLabel;

    [ObservableProperty]
    private ObservableCollection<Ruta> _filteredRutas = new();

    [ObservableProperty]
    private ObservableCollection<RutaGroupSummary> _rutaGroups = new();

    public ObservableCollection<string> AvailableRutaAgrupacionFilters { get; } = new() { "Todas" };
    public IReadOnlyList<string> AvailableRutaDificultadFilters { get; } = new List<string>
    {
        "Todas", "Principiante", "Intermedio", "Experto", "Nivel Dios"
    };
    public IReadOnlyList<string> AvailableRutaVisibilidadFilters { get; } = new List<string>
    {
        "Todas", "Públicas", "Privadas"
    };
    public IReadOnlyList<RutaDatePresetOption> RutaDatePresetOptions { get; } = new List<RutaDatePresetOption>
    {
        new() { Preset = RutaDatePreset.Todas, Label = "Todas las fechas" },
        new() { Preset = RutaDatePreset.Ultimos30Dias, Label = "Últimos 30 días" },
        new() { Preset = RutaDatePreset.Ultimos3Meses, Label = "Últimos 3 meses" },
        new() { Preset = RutaDatePreset.Ultimos6Meses, Label = "Últimos 6 meses" },
        new() { Preset = RutaDatePreset.MasDe6Meses, Label = "Más de 6 meses (revisar)" },
        new() { Preset = RutaDatePreset.MasDe1Anio, Label = "Más de 1 año (obsoleta)" }
    };
    public IReadOnlyList<RutaGroupModeOption> RutaGroupModeOptions { get; } = new List<RutaGroupModeOption>
    {
        new() { Mode = RutaGroupMode.Ninguno, Label = "Sin agrupar" },
        new() { Mode = RutaGroupMode.Dificultad, Label = "Dificultad" },
        new() { Mode = RutaGroupMode.Agrupacion, Label = "Agrupación" },
        new() { Mode = RutaGroupMode.AgrupacionYDificultad, Label = "Agrupación → Dificultad" },
        new() { Mode = RutaGroupMode.Antiguedad, Label = "Antigüedad" },
        new() { Mode = RutaGroupMode.AnioMes, Label = "Año → Mes" },
        new() { Mode = RutaGroupMode.Visibilidad, Label = "Pública / Privada" }
    };

    public string RutaDificultadCriterioTooltip => Ruta.DificultadCriterioTooltip;

    private System.Threading.CancellationTokenSource? _rutaSearchDebounceCts;
    private long _rutaQuerySeq;
    private long _rutaDetailsLoadSeq;
    private bool _isUpdatingRutaFilters;
    private string? _selectedRutaGroupPrimary;
    private string? _selectedRutaGroupSecondary;
    private string? _selectedRutaGroupLabel;
    public ObservableCollection<Agrupacion> FilteredAgrupaciones { get; } = new();
    public ObservableCollection<InvitacionRuta> FilteredInvitaciones { get; } = new();
    public ObservableCollection<ParticipanteInvitacion> FilteredParticipantes { get; } = new();
    public ObservableCollection<FraseDificultad> FilteredFrasesDificultad { get; } = new();
    public ObservableCollection<RequisitoSenderismo> FilteredRequisitosSenderismo { get; } = new();
    public ObservableCollection<ReporteFalta> FilteredReportesFalta { get; } = new();

    // Grid hijo (solo lectura) de invitaciones para la agrupación seleccionada
    public ObservableCollection<AgrupacionInvitacionRow> SelectedAgrupacionInvitaciones { get; } = new();

    [ObservableProperty]
    private string _agrupacionInvitacionesFilter = "Todas";

    private bool _agrupacionChildDataSynced;

    public bool HasSelectedAgrupacion => SelectedAgrupacion != null;
    public bool HasSelectedAgrupacionInvitaciones => SelectedAgrupacionInvitaciones.Count > 0;

    public string SelectedAgrupacionInvitacionesHeader
    {
        get
        {
            if (SelectedAgrupacion == null)
                return "📅 Invitaciones de la Agrupación (Selecciona una agrupación arriba)";

            int totalSalidas = SelectedAgrupacionInvitaciones.Count;
            int totalPart = SelectedAgrupacionInvitaciones.Sum(x => x.NumeroParticipantes);
            return $"📅 Invitaciones de \"{SelectedAgrupacion.Nombre}\" ({totalSalidas} salida(s) • {totalPart} participante(s) • Informativo / Solo lectura)";
        }
    }

    partial void OnAgrupacionInvitacionesFilterChanged(string value)
    {
        RefreshSelectedAgrupacionInvitaciones();
    }

    [RelayCommand]
    public void SetAgrupacionInvitacionesFilter(string filter)
    {
        if (!string.IsNullOrWhiteSpace(filter))
        {
            AgrupacionInvitacionesFilter = filter;
        }
    }

    // Workspace dedicado a la investigación y resolución de Reportes de Falta
    public ReporteFaltaWorkspaceViewModel ReporteWorkspace { get; }

    // Sub-ViewModel de la Pestaña 3: Estadísticas (Senderistas, Rutas, Agrupaciones)
    public AnalyticsPanelViewModel Analytics { get; }

    public bool CanShowAnalyticsTab =>
        CurrentTable is ActiveTable.Senderistas or ActiveTable.Rutas or ActiveTable.Agrupaciones;

    // Selections
    [ObservableProperty]
    private Senderista? _selectedSenderista;

    [ObservableProperty]
    private Ruta? _selectedRuta;

    [ObservableProperty]
    private Agrupacion? _selectedAgrupacion;

    [ObservableProperty]
    private InvitacionRuta? _selectedInvitacion;

    [ObservableProperty]
    private ParticipanteInvitacion? _selectedParticipante;

    [ObservableProperty]
    private FraseDificultad? _selectedFraseDificultad;

    [ObservableProperty]
    private RequisitoSenderismo? _selectedRequisitoSenderismo;

    [ObservableProperty]
    private ReporteFalta? _selectedReporteFalta;

    [ObservableProperty]
    private Senderista _formSenderista = new();

    private string _originalSenderistaRole = "S";
    private string? _originalSenderistaIdAgrupacion;
    private bool _isInternalRoleUpdate;

    partial void OnFormSenderistaChanged(Senderista value)
    {
        if (!_isInternalRoleUpdate && value != null)
        {
            _originalSenderistaRole = value.Rol ?? "S";
            _originalSenderistaIdAgrupacion = value.IdAgrupacion;
        }
        OnPropertyChanged(nameof(SelectedRoleOption));
        OnPropertyChanged(nameof(SelectedFormAgrupacion));
        NotifySenderistaRoleSecurityProperties();
    }

    public bool IsCurrentUserMasterUser => _authService.CurrentSession?.IsMasterUser == true;
    public bool IsOwnerRole =>
        _authService.CurrentSession?.IsSuperUser == true ||
        string.Equals(_authService.CurrentSession?.Role, "O", StringComparison.OrdinalIgnoreCase);

    public bool IsEditingSelf
    {
        get
        {
            if (FormSenderista == null) return false;

            // El Super Usuario Maestro no se considera autoedición sobre cuentas regulares de la base de datos
            if (IsCurrentUserMasterUser) return false;

            if (!string.IsNullOrWhiteSpace(CurrentUserEmail) &&
                string.Equals(FormSenderista.Email?.Trim(), CurrentUserEmail.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var sessionTel = _authService.CurrentSession?.Telefono;
            if (!string.IsNullOrWhiteSpace(sessionTel) &&
                !string.IsNullOrWhiteSpace(FormSenderista.Telefono) &&
                string.Equals(sessionTel.Trim(), FormSenderista.Telefono.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return false;
        }
    }

    public bool IsFormSenderistaSuperUser =>
        string.Equals(FormSenderista?.Rol, "O", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(_originalSenderistaRole, "O", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// El Super Usuario Maestro tiene autorización total para cambiar roles.
    /// Para el resto de usuarios: Un usuario que tiene el rol de 'O' no puede cambiarse el rol a sí mismo,
    /// ni ningún usuario con rol 'O' puede cambiar su rol.
    /// </summary>
    public bool CanEditFormSenderistaRole =>
        IsCurrentUserMasterUser ||
        (!(IsEditingSelf && (CurrentRoleCode == "O" || IsFormSenderistaSuperUser)) &&
         !IsFormSenderistaSuperUser);

    /// <summary>
    /// Un usuario que tiene el rol de 'O' no puede bloquearse a sí mismo.
    /// Cualquier otro usuario (incluyendo otro usuario con rol 'O') sí puede ser bloqueado por un administrador.
    /// </summary>
    public bool CanEditFormSenderistaBloqueado => !IsEditingSelf;

    public string? SenderistaRoleRestrictionMessage
    {
        get
        {
            if (IsCurrentUserMasterUser)
            {
                return null;
            }
            if (IsEditingSelf && (CurrentRoleCode == "O" || IsFormSenderistaSuperUser))
            {
                return "Restricción de seguridad: Un usuario con rol 'O' no puede cambiarse el rol a sí mismo ni bloquearse.";
            }
            if (IsFormSenderistaSuperUser)
            {
                return "Restricción de seguridad: Los usuarios con rol 'O' no pueden cambiar de rol ni ser eliminados.";
            }
            return null;
        }
    }

    public bool HasSenderistaRoleRestriction => !string.IsNullOrEmpty(SenderistaRoleRestrictionMessage);

    private void NotifySenderistaRoleSecurityProperties()
    {
        OnPropertyChanged(nameof(IsCurrentUserMasterUser));
        OnPropertyChanged(nameof(IsEditingSelf));
        OnPropertyChanged(nameof(IsFormSenderistaSuperUser));
        OnPropertyChanged(nameof(CanEditFormSenderistaRole));
        OnPropertyChanged(nameof(CanEditFormSenderistaBloqueado));
        OnPropertyChanged(nameof(SenderistaRoleRestrictionMessage));
        OnPropertyChanged(nameof(HasSenderistaRoleRestriction));
    }

    public ObservableCollection<RoleOption> AvailableRoles { get; } = new()
    {
        new() { Key = "O", Display = "O - Dueño / Super Administrador" },
        new() { Key = "A", Display = "A - Administrador de Agrupación" },
        new() { Key = "G", Display = "G - Guía de Ruta" },
        new() { Key = "S", Display = "S - Senderista (Estándar)" }
    };

    public ObservableCollection<Agrupacion> AvailableAgrupaciones { get; } = new();

    public Agrupacion? SelectedFormAgrupacion
    {
        get => AvailableAgrupaciones.FirstOrDefault(a => string.Equals(a.IdAgrupacion, FormSenderista?.IdAgrupacion, StringComparison.OrdinalIgnoreCase));
        set
        {
            if (FormSenderista != null)
            {
                FormSenderista.IdAgrupacion = value?.IdAgrupacion;
                OnPropertyChanged();
            }
        }
    }

    public RoleOption? SelectedRoleOption
    {
        get => AvailableRoles.FirstOrDefault(r => string.Equals(r.Key, FormSenderista?.Rol, StringComparison.OrdinalIgnoreCase))
               ?? AvailableRoles.FirstOrDefault(r => r.Key == "S");
        set
        {
            if (_isInternalRoleUpdate) return;
            if (value != null && FormSenderista != null)
            {
                var newRoleKey = value.Key;
                var currentRole = FormSenderista.Rol ?? "S";

                if (string.Equals(newRoleKey, currentRole, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                // Restricción: Un usuario con rol 'O' no puede cambiarse el rol
                if (!CanEditFormSenderistaRole)
                {
                    RevertRoleSelection(_originalSenderistaRole ?? "O");
                    StatusBanner = SenderistaRoleRestrictionMessage ?? "Restricción: Un usuario con rol 'O' no puede cambiarse el rol.";
                    return;
                }

                // 1. Cuando a un senderista le cambio el rol a 'A' de administrador
                if (string.Equals(newRoleKey, "A", StringComparison.OrdinalIgnoreCase))
                {
                    _ = HandleRoleChangeToAAsync(currentRole);
                    return;
                }

                // 2. Si algún administrador se le cambia el rol
                if (string.Equals(currentRole, "A", StringComparison.OrdinalIgnoreCase))
                {
                    _ = HandleRoleChangeFromAAsync(value);
                    return;
                }

                // Cambio estándar de roles
                FormSenderista.Rol = newRoleKey;
                _originalSenderistaRole = newRoleKey;
                OnPropertyChanged();
                NotifySenderistaRoleSecurityProperties();
            }
        }
    }

    private void RevertRoleSelection(string roleToRestore)
    {
        _isInternalRoleUpdate = true;
        try
        {
            if (FormSenderista != null)
            {
                FormSenderista.Rol = roleToRestore;
            }
            OnPropertyChanged(nameof(SelectedRoleOption));
            try
            {
                Avalonia.Threading.Dispatcher.UIThread?.Post(() => OnPropertyChanged(nameof(SelectedRoleOption)));
            }
            catch { }
        }
        finally
        {
            _isInternalRoleUpdate = false;
        }
    }

    private async Task HandleRoleChangeToAAsync(string previousRole)
    {
        if (FormSenderista == null) return;

        string senderistaNombre = !string.IsNullOrWhiteSpace(FormSenderista.Nombre) ? FormSenderista.Nombre : FormSenderista.Email;

        // 1. Validar que esté asociado a una agrupación
        if (string.IsNullOrWhiteSpace(FormSenderista.IdAgrupacion))
        {
            RevertRoleSelection(previousRole);
            StatusBanner = $"Validación requerida: El senderista '{senderistaNombre}' no está asociado a ninguna agrupación. Debe tener una agrupación registrada para ser Administrador ('A').";
            return;
        }

        // Verificar si id_agrupacion pertenece a alguna agrupación existente
        var ag = AvailableAgrupaciones.FirstOrDefault(a => string.Equals(a.IdAgrupacion, FormSenderista.IdAgrupacion, StringComparison.OrdinalIgnoreCase));
        if (ag == null)
        {
            try
            {
                var list = await _repository.GetAgrupacionesAsync();
                ag = list.FirstOrDefault(a => string.Equals(a.IdAgrupacion, FormSenderista.IdAgrupacion, StringComparison.OrdinalIgnoreCase));
            }
            catch { }
        }

        if (ag == null)
        {
            RevertRoleSelection(previousRole);
            StatusBanner = $"Validación fallida: La agrupación con ID '{FormSenderista.IdAgrupacion}' no fue encontrada en el sistema. No se puede asignar el rol de Administrador ('A').";
            return;
        }

        // Si este filtro pasa correctamente, se le pregunta al que está haciendo el cambio:
        // "¿Deseas que el senderista <nombre> sea administrador de la agrupación <nombre>?"
        string agrupacionNombre = !string.IsNullOrWhiteSpace(ag.Nombre) ? ag.Nombre : ag.IdAgrupacion;

        ShowConfirmationDialog(
            title: "Confirmar Administrador de Agrupación",
            subtitle: "Validación de pertenencia a agrupación aprobada",
            message: $"¿Deseas que el senderista '{senderistaNombre}' sea administrador de la agrupación '{agrupacionNombre}'?",
            icon: "👑",
            isDanger: false,
            confirmText: "Sí, Asignar Administrador",
            onConfirm: async () =>
            {
                IsLoading = true;
                try
                {
                    // Si indica que sí: a la agrupación en la columna de claves se agrega el email del senderista
                    string userEmail = (FormSenderista.Email ?? string.Empty).Trim();
                    if (!string.IsNullOrWhiteSpace(userEmail))
                    {
                        string currentClave = ag.Clave?.Trim() ?? string.Empty;
                        var emails = currentClave
                            .Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            .ToList();

                        if (!emails.Any(e => string.Equals(e, userEmail, StringComparison.OrdinalIgnoreCase)))
                        {
                            emails.Add(userEmail);
                            ag.Clave = string.Join(", ", emails);
                        }
                    }

                    // Se asigna el rol 'A' y se actualizan ambas tablas
                    _isInternalRoleUpdate = true;
                    try
                    {
                        FormSenderista.Rol = "A";
                        _originalSenderistaRole = "A";
                        _originalSenderistaIdAgrupacion = FormSenderista.IdAgrupacion;
                        OnPropertyChanged(nameof(SelectedRoleOption));
                    }
                    finally
                    {
                        _isInternalRoleUpdate = false;
                    }

                    await _repository.SaveAgrupacionAsync(ag);
                    await _repository.SaveSenderistaAsync(FormSenderista);

                    // Sincronizar listas en memoria
                    if (SelectedSenderista != null && string.Equals(SelectedSenderista.Email, FormSenderista.Email, StringComparison.OrdinalIgnoreCase))
                    {
                        SelectedSenderista.Rol = "A";
                        SelectedSenderista.IdAgrupacion = FormSenderista.IdAgrupacion;
                    }
                    var itemSenderista = FilteredSenderistas.FirstOrDefault(s => string.Equals(s.Email, FormSenderista.Email, StringComparison.OrdinalIgnoreCase));
                    if (itemSenderista != null)
                    {
                        itemSenderista.Rol = "A";
                        itemSenderista.IdAgrupacion = FormSenderista.IdAgrupacion;
                    }

                    var agMemory = _allAgrupaciones.FirstOrDefault(a => string.Equals(a.IdAgrupacion, ag.IdAgrupacion, StringComparison.OrdinalIgnoreCase));
                    if (agMemory != null)
                    {
                        agMemory.Clave = ag.Clave;
                    }
                    if (FormAgrupacion != null && string.Equals(FormAgrupacion.IdAgrupacion, ag.IdAgrupacion, StringComparison.OrdinalIgnoreCase))
                    {
                        FormAgrupacion.Clave = ag.Clave;
                    }

                    RefreshAvailableAgrupaciones();

                    // Avisándole al usuario que se realizó la actualización
                    StatusBanner = $"Se realizó la actualización: El senderista '{senderistaNombre}' ahora es administrador de la agrupación '{agrupacionNombre}'. Ambas tablas fueron actualizadas con éxito.";
                }
                catch (Exception ex)
                {
                    RevertRoleSelection(previousRole);
                    StatusBanner = $"Error al actualizar datos: {ex.Message}";
                }
                finally
                {
                    IsLoading = false;
                }
            },
            onCancel: () =>
            {
                RevertRoleSelection(previousRole);
                StatusBanner = "Operación cancelada: No se cambió el rol a Administrador.";
            }
        );
    }

    private async Task HandleRoleChangeFromAAsync(RoleOption newRole)
    {
        if (FormSenderista == null) return;

        string senderistaNombre = !string.IsNullOrWhiteSpace(FormSenderista.Nombre) ? FormSenderista.Nombre : FormSenderista.Email;
        string userEmail = (FormSenderista.Email ?? string.Empty).Trim();

        // Buscar la agrupación a la que pertenecía
        var ag = AvailableAgrupaciones.FirstOrDefault(a => string.Equals(a.IdAgrupacion, FormSenderista.IdAgrupacion, StringComparison.OrdinalIgnoreCase));
        if (ag == null && !string.IsNullOrWhiteSpace(FormSenderista.IdAgrupacion))
        {
            try
            {
                var list = await _repository.GetAgrupacionesAsync();
                ag = list.FirstOrDefault(a => string.Equals(a.IdAgrupacion, FormSenderista.IdAgrupacion, StringComparison.OrdinalIgnoreCase));
            }
            catch { }
        }

        string agrupacionNombre = ag != null
            ? (!string.IsNullOrWhiteSpace(ag.Nombre) ? ag.Nombre : ag.IdAgrupacion)
            : (FormSenderista.IdAgrupacion ?? "la agrupación");

        ShowConfirmationDialog(
            title: "Confirmar Cambio de Rol de Administrador",
            subtitle: "Se retirará al usuario como administrador y se actualizarán las tablas",
            message: $"¿Deseas cambiar el rol del administrador '{senderistaNombre}' a '{newRole.Display}'?\n\nSu correo ({userEmail}) será eliminado de las claves de la agrupación '{agrupacionNombre}' y se actualizarán ambas tablas.",
            icon: "⚠️",
            isDanger: true,
            confirmText: "Sí, Cambiar Rol",
            onConfirm: async () =>
            {
                IsLoading = true;
                try
                {
                    // 1. Se elimina su email de la columna de claves de la agrupación
                    if (ag != null && !string.IsNullOrWhiteSpace(userEmail))
                    {
                        string currentClave = ag.Clave?.Trim() ?? string.Empty;
                        var emails = currentClave
                            .Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            .ToList();

                        if (emails.RemoveAll(e => string.Equals(e, userEmail, StringComparison.OrdinalIgnoreCase)) > 0)
                        {
                            ag.Clave = string.Join(", ", emails);
                            await _repository.SaveAgrupacionAsync(ag);
                        }
                    }

                    // Por seguridad, si su email estaba registrado en claves de alguna otra agrupación, retirarlo también
                    if (!string.IsNullOrWhiteSpace(userEmail))
                    {
                        foreach (var otraAg in AvailableAgrupaciones)
                        {
                            if (ag != null && string.Equals(otraAg.IdAgrupacion, ag.IdAgrupacion, StringComparison.OrdinalIgnoreCase))
                                continue;

                            string cClave = otraAg.Clave?.Trim() ?? string.Empty;
                            var eList = cClave
                                .Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                                .ToList();

                            if (eList.RemoveAll(e => string.Equals(e, userEmail, StringComparison.OrdinalIgnoreCase)) > 0)
                            {
                                otraAg.Clave = string.Join(", ", eList);
                                await _repository.SaveAgrupacionAsync(otraAg);
                            }
                        }
                    }

                    // 2. Se actualiza el rol del senderista
                    _isInternalRoleUpdate = true;
                    try
                    {
                        FormSenderista.Rol = newRole.Key;
                        _originalSenderistaRole = newRole.Key;
                        _originalSenderistaIdAgrupacion = FormSenderista.IdAgrupacion;
                        OnPropertyChanged(nameof(SelectedRoleOption));
                    }
                    finally
                    {
                        _isInternalRoleUpdate = false;
                    }

                    await _repository.SaveSenderistaAsync(FormSenderista);

                    // Sincronizar listas en memoria
                    if (SelectedSenderista != null && string.Equals(SelectedSenderista.Email, FormSenderista.Email, StringComparison.OrdinalIgnoreCase))
                    {
                        SelectedSenderista.Rol = newRole.Key;
                    }
                    var itemSenderista = FilteredSenderistas.FirstOrDefault(s => string.Equals(s.Email, FormSenderista.Email, StringComparison.OrdinalIgnoreCase));
                    if (itemSenderista != null)
                    {
                        itemSenderista.Rol = newRole.Key;
                    }

                    var agMemory = _allAgrupaciones.FirstOrDefault(a => string.Equals(a.IdAgrupacion, ag?.IdAgrupacion, StringComparison.OrdinalIgnoreCase));
                    if (agMemory != null && ag != null)
                    {
                        agMemory.Clave = ag.Clave;
                    }
                    if (ag != null && FormAgrupacion != null && string.Equals(FormAgrupacion.IdAgrupacion, ag.IdAgrupacion, StringComparison.OrdinalIgnoreCase))
                    {
                        FormAgrupacion.Clave = ag.Clave;
                    }

                    RefreshAvailableAgrupaciones();

                    // Avisándole al usuario que se realizó la actualización
                    StatusBanner = $"Se realizó la actualización: Se retiró el rol de administrador para '{senderistaNombre}'. Su correo fue eliminado de las claves de la agrupación y ambas tablas fueron actualizadas con éxito.";
                }
                catch (Exception ex)
                {
                    RevertRoleSelection("A");
                    StatusBanner = $"Error al actualizar datos: {ex.Message}";
                }
                finally
                {
                    IsLoading = false;
                }
            },
            onCancel: () =>
            {
                RevertRoleSelection("A");
                StatusBanner = "Operación cancelada: Se mantuvo el rol de Administrador.";
            }
        );
    }

    [ObservableProperty]
    private Ruta _formRuta = new();

    [ObservableProperty]
    private DetallesRuta _currentRouteDetails = new();

    [ObservableProperty]
    private ObservableCollection<PuntoRutaItem> _currentPuntoItems = new();

    [ObservableProperty]
    private PuntoRutaItem? _selectedPuntoItem;

    [ObservableProperty]
    private bool _isPhotoViewerOpen;

    [ObservableProperty]
    private PuntoRutaItem? _currentViewingPhotoPoint;

    [ObservableProperty]
    private int _routeBookTabIndex; // 0: Puntos de Interés, 1: Mapa Interactivo

    public Agrupacion? SelectedFormRutaAgrupacion
    {
        get => AvailableAgrupaciones.FirstOrDefault(a =>
            string.Equals(a.IdAgrupacion, FormRuta?.Agrupacion, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(a.Nombre, FormRuta?.Agrupacion, StringComparison.OrdinalIgnoreCase));
        set
        {
            if (FormRuta != null)
            {
                var target = value?.IdAgrupacion ?? value?.Nombre;
                if (!string.Equals(FormRuta.Agrupacion, target, StringComparison.Ordinal))
                {
                    FormRuta.Agrupacion = target;
                    OnPropertyChanged();
                }
            }
        }
    }

    [ObservableProperty]
    private Agrupacion _formAgrupacion = new();

    partial void OnFormAgrupacionChanged(Agrupacion value)
    {
        UpdateAgrupacionLogoBitmap();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAgrupacionLogo))]
    private Bitmap? _formAgrupacionLogoBitmap;

    public bool HasAgrupacionLogo => FormAgrupacionLogoBitmap != null;

    public void UpdateAgrupacionLogoBitmap()
    {
        if (FormAgrupacion?.Logo != null && FormAgrupacion.Logo.Length > 0)
        {
            try
            {
                using var ms = new MemoryStream(FormAgrupacion.Logo);
                FormAgrupacionLogoBitmap = new Bitmap(ms);
            }
            catch
            {
                FormAgrupacionLogoBitmap = null;
            }
        }
        else
        {
            FormAgrupacionLogoBitmap = null;
        }
        OnPropertyChanged(nameof(HasAgrupacionLogo));
    }

    [ObservableProperty]
    private InvitacionRuta _formInvitacion = new();

    [ObservableProperty]
    private ParticipanteInvitacion _formParticipante = new();

    [ObservableProperty]
    private FraseDificultad _formFraseDificultad = new();

    [ObservableProperty]
    private RequisitoSenderismo _formRequisitoSenderismo = new();

    [ObservableProperty]
    private bool _isNewRecord;

    partial void OnIsNewRecordChanged(bool value)
    {
        OnPropertyChanged(nameof(CanAccessForm));
        OnPropertyChanged(nameof(CanDeleteFormRecord));
        OnPropertyChanged(nameof(FormTitle));
        OnPropertyChanged(nameof(RecordNavigationStatus));
        OnPropertyChanged(nameof(CanNavigatePrevious));
        OnPropertyChanged(nameof(CanNavigateNext));
    }

    [ObservableProperty]
    private int _selectedTabIndex; // 0: Grid, 1: Formulario, 2: Estadísticas

    partial void OnSelectedTabIndexChanged(int value)
    {
        if (value == 1 && !CanAccessForm)
        {
            SelectedTabIndex = 0;
            StatusBanner = "Debe seleccionar un registro de la lista antes de consultar o editar en el formulario.";
        }
        else if (value == 2)
        {
            if (!CanShowAnalyticsTab)
            {
                SelectedTabIndex = 0;
            }
            else
            {
                _ = Analytics.LoadForEntityAsync(CurrentTable);
            }
        }
        else if (value == 0 && IsNewRecord)
        {
            IsNewRecord = false;
            UpdateNavigationState();
        }
    }

    [ObservableProperty]
    private bool _isSidebarCollapsed;

    public double SidebarWidth => IsSidebarCollapsed ? 68 : 230;

    partial void OnIsSidebarCollapsedChanged(bool value)
    {
        OnPropertyChanged(nameof(SidebarWidth));
    }

    [RelayCommand]
    public void ToggleSidebar()
    {
        IsSidebarCollapsed = !IsSidebarCollapsed;
    }

    [ObservableProperty]
    private ActiveTable _currentTable = ActiveTable.Senderistas;

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    private string _filterRole = "Todos"; // Todos, O, A, G, S

    [ObservableProperty]
    private string _filterSenderistaAgrupacion = "Todas";

    [ObservableProperty]
    private string _filterSenderistaNivel = "Todos";

    [ObservableProperty]
    private string _filterSenderistaSexo = "Todos";

    [ObservableProperty]
    private SenderistaGroupModeOption? _selectedSenderistaGroupMode;

    [ObservableProperty]
    private int _senderistasMatchingFacetsCount;

    public bool IsSenderistaGroupingActive =>
        SelectedSenderistaGroupMode != null && SelectedSenderistaGroupMode.Mode != SenderistaGroupMode.Ninguno;

    public bool HasActiveSenderistaFilters =>
        !string.IsNullOrWhiteSpace(SearchQuery) ||
        (!string.IsNullOrEmpty(FilterRole) && FilterRole != "Todos") ||
        (!string.IsNullOrEmpty(FilterSenderistaAgrupacion) && FilterSenderistaAgrupacion != "Todas") ||
        (!string.IsNullOrEmpty(FilterSenderistaNivel) && FilterSenderistaNivel != "Todos") ||
        (!string.IsNullOrEmpty(FilterSenderistaSexo) && FilterSenderistaSexo != "Todos") ||
        IsSenderistaGroupingActive;

    public string SenderistaGroupDrilldownBanner =>
        string.IsNullOrEmpty(_selectedSenderistaGroupPrimary)
            ? $"Mostrando todos los grupos ({FilteredSenderistas.Count:N0} registros)"
            : $"Grupo activo: {_selectedSenderistaGroupLabel} ({FilteredSenderistas.Count:N0} de {SenderistasMatchingFacetsCount:N0})";

    [ObservableProperty]
    private string _filterRutaAgrupacion = "Todas";

    [ObservableProperty]
    private string _filterRutaDificultad = "Todas";

    [ObservableProperty]
    private string _filterRutaVisibilidad = "Todas";

    [ObservableProperty]
    private RutaDatePresetOption? _selectedRutaDatePreset;

    [ObservableProperty]
    private RutaGroupModeOption? _selectedRutaGroupMode;

    [ObservableProperty]
    private int _rutasMatchingFacetsCount;

    public bool IsRutaGroupingActive =>
        SelectedRutaGroupMode != null && SelectedRutaGroupMode.Mode != RutaGroupMode.Ninguno;

    public bool HasActiveRutaFilters =>
        !string.IsNullOrWhiteSpace(SearchQuery) ||
        (!string.IsNullOrEmpty(FilterRutaAgrupacion) && FilterRutaAgrupacion != "Todas") ||
        (!string.IsNullOrEmpty(FilterRutaDificultad) && FilterRutaDificultad != "Todas") ||
        (!string.IsNullOrEmpty(FilterRutaVisibilidad) && FilterRutaVisibilidad != "Todas") ||
        (SelectedRutaDatePreset != null && SelectedRutaDatePreset.Preset != RutaDatePreset.Todas) ||
        IsRutaGroupingActive;

    public string RutaGroupDrilldownBanner =>
        string.IsNullOrEmpty(_selectedRutaGroupPrimary)
            ? $"Mostrando todos los grupos ({FilteredRutas.Count:N0} rutas)"
            : $"Grupo activo: {_selectedRutaGroupLabel} ({FilteredRutas.Count:N0} de {RutasMatchingFacetsCount:N0})";

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private string _statusBanner = "Listo. Datos sincronizados con caché local SQLite.";

    [ObservableProperty]
    private bool _isBannerVisible = true;

    [ObservableProperty]
    private string _connectionState = "En línea (PostgREST + SQLite)";

    [ObservableProperty]
    private bool _isConfirmDialogVisible;

    [ObservableProperty]
    private string _confirmDialogTitle = "Confirmar Eliminación";

    [ObservableProperty]
    private string _confirmDialogSubtitle = "Advertencia: Esta acción es permanente e irreversible.";

    [ObservableProperty]
    private string _confirmDialogMessage = "¿Está seguro de que desea eliminar este registro?";

    [ObservableProperty]
    private string _confirmDialogIcon = "🗑";

    [ObservableProperty]
    private string _confirmDialogConfirmText = "Sí, Eliminar Definitivamente";

    [ObservableProperty]
    private bool _confirmDialogIsDanger = true;

    partial void OnConfirmDialogIsDangerChanged(bool value)
    {
        OnPropertyChanged(nameof(ConfirmDialogBorderBrush));
        OnPropertyChanged(nameof(ConfirmDialogHeaderBrush));
        OnPropertyChanged(nameof(ConfirmDialogIconBgBrush));
        OnPropertyChanged(nameof(ConfirmDialogSubtitleBrush));
    }

    public string ConfirmDialogBorderBrush => ConfirmDialogIsDanger ? "#EF4444" : "#0284C7";
    public string ConfirmDialogHeaderBrush => ConfirmDialogIsDanger ? "#F87171" : "#38BDF8";
    public string ConfirmDialogIconBgBrush => ConfirmDialogIsDanger ? "#3B1219" : "#0C4A6E";
    public string ConfirmDialogSubtitleBrush => ConfirmDialogIsDanger ? "#FCA5A5" : "#94A3B8";

    private Func<Task>? _pendingDeleteAction;
    private Action? _pendingCancelAction;

    // User info & Local Login Alias
    public string CurrentUserName => _authService.CurrentSession?.Username ?? "Usuario";
    public string CurrentUserEmail => _authService.CurrentSession?.Email ?? "";
    public string CurrentUserRole => _authService.CurrentSession?.RoleDisplayName ?? "Superadmin";
    public string CurrentRoleCode => _authService.CurrentSession?.Role ?? "O";
    public bool CanConfigureLocalAlias => !(_authService.CurrentSession?.IsMasterUser ?? false);

    [ObservableProperty]
    private string? _currentUserAlias;

    public bool HasCurrentUserAlias => !string.IsNullOrWhiteSpace(CurrentUserAlias);
    public string CurrentUserAliasTag => HasCurrentUserAlias ? $"({CurrentUserAlias})" : string.Empty;

    partial void OnCurrentUserAliasChanged(string? value)
    {
        OnPropertyChanged(nameof(HasCurrentUserAlias));
        OnPropertyChanged(nameof(CurrentUserAliasTag));
    }

    [ObservableProperty]
    private bool _isAliasModalVisible;

    [ObservableProperty]
    private string _aliasInputText = string.Empty;

    [ObservableProperty]
    private string? _aliasModalError;

    [RelayCommand]
    public async Task OpenAliasModalAsync()
    {
        AliasModalError = null;
        try
        {
            CurrentUserAlias = await _authService.GetCurrentUserAliasAsync();
        }
        catch { }
        AliasInputText = CurrentUserAlias ?? string.Empty;
        IsAliasModalVisible = true;
    }

    [RelayCommand]
    public async Task SaveUserAliasAsync()
    {
        AliasModalError = null;
        var (success, message) = await _authService.SaveCurrentUserAliasAsync(AliasInputText);
        if (!success)
        {
            AliasModalError = message;
            return;
        }

        CurrentUserAlias = AliasInputText.Trim();
        IsAliasModalVisible = false;
        StatusBanner = message;
        IsBannerVisible = true;
    }

    [RelayCommand]
    public async Task DeleteUserAliasAsync()
    {
        AliasModalError = null;
        await _authService.DeleteCurrentUserAliasAsync();
        CurrentUserAlias = null;
        AliasInputText = string.Empty;
        IsAliasModalVisible = false;
        StatusBanner = "Alias local eliminado. Podrás seguir accediendo con tu correo electrónico.";
        IsBannerVisible = true;
    }

    [RelayCommand]
    public void CloseAliasModal()
    {
        IsAliasModalVisible = false;
        AliasModalError = null;
    }

    // Table Counts
    [ObservableProperty]
    private int _senderistasCount;

    [ObservableProperty]
    private int _rutasCount;

    [ObservableProperty]
    private int _agrupacionesCount;

    [ObservableProperty]
    private int _invitacionesCount;

    [ObservableProperty]
    private int _participantesCount;

    [ObservableProperty]
    private int _frasesDificultadCount;

    [ObservableProperty]
    private int _requisitosSenderismoCount;

    [ObservableProperty]
    private int _reportesFaltaCount;

    [ObservableProperty]
    private int _pendingReportesCount;

    public bool HasPendingReportes => PendingReportesCount > 0;

    partial void OnPendingReportesCountChanged(int value)
    {
        OnPropertyChanged(nameof(HasPendingReportes));
    }

    public DashboardViewModel(
        IDataRepository repository,
        IAuthService authService,
        Action onLogout,
        ICloudinaryService? cloudinaryService = null,
        IAnalyticsService? analyticsService = null)
    {
        _repository = repository;
        _authService = authService;
        _onLogout = onLogout;
        _cloudinaryService = cloudinaryService ?? new CloudinaryService();
        _selectedSenderistaGroupMode = SenderistaGroupModeOptions[0];
        _selectedRutaDatePreset = RutaDatePresetOptions[0];
        _selectedRutaGroupMode = RutaGroupModeOptions[0];

        var resolvedAnalytics = analyticsService ?? new AnalyticsService(new SqliteCacheService());
        Analytics = new AnalyticsPanelViewModel(
            resolvedAnalytics,
            _repository,
            () => new SenderistaQueryCriteria
            {
                SearchText = SearchQuery,
                AgrupacionFilter = FilterSenderistaAgrupacion,
                NivelFilter = FilterSenderistaNivel,
                SexoFilter = FilterSenderistaSexo,
                RolFilter = FilterRole,
                GroupMode = SelectedSenderistaGroupMode?.Mode ?? SenderistaGroupMode.Ninguno,
                SelectedGroupPrimaryKey = _selectedSenderistaGroupPrimary,
                SelectedGroupSecondaryKey = _selectedSenderistaGroupSecondary
            },
            () => new RutaQueryCriteria
            {
                SearchText = SearchQuery,
                AgrupacionFilter = FilterRutaAgrupacion,
                DificultadFilter = FilterRutaDificultad,
                VisibilidadFilter = FilterRutaVisibilidad,
                DatePreset = SelectedRutaDatePreset?.Preset ?? RutaDatePreset.Todas,
                GroupMode = SelectedRutaGroupMode?.Mode ?? RutaGroupMode.Ninguno,
                SelectedGroupPrimaryKey = _selectedRutaGroupPrimary,
                SelectedGroupSecondaryKey = _selectedRutaGroupSecondary
            });

        ReporteWorkspace = new ReporteFaltaWorkspaceViewModel(
            _repository,
            _authService,
            _cloudinaryService,
            CleanupBlockedUserFutureActivitiesAsync,
            msg =>
            {
                StatusBanner = msg;
                IsBannerVisible = true;
            },
            async () =>
            {
                _allReportesFalta = await _repository.GetReportesFaltaAsync(false);
                ReportesFaltaCount = _allReportesFalta.Count;
                PendingReportesCount = _allReportesFalta.Count(r => string.Equals(r.Estado, "R", StringComparison.OrdinalIgnoreCase));
                if (CurrentTable == ActiveTable.ReportesFalta)
                {
                    ApplyCurrentFilter();
                }
            });

        _repository.OnSyncStatusChanged += status =>
        {
            StatusBanner = status;
            ConnectionState = _repository.IsOnline ? "En línea (PostgREST)" : "Modo Sin Conexión (SQLite)";
        };
    }

    public async Task InitializeAsync()
    {
        try
        {
            CurrentUserAlias = await _authService.GetCurrentUserAliasAsync();
        }
        catch { }

        try
        {
            _allAgrupaciones = await _repository.GetAgrupacionesAsync();
            RefreshAvailableAgrupaciones();
        }
        catch { }

        try
        {
            _allReportesFalta = await _repository.GetReportesFaltaAsync(false);
            ReportesFaltaCount = _allReportesFalta.Count;
            PendingReportesCount = _allReportesFalta.Count(r => string.Equals(r.Estado, "R", StringComparison.OrdinalIgnoreCase));
        }
        catch { }

        await LoadCurrentTableDataAsync();
    }

    private void RefreshAvailableAgrupaciones()
    {
        AvailableAgrupaciones.Clear();
        foreach (var ag in _allAgrupaciones)
        {
            AvailableAgrupaciones.Add(ag);
        }
        OnPropertyChanged(nameof(SelectedFormAgrupacion));
        ApplyCurrentFilter();
    }

    partial void OnSearchQueryChanged(string value)
    {
        OnPropertyChanged(nameof(HasActiveSenderistaFilters));
        OnPropertyChanged(nameof(HasActiveRutaFilters));
        if (CurrentTable == ActiveTable.Senderistas)
        {
            ScheduleDebouncedSenderistasQuery();
        }
        else if (CurrentTable == ActiveTable.Rutas)
        {
            ScheduleDebouncedRutasQuery();
        }
        else
        {
            ApplyCurrentFilter();
        }
    }

    partial void OnFilterRutaAgrupacionChanged(string value)
    {
        if (_isUpdatingRutaFilters) return;
        OnPropertyChanged(nameof(HasActiveRutaFilters));
        if (CurrentTable == ActiveTable.Rutas)
        {
            ResetSelectedRutaGroup();
            _ = RefreshRutasViewAsync();
        }
    }

    partial void OnFilterRutaDificultadChanged(string value)
    {
        if (_isUpdatingRutaFilters) return;
        OnPropertyChanged(nameof(HasActiveRutaFilters));
        if (CurrentTable == ActiveTable.Rutas)
        {
            ResetSelectedRutaGroup();
            _ = RefreshRutasViewAsync();
        }
    }

    partial void OnFilterRutaVisibilidadChanged(string value)
    {
        if (_isUpdatingRutaFilters) return;
        OnPropertyChanged(nameof(HasActiveRutaFilters));
        if (CurrentTable == ActiveTable.Rutas)
        {
            ResetSelectedRutaGroup();
            _ = RefreshRutasViewAsync();
        }
    }

    partial void OnSelectedRutaDatePresetChanged(RutaDatePresetOption? value)
    {
        if (_isUpdatingRutaFilters) return;
        OnPropertyChanged(nameof(HasActiveRutaFilters));
        if (CurrentTable == ActiveTable.Rutas)
        {
            ResetSelectedRutaGroup();
            _ = RefreshRutasViewAsync();
        }
    }

    partial void OnSelectedRutaGroupModeChanged(RutaGroupModeOption? value)
    {
        if (_isUpdatingRutaFilters) return;
        ResetSelectedRutaGroup();
        OnPropertyChanged(nameof(IsRutaGroupingActive));
        OnPropertyChanged(nameof(HasActiveRutaFilters));
        if (CurrentTable == ActiveTable.Rutas)
        {
            _ = RefreshRutasViewAsync();
        }
    }

    private void ResetSelectedRutaGroup()
    {
        _selectedRutaGroupPrimary = null;
        _selectedRutaGroupSecondary = null;
        _selectedRutaGroupLabel = null;
        OnPropertyChanged(nameof(RutaGroupDrilldownBanner));
    }

    [RelayCommand]
    public void SelectRutaGroup(RutaGroupSummary? group)
    {
        if (group == null) return;

        if (group.IsAllItem)
        {
            ResetSelectedRutaGroup();
        }
        else
        {
            _selectedRutaGroupPrimary = group.PrimaryKey;
            _selectedRutaGroupSecondary = group.SecondaryKey;
            _selectedRutaGroupLabel = string.IsNullOrWhiteSpace(group.SubLabel) ||
                                      group.SubLabel is "Dificultad oficial" or "Agrupación" or "Antigüedad de la ruta" or "Visibilidad"
                ? group.DisplayLabel
                : $"{group.DisplayLabel} → {group.SubLabel}";
        }

        OnPropertyChanged(nameof(RutaGroupDrilldownBanner));
        _ = RefreshRutasViewAsync();
    }

    [RelayCommand]
    public void ClearRutaFilters()
    {
        _isUpdatingRutaFilters = true;
        try
        {
            SearchQuery = string.Empty;
            FilterRutaAgrupacion = "Todas";
            FilterRutaDificultad = "Todas";
            FilterRutaVisibilidad = "Todas";
            SelectedRutaDatePreset = RutaDatePresetOptions[0];
            SelectedRutaGroupMode = RutaGroupModeOptions[0];
            ResetSelectedRutaGroup();
        }
        finally
        {
            _isUpdatingRutaFilters = false;
        }

        OnPropertyChanged(nameof(IsRutaGroupingActive));
        OnPropertyChanged(nameof(HasActiveRutaFilters));
        _ = RefreshRutasViewAsync();
    }

    private void ScheduleDebouncedRutasQuery()
    {
        try
        {
            _rutaSearchDebounceCts?.Cancel();
            _rutaSearchDebounceCts?.Dispose();
        }
        catch { }

        var cts = new System.Threading.CancellationTokenSource();
        _rutaSearchDebounceCts = cts;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(220, cts.Token);
                await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(async () =>
                {
                    if (!cts.IsCancellationRequested && CurrentTable == ActiveTable.Rutas)
                    {
                        await RefreshRutasViewAsync();
                    }
                });
            }
            catch (TaskCanceledException) { }
            catch { }
        });
    }

    private void RebuildRutaFilterOptions()
    {
        _isUpdatingRutaFilters = true;
        try
        {
            if (SelectedRutaDatePreset == null)
                SelectedRutaDatePreset = RutaDatePresetOptions[0];
            if (SelectedRutaGroupMode == null)
                SelectedRutaGroupMode = RutaGroupModeOptions[0];

            string prevAgrup = FilterRutaAgrupacion;
            var agrups = new List<string> { "Todas" };
            bool hasIndep = _allRutas.Any(r => Agrupacion.IsIndependentCode(r.Agrupacion));
            var distinctAgrups = _allRutas
                .Where(r => !Agrupacion.IsIndependentCode(r.Agrupacion))
                .Select(r => r.Agrupacion!.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, TextNormalizationHelper.InternationalComparer)
                .ToList();
            agrups.AddRange(distinctAgrups);
            if (hasIndep) agrups.Add($"Independiente ({Agrupacion.IndependentCode})");

            AvailableRutaAgrupacionFilters.Clear();
            foreach (var a in agrups) AvailableRutaAgrupacionFilters.Add(a);
            FilterRutaAgrupacion = agrups.Contains(prevAgrup, StringComparer.OrdinalIgnoreCase) ? prevAgrup : "Todas";
        }
        finally
        {
            _isUpdatingRutaFilters = false;
        }
    }

    public async Task RefreshRutasViewAsync()
    {
        long reqId = ++_rutaQuerySeq;
        try
        {
            var mode = SelectedRutaGroupMode?.Mode ?? RutaGroupMode.Ninguno;
            var preset = SelectedRutaDatePreset?.Preset ?? RutaDatePreset.Todas;
            var criteria = new RutaQueryCriteria
            {
                SearchText = SearchQuery,
                AgrupacionFilter = FilterRutaAgrupacion,
                DificultadFilter = FilterRutaDificultad,
                VisibilidadFilter = FilterRutaVisibilidad,
                DatePreset = preset,
                GroupMode = mode,
                SelectedGroupPrimaryKey = _selectedRutaGroupPrimary,
                SelectedGroupSecondaryKey = _selectedRutaGroupSecondary
            };

            var result = await _repository.QueryRutasLocalAsync(criteria);
            if (reqId != _rutaQuerySeq)
                return;

            RutasMatchingFacetsCount = result.TotalMatchingFacets;
            FilteredRutas = new ObservableCollection<Ruta>(result.Items);
            RutaGroups = new ObservableCollection<RutaGroupSummary>(result.Groups);

            if (!string.IsNullOrEmpty(_selectedRutaGroupPrimary) &&
                !result.Groups.Any(g => !g.IsAllItem && g.IsSelected))
            {
                ResetSelectedRutaGroup();
                var fallback = await _repository.QueryRutasLocalAsync(new RutaQueryCriteria
                {
                    SearchText = criteria.SearchText,
                    AgrupacionFilter = criteria.AgrupacionFilter,
                    DificultadFilter = criteria.DificultadFilter,
                    VisibilidadFilter = criteria.VisibilidadFilter,
                    DatePreset = criteria.DatePreset,
                    GroupMode = criteria.GroupMode
                });
                if (reqId == _rutaQuerySeq)
                {
                    RutasMatchingFacetsCount = fallback.TotalMatchingFacets;
                    FilteredRutas = new ObservableCollection<Ruta>(fallback.Items);
                    RutaGroups = new ObservableCollection<RutaGroupSummary>(fallback.Groups);
                }
            }

            OnPropertyChanged(nameof(RutaGroupDrilldownBanner));
            UpdateNavigationState();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error en RefreshRutasViewAsync: {ex.Message}");
        }
    }

    partial void OnFilterRoleChanged(string value)
    {
        if (_isUpdatingSenderistaFilters) return;
        OnPropertyChanged(nameof(HasActiveSenderistaFilters));
        if (CurrentTable == ActiveTable.Senderistas)
        {
            ResetSelectedSenderistaGroup();
            _ = RefreshSenderistasViewAsync();
        }
    }

    partial void OnFilterSenderistaAgrupacionChanged(string value)
    {
        if (_isUpdatingSenderistaFilters) return;
        OnPropertyChanged(nameof(HasActiveSenderistaFilters));
        if (CurrentTable == ActiveTable.Senderistas)
        {
            ResetSelectedSenderistaGroup();
            _ = RefreshSenderistasViewAsync();
        }
    }

    partial void OnFilterSenderistaNivelChanged(string value)
    {
        if (_isUpdatingSenderistaFilters) return;
        OnPropertyChanged(nameof(HasActiveSenderistaFilters));
        if (CurrentTable == ActiveTable.Senderistas)
        {
            ResetSelectedSenderistaGroup();
            _ = RefreshSenderistasViewAsync();
        }
    }

    partial void OnFilterSenderistaSexoChanged(string value)
    {
        if (_isUpdatingSenderistaFilters) return;
        OnPropertyChanged(nameof(HasActiveSenderistaFilters));
        if (CurrentTable == ActiveTable.Senderistas)
        {
            ResetSelectedSenderistaGroup();
            _ = RefreshSenderistasViewAsync();
        }
    }

    partial void OnSelectedSenderistaGroupModeChanged(SenderistaGroupModeOption? value)
    {
        if (_isUpdatingSenderistaFilters) return;
        ResetSelectedSenderistaGroup();
        OnPropertyChanged(nameof(IsSenderistaGroupingActive));
        OnPropertyChanged(nameof(HasActiveSenderistaFilters));
        if (CurrentTable == ActiveTable.Senderistas)
        {
            _ = RefreshSenderistasViewAsync();
        }
    }

    private void ResetSelectedSenderistaGroup()
    {
        _selectedSenderistaGroupPrimary = null;
        _selectedSenderistaGroupSecondary = null;
        _selectedSenderistaGroupLabel = null;
        OnPropertyChanged(nameof(SenderistaGroupDrilldownBanner));
    }

    [RelayCommand]
    public void SelectSenderistaGroup(SenderistaGroupSummary? group)
    {
        if (group == null) return;

        if (group.IsAllItem)
        {
            ResetSelectedSenderistaGroup();
        }
        else
        {
            _selectedSenderistaGroupPrimary = group.PrimaryKey;
            _selectedSenderistaGroupSecondary = group.SecondaryKey;
            _selectedSenderistaGroupLabel = string.IsNullOrWhiteSpace(group.SubLabel) ||
                                           group.SubLabel is "Nivel de senderista" or "Sexo" or "Agrupación" or "Rol de usuario"
                ? group.DisplayLabel
                : $"{group.DisplayLabel} → {group.SubLabel}";
        }

        OnPropertyChanged(nameof(SenderistaGroupDrilldownBanner));
        _ = RefreshSenderistasViewAsync();
    }

    [RelayCommand]
    public void ClearSenderistaFilters()
    {
        _isUpdatingSenderistaFilters = true;
        try
        {
            SearchQuery = string.Empty;
            FilterRole = "Todos";
            FilterSenderistaAgrupacion = "Todas";
            FilterSenderistaNivel = "Todos";
            FilterSenderistaSexo = "Todos";
            SelectedSenderistaGroupMode = SenderistaGroupModeOptions[0];
            ResetSelectedSenderistaGroup();
        }
        finally
        {
            _isUpdatingSenderistaFilters = false;
        }

        OnPropertyChanged(nameof(IsSenderistaGroupingActive));
        OnPropertyChanged(nameof(HasActiveSenderistaFilters));
        _ = RefreshSenderistasViewAsync();
    }

    private void ScheduleDebouncedSenderistasQuery()
    {
        try
        {
            _senderistaSearchDebounceCts?.Cancel();
            _senderistaSearchDebounceCts?.Dispose();
        }
        catch { }

        var cts = new System.Threading.CancellationTokenSource();
        _senderistaSearchDebounceCts = cts;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(220, cts.Token);
                await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(async () =>
                {
                    if (!cts.IsCancellationRequested && CurrentTable == ActiveTable.Senderistas)
                    {
                        await RefreshSenderistasViewAsync();
                    }
                });
            }
            catch (TaskCanceledException) { }
            catch { }
        });
    }

    private void RebuildSenderistaFilterOptions()
    {
        _isUpdatingSenderistaFilters = true;
        try
        {
            if (SelectedSenderistaGroupMode == null)
                SelectedSenderistaGroupMode = SenderistaGroupModeOptions[0];

            // Agrupaciones presentes
            string prevAgrup = FilterSenderistaAgrupacion;
            var agrups = new List<string> { "Todas" };
            bool hasIndep = _allSenderistas.Any(s => Agrupacion.IsIndependentCode(s.IdAgrupacion));
            var distinctAgrups = _allSenderistas
                .Where(s => !Agrupacion.IsIndependentCode(s.IdAgrupacion))
                .Select(s => s.IdAgrupacion!.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, TextNormalizationHelper.InternationalComparer)
                .ToList();
            agrups.AddRange(distinctAgrups);
            if (hasIndep) agrups.Add($"Independiente ({Agrupacion.IndependentCode})");

            AvailableSenderistaAgrupacionFilters.Clear();
            foreach (var a in agrups) AvailableSenderistaAgrupacionFilters.Add(a);
            FilterSenderistaAgrupacion = agrups.Contains(prevAgrup, StringComparer.OrdinalIgnoreCase) ? prevAgrup : "Todas";

            // Niveles presentes
            string prevNivel = FilterSenderistaNivel;
            var niveles = new List<string> { "Todos" };
            bool hasEmptyNivel = _allSenderistas.Any(s => string.IsNullOrWhiteSpace(s.NivelSenderista));
            var distinctNiveles = _allSenderistas
                .Where(s => !string.IsNullOrWhiteSpace(s.NivelSenderista))
                .Select(s => TextNormalizationHelper.FormatNivelDisplay(s.NivelSenderista))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, TextNormalizationHelper.InternationalComparer)
                .ToList();
            niveles.AddRange(distinctNiveles);
            if (hasEmptyNivel) niveles.Add("Sin nivel");

            AvailableSenderistaNivelFilters.Clear();
            foreach (var n in niveles) AvailableSenderistaNivelFilters.Add(n);
            FilterSenderistaNivel = niveles.Contains(prevNivel, StringComparer.OrdinalIgnoreCase) ? prevNivel : "Todos";

            // Sexos presentes
            string prevSexo = FilterSenderistaSexo;
            var sexos = new List<string> { "Todos" };
            bool hasEmptySexo = _allSenderistas.Any(s => string.IsNullOrWhiteSpace(s.Sexo));
            var distinctSexos = _allSenderistas
                .Where(s => !string.IsNullOrWhiteSpace(s.Sexo))
                .Select(s => s.Sexo!.Trim().ToUpperInvariant())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToList();
            foreach (var sx in new[] { "M", "F" })
            {
                if (!distinctSexos.Contains(sx, StringComparer.OrdinalIgnoreCase))
                    distinctSexos.Add(sx);
            }
            sexos.AddRange(distinctSexos);
            if (hasEmptySexo) sexos.Add("Sin especificar");

            AvailableSenderistaSexoFilters.Clear();
            foreach (var sx in sexos) AvailableSenderistaSexoFilters.Add(sx);
            FilterSenderistaSexo = sexos.Contains(prevSexo, StringComparer.OrdinalIgnoreCase) ? prevSexo : "Todos";

            // Roles presentes (incluye O, A, G, S y cualquier rol atípico como '?')
            string prevRol = FilterRole;
            var roles = new List<string> { "Todos", "O", "A", "G", "S" };
            foreach (var extraRol in _allSenderistas
                .Where(s => !string.IsNullOrWhiteSpace(s.Rol))
                .Select(s => s.Rol.Trim().ToUpperInvariant())
                .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!roles.Contains(extraRol, StringComparer.OrdinalIgnoreCase))
                    roles.Add(extraRol);
            }
            AvailableSenderistaRolFilters.Clear();
            foreach (var r in roles) AvailableSenderistaRolFilters.Add(r);
            FilterRole = roles.Contains(prevRol, StringComparer.OrdinalIgnoreCase) ? prevRol : "Todos";
        }
        finally
        {
            _isUpdatingSenderistaFilters = false;
        }
    }

    public async Task RefreshSenderistasViewAsync()
    {
        long reqId = ++_senderistaQuerySeq;
        try
        {
            var mode = SelectedSenderistaGroupMode?.Mode ?? SenderistaGroupMode.Ninguno;
            var criteria = new SenderistaQueryCriteria
            {
                SearchText = SearchQuery,
                AgrupacionFilter = FilterSenderistaAgrupacion,
                NivelFilter = FilterSenderistaNivel,
                SexoFilter = FilterSenderistaSexo,
                RolFilter = FilterRole,
                GroupMode = mode,
                SelectedGroupPrimaryKey = _selectedSenderistaGroupPrimary,
                SelectedGroupSecondaryKey = _selectedSenderistaGroupSecondary
            };

            var result = await _repository.QuerySenderistasLocalAsync(criteria);
            if (reqId != _senderistaQuerySeq)
                return; // Descartar resultados obsoletos si ya llegó una consulta más reciente

            SenderistasMatchingFacetsCount = result.TotalMatchingFacets;
            FilteredSenderistas = new ObservableCollection<Senderista>(result.Items);
            SenderistaGroups = new ObservableCollection<SenderistaGroupSummary>(result.Groups);

            // Si el grupo que estaba seleccionado quedó vacío tras cambiar filtros, volver a "Todos"
            if (!string.IsNullOrEmpty(_selectedSenderistaGroupPrimary) &&
                !result.Groups.Any(g => !g.IsAllItem && g.IsSelected))
            {
                ResetSelectedSenderistaGroup();
                var fallback = await _repository.QuerySenderistasLocalAsync(new SenderistaQueryCriteria
                {
                    SearchText = criteria.SearchText,
                    AgrupacionFilter = criteria.AgrupacionFilter,
                    NivelFilter = criteria.NivelFilter,
                    SexoFilter = criteria.SexoFilter,
                    RolFilter = criteria.RolFilter,
                    GroupMode = criteria.GroupMode
                });
                if (reqId == _senderistaQuerySeq)
                {
                    SenderistasMatchingFacetsCount = fallback.TotalMatchingFacets;
                    FilteredSenderistas = new ObservableCollection<Senderista>(fallback.Items);
                    SenderistaGroups = new ObservableCollection<SenderistaGroupSummary>(fallback.Groups);
                }
            }

            OnPropertyChanged(nameof(SenderistaGroupDrilldownBanner));
            UpdateNavigationState();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error en RefreshSenderistasViewAsync: {ex.Message}");
        }
    }

    public IReadOnlyList<string> AvailableFraseCategorias => FraseDificultad.CategoriasOficiales;

    [ObservableProperty]
    private string _filterFraseCategoria = "Todas";

    partial void OnFilterFraseCategoriaChanged(string value)
    {
        ApplyCurrentFilter();
    }

    [RelayCommand]
    public void SetFraseCategoriaFilter(string categoria)
    {
        if (!string.IsNullOrWhiteSpace(categoria))
        {
            FilterFraseCategoria = categoria;
        }
    }

    public string SelectedFormFraseCategoria
    {
        get => FraseDificultad.CategoriasOficiales.FirstOrDefault(c =>
                   string.Equals(c, FormFraseDificultad?.Dificultad, StringComparison.OrdinalIgnoreCase))
               ?? "Principiante";
        set
        {
            if (FormFraseDificultad != null && !string.IsNullOrWhiteSpace(value))
            {
                if (!string.Equals(FormFraseDificultad.Dificultad, value, StringComparison.OrdinalIgnoreCase))
                {
                    FormFraseDificultad.Dificultad = value;
                    if (IsNewRecord)
                    {
                        FormFraseDificultad.Id = GenerateNextFraseId(value);
                    }
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(FormTitle));
                }
            }
        }
    }

    public string GenerateNextFraseId(string? categoria)
    {
        string prefix = FraseDificultad.GetPrefixForCategoria(categoria);
        int maxNum = 0;
        foreach (var f in _allFrasesDificultad)
        {
            if (string.IsNullOrWhiteSpace(f.Id)) continue;
            string id = f.Id.Trim();
            if (id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(id.Substring(prefix.Length), out int num) &&
                num > maxNum)
            {
                maxNum = num;
            }
        }
        return $"{prefix}{maxNum + 1}";
    }

    public bool CanCreateNew => CurrentTable == ActiveTable.Agrupaciones || CurrentTable == ActiveTable.FrasesDificultad;

    public bool IsRequisitosWorkspaceActive => CurrentTable == ActiveTable.RequisitosSenderismo;

    private RequisitoSenderismo? _requisitoBaseline;
    private RequisitoSenderismo? _subscribedFormRequisito;
    private RequisitoSenderismo? _pendingSwitchRequisito;
    private bool _pendingSwitchToNewRequisito;

    [ObservableProperty]
    private bool _hasUnsavedRequisitosChanges;

    [ObservableProperty]
    private bool _hasPendingSwitchRequisito;

    [ObservableProperty]
    private string _pendingSwitchRequisitoMessage = string.Empty;

    partial void OnFormRequisitoSenderismoChanged(RequisitoSenderismo value)
    {
        if (_subscribedFormRequisito != null)
        {
            _subscribedFormRequisito.PropertyChanged -= OnFormRequisitoPropertyChanged;
        }

        _subscribedFormRequisito = value;
        if (_subscribedFormRequisito != null)
        {
            _subscribedFormRequisito.PropertyChanged += OnFormRequisitoPropertyChanged;
        }
    }

    private void OnFormRequisitoPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(RequisitoSenderismo.Id)
            or nameof(RequisitoSenderismo.NivelCodigo)
            or nameof(RequisitoSenderismo.NivelNombre)
            or nameof(RequisitoSenderismo.DescripcionTerreno)
            or nameof(RequisitoSenderismo.EquipoRequerido))
        {
            RecalculateRequisitosDirty();
        }
    }

    private void RecalculateRequisitosDirty()
    {
        if (_requisitoBaseline == null || FormRequisitoSenderismo == null)
        {
            HasUnsavedRequisitosChanges = false;
            return;
        }

        HasUnsavedRequisitosChanges =
            !string.Equals(FormRequisitoSenderismo.Id ?? string.Empty, _requisitoBaseline.Id ?? string.Empty, StringComparison.Ordinal) ||
            !string.Equals(FormRequisitoSenderismo.NivelCodigo ?? string.Empty, _requisitoBaseline.NivelCodigo ?? string.Empty, StringComparison.Ordinal) ||
            !string.Equals(FormRequisitoSenderismo.NivelNombre ?? string.Empty, _requisitoBaseline.NivelNombre ?? string.Empty, StringComparison.Ordinal) ||
            !string.Equals(FormRequisitoSenderismo.DescripcionTerreno ?? string.Empty, _requisitoBaseline.DescripcionTerreno ?? string.Empty, StringComparison.Ordinal) ||
            !string.Equals(FormRequisitoSenderismo.EquipoRequerido ?? string.Empty, _requisitoBaseline.EquipoRequerido ?? string.Empty, StringComparison.Ordinal);
    }

    private void SyncRequisitoTabSelectionState()
    {
        string? activeId = IsNewRecord ? null : SelectedRequisitoSenderismo?.Id;
        foreach (var item in FilteredRequisitosSenderismo)
        {
            item.IsSelectedTab = !string.IsNullOrEmpty(activeId) &&
                                 string.Equals(item.Id, activeId, StringComparison.OrdinalIgnoreCase);
        }
    }

    private void ApplyRequisitoSelection(RequisitoSenderismo level)
    {
        HasPendingSwitchRequisito = false;
        _pendingSwitchRequisito = null;
        _pendingSwitchToNewRequisito = false;
        IsNewRecord = false;
        SelectedRequisitoSenderismo = level;
        FormRequisitoSenderismo = level.Clone();
        _requisitoBaseline = level.Clone();
        HasUnsavedRequisitosChanges = false;
        SyncRequisitoTabSelectionState();
        UpdateNavigationState();
    }

    private void StartNewRequisitoLevel()
    {
        HasPendingSwitchRequisito = false;
        _pendingSwitchRequisito = null;
        _pendingSwitchToNewRequisito = false;

        int maxId = 0;
        foreach (var r in _allRequisitosSenderismo)
        {
            if (int.TryParse(r.Id, out int n) && n > maxId)
                maxId = n;
        }

        var draft = new RequisitoSenderismo
        {
            Id = (maxId + 1).ToString(),
            NivelCodigo = string.Empty,
            NivelNombre = string.Empty,
            DescripcionTerreno = string.Empty,
            EquipoRequerido = "*CALZADO Y VESTIMENTA:*\n- \n\n*HIDRATACIÓN:*\n- \n\n*ALIMENTACIÓN:*\n- \n\n*EQUIPO BÁSICO Y SEGURIDAD:*\n- "
        };

        IsNewRecord = true;
        SelectedRequisitoSenderismo = null;
        FormRequisitoSenderismo = draft;
        _requisitoBaseline = draft.Clone();
        HasUnsavedRequisitosChanges = false;
        SyncRequisitoTabSelectionState();
        UpdateNavigationState();
        StatusBanner = $"Nuevo nivel (ID {draft.Id}) listo para capturar. Completa Código, Nombre y Equipo y pulsa Guardar.";
        IsBannerVisible = true;
    }

    [RelayCommand]
    public void SelectRequisitoLevel(RequisitoSenderismo? level)
    {
        if (level == null) return;
        if (!IsNewRecord && SelectedRequisitoSenderismo != null &&
            string.Equals(SelectedRequisitoSenderismo.Id, level.Id, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (HasUnsavedRequisitosChanges)
        {
            _pendingSwitchRequisito = level;
            _pendingSwitchToNewRequisito = false;
            string currentLabel = !string.IsNullOrWhiteSpace(FormRequisitoSenderismo.NivelNombre)
                ? FormRequisitoSenderismo.NivelNombre
                : (!string.IsNullOrWhiteSpace(FormRequisitoSenderismo.NivelCodigo) ? FormRequisitoSenderismo.NivelCodigo : "el nivel actual");
            PendingSwitchRequisitoMessage = $"Tienes cambios sin guardar en '{currentLabel}'. ¿Guardar antes de cambiar a '{level.NivelButtonCaption}'?";
            HasPendingSwitchRequisito = true;
            return;
        }

        ApplyRequisitoSelection(level);
    }

    [RelayCommand]
    public void CreateNewRequisitoLevel()
    {
        if (HasUnsavedRequisitosChanges)
        {
            _pendingSwitchRequisito = null;
            _pendingSwitchToNewRequisito = true;
            string currentLabel = !string.IsNullOrWhiteSpace(FormRequisitoSenderismo.NivelNombre)
                ? FormRequisitoSenderismo.NivelNombre
                : "el nivel actual";
            PendingSwitchRequisitoMessage = $"Tienes cambios sin guardar en '{currentLabel}'. ¿Guardar antes de crear un nuevo nivel?";
            HasPendingSwitchRequisito = true;
            return;
        }

        StartNewRequisitoLevel();
    }

    [RelayCommand]
    public async Task SaveAndContinueRequisitoSwitchAsync()
    {
        var target = _pendingSwitchRequisito;
        bool toNew = _pendingSwitchToNewRequisito;

        await SaveFormAsync();

        if (!HasUnsavedRequisitosChanges)
        {
            if (toNew)
            {
                StartNewRequisitoLevel();
            }
            else if (target != null)
            {
                var refreshed = FilteredRequisitosSenderismo.FirstOrDefault(r => string.Equals(r.Id, target.Id, StringComparison.OrdinalIgnoreCase));
                if (refreshed != null)
                    ApplyRequisitoSelection(refreshed);
            }
        }
    }

    [RelayCommand]
    public void DiscardAndContinueRequisitoSwitch()
    {
        var target = _pendingSwitchRequisito;
        bool toNew = _pendingSwitchToNewRequisito;
        HasUnsavedRequisitosChanges = false;
        HasPendingSwitchRequisito = false;

        if (toNew)
            StartNewRequisitoLevel();
        else if (target != null)
            ApplyRequisitoSelection(target);
    }

    [RelayCommand]
    public void CancelRequisitoSwitch()
    {
        _pendingSwitchRequisito = null;
        _pendingSwitchToNewRequisito = false;
        HasPendingSwitchRequisito = false;
    }

    partial void OnCurrentTableChanged(ActiveTable value)
    {
        SearchQuery = string.Empty;
        IsNewRecord = false;
        HasUnsavedRequisitosChanges = false;
        HasPendingSwitchRequisito = false;
        _pendingSwitchRequisito = null;
        _pendingSwitchToNewRequisito = false;
        SelectedSenderista = null;
        SelectedRuta = null;
        SelectedAgrupacion = null;
        SelectedInvitacion = null;
        SelectedParticipante = null;
        SelectedFraseDificultad = null;
        SelectedRequisitoSenderismo = null;
        SelectedReporteFalta = null;
        SelectedTabIndex = 0; // Regresar a Grid al cambiar de tabla
        OnPropertyChanged(nameof(CanCreateNew));
        OnPropertyChanged(nameof(IsRequisitosWorkspaceActive));
        OnPropertyChanged(nameof(CanShowAnalyticsTab));
        OnPropertyChanged(nameof(FormTitle));
        UpdateNavigationState();
        _ = LoadCurrentTableDataAsync();
    }

    partial void OnSelectedSenderistaChanged(Senderista? value)
    {
        if (value != null)
        {
            _isInternalRoleUpdate = true;
            try
            {
                FormSenderista = value.Clone();
                _originalSenderistaRole = FormSenderista.Rol ?? "S";
                _originalSenderistaIdAgrupacion = FormSenderista.IdAgrupacion;
                IsNewRecord = false;
                OnPropertyChanged(nameof(SelectedRoleOption));
                OnPropertyChanged(nameof(SelectedFormAgrupacion));
            }
            finally
            {
                _isInternalRoleUpdate = false;
            }
            NotifySenderistaRoleSecurityProperties();
        }
        UpdateNavigationState();
    }

    partial void OnSelectedRutaChanged(Ruta? value)
    {
        if (value != null)
        {
            FormRuta = value.Clone();
            IsNewRecord = false;
            OnPropertyChanged(nameof(SelectedFormRutaAgrupacion));
            if (string.IsNullOrWhiteSpace(FormRuta.DatosEncriptados))
            {
                _ = LoadRutaDatosEncriptadosLazyAsync(FormRuta);
            }
            else
            {
                LoadRouteDetails(FormRuta);
            }
        }
        else
        {
            LoadRouteDetails(null);
        }
        UpdateNavigationState();
    }

    private async Task LoadRutaDatosEncriptadosLazyAsync(Ruta targetRuta)
    {
        long seq = ++_rutaDetailsLoadSeq;
        try
        {
            string? blob = await _repository.GetRutaDatosEncriptadosAsync(targetRuta.Id);
            if (seq != _rutaDetailsLoadSeq || FormRuta == null || !string.Equals(FormRuta.Id, targetRuta.Id, StringComparison.OrdinalIgnoreCase))
                return;

            if (!string.IsNullOrWhiteSpace(blob))
            {
                FormRuta.DatosEncriptados = blob;
                if (SelectedRuta != null && string.Equals(SelectedRuta.Id, targetRuta.Id, StringComparison.OrdinalIgnoreCase))
                {
                    SelectedRuta.DatosEncriptados = blob;
                }
            }
            LoadRouteDetails(FormRuta);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[DashboardViewModel] Error en carga perezosa de ruta {targetRuta.Id}: {ex.Message}");
        }
    }

    partial void OnFormRutaChanged(Ruta value)
    {
        OnPropertyChanged(nameof(SelectedFormRutaAgrupacion));
        OnPropertyChanged(nameof(FormTitle));
        LoadRouteDetails(value);
    }

    private void LoadRouteDetails(Ruta? ruta)
    {
        CurrentPuntoItems.Clear();
        if (ruta == null || string.IsNullOrWhiteSpace(ruta.DatosEncriptados))
        {
            CurrentRouteDetails = new DetallesRuta();
            return;
        }

        try
        {
            string decrypted = CryptoService.DecryptString(ruta.DatosEncriptados);
            var details = CryptoService.ParseRouteDetails(decrypted);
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
        catch (Exception ex)
        {
            Console.WriteLine($"[DashboardViewModel] Error al cargar detalles de la ruta: {ex.Message}");
            CurrentRouteDetails = new DetallesRuta();
        }
    }

    public Action<PuntoRuta>? RequestCenterMapOnPunto { get; set; }

    [RelayCommand]
    public void FocusMapOnPunto(PuntoRutaItem? item)
    {
        if (item == null) return;
        RouteBookTabIndex = 1; // Cambiar automáticamente a la pestaña Recorrido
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

    [RelayCommand]
    public void RequestPointAction(PuntoRutaItem? item)
    {
        if (item == null) return;
        TargetPointItem = item;
        IsMotiveInputVisible = false;
        RemovalMotiveText = string.Empty;
        PointActionDialogTitle = $"Gestión del Punto #{item.Indice}";
        PointActionDialogSubtitle = $"Coordenadas: {item.CoordenadasFormateadas}";
        IsPointActionDialogVisible = true;
    }

    [RelayCommand]
    public void RequestDeletePunto(PuntoRutaItem? item)
    {
        if (item == null) return;
        TargetPointItem = item;
        IsMotiveInputVisible = false;
        RemovalMotiveText = string.Empty;
        PointActionDialogTitle = $"¿Eliminar Punto #{item.Indice}?";
        PointActionDialogSubtitle = "Se mantendrá la traza GPS para seguir el camino sin alteraciones.";
        IsPointActionDialogVisible = true;
    }

    [RelayCommand]
    public void OpenMotiveInput()
    {
        IsMotiveInputVisible = true;
        if (string.IsNullOrWhiteSpace(RemovalMotiveText))
        {
            RemovalMotiveText = "Fotografía no representativa del camino o sendero";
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
        RemovalMotiveText = string.Empty;
    }

    [RelayCommand]
    public async Task ConfirmDeletePointKeepTrazaAsync()
    {
        var item = TargetPointItem;
        if (item == null || CurrentRouteDetails == null || FormRuta == null)
        {
            IsPointActionDialogVisible = false;
            return;
        }

        try
        {
            int oldIndex = item.Indice;
            CurrentRouteDetails.Puntos.Remove(item.Punto);
            CurrentRouteDetails.Puntos = new List<PuntoRuta>(CurrentRouteDetails.Puntos);

            CurrentPuntoItems.Clear();
            for (int i = 0; i < CurrentRouteDetails.Puntos.Count; i++)
            {
                CurrentPuntoItems.Add(new PuntoRutaItem(
                    CurrentRouteDetails.Puntos[i],
                    i + 1,
                    OpenPhotoViewer,
                    RequestPointAction,
                    FocusMapOnPunto,
                    RequestDeletePunto,
                    canEditAsOwner: IsOwnerRole,
                    onSavePuntoToCloud: SavePuntoChangesToCloudAsync));
            }

            OnPropertyChanged(nameof(CurrentRouteDetails));
            OnPropertyChanged(nameof(CurrentPuntoItems));

            if (IsPhotoViewerOpen && CurrentViewingPhotoPoint == item)
            {
                ClosePhotoViewer();
            }

            IsPointActionDialogVisible = false;
            await SaveRouteDetailsAndStayInFormAsync($"Punto #{oldIndex} eliminado (traza GPS conservada)");
        }
        catch (Exception ex)
        {
            StatusBanner = $"Error al eliminar punto: {ex.Message}";
            IsBannerVisible = true;
        }
    }

    [RelayCommand]
    public async Task ConfirmReplacePhotoWithMotiveAsync()
    {
        var item = TargetPointItem;
        if (item == null || CurrentRouteDetails == null || FormRuta == null)
        {
            IsPointActionDialogVisible = false;
            return;
        }

        try
        {
            string motivo = string.IsNullOrWhiteSpace(RemovalMotiveText)
                ? "Fotografía retirada por moderación"
                : RemovalMotiveText.Trim();

            string puntoInfo = $"Punto #{item.Indice} ({item.CoordenadasTexto})";
            byte[] jpgBytes = ImageGeneratorService.GenerateMotiveJpgBytes(motivo, puntoInfo);

            StatusBanner = "Subiendo imagen de moderación a Cloudinary...";
            IsBannerVisible = true;

            string cleanRouteId = (FormRuta.Id ?? "RUTA").Trim();
            int pointId = item.Punto.Id > 0 ? item.Punto.Id : item.Indice;
            long ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            string publicId = $"{cleanRouteId}_{pointId}_motivo_{ts}";

            string? cloudUrl = await _cloudinaryService.UploadImageAsync(jpgBytes, publicId, "rutas_senderismo");
            if (string.IsNullOrWhiteSpace(cloudUrl))
            {
                StatusBanner = "Error: No se pudo subir el archivo JPG a Cloudinary. Verifique su conexión a internet.";
                IsBannerVisible = true;
                return;
            }

            item.Punto.FotoPath = cloudUrl;

            using (var ms = new MemoryStream(jpgBytes))
            {
                item.FotoBitmap = new Avalonia.Media.Imaging.Bitmap(ms);
            }
            item.NotifyFotoChanged();

            if (CurrentViewingPhotoPoint == item)
            {
                CurrentViewingPhotoPoint.FotoBitmap = item.FotoBitmap;
            }

            IsPointActionDialogVisible = false;
            IsMotiveInputVisible = false;
            await SaveRouteDetailsAndStayInFormAsync($"Fotografía del Punto #{item.Indice} sustituida por motivo: \"{motivo}\" (Cloudinary JPG)");
        }
        catch (Exception ex)
        {
            StatusBanner = $"Error al sustituir fotografía: {ex.Message}";
            IsBannerVisible = true;
        }
    }

    private async Task SaveRouteDetailsAndStayInFormAsync(string actionSummary)
    {
        if (FormRuta == null || CurrentRouteDetails == null) return;

        try
        {
            IsLoading = true;

            // 1. Serializar y encriptar detalles de la ruta (incluyendo el objeto 'ruta' para compatibilidad total con la app senderista)
            string json = CryptoService.SerializeRouteDetails(CurrentRouteDetails, FormRuta);
            string encrypted = CryptoService.EncryptString(json);
            FormRuta.DatosEncriptados = encrypted;

            // 2. Sincronizar en memoria en _allRutas y SelectedRuta
            var existingRuta = _allRutas.FirstOrDefault(r => string.Equals(r.Id, FormRuta.Id, StringComparison.OrdinalIgnoreCase));
            if (existingRuta != null)
            {
                existingRuta.DatosEncriptados = encrypted;
                existingRuta.Agrupacion = FormRuta.Agrupacion;
                existingRuta.Nombre = FormRuta.Nombre;
            }
            if (SelectedRuta != null && string.Equals(SelectedRuta.Id, FormRuta.Id, StringComparison.OrdinalIgnoreCase))
            {
                SelectedRuta.DatosEncriptados = encrypted;
                SelectedRuta.Agrupacion = FormRuta.Agrupacion;
            }

            // 3. Persistir a PostgreSQL (vía PATCH) y a SQLite (vía Upsert)
            bool apiSaved = await _repository.SaveRutaAsync(existingRuta ?? FormRuta);

            // 4. Asegurar que permanecemos en la Ficha / Formulario de la Ruta
            SelectedTabIndex = 1;

            StatusBanner = apiSaved
                ? $"{actionSummary} • Sincronizado en PostgreSQL (Neon Cloud) y SQLite."
                : $"{actionSummary} • Guardado en caché local SQLite (sin conexión API).";
            IsBannerVisible = true;
        }
        catch (Exception ex)
        {
            StatusBanner = $"Error al sincronizar ruta: {ex.Message}";
            IsBannerVisible = true;
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task<bool> UploadPendingRotatedPhotoIfAnyAsync(PuntoRutaItem item)
    {
        if (!item.HasPendingPhotoRotation || item.WorkingPhotoBytes == null || FormRuta == null)
            return true;

        StatusBanner = $"Subiendo fotografía girada del Punto #{item.Indice} a Cloudinary...";
        IsBannerVisible = true;

        byte[] rotatedBytes = item.WorkingPhotoBytes;
        string cleanRouteId = (FormRuta.Id ?? "RUTA").Trim();
        int pointId = item.Punto.Id > 0 ? item.Punto.Id : item.Indice;
        long ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        string publicId = $"{cleanRouteId}_{pointId}_rot_{ts}";

        string? cloudUrl = await _cloudinaryService.UploadImageAsync(rotatedBytes, publicId, "rutas_senderismo");
        if (string.IsNullOrWhiteSpace(cloudUrl))
        {
            StatusBanner = $"Error: No se pudo subir la foto girada del Punto #{item.Indice} a Cloudinary. Verifique su conexión.";
            IsBannerVisible = true;
            return false;
        }

        item.MarkCloudSynced(cloudUrl, item.FotoBitmap, rotatedBytes);
        return true;
    }

    public async Task SavePuntoChangesToCloudAsync(PuntoRutaItem? item)
    {
        if (item == null || FormRuta == null || CurrentRouteDetails == null) return;
        if (!IsOwnerRole)
        {
            StatusBanner = "Acceso denegado: Solo usuarios con rol Owner ('O') pueden modificar descripciones o girar fotografías.";
            IsBannerVisible = true;
            return;
        }

        IsLoading = true;
        try
        {
            bool hadRotation = item.HasPendingPhotoRotation;
            bool hadDesc = item.HasPendingDescriptionChange;

            if (hadRotation)
            {
                bool uploaded = await UploadPendingRotatedPhotoIfAnyAsync(item);
                if (!uploaded) return;
            }
            else
            {
                item.MarkCloudSynced();
            }

            string summary = (hadRotation, hadDesc) switch
            {
                (true, true) => $"Foto girada y descripción del Punto #{item.Indice} actualizadas en la nube",
                (true, false) => $"Foto girada del Punto #{item.Indice} actualizada en Cloudinary y BD",
                _ => $"Descripción del Punto #{item.Indice} actualizada en la nube"
            };

            await SaveRouteDetailsAndStayInFormAsync(summary);
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    public async Task SaveCurrentRouteAsync()
    {
        if (IsOwnerRole)
        {
            foreach (var p in CurrentPuntoItems)
            {
                if (p.HasPendingPhotoRotation)
                {
                    bool uploaded = await UploadPendingRotatedPhotoIfAnyAsync(p);
                    if (!uploaded) return;
                }
                else if (p.HasPendingDescriptionChange)
                {
                    p.MarkCloudSynced();
                }
            }
        }
        await SaveRouteDetailsAndStayInFormAsync("Ruta guardada");
    }

    [RelayCommand]
    public void RequestRemovePhoto(PuntoRutaItem? item)
    {
        RequestPointAction(item);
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

    [ObservableProperty]
    private bool _isRouteDetailsVisible = true;

    partial void OnIsRouteDetailsVisibleChanged(bool value)
    {
        OnPropertyChanged(nameof(RouteDetailsToggleText));
    }

    public string RouteDetailsToggleText => IsRouteDetailsVisible ? "◀ Ocultar Ficha" : "▶ Ver Ficha de Ruta";

    [RelayCommand]
    public void ToggleRouteDetails()
    {
        IsRouteDetailsVisible = !IsRouteDetailsVisible;
    }

    [RelayCommand]
    public void OpenOpenStreetMapWeb()
    {
        try
        {
            double centerLat = FormRuta?.LatitudOrig ?? 25.6866;
            double centerLon = FormRuta?.LongitudOrig ?? -100.3161;
            if (CurrentRouteDetails?.Traza != null && CurrentRouteDetails.Traza.Count > 0)
            {
                centerLat = CurrentRouteDetails.Traza.Average(t => t.Latitud);
                centerLon = CurrentRouteDetails.Traza.Average(t => t.Longitud);
            }
            string url = FormattableString.Invariant($"https://www.openstreetmap.org/#map=14/{centerLat:F5}/{centerLon:F5}");
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            StatusBanner = $"No se pudo abrir OpenStreetMap en el navegador: {ex.Message}";
            IsBannerVisible = true;
        }
    }

    partial void OnSelectedAgrupacionChanged(Agrupacion? value)
    {
        if (value != null)
        {
            FormAgrupacion = value.Clone();
            UpdateAgrupacionLogoBitmap();
            IsNewRecord = false;
        }
        else
        {
            UpdateAgrupacionLogoBitmap();
        }
        RefreshSelectedAgrupacionInvitaciones();
        OnPropertyChanged(nameof(HasSelectedAgrupacion));
        OnPropertyChanged(nameof(SelectedAgrupacionInvitacionesHeader));
        UpdateNavigationState();
    }

    private void RefreshSelectedAgrupacionInvitaciones()
    {
        SelectedAgrupacionInvitaciones.Clear();
        if (SelectedAgrupacion == null)
        {
            OnPropertyChanged(nameof(HasSelectedAgrupacionInvitaciones));
            OnPropertyChanged(nameof(SelectedAgrupacionInvitacionesHeader));
            return;
        }

        var ag = SelectedAgrupacion;
        var rutaById = _allRutas
            .GroupBy(r => r.Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var partCountByInv = _allParticipantes
            .GroupBy(p => p.IdInvitacion, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

        var matching = _allInvitaciones
            .Where(inv => Agrupacion.MatchesAgrupacion(inv.IdAgrupacion, ag))
            .OrderByDescending(inv => inv.FechaSalida)
            .ToList();

        foreach (var inv in matching)
        {
            bool esFutura = IsFutureDate(inv.FechaSalida);
            if (AgrupacionInvitacionesFilter == "Próximas" && !esFutura) continue;
            if (AgrupacionInvitacionesFilter == "Pasadas" && esFutura) continue;

            Ruta? ruta = !string.IsNullOrWhiteSpace(inv.IdRuta) && rutaById.TryGetValue(inv.IdRuta, out var foundRuta)
                ? foundRuta
                : null;

            string nombreRuta = !string.IsNullOrWhiteSpace(ruta?.Nombre)
                ? ruta.Nombre
                : (!string.IsNullOrWhiteSpace(inv.Titulo) ? inv.Titulo : (inv.IdRuta ?? "Sin ruta"));

            string descRuta = !string.IsNullOrWhiteSpace(ruta?.Descripcion)
                ? ruta.Descripcion
                : (!string.IsNullOrWhiteSpace(inv.PuntoEncuentro) ? inv.PuntoEncuentro : "Sin descripción");

            int numPart = partCountByInv.TryGetValue(inv.IdInvitacion, out int c) ? c : 0;

            SelectedAgrupacionInvitaciones.Add(new AgrupacionInvitacionRow
            {
                IdInvitacion = inv.IdInvitacion,
                FechaSalidaFormateada = FormatFechaSalida(inv.FechaSalida),
                NombreRuta = nombreRuta,
                DescripcionRuta = descRuta,
                NumeroParticipantes = numPart,
                EsFutura = esFutura
            });
        }

        OnPropertyChanged(nameof(HasSelectedAgrupacionInvitaciones));
        OnPropertyChanged(nameof(SelectedAgrupacionInvitacionesHeader));
    }

    private static string FormatFechaSalida(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "—";
        if (DateTimeOffset.TryParse(raw, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var dto))
            return dto.ToString("dd/MM/yyyy HH:mm");
        if (DateTime.TryParse(raw, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var dt))
            return dt.ToString("dd/MM/yyyy HH:mm");
        return raw;
    }

    partial void OnSelectedInvitacionChanged(InvitacionRuta? value)
    {
        if (value != null)
        {
            FormInvitacion = value.Clone();
            IsNewRecord = false;
        }
        UpdateNavigationState();
    }

    partial void OnSelectedParticipanteChanged(ParticipanteInvitacion? value)
    {
        if (value != null)
        {
            FormParticipante = value.Clone();
            IsNewRecord = false;
        }
        UpdateNavigationState();
    }

    partial void OnSelectedFraseDificultadChanged(FraseDificultad? value)
    {
        if (value != null)
        {
            FormFraseDificultad = value.Clone();
            IsNewRecord = false;
            OnPropertyChanged(nameof(SelectedFormFraseCategoria));
        }
        UpdateNavigationState();
    }

    partial void OnSelectedRequisitoSenderismoChanged(RequisitoSenderismo? value)
    {
        if (value != null)
        {
            FormRequisitoSenderismo = value.Clone();
            _requisitoBaseline = value.Clone();
            HasUnsavedRequisitosChanges = false;
            IsNewRecord = false;
        }
        SyncRequisitoTabSelectionState();
        UpdateNavigationState();
    }

    partial void OnSelectedReporteFaltaChanged(ReporteFalta? value)
    {
        if (value != null)
        {
            IsNewRecord = false;
            ReporteWorkspace.LoadReporte(value, _allReportesFalta);
        }
        UpdateNavigationState();
    }

    // --- BARRA DE NAVEGACIÓN DE REGISTROS EN EL FORMULARIO ---
    public int CurrentRecordIndex
    {
        get
        {
            return CurrentTable switch
            {
                ActiveTable.Senderistas => SelectedSenderista != null ? FilteredSenderistas.IndexOf(SelectedSenderista) : -1,
                ActiveTable.Rutas => SelectedRuta != null ? FilteredRutas.IndexOf(SelectedRuta) : -1,
                ActiveTable.Agrupaciones => SelectedAgrupacion != null ? FilteredAgrupaciones.IndexOf(SelectedAgrupacion) : -1,
                ActiveTable.Invitaciones => SelectedInvitacion != null ? FilteredInvitaciones.IndexOf(SelectedInvitacion) : -1,
                ActiveTable.Participantes => SelectedParticipante != null ? FilteredParticipantes.IndexOf(SelectedParticipante) : -1,
                ActiveTable.FrasesDificultad => SelectedFraseDificultad != null ? FilteredFrasesDificultad.IndexOf(SelectedFraseDificultad) : -1,
                ActiveTable.RequisitosSenderismo => SelectedRequisitoSenderismo != null ? FilteredRequisitosSenderismo.IndexOf(SelectedRequisitoSenderismo) : -1,
                ActiveTable.ReportesFalta => SelectedReporteFalta != null ? FilteredReportesFalta.IndexOf(SelectedReporteFalta) : -1,
                _ => -1
            };
        }
    }

    public int CurrentTotalRecords
    {
        get
        {
            return CurrentTable switch
            {
                ActiveTable.Senderistas => FilteredSenderistas.Count,
                ActiveTable.Rutas => FilteredRutas.Count,
                ActiveTable.Agrupaciones => FilteredAgrupaciones.Count,
                ActiveTable.Invitaciones => FilteredInvitaciones.Count,
                ActiveTable.Participantes => FilteredParticipantes.Count,
                ActiveTable.FrasesDificultad => FilteredFrasesDificultad.Count,
                ActiveTable.RequisitosSenderismo => FilteredRequisitosSenderismo.Count,
                ActiveTable.ReportesFalta => FilteredReportesFalta.Count,
                _ => 0
            };
        }
    }

    public bool CanAccessForm => HasSelectedRecord || IsNewRecord;

    public bool HasSelectedRecord
    {
        get
        {
            return CurrentTable switch
            {
                ActiveTable.Senderistas => SelectedSenderista != null,
                ActiveTable.Rutas => SelectedRuta != null,
                ActiveTable.Agrupaciones => SelectedAgrupacion != null,
                ActiveTable.Invitaciones => SelectedInvitacion != null,
                ActiveTable.Participantes => SelectedParticipante != null,
                ActiveTable.FrasesDificultad => SelectedFraseDificultad != null,
                ActiveTable.RequisitosSenderismo => SelectedRequisitoSenderismo != null,
                ActiveTable.ReportesFalta => SelectedReporteFalta != null,
                _ => false
            };
        }
    }

    public string FormTitle
    {
        get
        {
            if (CurrentTable == ActiveTable.Rutas)
            {
                var routeName = FormRuta?.Nombre?.Trim();
                if (string.IsNullOrWhiteSpace(routeName))
                {
                    routeName = FormRuta?.Id?.Trim();
                }

                if (!string.IsNullOrWhiteSpace(routeName))
                {
                    return $"Detalle y Edición: {routeName}";
                }
                return IsNewRecord ? "Detalle y Edición: Nueva Ruta" : "Detalle y Edición: Ruta";
            }

            if (CurrentTable == ActiveTable.Senderistas)
            {
                var name = FormSenderista?.Nombre?.Trim();
                if (string.IsNullOrWhiteSpace(name)) name = FormSenderista?.Email?.Trim();
                return !string.IsNullOrWhiteSpace(name) ? $"Detalle y Edición: {name}" : "Detalle y Edición: Senderista";
            }

            if (CurrentTable == ActiveTable.Agrupaciones)
            {
                var name = FormAgrupacion?.Nombre?.Trim();
                if (IsNewRecord)
                {
                    return !string.IsNullOrWhiteSpace(name) ? $"Nueva Agrupación: {name}" : "Nueva Agrupación";
                }
                return !string.IsNullOrWhiteSpace(name) ? $"Detalle y Edición: {name}" : "Detalle y Edición: Agrupación";
            }

            if (CurrentTable == ActiveTable.Invitaciones)
            {
                var name = FormInvitacion?.Titulo?.Trim();
                if (string.IsNullOrWhiteSpace(name)) name = FormInvitacion?.IdInvitacion?.Trim();
                return !string.IsNullOrWhiteSpace(name) ? $"Detalle y Edición: {name}" : (IsNewRecord ? "Detalle y Edición: Nueva Invitación" : "Detalle y Edición: Invitación");
            }

            if (CurrentTable == ActiveTable.Participantes)
            {
                var name = FormParticipante?.EmailSenderista?.Trim();
                return !string.IsNullOrWhiteSpace(name) ? $"Detalle y Edición: {name}" : (IsNewRecord ? "Detalle y Edición: Nuevo Participante" : "Detalle y Edición: Participante");
            }

            if (CurrentTable == ActiveTable.FrasesDificultad)
            {
                return IsNewRecord ? "Detalle y Edición: Nueva Frase" : "Detalle y Edición: Frases Dificultad";
            }

            if (CurrentTable == ActiveTable.RequisitosSenderismo)
            {
                var nivelName = FormRequisitoSenderismo?.NivelNombre?.Trim();
                if (!string.IsNullOrWhiteSpace(nivelName))
                    return $"Detalle y Edición: Requisitos — {nivelName}";
                return IsNewRecord ? "Detalle y Edición: Nuevo Nivel de Requisitos" : "Detalle y Edición: Requisitos de Senderismo";
            }

            if (CurrentTable == ActiveTable.ReportesFalta)
            {
                var folio = ReporteWorkspace.FormReporte?.Folio?.Trim();
                return !string.IsNullOrWhiteSpace(folio) ? $"Investigación de Falta: {folio}" : "Investigación de Falta";
            }

            return "Detalle y Edición";
        }
    }

    public string RecordNavigationStatus
    {
        get
        {
            if (IsNewRecord) return "Nuevo registro";
            int total = CurrentTotalRecords;
            if (total == 0) return "0 de 0";
            int index = CurrentRecordIndex;
            if (index < 0) return $"1 de {total}";
            return $"{index + 1} de {total}";
        }
    }

    public bool CanNavigatePrevious => CurrentRecordIndex > 0;
    public bool CanNavigateNext => CurrentRecordIndex >= 0 && CurrentRecordIndex < CurrentTotalRecords - 1;

    [RelayCommand]
    public void NavigateFirstRecord()
    {
        NavigateToRecordIndex(0);
    }

    [RelayCommand]
    public void NavigatePreviousRecord()
    {
        int current = CurrentRecordIndex;
        if (current > 0)
        {
            NavigateToRecordIndex(current - 1);
        }
    }

    [RelayCommand]
    public void NavigateNextRecord()
    {
        int current = CurrentRecordIndex;
        if (current < CurrentTotalRecords - 1)
        {
            NavigateToRecordIndex(current + 1);
        }
    }

    [RelayCommand]
    public void NavigateLastRecord()
    {
        int total = CurrentTotalRecords;
        if (total > 0)
        {
            NavigateToRecordIndex(total - 1);
        }
    }

    private void NavigateToRecordIndex(int index)
    {
        if (index < 0 || index >= CurrentTotalRecords) return;

        switch (CurrentTable)
        {
            case ActiveTable.Senderistas:
                SelectedSenderista = FilteredSenderistas[index];
                break;
            case ActiveTable.Rutas:
                SelectedRuta = FilteredRutas[index];
                break;
            case ActiveTable.Agrupaciones:
                SelectedAgrupacion = FilteredAgrupaciones[index];
                break;
            case ActiveTable.Invitaciones:
                SelectedInvitacion = FilteredInvitaciones[index];
                break;
            case ActiveTable.Participantes:
                SelectedParticipante = FilteredParticipantes[index];
                break;
            case ActiveTable.FrasesDificultad:
                SelectedFraseDificultad = FilteredFrasesDificultad[index];
                break;
            case ActiveTable.RequisitosSenderismo:
                SelectedRequisitoSenderismo = FilteredRequisitosSenderismo[index];
                break;
            case ActiveTable.ReportesFalta:
                SelectedReporteFalta = FilteredReportesFalta[index];
                break;
        }

        UpdateNavigationState();
    }

    public bool CanDeleteSelected
    {
        get
        {
            return CurrentTable switch
            {
                ActiveTable.Senderistas =>
                    SelectedSenderista != null &&
                    (IsCurrentUserMasterUser || !string.Equals(SelectedSenderista.Rol, "O", StringComparison.OrdinalIgnoreCase)) &&
                    !string.Equals(SelectedSenderista.Email, CurrentUserEmail, StringComparison.OrdinalIgnoreCase) &&
                    !(!string.IsNullOrWhiteSpace(_authService.CurrentSession?.Telefono) && string.Equals(SelectedSenderista.Telefono?.Trim(), _authService.CurrentSession?.Telefono?.Trim(), StringComparison.OrdinalIgnoreCase)),
                ActiveTable.Rutas => SelectedRuta != null,
                ActiveTable.Agrupaciones => SelectedAgrupacion != null,
                ActiveTable.Invitaciones => SelectedInvitacion != null,
                ActiveTable.Participantes => SelectedParticipante != null,
                ActiveTable.FrasesDificultad => SelectedFraseDificultad != null,
                ActiveTable.RequisitosSenderismo => SelectedRequisitoSenderismo != null,
                ActiveTable.ReportesFalta => SelectedReporteFalta != null,
                _ => false
            };
        }
    }

    public bool CanDeleteFormRecord
    {
        get
        {
            if (IsNewRecord) return false;

            return CurrentTable switch
            {
                ActiveTable.Senderistas =>
                    !string.IsNullOrWhiteSpace(FormSenderista.Email) &&
                    (IsCurrentUserMasterUser || (!string.Equals(FormSenderista.Rol, "O", StringComparison.OrdinalIgnoreCase) &&
                                                 !string.Equals(_originalSenderistaRole, "O", StringComparison.OrdinalIgnoreCase))) &&
                    !IsEditingSelf &&
                    !string.Equals(FormSenderista.Email, CurrentUserEmail, StringComparison.OrdinalIgnoreCase),
                ActiveTable.Rutas => !string.IsNullOrWhiteSpace(FormRuta.Id),
                ActiveTable.Agrupaciones => !string.IsNullOrWhiteSpace(FormAgrupacion.IdAgrupacion),
                ActiveTable.Invitaciones => !string.IsNullOrWhiteSpace(FormInvitacion.IdInvitacion),
                ActiveTable.Participantes => !string.IsNullOrWhiteSpace(FormParticipante.IdInvitacion) && !string.IsNullOrWhiteSpace(FormParticipante.EmailSenderista),
                ActiveTable.FrasesDificultad => !string.IsNullOrWhiteSpace(FormFraseDificultad.Id),
                ActiveTable.RequisitosSenderismo => !string.IsNullOrWhiteSpace(FormRequisitoSenderismo.Id),
                ActiveTable.ReportesFalta => ReporteWorkspace.FormReporte.IdReporte > 0,
                _ => false
            };
        }
    }

    public void UpdateNavigationState()
    {
        OnPropertyChanged(nameof(CurrentRecordIndex));
        OnPropertyChanged(nameof(CurrentTotalRecords));
        OnPropertyChanged(nameof(RecordNavigationStatus));
        OnPropertyChanged(nameof(CanNavigatePrevious));
        OnPropertyChanged(nameof(CanNavigateNext));
        OnPropertyChanged(nameof(CanDeleteSelected));
        OnPropertyChanged(nameof(CanDeleteFormRecord));
        OnPropertyChanged(nameof(FormTitle));
        OnPropertyChanged(nameof(HasSelectedRecord));
        OnPropertyChanged(nameof(CanAccessForm));
        OnPropertyChanged(nameof(CanCreateNew));
    }

    [RelayCommand]
    public void SelectTable(string tableName)
    {
        if (Enum.TryParse<ActiveTable>(tableName, true, out var table))
        {
            CurrentTable = table;
        }
    }

    [RelayCommand]
    public async Task RefreshCurrentTableAsync()
    {
        await LoadCurrentTableDataAsync(forceRefresh: true);
    }

    [RelayCommand]
    public async Task SyncAllTablesAsync()
    {
        IsLoading = true;
        try
        {
            var result = await _repository.SyncAllTablesAsync();
            StatusBanner = result.Message;
            await LoadCurrentTableDataAsync();
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task LoadCurrentTableDataAsync(bool forceRefresh = false)
    {
        IsLoading = true;
        try
        {
            switch (CurrentTable)
            {
                case ActiveTable.Senderistas:
                    _allSenderistas = await _repository.GetSenderistasAsync(forceRefresh);
                    SenderistasCount = _allSenderistas.Count;
                    RebuildSenderistaFilterOptions();
                    await RefreshSenderistasViewAsync();
                    return;
                case ActiveTable.Rutas:
                    _allRutas = await _repository.GetRutasLightweightAsync(forceRefresh);
                    RutasCount = _allRutas.Count;
                    RebuildRutaFilterOptions();
                    await RefreshRutasViewAsync();
                    return;
                case ActiveTable.Agrupaciones:
                    _allAgrupaciones = await _repository.GetAgrupacionesAsync(forceRefresh);
                    AgrupacionesCount = _allAgrupaciones.Count;
                    // Cargar invitaciones, participantes, rutas y senderistas para el grid hijo informativo y conteo de impacto
                    _allInvitaciones = await _repository.GetInvitacionesAsync(forceRefresh || !_agrupacionChildDataSynced);
                    _allParticipantes = await _repository.GetParticipantesAsync(forceRefresh || !_agrupacionChildDataSynced);
                    if (_allRutas.Count == 0 || forceRefresh)
                        _allRutas = await _repository.GetRutasAsync(forceRefresh);
                    if (_allSenderistas.Count == 0 || forceRefresh)
                        _allSenderistas = await _repository.GetSenderistasAsync(forceRefresh);
                    _agrupacionChildDataSynced = true;
                    RefreshAvailableAgrupaciones();
                    RefreshSelectedAgrupacionInvitaciones();
                    break;
                case ActiveTable.Invitaciones:
                    _allInvitaciones = await _repository.GetInvitacionesAsync(forceRefresh);
                    InvitacionesCount = _allInvitaciones.Count;
                    break;
                case ActiveTable.Participantes:
                    _allParticipantes = await _repository.GetParticipantesAsync(forceRefresh);
                    ParticipantesCount = _allParticipantes.Count;
                    break;
                case ActiveTable.FrasesDificultad:
                    _allFrasesDificultad = await _repository.GetFrasesDificultadAsync(forceRefresh);
                    FrasesDificultadCount = _allFrasesDificultad.Count;
                    break;
                case ActiveTable.RequisitosSenderismo:
                    _allRequisitosSenderismo = await _repository.GetRequisitosSenderismoAsync(forceRefresh);
                    RequisitosSenderismoCount = _allRequisitosSenderismo.Count;
                    break;
                case ActiveTable.ReportesFalta:
                    _allReportesFalta = await _repository.GetReportesFaltaAsync(forceRefresh);
                    ReportesFaltaCount = _allReportesFalta.Count;
                    PendingReportesCount = _allReportesFalta.Count(r => string.Equals(r.Estado, "R", StringComparison.OrdinalIgnoreCase));
                    break;
            }

            ApplyCurrentFilter();
        }
        catch (Exception ex)
        {
            StatusBanner = $"Error cargando datos: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void ApplyCurrentFilter()
    {
        string q = SearchQuery?.Trim().ToLowerInvariant() ?? string.Empty;

        switch (CurrentTable)
        {
            case ActiveTable.Senderistas:
                _ = RefreshSenderistasViewAsync();
                break;

            case ActiveTable.Rutas:
                _ = RefreshRutasViewAsync();
                break;

            case ActiveTable.Agrupaciones:
                var queryA = _allAgrupaciones.AsEnumerable();
                if (!string.IsNullOrEmpty(q))
                {
                    queryA = queryA.Where(a =>
                        (a.Nombre?.ToLowerInvariant().Contains(q) ?? false) ||
                        (a.IdAgrupacion?.ToLowerInvariant().Contains(q) ?? false) ||
                        (a.Responsable?.ToLowerInvariant().Contains(q) ?? false) ||
                        (a.Email?.ToLowerInvariant().Contains(q) ?? false) ||
                        (a.Telefono?.ToLowerInvariant().Contains(q) ?? false) ||
                        (a.Ciudad?.ToLowerInvariant().Contains(q) ?? false) ||
                        (a.Contacto?.ToLowerInvariant().Contains(q) ?? false));
                }
                FilteredAgrupaciones.Clear();
                foreach (var item in queryA) FilteredAgrupaciones.Add(item);
                break;

            case ActiveTable.Invitaciones:
                var queryI = _allInvitaciones.AsEnumerable();
                if (!string.IsNullOrEmpty(q))
                {
                    queryI = queryI.Where(i =>
                        (i.Titulo?.ToLowerInvariant().Contains(q) ?? false) ||
                        (i.IdInvitacion?.ToLowerInvariant().Contains(q) ?? false) ||
                        (i.IdAgrupacion?.ToLowerInvariant().Contains(q) ?? false));
                }
                FilteredInvitaciones.Clear();
                foreach (var item in queryI) FilteredInvitaciones.Add(item);
                break;

            case ActiveTable.Participantes:
                var queryP = _allParticipantes.AsEnumerable();
                if (!string.IsNullOrEmpty(q))
                {
                    queryP = queryP.Where(p =>
                        (p.EmailSenderista?.ToLowerInvariant().Contains(q) ?? false) ||
                        (p.IdInvitacion?.ToLowerInvariant().Contains(q) ?? false) ||
                        (p.Estado?.ToLowerInvariant().Contains(q) ?? false));
                }
                FilteredParticipantes.Clear();
                foreach (var item in queryP) FilteredParticipantes.Add(item);
                break;

            case ActiveTable.FrasesDificultad:
                var queryF = _allFrasesDificultad.AsEnumerable();
                if (!string.IsNullOrEmpty(FilterFraseCategoria) && FilterFraseCategoria != "Todas")
                {
                    queryF = queryF.Where(f => string.Equals(f.Dificultad, FilterFraseCategoria, StringComparison.OrdinalIgnoreCase));
                }
                if (!string.IsNullOrEmpty(q))
                {
                    queryF = queryF.Where(f =>
                        (f.Frase?.ToLowerInvariant().Contains(q) ?? false) ||
                        (f.Dificultad?.ToLowerInvariant().Contains(q) ?? false) ||
                        (f.Id?.ToLowerInvariant().Contains(q) ?? false));
                }

                static int CategoriaSortOrder(string? cat) => (cat ?? string.Empty).Trim().ToLowerInvariant() switch
                {
                    "principiante" => 1,
                    "intermedio" => 2,
                    "experto" => 3,
                    "nivel dios" => 4,
                    _ => 99
                };

                static int IdTrailingNumber(string? id)
                {
                    if (string.IsNullOrWhiteSpace(id) || id.Length < 2) return int.MaxValue;
                    return int.TryParse(id.Trim().Substring(1), out int n) ? n : int.MaxValue;
                }

                FilteredFrasesDificultad.Clear();
                foreach (var item in queryF
                    .OrderBy(f => CategoriaSortOrder(f.Dificultad))
                    .ThenBy(f => IdTrailingNumber(f.Id))
                    .ThenBy(f => f.Id, StringComparer.OrdinalIgnoreCase))
                {
                    FilteredFrasesDificultad.Add(item);
                }
                break;

            case ActiveTable.RequisitosSenderismo:
                var queryReq = _allRequisitosSenderismo.AsEnumerable();
                if (!string.IsNullOrEmpty(q))
                {
                    queryReq = queryReq.Where(rq =>
                        (rq.NivelCodigo?.ToLowerInvariant().Contains(q) ?? false) ||
                        (rq.NivelNombre?.ToLowerInvariant().Contains(q) ?? false) ||
                        (rq.DescripcionTerreno?.ToLowerInvariant().Contains(q) ?? false) ||
                        (rq.EquipoRequerido?.ToLowerInvariant().Contains(q) ?? false) ||
                        (rq.Id?.ToLowerInvariant().Contains(q) ?? false));
                }
                var prevSelectedReqId = SelectedRequisitoSenderismo?.Id ?? (IsNewRecord ? FormRequisitoSenderismo?.Id : null);
                FilteredRequisitosSenderismo.Clear();
                foreach (var item in queryReq.OrderBy(r => int.TryParse(r.Id, out int n) ? n : int.MaxValue).ThenBy(r => r.Id))
                {
                    FilteredRequisitosSenderismo.Add(item);
                }
                if (FilteredRequisitosSenderismo.Count > 0)
                {
                    var matchReq = FilteredRequisitosSenderismo.FirstOrDefault(r => string.Equals(r.Id, prevSelectedReqId, StringComparison.OrdinalIgnoreCase))
                        ?? FilteredRequisitosSenderismo[0];
                    ApplyRequisitoSelection(matchReq);
                }
                else
                {
                    SelectedRequisitoSenderismo = null;
                    SyncRequisitoTabSelectionState();
                }
                break;

            case ActiveTable.ReportesFalta:
                var queryRep = _allReportesFalta.AsEnumerable();
                if (!string.IsNullOrEmpty(q))
                {
                    queryRep = queryRep.Where(rep =>
                        (rep.Folio?.ToLowerInvariant().Contains(q) ?? false) ||
                        (rep.ReportanteNombre?.ToLowerInvariant().Contains(q) ?? false) ||
                        (rep.ReportanteEmail?.ToLowerInvariant().Contains(q) ?? false) ||
                        (rep.RutaReferencia?.ToLowerInvariant().Contains(q) ?? false) ||
                        (rep.PuntoReferencia?.ToLowerInvariant().Contains(q) ?? false) ||
                        (rep.TipoFalta?.ToLowerInvariant().Contains(q) ?? false) ||
                        (rep.DescripcionFalta?.ToLowerInvariant().Contains(q) ?? false) ||
                        (rep.IdRutaInvestigada?.ToLowerInvariant().Contains(q) ?? false) ||
                        (rep.EmailInfractor?.ToLowerInvariant().Contains(q) ?? false) ||
                        (rep.Estado?.ToLowerInvariant().Contains(q) ?? false));
                }
                FilteredReportesFalta.Clear();
                foreach (var item in queryRep) FilteredReportesFalta.Add(item);
                break;
        }

        UpdateNavigationState();
    }

    [RelayCommand]
    public void NewRecord()
    {
        if (CurrentTable == ActiveTable.Agrupaciones)
        {
            SelectedAgrupacion = null;
            FormAgrupacion = new Agrupacion
            {
                FechaCreacion = DateTime.Now.ToString("yyyy-MM-dd")
            };
            UpdateAgrupacionLogoBitmap();
            IsNewRecord = true;
            UpdateNavigationState();
            SelectedTabIndex = 1;
            StatusBanner = "Nueva agrupación: complete los datos y pulse 'Guardar Cambios' (el logo es opcional y puede agregarse después).";
            IsBannerVisible = true;
            return;
        }

        if (CurrentTable == ActiveTable.FrasesDificultad)
        {
            string defaultCat = !string.IsNullOrWhiteSpace(FilterFraseCategoria) && FilterFraseCategoria != "Todas"
                ? FilterFraseCategoria
                : "Principiante";

            SelectedFraseDificultad = null;
            FormFraseDificultad = new FraseDificultad
            {
                Dificultad = defaultCat,
                Id = GenerateNextFraseId(defaultCat),
                Frase = string.Empty
            };
            IsNewRecord = true;
            OnPropertyChanged(nameof(SelectedFormFraseCategoria));
            UpdateNavigationState();
            SelectedTabIndex = 1;
            StatusBanner = $"Nueva frase ({defaultCat}): ID sugerido '{FormFraseDificultad.Id}'. Escribe la frase y pulsa 'Guardar Cambios'.";
            IsBannerVisible = true;
            return;
        }

        StatusBanner = "Esta aplicación no registra nuevos elementos; su función es únicamente auditar, revisar y ajustar registros existentes.";
    }

    [RelayCommand]
    public void EditSelected()
    {
        if (!HasSelectedRecord)
        {
            StatusBanner = "Debe seleccionar un registro de la lista antes de consultar o editar en el formulario.";
            return;
        }

        IsNewRecord = false;
        UpdateNavigationState();
        SelectedTabIndex = 1; // Ir a pestaña Formulario
    }

    [RelayCommand]
    public async Task SelectAgrupacionLogoAsync()
    {
        try
        {
            IStorageProvider? storage = null;
            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                storage = desktop.MainWindow?.StorageProvider;
            }

            if (storage == null)
            {
                StatusBanner = "No se pudo acceder al explorador de archivos del sistema.";
                IsBannerVisible = true;
                return;
            }

            var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Seleccionar Logo de la Agrupación",
                AllowMultiple = false,
                FileTypeFilter = new List<FilePickerFileType>
                {
                    FilePickerFileTypes.ImageAll,
                    new("Archivos de imagen")
                    {
                        Patterns = new[] { "*.png", "*.jpg", "*.jpeg", "*.webp", "*.bmp", "*.ico" }
                    }
                }
            });

            if (files != null && files.Count > 0)
            {
                var file = files[0];
                await using var stream = await file.OpenReadAsync();
                using var ms = new MemoryStream();
                await stream.CopyToAsync(ms);
                byte[] bytes = ms.ToArray();

                FormAgrupacion.Logo = bytes;
                UpdateAgrupacionLogoBitmap();
                StatusBanner = $"Logo seleccionado ({bytes.Length / 1024.0:F1} KB): {file.Name}. Pulsa 'Guardar Cambios' para sincronizar.";
                IsBannerVisible = true;
            }
        }
        catch (Exception ex)
        {
            StatusBanner = $"Error al seleccionar logo: {ex.Message}";
            IsBannerVisible = true;
        }
    }

    [RelayCommand]
    public void RemoveAgrupacionLogo()
    {
        FormAgrupacion.Logo = null;
        UpdateAgrupacionLogoBitmap();
        StatusBanner = "Logo quitado. Pulsa 'Guardar Cambios' para aplicar en Neon y SQLite.";
        IsBannerVisible = true;
    }

    [RelayCommand]
    public async Task SaveFormAsync()
    {
        IsLoading = true;
        try
        {
            bool success = false;
            switch (CurrentTable)
            {
                case ActiveTable.Senderistas:
                    if (string.IsNullOrWhiteSpace(FormSenderista.Email))
                    {
                        StatusBanner = "El correo del senderista es obligatorio.";
                        return;
                    }

                    // Validación de seguridad para Rol 'O':
                    // El Super Usuario Maestro tiene autorización total. Para los demás:
                    // Un usuario con rol de 'O' no puede cambiarse el rol a sí mismo ni bloquearse
                    if (!IsCurrentUserMasterUser && IsEditingSelf && (CurrentRoleCode == "O" || string.Equals(_originalSenderistaRole, "O", StringComparison.OrdinalIgnoreCase)))
                    {
                        if (!string.Equals(FormSenderista.Rol, "O", StringComparison.OrdinalIgnoreCase))
                        {
                            FormSenderista.Rol = "O";
                            OnPropertyChanged(nameof(SelectedRoleOption));
                            NotifySenderistaRoleSecurityProperties();
                            StatusBanner = "Acción denegada: Un usuario con rol 'O' no puede cambiarse el rol a sí mismo.";
                            return;
                        }

                        if (FormSenderista.Bloqueado)
                        {
                            FormSenderista.Bloqueado = false;
                            NotifySenderistaRoleSecurityProperties();
                            StatusBanner = "Acción denegada: Un usuario con rol 'O' no puede bloquearse a sí mismo.";
                            return;
                        }
                    }


                    Agrupacion? targetAgrupacion = null;
                    if (string.Equals(FormSenderista.Rol, "A", StringComparison.OrdinalIgnoreCase))
                    {
                        if (string.IsNullOrWhiteSpace(FormSenderista.IdAgrupacion))
                        {
                            StatusBanner = "Para asignar el rol 'A' (Administrador), debe seleccionar a qué agrupación pertenece el senderista.";
                            return;
                        }

                        targetAgrupacion = AvailableAgrupaciones.FirstOrDefault(a => string.Equals(a.IdAgrupacion, FormSenderista.IdAgrupacion, StringComparison.OrdinalIgnoreCase));
                        if (targetAgrupacion == null)
                        {
                            var freshList = await _repository.GetAgrupacionesAsync();
                            targetAgrupacion = freshList.FirstOrDefault(a => string.Equals(a.IdAgrupacion, FormSenderista.IdAgrupacion, StringComparison.OrdinalIgnoreCase));
                        }

                        if (targetAgrupacion == null)
                        {
                            StatusBanner = $"La agrupación '{FormSenderista.IdAgrupacion}' no fue encontrada.";
                            return;
                        }

                        // Agregar el correo del senderista en el campo Clave de la agrupación
                        string userEmail = FormSenderista.Email.Trim();
                        string currentClave = targetAgrupacion.Clave?.Trim() ?? string.Empty;
                        var existingEmails = currentClave
                            .Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            .ToList();

                        if (!existingEmails.Any(e => string.Equals(e, userEmail, StringComparison.OrdinalIgnoreCase)))
                        {
                            existingEmails.Add(userEmail);
                            targetAgrupacion.Clave = string.Join(", ", existingEmails);
                            await _repository.SaveAgrupacionAsync(targetAgrupacion);
                            RefreshAvailableAgrupaciones();
                        }
                    }
                    else if (string.Equals(_originalSenderistaRole, "A", StringComparison.OrdinalIgnoreCase))
                    {
                        // Si era administrador y ahora se guardó con otro rol, retirar su email de las claves de la agrupación
                        string userEmail = FormSenderista.Email.Trim();
                        var prevAgrupacion = AvailableAgrupaciones.FirstOrDefault(a => string.Equals(a.IdAgrupacion, _originalSenderistaIdAgrupacion ?? FormSenderista.IdAgrupacion, StringComparison.OrdinalIgnoreCase));
                        if (prevAgrupacion != null && !string.IsNullOrWhiteSpace(userEmail))
                        {
                            string currentClave = prevAgrupacion.Clave?.Trim() ?? string.Empty;
                            var existingEmails = currentClave
                                .Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                                .ToList();

                            if (existingEmails.RemoveAll(e => string.Equals(e, userEmail, StringComparison.OrdinalIgnoreCase)) > 0)
                            {
                                prevAgrupacion.Clave = string.Join(", ", existingEmails);
                                await _repository.SaveAgrupacionAsync(prevAgrupacion);
                                RefreshAvailableAgrupaciones();
                            }
                        }
                    }

                    success = await _repository.SaveSenderistaAsync(FormSenderista);
                    if (success)
                    {
                        _originalSenderistaRole = FormSenderista.Rol;
                        _originalSenderistaIdAgrupacion = FormSenderista.IdAgrupacion;

                        if (FormSenderista.Bloqueado)
                        {
                            var (delParts, delInvs) = await CleanupBlockedUserFutureActivitiesAsync(FormSenderista);
                            string cleanupDetails = (delParts > 0 || delInvs > 0)
                                ? $" Se eliminaron {delParts} participación(es) y {delInvs} convocatoria(s) futuras asociadas al usuario. El historial anterior se conservó para estadísticas."
                                : " No se encontraron participaciones ni convocatorias futuras asociadas. El historial anterior se conservó para estadísticas.";

                            StatusBanner = $"Senderista bloqueado exitosamente.{cleanupDetails}";
                        }
                        else if (string.Equals(FormSenderista.Rol, "A", StringComparison.OrdinalIgnoreCase) && targetAgrupacion != null)
                        {
                            StatusBanner = $"Senderista guardado con éxito. Ahora es administrador de la agrupación '{targetAgrupacion.Nombre}' y ambas tablas han sido actualizadas.";
                        }
                        else
                        {
                            StatusBanner = "Senderista guardado con éxito en ambas fuentes de datos.";
                        }
                    }
                    break;

                case ActiveTable.Rutas:
                    if (string.IsNullOrWhiteSpace(FormRuta.Id))
                    {
                        StatusBanner = "El ID de la ruta es obligatorio.";
                        return;
                    }

                    if (IsOwnerRole)
                    {
                        foreach (var p in CurrentPuntoItems)
                        {
                            if (p.HasPendingPhotoRotation)
                            {
                                bool uploaded = await UploadPendingRotatedPhotoIfAnyAsync(p);
                                if (!uploaded) return;
                            }
                            else if (p.HasPendingDescriptionChange)
                            {
                                p.MarkCloudSynced();
                            }
                        }
                    }

                    // Aseguramos serializar y sincronizar los datos encriptados modificados (puntos, traza, fotos)
                    if (CurrentRouteDetails != null)
                    {
                        string json = CryptoService.SerializeRouteDetails(CurrentRouteDetails, FormRuta);
                        FormRuta.DatosEncriptados = CryptoService.EncryptString(json);
                    }

                    var existingRuta = _allRutas.FirstOrDefault(r => string.Equals(r.Id, FormRuta.Id, StringComparison.OrdinalIgnoreCase));
                    if (existingRuta != null)
                    {
                        existingRuta.Agrupacion = FormRuta.Agrupacion;
                        existingRuta.DatosEncriptados = FormRuta.DatosEncriptados;
                        existingRuta.Nombre = FormRuta.Nombre;
                        success = await _repository.SaveRutaAsync(existingRuta);
                        FormRuta = existingRuta.Clone();
                        if (SelectedRuta != null && string.Equals(SelectedRuta.Id, existingRuta.Id, StringComparison.OrdinalIgnoreCase))
                        {
                            SelectedRuta.Agrupacion = existingRuta.Agrupacion;
                            SelectedRuta.DatosEncriptados = existingRuta.DatosEncriptados;
                        }
                    }
                    else
                    {
                        success = await _repository.SaveRutaAsync(FormRuta);
                    }

                    if (success)
                    {
                        StatusBanner = $"Ruta '{FormRuta.Nombre}' sincronizada con éxito en PostgreSQL y SQLite.";
                    }
                    else
                    {
                        StatusBanner = $"Ruta '{FormRuta.Nombre}' guardada solo en caché local SQLite (la API no confirmó el guardado).";
                    }
                    IsBannerVisible = true;
                    break;

                case ActiveTable.Agrupaciones:
                    FormAgrupacion.IdAgrupacion = FormAgrupacion.IdAgrupacion?.Trim() ?? string.Empty;
                    FormAgrupacion.Nombre = FormAgrupacion.Nombre?.Trim() ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(FormAgrupacion.IdAgrupacion) || string.IsNullOrWhiteSpace(FormAgrupacion.Nombre))
                    {
                        StatusBanner = "El ID y Nombre de la agrupación son obligatorios.";
                        IsBannerVisible = true;
                        return;
                    }
                    if (IsNewRecord && _allAgrupaciones.Any(a => string.Equals(a.IdAgrupacion, FormAgrupacion.IdAgrupacion, StringComparison.OrdinalIgnoreCase)))
                    {
                        StatusBanner = $"Ya existe una agrupación con el ID '{FormAgrupacion.IdAgrupacion}'. Ingrese un ID diferente.";
                        IsBannerVisible = true;
                        return;
                    }
                    if (string.IsNullOrWhiteSpace(FormAgrupacion.FechaCreacion))
                    {
                        FormAgrupacion.FechaCreacion = null;
                    }
                    success = await _repository.SaveAgrupacionAsync(FormAgrupacion);
                    break;

                case ActiveTable.Invitaciones:
                case ActiveTable.Participantes:
                    StatusBanner = "Esta aplicación no permite crear ni modificar invitaciones ni participantes.";
                    return;

                case ActiveTable.FrasesDificultad:
                    FormFraseDificultad.Id = FormFraseDificultad.Id?.Trim() ?? string.Empty;
                    FormFraseDificultad.Dificultad = FormFraseDificultad.Dificultad?.Trim() ?? "Principiante";
                    FormFraseDificultad.Frase = FormFraseDificultad.Frase?.Trim() ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(FormFraseDificultad.Id) || string.IsNullOrWhiteSpace(FormFraseDificultad.Frase))
                    {
                        StatusBanner = "El ID y la Frase son obligatorios.";
                        IsBannerVisible = true;
                        return;
                    }
                    if (IsNewRecord && _allFrasesDificultad.Any(f => string.Equals(f.Id, FormFraseDificultad.Id, StringComparison.OrdinalIgnoreCase)))
                    {
                        StatusBanner = $"Ya existe una frase con el ID '{FormFraseDificultad.Id}'. Ingrese un ID diferente.";
                        IsBannerVisible = true;
                        return;
                    }
                    success = await _repository.SaveFraseDificultadAsync(FormFraseDificultad);
                    break;

                case ActiveTable.RequisitosSenderismo:
                    FormRequisitoSenderismo.Id = FormRequisitoSenderismo.Id?.Trim() ?? string.Empty;
                    FormRequisitoSenderismo.NivelCodigo = FormRequisitoSenderismo.NivelCodigo?.Trim().ToUpperInvariant() ?? string.Empty;
                    FormRequisitoSenderismo.NivelNombre = FormRequisitoSenderismo.NivelNombre?.Trim() ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(FormRequisitoSenderismo.Id) ||
                        string.IsNullOrWhiteSpace(FormRequisitoSenderismo.NivelCodigo) ||
                        string.IsNullOrWhiteSpace(FormRequisitoSenderismo.NivelNombre))
                    {
                        StatusBanner = "El ID, el Código de Nivel y el Nombre del Nivel son obligatorios.";
                        IsBannerVisible = true;
                        return;
                    }
                    if (IsNewRecord && _allRequisitosSenderismo.Any(r =>
                            string.Equals(r.Id, FormRequisitoSenderismo.Id, StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(r.NivelCodigo, FormRequisitoSenderismo.NivelCodigo, StringComparison.OrdinalIgnoreCase)))
                    {
                        StatusBanner = $"Ya existe un nivel con ID '{FormRequisitoSenderismo.Id}' o código '{FormRequisitoSenderismo.NivelCodigo}'.";
                        IsBannerVisible = true;
                        return;
                    }
                    success = await _repository.SaveRequisitoSenderismoAsync(FormRequisitoSenderismo);
                    if (success)
                    {
                        _requisitoBaseline = FormRequisitoSenderismo.Clone();
                        HasUnsavedRequisitosChanges = false;
                        HasPendingSwitchRequisito = false;
                        // Mantener seleccionado el nivel guardado al recargar
                        SelectedRequisitoSenderismo = FormRequisitoSenderismo.Clone();
                    }
                    break;

                case ActiveTable.ReportesFalta:
                    success = await ReporteWorkspace.SaveCurrentReporteAsync();
                    break;
            }

            if (success)
            {
                bool wasNew = IsNewRecord;
                bool syncedOnline = _repository.IsOnline;
                string offlineStatus = StatusBanner;
                IsNewRecord = false;
                if (CurrentTable != ActiveTable.Rutas && CurrentTable != ActiveTable.ReportesFalta)
                {
                    await LoadCurrentTableDataAsync();
                    SelectedTabIndex = 0; // Regresar al Grid
                    if (syncedOnline)
                    {
                        StatusBanner = wasNew && CurrentTable == ActiveTable.Agrupaciones
                            ? $"Agrupación '{FormAgrupacion.Nombre}' ({FormAgrupacion.IdAgrupacion}) agregada exitosamente en API y caché local SQLite."
                            : "Registro guardado exitosamente en API y base de datos local SQLite.";
                    }
                    else
                    {
                        StatusBanner = offlineStatus;
                    }
                    IsBannerVisible = true;
                }
                else
                {
                    if (CurrentTable == ActiveTable.ReportesFalta)
                    {
                        await LoadCurrentTableDataAsync();
                    }
                    StatusBanner = "Registro guardado exitosamente en API y base de datos local SQLite.";
                    SelectedTabIndex = 1; // Para Rutas y Reportes de Falta, permanecer en el formulario
                }
            }
        }
        catch (Exception ex)
        {
            StatusBanner = $"Error al guardar: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Compara dos números de teléfono normalizados por sus dígitos o últimos 10 dígitos.
    /// </summary>
    public static bool PhonesMatch(string? phone1, string? phone2)
    {
        if (string.IsNullOrWhiteSpace(phone1) || string.IsNullOrWhiteSpace(phone2)) return false;
        string digits1 = new string(phone1.Where(char.IsDigit).ToArray());
        string digits2 = new string(phone2.Where(char.IsDigit).ToArray());
        if (string.IsNullOrEmpty(digits1) || string.IsNullOrEmpty(digits2)) return false;
        if (digits1 == digits2) return true;
        if (digits1.Length >= 10 && digits2.Length >= 10)
        {
            return digits1.Substring(digits1.Length - 10) == digits2.Substring(digits2.Length - 10);
        }
        return false;
    }

    /// <summary>
    /// Determina si una fecha/hora corresponde a una salida en el futuro.
    /// Las fechas pasadas retornan false para preservarlas con propósitos estadísticos.
    /// </summary>
    public static bool IsFutureDate(string? dateStr)
    {
        if (string.IsNullOrWhiteSpace(dateStr)) return false;

        // Formatos ISO 8601 con offset o Z
        if (DateTimeOffset.TryParse(dateStr, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var dto))
        {
            if (dateStr.Contains(':') || dateStr.Contains('T'))
            {
                return dto > DateTimeOffset.Now;
            }
            return dto.Date >= DateTime.Today;
        }

        // Formatos locales o estándar DateTime
        if (DateTime.TryParse(dateStr, System.Globalization.CultureInfo.CurrentCulture, System.Globalization.DateTimeStyles.None, out var dt) ||
            DateTime.TryParse(dateStr, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out dt))
        {
            if (dateStr.Contains(':') || dateStr.Contains('T'))
            {
                return dt > DateTime.Now;
            }
            return dt.Date >= DateTime.Today;
        }

        return false;
    }

    /// <summary>
    /// Cuando un usuario es bloqueado:
    /// 1. Se eliminan sus inscripciones a salidas con fecha futura (participantes_invitacion). Las pasadas se conservan por estadísticas.
    /// 2. Se eliminan las invitaciones creadas por dicho usuario con fecha futura (invitaciones_ruta, matching por teléfono o email).
    ///    Antes de borrar la invitación, se eliminan sus participantes por integridad referencial. Las pasadas se conservan por estadísticas.
    /// </summary>
    public async Task<(int DeletedParticipaciones, int DeletedInvitaciones)> CleanupBlockedUserFutureActivitiesAsync(Senderista senderista)
    {
        int deletedParts = 0;
        int deletedInvs = 0;

        try
        {
            var allInvitaciones = await _repository.GetInvitacionesAsync();
            var allParticipantes = await _repository.GetParticipantesAsync();

            string userEmail = senderista.Email?.Trim() ?? string.Empty;
            string userTel = senderista.Telefono?.Trim() ?? string.Empty;

            // 1. Verificar si está inscrito en participantes con fecha futura.
            var futureParticipations = allParticipantes.Where(p =>
            {
                bool isUser = (!string.IsNullOrEmpty(userEmail) && string.Equals(p.EmailSenderista, userEmail, StringComparison.OrdinalIgnoreCase)) ||
                              (!string.IsNullOrEmpty(userTel) && PhonesMatch(p.TelefonoSenderista, userTel));
                if (!isUser) return false;

                var inv = allInvitaciones.FirstOrDefault(i => string.Equals(i.IdInvitacion, p.IdInvitacion, StringComparison.OrdinalIgnoreCase));
                if (inv == null) return false;

                string? dateStr = inv.FechaSalida ?? inv.FechaHoraSalida;
                return IsFutureDate(dateStr);
            }).ToList();

            foreach (var part in futureParticipations)
            {
                try
                {
                    await _repository.DeleteParticipanteAsync(part.IdInvitacion, part.EmailSenderista);
                    deletedParts++;
                }
                catch { }
            }

            // 2. Si creó invitaciones (asociado al teléfono del senderista o email del organizador) con fecha futura.
            var futureInvitationsCreated = allInvitaciones.Where(inv =>
            {
                bool isCreator = (!string.IsNullOrEmpty(userTel) && PhonesMatch(inv.Telefono, userTel)) ||
                                 (!string.IsNullOrEmpty(userEmail) && string.Equals(inv.EmailOrganizador, userEmail, StringComparison.OrdinalIgnoreCase));
                if (!isCreator) return false;

                string? dateStr = inv.FechaSalida ?? inv.FechaHoraSalida;
                return IsFutureDate(dateStr);
            }).ToList();

            foreach (var inv in futureInvitationsCreated)
            {
                try
                {
                    // Eliminar primero participantes inscritos a esta invitación (integridad referencial)
                    var enrolled = allParticipantes.Where(p => string.Equals(p.IdInvitacion, inv.IdInvitacion, StringComparison.OrdinalIgnoreCase)).ToList();
                    foreach (var ep in enrolled)
                    {
                        try
                        {
                            await _repository.DeleteParticipanteAsync(ep.IdInvitacion, ep.EmailSenderista);
                        }
                        catch { }
                    }

                    await _repository.DeleteInvitacionAsync(inv.IdInvitacion);
                    deletedInvs++;
                }
                catch { }
            }

            // Sincronizar listas en memoria si se eliminó algún registro
            if (deletedParts > 0 || deletedInvs > 0)
            {
                _allInvitaciones = await _repository.GetInvitacionesAsync();
                InvitacionesCount = _allInvitaciones.Count;
                _allParticipantes = await _repository.GetParticipantesAsync();
                ParticipantesCount = _allParticipantes.Count;

                if (CurrentTable == ActiveTable.Invitaciones || CurrentTable == ActiveTable.Participantes)
                {
                    ApplyCurrentFilter();
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error en limpieza de actividades de senderista bloqueado: {ex.Message}");
        }

        return (deletedParts, deletedInvs);
    }

    [RelayCommand]
    public void CancelDelete()
    {
        IsConfirmDialogVisible = false;
        var cancelAction = _pendingCancelAction;
        _pendingDeleteAction = null;
        _pendingCancelAction = null;
        cancelAction?.Invoke();
    }

    [RelayCommand]
    public async Task ConfirmDeleteAsync()
    {
        IsConfirmDialogVisible = false;
        _pendingCancelAction = null;
        if (_pendingDeleteAction != null)
        {
            var action = _pendingDeleteAction;
            _pendingDeleteAction = null;
            await action.Invoke();
        }
    }

    private void ShowDeleteConfirmation(string title, string message, Func<Task> action)
    {
        ConfirmDialogTitle = title;
        ConfirmDialogSubtitle = "Advertencia: Esta acción es permanente e irreversible.";
        ConfirmDialogMessage = message;
        ConfirmDialogIcon = "🗑";
        ConfirmDialogIsDanger = true;
        ConfirmDialogConfirmText = "Sí, Eliminar Definitivamente";
        _pendingCancelAction = null;
        _pendingDeleteAction = action;
        IsConfirmDialogVisible = true;
    }

    private void ShowConfirmationDialog(string title, string subtitle, string message, string icon, bool isDanger, string confirmText, Func<Task> onConfirm, Action? onCancel = null)
    {
        ConfirmDialogTitle = title;
        ConfirmDialogSubtitle = subtitle;
        ConfirmDialogMessage = message;
        ConfirmDialogIcon = icon;
        ConfirmDialogIsDanger = isDanger;
        ConfirmDialogConfirmText = confirmText;
        _pendingDeleteAction = onConfirm;
        _pendingCancelAction = onCancel;
        IsConfirmDialogVisible = true;
    }

    [RelayCommand]
    public void DeleteSelected()
    {
        switch (CurrentTable)
        {
            case ActiveTable.Senderistas:
                if (SelectedSenderista == null)
                {
                    StatusBanner = "Seleccione un senderista de la lista para eliminar.";
                    return;
                }
                var s = SelectedSenderista;
                if (!IsCurrentUserMasterUser && string.Equals(s.Rol, "O", StringComparison.OrdinalIgnoreCase))
                {
                    StatusBanner = "Acción denegada: Un usuario con rol 'O' (Dueño / Super Administrador) no puede ser eliminado del sistema.";
                    return;
                }
                if (string.Equals(s.Email, CurrentUserEmail, StringComparison.OrdinalIgnoreCase))
                {
                    StatusBanner = "Acción denegada: No puede eliminar su propia cuenta de usuario.";
                    return;
                }
                ShowDeleteConfirmation(
                    "Confirmar Eliminación de Senderista",
                    $"¿Está seguro de que desea eliminar permanentemente al senderista '{s.Nombre}' ({s.Email})?\n\nEsta operación eliminará el registro tanto en la nube (PostgREST) como en el caché local de SQLite.",
                    async () =>
                    {
                        IsLoading = true;
                        try
                        {
                            await _repository.DeleteSenderistaAsync(s.Email);
                            await LoadCurrentTableDataAsync();
                            StatusBanner = $"Senderista '{s.Email}' eliminado con éxito.";
                        }
                        catch (Exception ex)
                        {
                            StatusBanner = $"Error al eliminar: {ex.Message}";
                        }
                        finally { IsLoading = false; }
                    });
                break;

            case ActiveTable.Rutas:
                if (SelectedRuta == null)
                {
                    StatusBanner = "Seleccione una ruta de la lista para eliminar.";
                    return;
                }
                var r = SelectedRuta;
                ShowDeleteConfirmation(
                    "Confirmar Eliminación de Ruta",
                    $"¿Está seguro de que desea eliminar la ruta '{r.Nombre}' (ID: {r.Id})?\n\nEsta operación se aplicará en la base de datos en la nube y en el caché local.",
                    async () =>
                    {
                        IsLoading = true;
                        try
                        {
                            await _repository.DeleteRutaAsync(r.Id);
                            await LoadCurrentTableDataAsync();
                            StatusBanner = $"Ruta '{r.Id}' eliminada con éxito.";
                        }
                        catch (Exception ex)
                        {
                            StatusBanner = $"Error al eliminar: {ex.Message}";
                        }
                        finally { IsLoading = false; }
                    });
                break;

            case ActiveTable.Agrupaciones:
                if (SelectedAgrupacion == null)
                {
                    StatusBanner = "Seleccione una agrupación para eliminar.";
                    return;
                }
                RequestDeleteAgrupacionWithImpact(SelectedAgrupacion);
                break;

            case ActiveTable.Invitaciones:
            case ActiveTable.Participantes:
                StatusBanner = "Las invitaciones y participaciones son de solo lectura; solo pueden eliminarse en bloque al borrar su agrupación.";
                break;

            case ActiveTable.FrasesDificultad:
                if (SelectedFraseDificultad == null)
                {
                    StatusBanner = "Seleccione una frase para eliminar.";
                    return;
                }
                var f = SelectedFraseDificultad;
                ShowDeleteConfirmation(
                    "Confirmar Eliminación de Frase",
                    $"¿Está seguro de que desea eliminar la frase '{f.Frase}' (ID: {f.Id})?",
                    async () =>
                    {
                        IsLoading = true;
                        try
                        {
                            await _repository.DeleteFraseDificultadAsync(f.Id);
                            await LoadCurrentTableDataAsync();
                            StatusBanner = $"Frase eliminada.";
                        }
                        catch (Exception ex)
                        {
                            StatusBanner = $"Error al eliminar: {ex.Message}";
                        }
                        finally { IsLoading = false; }
                    });
                break;

            case ActiveTable.RequisitosSenderismo:
                if (SelectedRequisitoSenderismo == null)
                {
                    StatusBanner = "Seleccione un nivel de requisitos para eliminar.";
                    return;
                }
                var req = SelectedRequisitoSenderismo;
                ShowDeleteConfirmation(
                    "Confirmar Eliminación de Nivel de Requisitos",
                    $"¿Está seguro de que desea eliminar los requisitos del nivel '{req.NivelNombre}' ({req.NivelCodigo}, ID: {req.Id})?",
                    async () =>
                    {
                        IsLoading = true;
                        try
                        {
                            await _repository.DeleteRequisitoSenderismoAsync(req.Id);
                            await LoadCurrentTableDataAsync();
                            StatusBanner = $"Nivel de requisitos '{req.NivelNombre}' eliminado.";
                        }
                        catch (Exception ex)
                        {
                            StatusBanner = $"Error al eliminar: {ex.Message}";
                        }
                        finally { IsLoading = false; }
                    });
                break;

            case ActiveTable.ReportesFalta:
                if (SelectedReporteFalta == null)
                {
                    StatusBanner = "Seleccione un reporte de falta para eliminar.";
                    return;
                }
                var rep = SelectedReporteFalta;
                ShowDeleteConfirmation(
                    "Confirmar Eliminación de Reporte de Falta",
                    $"¿Está seguro de que desea eliminar permanentemente el reporte '{rep.Folio}' (ID: {rep.IdReporte})?",
                    async () =>
                    {
                        IsLoading = true;
                        try
                        {
                            await _repository.DeleteReporteFaltaAsync(rep.IdReporte);
                            await LoadCurrentTableDataAsync();
                            SelectedTabIndex = 0;
                            StatusBanner = $"Reporte '{rep.Folio}' eliminado.";
                        }
                        catch (Exception ex)
                        {
                            StatusBanner = $"Error al eliminar: {ex.Message}";
                        }
                        finally { IsLoading = false; }
                    });
                break;
        }
    }

    [RelayCommand]
    public void DeleteCurrentFormRecord()
    {
        switch (CurrentTable)
        {
            case ActiveTable.Senderistas:
                if (string.IsNullOrWhiteSpace(FormSenderista.Email)) return;
                if (IsEditingSelf || string.Equals(FormSenderista.Email, CurrentUserEmail, StringComparison.OrdinalIgnoreCase))
                {
                    StatusBanner = "Acción denegada: No puede eliminar su propia cuenta de usuario.";
                    return;
                }
                if (!IsCurrentUserMasterUser && (string.Equals(FormSenderista.Rol, "O", StringComparison.OrdinalIgnoreCase) ||
                                                 string.Equals(_originalSenderistaRole, "O", StringComparison.OrdinalIgnoreCase)))
                {
                    StatusBanner = "Acción denegada: Un usuario con rol 'O' (Dueño / Super Administrador) no puede ser eliminado del sistema.";
                    return;
                }
                var email = FormSenderista.Email;
                var nombre = FormSenderista.Nombre;
                ShowDeleteConfirmation(
                    "Confirmar Eliminación de Senderista",
                    $"¿Está seguro de que desea eliminar permanentemente al senderista '{nombre}' ({email})?\n\nEsta operación lo borrará del sistema en la nube (PostgREST) y de la base de datos local SQLite.",
                    async () =>
                    {
                        IsLoading = true;
                        try
                        {
                            await _repository.DeleteSenderistaAsync(email);
                            await LoadCurrentTableDataAsync();
                            SelectedTabIndex = 0;
                            StatusBanner = $"Senderista '{email}' eliminado con éxito.";
                        }
                        catch (Exception ex)
                        {
                            StatusBanner = $"Error al eliminar: {ex.Message}";
                        }
                        finally { IsLoading = false; }
                    });
                break;

            case ActiveTable.Rutas:
                if (string.IsNullOrWhiteSpace(FormRuta.Id)) return;
                var rutaId = FormRuta.Id;
                var rutaNombre = FormRuta.Nombre;
                ShowDeleteConfirmation(
                    "Confirmar Eliminación de Ruta",
                    $"¿Está seguro de que desea eliminar la ruta '{rutaNombre}' (ID: {rutaId})?",
                    async () =>
                    {
                        IsLoading = true;
                        try
                        {
                            await _repository.DeleteRutaAsync(rutaId);
                            await LoadCurrentTableDataAsync();
                            SelectedTabIndex = 0;
                            StatusBanner = $"Ruta '{rutaId}' eliminada con éxito.";
                        }
                        catch (Exception ex)
                        {
                            StatusBanner = $"Error al eliminar: {ex.Message}";
                        }
                        finally { IsLoading = false; }
                    });
                break;

            case ActiveTable.Agrupaciones:
                if (string.IsNullOrWhiteSpace(FormAgrupacion.IdAgrupacion)) return;
                var agTarget = _allAgrupaciones.FirstOrDefault(x => string.Equals(x.IdAgrupacion, FormAgrupacion.IdAgrupacion, StringComparison.OrdinalIgnoreCase)) ?? FormAgrupacion;
                RequestDeleteAgrupacionWithImpact(agTarget);
                break;

            default:
                DeleteSelected();
                break;
        }
    }

    private void RequestDeleteAgrupacionWithImpact(Agrupacion a)
    {
        var invs = _allInvitaciones.Where(i => Agrupacion.MatchesAgrupacion(i.IdAgrupacion, a)).ToList();
        var invIds = new HashSet<string>(invs.Select(i => i.IdInvitacion), StringComparer.OrdinalIgnoreCase);
        int partCount = _allParticipantes.Count(p => invIds.Contains(p.IdInvitacion));
        var members = _allSenderistas.Where(s => Agrupacion.MatchesAgrupacion(s.IdAgrupacion, a)).ToList();
        int demoteCount = members.Count(s =>
            string.Equals(s.Rol, "A", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(s.Rol, "G", StringComparison.OrdinalIgnoreCase));
        int routesCount = _allRutas.Count(r => Agrupacion.MatchesAgrupacion(r.Agrupacion, a));

        string msg =
            $"¿Está seguro de eliminar la agrupación '{a.Nombre}' (ID: {a.IdAgrupacion})?\n\n" +
            $"Resumen del impacto automático:\n" +
            $"• Se eliminarán en bloque {invs.Count} invitación(es) y {partCount} registro(s) de participación.\n" +
            $"• {members.Count} miembro(s) pasarán a Independiente ({Agrupacion.IndependentCode}) y {demoteCount} usuario(s) con rol A/G bajarán a Senderista ('S').\n" +
            $"• Las {routesCount} ruta(s) creadas por sus miembros NO se eliminarán; se marcarán como Independiente ({Agrupacion.IndependentCode}).";

        ShowDeleteConfirmation(
            "Confirmar Eliminación en Bloque de Agrupación",
            msg,
            async () =>
            {
                IsLoading = true;
                try
                {
                    var res = await _repository.DeleteAgrupacionWithCascadeAsync(a);
                    _allSenderistas = await _repository.GetSenderistasAsync(false);
                    _allRutas = await _repository.GetRutasAsync(false);
                    _allInvitaciones = await _repository.GetInvitacionesAsync(false);
                    _allParticipantes = await _repository.GetParticipantesAsync(false);
                    SelectedAgrupacion = null;
                    SelectedTabIndex = 0;
                    await LoadCurrentTableDataAsync(forceRefresh: true);
                    StatusBanner = res.Message;
                    IsBannerVisible = true;
                }
                catch (Exception ex)
                {
                    StatusBanner = $"Error al eliminar agrupación: {ex.Message}";
                    IsBannerVisible = true;
                }
                finally { IsLoading = false; }
            });
    }

    [RelayCommand]
    public void BackToGrid()
    {
        SelectedTabIndex = 0;
    }

    [RelayCommand]
    public void Logout()
    {
        _authService.Logout();
        Environment.Exit(0);
    }
}

public class AgrupacionInvitacionRow
{
    public string IdInvitacion { get; set; } = string.Empty;
    public string FechaSalidaFormateada { get; set; } = string.Empty;
    public string NombreRuta { get; set; } = string.Empty;
    public string DescripcionRuta { get; set; } = string.Empty;
    public int NumeroParticipantes { get; set; }
    public bool EsFutura { get; set; }
    public string ParticipantesBadge => $"👥 {NumeroParticipantes}";
}

public class RoleOption
{
    public string Key { get; set; } = string.Empty;
    public string Display { get; set; } = string.Empty;
    public override string ToString() => Display;
}
