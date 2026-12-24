using System;
using System.Threading.Tasks;
using AdministracionSenderistas.Models;
using AdministracionSenderistas.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AdministracionSenderistas.ViewModels;

public partial class AnalyticsPanelViewModel : ViewModelBase
{
    private readonly IAnalyticsService _analyticsService;
    private readonly IDataRepository _repository;
    private readonly Func<SenderistaQueryCriteria> _getSenderistaCriteria;
    private readonly Func<RutaQueryCriteria> _getRutaCriteria;
    private bool _auxTablesSyncedOnce;

    [ObservableProperty]
    private ActiveTable _currentEntity = ActiveTable.Senderistas;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private bool _useActiveFilters;

    [ObservableProperty]
    private SenderistasAnalyticsSnapshot _senderistasStats = new();

    [ObservableProperty]
    private RutasAnalyticsSnapshot _rutasStats = new();

    [ObservableProperty]
    private AgrupacionesAnalyticsSnapshot _agrupacionesStats = new();

    [ObservableProperty]
    private string _computedBadgeText = string.Empty;

    [ObservableProperty]
    private string? _errorMessage;

    public bool IsSenderistasVisible => CurrentEntity == ActiveTable.Senderistas;
    public bool IsRutasVisible => CurrentEntity == ActiveTable.Rutas;
    public bool IsAgrupacionesVisible => CurrentEntity == ActiveTable.Agrupaciones;
    public bool SupportsFilterScope => CurrentEntity is ActiveTable.Senderistas or ActiveTable.Rutas;

    public string HeaderTitle => CurrentEntity switch
    {
        ActiveTable.Senderistas => "📊 Estadísticas de Senderistas",
        ActiveTable.Rutas => "📊 Estadísticas de Rutas",
        ActiveTable.Agrupaciones => "📊 Estadísticas de Agrupaciones",
        _ => "📊 Estadísticas"
    };

    public string HeaderSubtitle => CurrentEntity switch
    {
        ActiveTable.Senderistas => "Comportamiento demográfico, niveles, participación en salidas y salud de datos",
        ActiveTable.Rutas => "Dificultad oficial, obsolescencia por antigüedad, señal celular y aprovechamiento en salidas",
        ActiveTable.Agrupaciones => "Actividad por agrupación, proporción de guías, salidas convocadas e independientes (@&)",
        _ => string.Empty
    };

    public string GlobalBtnBackground => !UseActiveFilters ? "#0C2D48" : "#0F172A";
    public string GlobalBtnBorder => !UseActiveFilters ? "#38BDF8" : "#253248";
    public string GlobalBtnForeground => !UseActiveFilters ? "#F8FAFC" : "#94A3B8";

    public string FilteredBtnBackground => UseActiveFilters ? "#0C2D48" : "#0F172A";
    public string FilteredBtnBorder => UseActiveFilters ? "#38BDF8" : "#253248";
    public string FilteredBtnForeground => UseActiveFilters ? "#F8FAFC" : "#94A3B8";

    public bool HasRutasMonthlyData => RutasStats?.MonthlyRegistrations?.Count > 0;
    public bool HasRutasTopConvocadas => RutasStats?.TopConvocadas?.Count > 0;
    public bool HasSenderistasTopActivos => SenderistasStats?.TopActivos?.Count > 0;
    public bool HasAgrupacionesMonthlyData => AgrupacionesStats?.MonthlySalidas?.Count > 0;

    public AnalyticsPanelViewModel(
        IAnalyticsService analyticsService,
        IDataRepository repository,
        Func<SenderistaQueryCriteria> getSenderistaCriteria,
        Func<RutaQueryCriteria> getRutaCriteria)
    {
        _analyticsService = analyticsService;
        _repository = repository;
        _getSenderistaCriteria = getSenderistaCriteria;
        _getRutaCriteria = getRutaCriteria;
    }

