using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AdministracionSenderistas.Models;

public partial class RequisitoSenderismo : ObservableObject
{
    private string _id = string.Empty;
    [JsonPropertyName("id")]
    public string Id
    {
        get => _id;
        set => SetProperty(ref _id, value);
    }

    private string _nivelCodigo = string.Empty;
    [JsonPropertyName("nivel_codigo")]
    public string NivelCodigo
    {
        get => _nivelCodigo;
        set
        {
            if (SetProperty(ref _nivelCodigo, value))
            {
                OnPropertyChanged(nameof(NivelBadge));
                OnPropertyChanged(nameof(NivelButtonCaption));
                OnPropertyChanged(nameof(NivelColor));
                OnPropertyChanged(nameof(NivelFondo));
            }
        }
    }

    private string _nivelNombre = string.Empty;
    [JsonPropertyName("nivel_nombre")]
    public string NivelNombre
    {
        get => _nivelNombre;
        set
        {
            if (SetProperty(ref _nivelNombre, value))
            {
                OnPropertyChanged(nameof(NivelButtonCaption));
            }
        }
    }

    private string _descripcionTerreno = string.Empty;
    [JsonPropertyName("descripcion_terreno")]
    public string DescripcionTerreno
    {
        get => _descripcionTerreno;
        set => SetProperty(ref _descripcionTerreno, value);
    }

    private string _equipoRequerido = string.Empty;
    [JsonPropertyName("equipo_requerido")]
    public string EquipoRequerido
    {
        get => _equipoRequerido;
        set
        {
            if (SetProperty(ref _equipoRequerido, value))
            {
                OnPropertyChanged(nameof(EquipoSeccionesResumen));
                OnPropertyChanged(nameof(EquipoConteoResumen));
                OnPropertyChanged(nameof(EquipoEstadisticasResumen));
                OnPropertyChanged(nameof(EquipoPreview));
            }
        }
    }

    private string? _fupdate;
    [JsonPropertyName("fupdate")]
    public string? Fupdate
    {
        get => _fupdate;
        set
        {
            if (SetProperty(ref _fupdate, value))
            {
                OnPropertyChanged(nameof(FupdateDisplay));
            }
        }
    }

    private bool _isSelectedTab;
    [JsonIgnore]
    public bool IsSelectedTab
    {
        get => _isSelectedTab;
        set
        {
            if (SetProperty(ref _isSelectedTab, value))
            {
                OnPropertyChanged(nameof(TabBackground));
                OnPropertyChanged(nameof(TabBorderBrush));
                OnPropertyChanged(nameof(TabForeground));
            }
        }
    }

    [JsonIgnore]
    public string NivelButtonCaption => (NivelCodigo ?? string.Empty).Trim().ToUpperInvariant() switch
    {
        "PRINCIPIANTE" => "🟢 Principiante",
        "INTERMEDIO" => "🔵 Intermedio",
        "AVANZADO" => "🔴 Experto / Nivel Dios",
        "EXPERTO" => "🔴 Experto / Nivel Dios",
        "NIVEL_DIOS" => "🟣 Nivel Dios",
        "" => "✨ Nuevo Nivel",
        _ => !string.IsNullOrWhiteSpace(NivelNombre) ? $"🏷️ {NivelNombre}" : $"🏷️ {NivelCodigo}"
    };

    [JsonIgnore]
    public string NivelBadge => (NivelCodigo ?? string.Empty).Trim().ToUpperInvariant() switch
    {
        "PRINCIPIANTE" => "🟢 PRINCIPIANTE",
        "INTERMEDIO" => "🔵 INTERMEDIO",
        "AVANZADO" => "🔴 EXPERTO / NIVEL DIOS",
        "EXPERTO" => "🔴 EXPERTO / NIVEL DIOS",
        "NIVEL_DIOS" => "🟣 NIVEL DIOS",
        "" => "⚪ SIN NIVEL",
        var other => $"🏷️ {other}"
    };

