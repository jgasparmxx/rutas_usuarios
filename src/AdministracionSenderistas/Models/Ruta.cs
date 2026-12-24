using System;
using System.Globalization;
using System.Text.Json.Serialization;
using AdministracionSenderistas.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AdministracionSenderistas.Models;

public partial class Ruta : ObservableObject
{
    public const string DificultadCriterioTooltip =
        "Criterio oficial de dificultad (Distancia GPS y Desnivel +):\n" +
        "• 🟢 Principiante: < 5 km y < 150 m de desnivel +\n" +
        "• 🔵 Intermedio: < 12 km y < 500 m de desnivel +\n" +
        "• 🟠 Experto: < 25 km y < 1,200 m de desnivel +\n" +
        "• 🔴 Nivel Dios: ≥ 25 km o ≥ 1,200 m de desnivel +\n" +
        "(Nota: en requisitos de equipo, Experto y Nivel Dios comparten guía avanzada.)";

    public static double ToKilometers(double? distanciaGps)
    {
        if (distanciaGps == null || distanciaGps <= 0) return 0.0;
        // Las rutas de GPS suelen guardarse en metros (ej. 4829.24 m); si es > 100 asumimos metros
        return distanciaGps.Value > 100.0 ? distanciaGps.Value / 1000.0 : distanciaGps.Value;
    }

    public static string CalcularDificultad(double? distanciaGps, double? desnivelPositivo)
    {
        double km = ToKilometers(distanciaGps);
        double elev = desnivelPositivo ?? 0.0;

        if (km < 5.0 && elev < 150.0) return "Principiante";
        if (km < 12.0 && elev < 500.0) return "Intermedio";
        if (km < 25.0 && elev < 1200.0) return "Experto";
        return "Nivel Dios";
    }

    private string _id = string.Empty;
    [JsonPropertyName("id")]
    public string Id
    {
        get => _id;
        set => SetProperty(ref _id, value);
    }

    private string _nombre = string.Empty;
    [JsonPropertyName("nombre")]
    public string Nombre
    {
        get => _nombre;
        set => SetProperty(ref _nombre, TextNormalizationHelper.RepairMojibakeIfNeeded(value));
    }

    private string? _fecha;
    [JsonPropertyName("fecha")]
    public string? Fecha
    {
        get => _fecha;
        set
        {
            if (SetProperty(ref _fecha, value))
            {
                NotifyFechaChanged();
            }
        }
    }

    private double? _distanciaGps;
    [JsonPropertyName("distancia_gps")]
    public double? DistanciaGps
    {
        get => _distanciaGps;
        set
        {
            if (SetProperty(ref _distanciaGps, value))
            {
                OnPropertyChanged(nameof(DistanciaKmFormateada));
                NotifyDificultadChanged();
            }
        }
    }

    private double? _distanciaBeacons;
    [JsonPropertyName("distancia_beacons")]
    public double? DistanciaBeacons
    {
        get => _distanciaBeacons;
        set => SetProperty(ref _distanciaBeacons, value);
    }

    private double? _latitudOrig;
    [JsonPropertyName("latitud_orig")]
    public double? LatitudOrig
    {
        get => _latitudOrig;
        set => SetProperty(ref _latitudOrig, value);
    }

    private double? _longitudOrig;
    [JsonPropertyName("longitud_orig")]
    public double? LongitudOrig
    {
        get => _longitudOrig;
        set => SetProperty(ref _longitudOrig, value);
    }

    private string? _emailCreador;
    [JsonPropertyName("email_creador")]
    public string? EmailCreador
    {
        get => _emailCreador;
        set => SetProperty(ref _emailCreador, value);
    }

    private string? _telefonoCreador;
    [JsonPropertyName("telefono_creador")]
    public string? TelefonoCreador
    {
        get => _telefonoCreador;
        set => SetProperty(ref _telefonoCreador, value);
    }

    private bool _publico = true;
    [JsonPropertyName("publico")]
    public bool Publico
    {
        get => _publico;
        set => SetProperty(ref _publico, value);
    }

    private string? _agrupacion;
    [JsonPropertyName("agrupacion")]
    public string? Agrupacion
    {
        get => _agrupacion;
        set
        {
            if (SetProperty(ref _agrupacion, value))
            {
                OnPropertyChanged(nameof(AgrupacionDisplay));
            }
        }
    }

    [JsonIgnore]
    public string AgrupacionDisplay => Models.Agrupacion.IsIndependentCode(Agrupacion)
        ? $"Independiente ({Models.Agrupacion.IndependentCode})"
        : Agrupacion!;

