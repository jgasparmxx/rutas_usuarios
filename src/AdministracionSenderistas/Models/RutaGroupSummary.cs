using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AdministracionSenderistas.Models;

public enum RutaGroupMode
{
    Ninguno,
    Dificultad,
    Agrupacion,
    AgrupacionYDificultad,
    Antiguedad,
    AnioMes,
    Visibilidad
}

public enum RutaDatePreset
{
    Todas,
    Ultimos30Dias,
    Ultimos3Meses,
    Ultimos6Meses,
    MasDe6Meses,
    MasDe1Anio
}

public sealed class RutaGroupModeOption
{
    public RutaGroupMode Mode { get; init; }
    public string Label { get; init; } = string.Empty;
    public override string ToString() => Label;
}

public sealed class RutaDatePresetOption
{
    public RutaDatePreset Preset { get; init; }
    public string Label { get; init; } = string.Empty;
    public override string ToString() => Label;
}

public partial class RutaGroupSummary : ObservableObject
{
    public bool IsAllItem { get; init; }
    public string PrimaryKey { get; init; } = string.Empty;
    public string? SecondaryKey { get; init; }
    public string DisplayLabel { get; init; } = string.Empty;
    public string SubLabel { get; init; } = string.Empty;
    public int Count { get; init; }
    public double Percentage { get; init; }
    public string PercentageText => $"{Percentage:0.#}%";
    public string CountBadge => Count.ToString("N0");

    [ObservableProperty]
    private bool _isSelected;

    public string CardBackground => IsSelected ? "#0C2D48" : "#0F172A";
    public string CardBorderBrush => IsSelected ? "#38BDF8" : "#1E293B";
    public string TitleForeground => IsSelected ? "#F8FAFC" : "#CBD5E1";

    partial void OnIsSelectedChanged(bool value)
    {
        OnPropertyChanged(nameof(CardBackground));
        OnPropertyChanged(nameof(CardBorderBrush));
        OnPropertyChanged(nameof(TitleForeground));
    }
}

public sealed class RutaQueryCriteria
{
    public string? SearchText { get; init; }
    public string? AgrupacionFilter { get; init; }
    public string? DificultadFilter { get; init; }
    public string? VisibilidadFilter { get; init; } // Todas, Públicas, Privadas
    public RutaDatePreset DatePreset { get; init; } = RutaDatePreset.Todas;
    public RutaGroupMode GroupMode { get; init; } = RutaGroupMode.Ninguno;
    public string? SelectedGroupPrimaryKey { get; init; }
    public string? SelectedGroupSecondaryKey { get; init; }
}

public sealed class RutaQueryResult
{
    public List<Ruta> Items { get; init; } = new();
    public List<RutaGroupSummary> Groups { get; init; } = new();
    public int TotalMatchingFacets { get; init; }
}