    [JsonIgnore]
    public string NivelColor => (NivelCodigo ?? string.Empty).Trim().ToUpperInvariant() switch
    {
        "PRINCIPIANTE" => "#34D399",
        "INTERMEDIO" => "#38BDF8",
        "AVANZADO" => "#F87171",
        "EXPERTO" => "#F87171",
        "NIVEL_DIOS" => "#C084FC",
        _ => "#CBD5E1"
    };

    [JsonIgnore]
    public string NivelFondo => (NivelCodigo ?? string.Empty).Trim().ToUpperInvariant() switch
    {
        "PRINCIPIANTE" => "#064E3B",
        "INTERMEDIO" => "#0C2D48",
        "AVANZADO" => "#450A0A",
        "EXPERTO" => "#450A0A",
        "NIVEL_DIOS" => "#3B0764",
        _ => "#1E293B"
    };

    [JsonIgnore]
    public string TabBackground => IsSelectedTab ? NivelFondo : "#0F172A";

    [JsonIgnore]
    public string TabBorderBrush => IsSelectedTab ? NivelColor : "#253248";

    [JsonIgnore]
    public string TabForeground => IsSelectedTab ? "#F8FAFC" : "#94A3B8";

    [JsonIgnore]
    public string EquipoSeccionesResumen
    {
        get
        {
            if (string.IsNullOrWhiteSpace(EquipoRequerido))
                return "Sin equipo especificado";

            var secciones = new List<string>();
            foreach (var rawLine in EquipoRequerido.Split('\n'))
            {
                var line = rawLine.Trim().Trim('*', '_', '~');
                if (line.Length >= 3 && line.EndsWith(':') && !line.StartsWith('-') && !line.StartsWith('•'))
                {
                    var title = line.TrimEnd(':');
                    if (title == title.ToUpperInvariant())
                    {
                        secciones.Add(CultureInfo.GetCultureInfo("es-MX").TextInfo.ToTitleCase(title.ToLowerInvariant()));
                    }
                }
            }

            return secciones.Count > 0
                ? string.Join("  •  ", secciones)
                : "Lista general de requisitos";
        }
    }

    [JsonIgnore]
    public string EquipoConteoResumen
    {
        get
        {
            if (string.IsNullOrWhiteSpace(EquipoRequerido))
                return "0 elementos";

            var lines = EquipoRequerido.Split('\n').Select(l => l.Trim()).Where(l => !string.IsNullOrEmpty(l)).ToList();
            int secciones = lines.Count(l =>
            {
                var clean = l.Trim('*', '_', '~');
                return clean.EndsWith(':') && !clean.StartsWith('-') && !clean.StartsWith('•') && clean == clean.ToUpperInvariant();
            });
            int items = lines.Count(l => l.StartsWith('-') || l.StartsWith('•'));

            if (secciones > 0 && items > 0)
                return $"{secciones} secciones · {items} requisitos";
            if (items > 0)
                return $"{items} requisitos";
            return $"{lines.Count} líneas";
        }
    }

    [JsonIgnore]
    public string EquipoEstadisticasResumen =>
        $"{EquipoConteoResumen} · {(EquipoRequerido?.Length ?? 0)} caracteres";

    [JsonIgnore]
    public string EquipoPreview
    {
        get
        {
            if (string.IsNullOrWhiteSpace(EquipoRequerido))
                return "—";

            var lines = EquipoRequerido
                .Replace("\r\n", "\n")
                .Split('\n')
                .Select(l => l.Trim())
                .Where(l => !string.IsNullOrWhiteSpace(l))
                .ToList();

            return lines.Count <= 4
                ? string.Join("\n", lines)
                : string.Join("\n", lines.Take(4)) + "\n… (ver lista completa)";
        }
    }

    [JsonIgnore]
    public string FupdateDisplay
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Fupdate))
                return "—";
            if (DateTime.TryParse(Fupdate, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var dt))
                return dt.ToLocalTime().ToString("dd/MM/yyyy HH:mm");
            return Fupdate;
        }
    }

    public RequisitoSenderismo Clone() => new()
    {
        Id = Id,
        NivelCodigo = NivelCodigo,
        NivelNombre = NivelNombre,
        DescripcionTerreno = DescripcionTerreno,
        EquipoRequerido = EquipoRequerido,
        Fupdate = Fupdate
    };
}