    private string? _dificultadOverride;
    [JsonIgnore]
    public string? Dificultad
    {
        get => !string.IsNullOrWhiteSpace(_dificultadOverride) &&
               !string.Equals(_dificultadOverride, "Moderada", StringComparison.OrdinalIgnoreCase)
            ? _dificultadOverride
            : DificultadCalculada;
        set
        {
            if (SetProperty(ref _dificultadOverride, value))
            {
                NotifyDificultadChanged();
            }
        }
    }

    [JsonIgnore]
    public string DificultadCalculada => CalcularDificultad(DistanciaGps, DesnivelPositivo);

    [JsonIgnore]
    public string DificultadBadge => Dificultad switch
    {
        "Principiante" => "🟢 Principiante",
        "Intermedio" => "🔵 Intermedio",
        "Experto" => "🟠 Experto",
        "Nivel Dios" => "🔴 Nivel Dios",
        _ => $"🏷️ {Dificultad}"
    };

    [JsonIgnore]
    public string DificultadColor => Dificultad switch
    {
        "Principiante" => "#34D399",
        "Intermedio" => "#38BDF8",
        "Experto" => "#FB923C",
        "Nivel Dios" => "#F87171",
        _ => "#CBD5E1"
    };

    [JsonIgnore]
    public string DificultadFondo => Dificultad switch
    {
        "Principiante" => "#064E3B",
        "Intermedio" => "#0C2D48",
        "Experto" => "#431407",
        "Nivel Dios" => "#450A0A",
        _ => "#1E293B"
    };

    private string? _duracionEstimada;
    [JsonIgnore]
    public string? DuracionEstimada
    {
        get => _duracionEstimada;
        set
        {
            if (SetProperty(ref _duracionEstimada, value))
            {
                OnPropertyChanged(nameof(DuracionFormateada));
            }
        }
    }

    private long? _duracionSegundos;
    [JsonPropertyName("duracion_segundos")]
    public long? DuracionSegundos
    {
        get => _duracionSegundos;
        set
        {
            if (SetProperty(ref _duracionSegundos, value))
            {
                OnPropertyChanged(nameof(DuracionFormateada));
            }
        }
    }

    private double? _desnivelPositivo;
    [JsonPropertyName("desnivel_positivo")]
    public double? DesnivelPositivo
    {
        get => _desnivelPositivo;
        set
        {
            if (SetProperty(ref _desnivelPositivo, value))
            {
                OnPropertyChanged(nameof(DesnivelPositivoFormateado));
                NotifyDificultadChanged();
            }
        }
    }

    [JsonIgnore]
    public string DesnivelPositivoFormateado => DesnivelPositivo.HasValue && DesnivelPositivo.Value > 0
        ? $"+{DesnivelPositivo.Value:0} m"
        : "0 m";

    private double? _desnivelNegativo;
    [JsonPropertyName("desnivel_negativo")]
    public double? DesnivelNegativo
    {
        get => _desnivelNegativo;
        set => SetProperty(ref _desnivelNegativo, value);
    }

    private int? _contadorSubidas;
    [JsonPropertyName("contador_subidas")]
    public int? ContadorSubidas
    {
        get => _contadorSubidas;
        set => SetProperty(ref _contadorSubidas, value);
    }

    private int? _contadorBajadas;
    [JsonPropertyName("contador_bajadas")]
    public int? ContadorBajadas
    {
        get => _contadorBajadas;
        set => SetProperty(ref _contadorBajadas, value);
    }

    private double? _conectividad;
    [JsonPropertyName("conectividad")]
    public double? Conectividad
    {
        get => _conectividad;
        set => SetProperty(ref _conectividad, value);
    }

    private string? _codigo;
    [JsonPropertyName("codigo")]
    public string? Codigo
    {
        get => _codigo;
        set => SetProperty(ref _codigo, value);
    }

    private string? _fechaHoraInicio;
    [JsonPropertyName("fecha_hora_inicio")]
    public string? FechaHoraInicio
    {
        get => _fechaHoraInicio;
        set
        {
            if (SetProperty(ref _fechaHoraInicio, value))
            {
                NotifyFechaChanged();
            }
        }
    }

    private string? _fechaHoraFin;
    [JsonPropertyName("fecha_hora_fin")]
    public string? FechaHoraFin
    {
        get => _fechaHoraFin;
        set => SetProperty(ref _fechaHoraFin, value);
    }

