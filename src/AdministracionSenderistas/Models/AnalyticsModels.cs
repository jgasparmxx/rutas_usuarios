using System.Collections.Generic;

namespace AdministracionSenderistas.Models;

public sealed class KpiCardItem
{
    public string Icon { get; init; } = "📊";
    public string Title { get; init; } = string.Empty;
    public string Value { get; init; } = "0";
    public string Subtitle { get; init; } = string.Empty;
    public string AccentColor { get; init; } = "#38BDF8";
}

public sealed class BarMetricItem
{
    public string Label { get; init; } = string.Empty;
    public int Count { get; init; }
    public string CountText => Count.ToString("N0");
    public double Percentage { get; init; }
    public string PercentageText => $"{Percentage:0.#}%";
    public string BarColor { get; init; } = "#38BDF8";
    public string SecondaryText { get; init; } = string.Empty;
}

public sealed class MonthlyColumnItem
{
    public string MonthKey { get; init; } = string.Empty;
    public string ShortLabel { get; init; } = string.Empty;
    public int PrimaryValue { get; init; }
    public int SecondaryValue { get; init; }
    public double BarHeightPx { get; init; }
    public string ValueLabel => PrimaryValue.ToString("N0");
    public string TooltipText { get; init; } = string.Empty;
    public string BarColor { get; init; } = "#38BDF8";
}

public sealed class RankingRowItem
{
    public int Rank { get; init; }
    public string RankText => $"#{Rank}";
    public string Title { get; init; } = string.Empty;
    public string Subtitle { get; init; } = string.Empty;
    public string PrimaryMetric { get; init; } = string.Empty;
    public string SecondaryMetric { get; init; } = string.Empty;
    public string BadgeColor { get; init; } = "#34D399";
}

public sealed class AlertNoticeItem
{
    public string Icon { get; init; } = "⚠️";
    public string Message { get; init; } = string.Empty;
    public string AccentColor { get; init; } = "#F59E0B";
    public string BackgroundColor { get; init; } = "#281D08";
}

public sealed class AgrupacionPerformanceRow
{
    public string IdAgrupacion { get; init; } = string.Empty;
    public string Nombre { get; init; } = string.Empty;
    public int Miembros { get; init; }
    public int Guias { get; init; }
    public int Rutas { get; init; }
    public int Salidas { get; init; }
    public int AsistentesTotal { get; init; }
    public double PromedioAsistentes { get; init; }
    public string PromedioAsistentesTexto => Salidas > 0 ? $"{PromedioAsistentes:0.0}" : "—";
    public string UltimaSalidaDisplay { get; init; } = "Sin salidas";
    public string EstadoBadge { get; init; } = "Sin actividad";
    public string EstadoColor { get; init; } = "#94A3B8";
    public string EstadoFondo { get; init; } = "#1E293B";
}

public sealed class SenderistasAnalyticsSnapshot
{
    public string ScopeLabel { get; init; } = "Todo el catálogo";
    public long ComputedMs { get; init; }
    public int TotalCount { get; init; }
    public List<KpiCardItem> Kpis { get; init; } = new();
    public List<BarMetricItem> ByNivel { get; init; } = new();
    public List<BarMetricItem> BySexo { get; init; } = new();
    public List<BarMetricItem> ByEdad { get; init; } = new();
    public List<BarMetricItem> ByRol { get; init; } = new();
    public List<BarMetricItem> ByAgrupacion { get; init; } = new();
    public List<BarMetricItem> ByMinDistancia { get; init; } = new();
    public List<RankingRowItem> TopActivos { get; init; } = new();
    public List<AlertNoticeItem> Alerts { get; init; } = new();
}

public sealed class RutasAnalyticsSnapshot
{
    public string ScopeLabel { get; init; } = "Todo el catálogo";
    public long ComputedMs { get; init; }
    public int TotalCount { get; init; }
    public List<KpiCardItem> Kpis { get; init; } = new();
    public List<BarMetricItem> ByDificultad { get; init; } = new();
    public List<BarMetricItem> ByAntiguedad { get; init; } = new();
    public List<BarMetricItem> ByConectividad { get; init; } = new();
    public List<BarMetricItem> ByAgrupacion { get; init; } = new();
    public List<MonthlyColumnItem> MonthlyRegistrations { get; init; } = new();
    public List<RankingRowItem> TopConvocadas { get; init; } = new();
    public List<RankingRowItem> TopCreadores { get; init; } = new();
    public List<AlertNoticeItem> Alerts { get; init; } = new();
}

public sealed class AgrupacionesAnalyticsSnapshot
{
    public string ScopeLabel { get; init; } = "Todas las agrupaciones";
    public long ComputedMs { get; init; }
    public int TotalCount { get; init; }
    public List<KpiCardItem> Kpis { get; init; } = new();
    public List<AgrupacionPerformanceRow> PerformanceRows { get; init; } = new();
    public List<BarMetricItem> MiembrosAgrupVsIndep { get; init; } = new();
    public List<BarMetricItem> RutasAgrupVsIndep { get; init; } = new();
    public List<MonthlyColumnItem> MonthlySalidas { get; init; } = new();
    public List<AlertNoticeItem> Alerts { get; init; } = new();
}