    partial void OnCurrentEntityChanged(ActiveTable value)
    {
        OnPropertyChanged(nameof(IsSenderistasVisible));
        OnPropertyChanged(nameof(IsRutasVisible));
        OnPropertyChanged(nameof(IsAgrupacionesVisible));
        OnPropertyChanged(nameof(SupportsFilterScope));
        OnPropertyChanged(nameof(HeaderTitle));
        OnPropertyChanged(nameof(HeaderSubtitle));
    }

    partial void OnUseActiveFiltersChanged(bool value)
    {
        OnPropertyChanged(nameof(GlobalBtnBackground));
        OnPropertyChanged(nameof(GlobalBtnBorder));
        OnPropertyChanged(nameof(GlobalBtnForeground));
        OnPropertyChanged(nameof(FilteredBtnBackground));
        OnPropertyChanged(nameof(FilteredBtnBorder));
        OnPropertyChanged(nameof(FilteredBtnForeground));
    }

    [RelayCommand]
    public async Task SetGlobalScopeAsync()
    {
        if (!UseActiveFilters) return;
        UseActiveFilters = false;
        await LoadForEntityAsync(CurrentEntity);
    }

    [RelayCommand]
    public async Task SetFilteredScopeAsync()
    {
        if (UseActiveFilters) return;
        UseActiveFilters = true;
        await LoadForEntityAsync(CurrentEntity);
    }

    [RelayCommand]
    public async Task RefreshAnalyticsAsync()
    {
        _auxTablesSyncedOnce = false;
        await LoadForEntityAsync(CurrentEntity);
    }

    private async Task EnsureCrossTablesCachedAsync()
    {
        if (_auxTablesSyncedOnce) return;
        _auxTablesSyncedOnce = true;

        try
        {
            // Asegurar que existan los cruces en SQLite local (invitaciones, participantes, rutas ligeras, senderistas)
            await _repository.GetInvitacionesAsync(false);
            await _repository.GetParticipantesAsync(false);
            await _repository.GetRutasLightweightAsync(false);
            await _repository.GetSenderistasAsync(false);
            await _repository.GetAgrupacionesAsync(false);
        }
        catch { }
    }

    public async Task LoadForEntityAsync(ActiveTable entity)
    {
        if (entity is not (ActiveTable.Senderistas or ActiveTable.Rutas or ActiveTable.Agrupaciones))
            return;

        CurrentEntity = entity;
        IsLoading = true;
        ErrorMessage = null;

        try
        {
            await EnsureCrossTablesCachedAsync();

            switch (entity)
            {
                case ActiveTable.Senderistas:
                    var sCriteria = UseActiveFilters ? _getSenderistaCriteria() : null;
                    SenderistasStats = await _analyticsService.ComputeSenderistasAnalyticsAsync(sCriteria);
                    ComputedBadgeText = $"⚡ {SenderistasStats.ScopeLabel} · {SenderistasStats.TotalCount:N0} registros · {SenderistasStats.ComputedMs} ms";
                    OnPropertyChanged(nameof(HasSenderistasTopActivos));
                    break;

                case ActiveTable.Rutas:
                    var rCriteria = UseActiveFilters ? _getRutaCriteria() : null;
                    RutasStats = await _analyticsService.ComputeRutasAnalyticsAsync(rCriteria);
                    ComputedBadgeText = $"⚡ {RutasStats.ScopeLabel} · {RutasStats.TotalCount:N0} rutas · {RutasStats.ComputedMs} ms";
                    OnPropertyChanged(nameof(HasRutasMonthlyData));
                    OnPropertyChanged(nameof(HasRutasTopConvocadas));
                    break;

                case ActiveTable.Agrupaciones:
                    AgrupacionesStats = await _analyticsService.ComputeAgrupacionesAnalyticsAsync();
                    ComputedBadgeText = $"⚡ {AgrupacionesStats.TotalCount:N0} agrupaciones · {AgrupacionesStats.ComputedMs} ms";
                    OnPropertyChanged(nameof(HasAgrupacionesMonthlyData));
                    break;
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Error al calcular estadísticas: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }
}