    private string? _fechaRegistroNube;
    [JsonPropertyName("fecha_registro_nube")]
    public string? FechaRegistroNube
    {
        get => _fechaRegistroNube;
        set
        {
            if (SetProperty(ref _fechaRegistroNube, value))
            {
                NotifyFechaChanged();
            }
        }
    }

    [JsonIgnore]
    public string? FechaReferenciaRaw =>
        !string.IsNullOrWhiteSpace(FechaHoraInicio) ? FechaHoraInicio :
        !string.IsNullOrWhiteSpace(FechaRegistroNube) ? FechaRegistroNube :
        !string.IsNullOrWhiteSpace(Fecha) ? Fecha : null;

    [JsonIgnore]
    public DateTime? FechaReferenciaDt
    {
        get
        {
            string? raw = FechaReferenciaRaw;
            if (string.IsNullOrWhiteSpace(raw)) return null;
            if (DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dto))
                return dto.LocalDateTime;
            if (DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var dt))
                return dt;
            return null;
        }
    }

    [JsonIgnore]
    public string FechaDisplay => FechaReferenciaDt.HasValue
        ? FechaReferenciaDt.Value.ToString("dd/MM/yyyy")
        : "—";

    [JsonIgnore]
    public string FechaSortKey => FechaReferenciaDt.HasValue
        ? FechaReferenciaDt.Value.ToString("yyyy-MM-dd")
        : string.Empty;

    private string? _datosEncriptados;
    [JsonPropertyName("datos_encriptados")]
    public string? DatosEncriptados
    {
        get => _datosEncriptados;
        set => SetProperty(ref _datosEncriptados, value);
    }

    private string? _descripcion;
    [JsonPropertyName("descripcion")]
    public string? Descripcion
    {
        get => _descripcion;
        set => SetProperty(ref _descripcion, TextNormalizationHelper.RepairMojibakeIfNeeded(value));
    }

    [JsonIgnore]
    public string DistanciaKmFormateada
    {
        get
        {
            double kms = ToKilometers(DistanciaGps);
            return $"{kms:F2} km";
        }
    }

    [JsonIgnore]
    public string DuracionFormateada
    {
        get
        {
            if (DuracionSegundos == null || DuracionSegundos <= 0)
                return !string.IsNullOrWhiteSpace(DuracionEstimada) ? DuracionEstimada : "--:--";

            long totalSec = DuracionSegundos.Value;
            long hrs = totalSec / 3600;
            long mins = (totalSec % 3600) / 60;
            long secs = totalSec % 60;
            return hrs > 0 ? $"{hrs}h {mins:00}m" : $"{mins}m {secs:00}s";
        }
    }

    private string? _fupdate;
    [JsonPropertyName("fupdate")]
    public string? Fupdate
    {
        get => _fupdate;
        set => SetProperty(ref _fupdate, value);
    }

    private void NotifyDificultadChanged()
    {
        OnPropertyChanged(nameof(Dificultad));
        OnPropertyChanged(nameof(DificultadCalculada));
        OnPropertyChanged(nameof(DificultadBadge));
        OnPropertyChanged(nameof(DificultadColor));
        OnPropertyChanged(nameof(DificultadFondo));
    }

    private void NotifyFechaChanged()
    {
        OnPropertyChanged(nameof(FechaReferenciaRaw));
        OnPropertyChanged(nameof(FechaReferenciaDt));
        OnPropertyChanged(nameof(FechaDisplay));
        OnPropertyChanged(nameof(FechaSortKey));
    }

    public Ruta Clone() => new()
    {
        Id = Id,
        Nombre = Nombre,
        Fecha = Fecha,
        DistanciaGps = DistanciaGps,
        DistanciaBeacons = DistanciaBeacons,
        LatitudOrig = LatitudOrig,
        LongitudOrig = LongitudOrig,
        EmailCreador = EmailCreador,
        TelefonoCreador = TelefonoCreador,
        Publico = Publico,
        Agrupacion = Agrupacion,
        Dificultad = DificultadCalculada,
        DuracionEstimada = DuracionEstimada,
        DuracionSegundos = DuracionSegundos,
        DesnivelPositivo = DesnivelPositivo,
        DesnivelNegativo = DesnivelNegativo,
        ContadorSubidas = ContadorSubidas,
        ContadorBajadas = ContadorBajadas,
        Conectividad = Conectividad,
        Codigo = Codigo,
        FechaHoraInicio = FechaHoraInicio,
        FechaHoraFin = FechaHoraFin,
        FechaRegistroNube = FechaRegistroNube,
        DatosEncriptados = DatosEncriptados,
        Descripcion = Descripcion,
        Fupdate = Fupdate
    };
}
