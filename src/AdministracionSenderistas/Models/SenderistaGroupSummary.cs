using CommunityToolkit.Mvvm.ComponentModel;

namespace AdministracionSenderistas.Models;

public enum SenderistaGroupMode
{
    Ninguno,
    Nivel,
    Sexo,
    NivelYSexo,
    Agrupacion,
    AgrupacionYNivel,
    Rol
}

public sealed class SenderistaGroupModeOption
{
    public SenderistaGroupMode Mode { get; init; }
    public string Label { get; init; } = string.Empty;
    public override string ToString() => Label;
}

public partial class SenderistaGroupSummary : ObservableObject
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

public sealed class SenderistaQueryCriteria
{
    public string? SearchText { get; init; }
    public string? AgrupacionFilter { get; init; }
    public string? NivelFilter { get; init; }
    public string? SexoFilter { get; init; }
    public string? RolFilter { get; init; }
    public SenderistaGroupMode GroupMode { get; init; } = SenderistaGroupMode.Ninguno;
    public string? SelectedGroupPrimaryKey { get; init; }
    public string? SelectedGroupSecondaryKey { get; init; }
}

public sealed class SenderistaQueryResult
{
    public System.Collections.Generic.List<Senderista> Items { get; init; } = new();
    public System.Collections.Generic.List<SenderistaGroupSummary> Groups { get; init; } = new();
    public int TotalMatchingFacets { get; init; }
}
