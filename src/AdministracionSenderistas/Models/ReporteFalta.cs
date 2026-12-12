using System;
using System.Text.Json.Serialization;
using AdministracionSenderistas.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AdministracionSenderistas.Models;

public partial class ReporteFalta : ObservableObject
{
    private long _idReporte;
    [JsonPropertyName("id_reporte")]
    public long IdReporte
    {
        get => _idReporte;
        set => SetProperty(ref _idReporte, value);
    }

    private string _folio = string.Empty;
    [JsonPropertyName("folio")]
    public string Folio
    {
        get => _folio;
        set => SetProperty(ref _folio, value);
    }

    private string? _reportanteNombre;
    [JsonPropertyName("reportante_nombre")]
    public string? ReportanteNombre
    {
        get => _reportanteNombre;
        set => SetProperty(ref _reportanteNombre, value);
    }

    private string? _reportanteEmail;
    [JsonPropertyName("reportante_email")]
    public string? ReportanteEmail
    {
        get => _reportanteEmail;
        set => SetProperty(ref _reportanteEmail, value);
    }

    private string? _reportanteTelefono;
    [JsonPropertyName("reportante_telefono")]
    public string? ReportanteTelefono
    {
        get => _reportanteTelefono;
        set => SetProperty(ref _reportanteTelefono, value);
    }

    private bool _esPropietarioTerreno;
    [JsonPropertyName("es_propietario_terreno")]
    public bool EsPropietarioTerreno
    {
        get => _esPropietarioTerreno;
        set
        {
            if (SetProperty(ref _esPropietarioTerreno, value))
            {
                OnPropertyChanged(nameof(PropietarioTexto));
            }
        }
    }

    private string? _origen = "WEB";
    [JsonPropertyName("origen")]
    public string? Origen
    {
        get => _origen;
        set => SetProperty(ref _origen, value);
    }

    private string? _fechaDescubrimiento;
    [JsonPropertyName("fecha_descubrimiento")]
    public string? FechaDescubrimiento
    {
        get => _fechaDescubrimiento;
        set => SetProperty(ref _fechaDescubrimiento, value);
    }

    private string? _idAgrupacionReferencia;
    [JsonPropertyName("id_agrupacion_referencia")]
    public string? IdAgrupacionReferencia
    {
        get => _idAgrupacionReferencia;
        set => SetProperty(ref _idAgrupacionReferencia, value);
    }

    private string? _agrupacionReferencia;
    [JsonPropertyName("agrupacion_referencia")]
    public string? AgrupacionReferencia
    {
        get => _agrupacionReferencia;
        set => SetProperty(ref _agrupacionReferencia, value);
    }

    private string? _rutaReferencia;
    [JsonPropertyName("ruta_referencia")]
    public string? RutaReferencia
    {
        get => _rutaReferencia;
        set => SetProperty(ref _rutaReferencia, value);
    }

    private string? _puntoReferencia;
    [JsonPropertyName("punto_referencia")]
    public string? PuntoReferencia
    {
        get => _puntoReferencia;
        set => SetProperty(ref _puntoReferencia, value);
    }

    private string? _tipoFalta;
    [JsonPropertyName("tipo_falta")]
    public string? TipoFalta
    {
        get => _tipoFalta;
        set => SetProperty(ref _tipoFalta, value);
    }

    private string? _descripcionFalta;
    [JsonPropertyName("descripcion_falta")]
    public string? DescripcionFalta
    {
        get => _descripcionFalta;
        set => SetProperty(ref _descripcionFalta, value);
    }

    private string? _accionSolicitada;
    [JsonPropertyName("accion_solicitada")]
    public string? AccionSolicitada
    {
        get => _accionSolicitada;
        set => SetProperty(ref _accionSolicitada, value);
    }

    private byte[]? _evidenciaImagen;
    [JsonPropertyName("evidencia_imagen")]
    [JsonConverter(typeof(PostgresByteaJsonConverter))]
    public byte[]? EvidenciaImagen
    {
        get => _evidenciaImagen;
        set
        {
            if (SetProperty(ref _evidenciaImagen, value))
            {
                OnPropertyChanged(nameof(HasEvidencia));
                OnPropertyChanged(nameof(EvidenciaTexto));
                OnPropertyChanged(nameof(EvidenciaSizeText));
            }
        }
    }

    private string _estado = "R";
    [JsonPropertyName("estado")]
    public string Estado
    {
        get => _estado;
        set
        {
            var normalized = string.IsNullOrWhiteSpace(value) ? "R" : value.Trim().Substring(0, 1).ToUpperInvariant();
            if (SetProperty(ref _estado, normalized))
            {
                OnPropertyChanged(nameof(EstadoDescripcion));
                OnPropertyChanged(nameof(EstadoColor));
            }
        }
    }

    private string _prioridad = "NORMAL";
    [JsonPropertyName("prioridad")]
    public string Prioridad
    {
        get => _prioridad;
        set
        {
            if (SetProperty(ref _prioridad, string.IsNullOrWhiteSpace(value) ? "NORMAL" : value.Trim().ToUpperInvariant()))
            {
                OnPropertyChanged(nameof(PrioridadColor));
            }
        }
    }

    private string? _idRutaInvestigada;
    [JsonPropertyName("id_ruta_investigada")]
    public string? IdRutaInvestigada
    {
        get => _idRutaInvestigada;
        set => SetProperty(ref _idRutaInvestigada, value);
    }

    private string? _idAgrupacionInvestigada;
    [JsonPropertyName("id_agrupacion_investigada")]
    public string? IdAgrupacionInvestigada
    {
        get => _idAgrupacionInvestigada;
        set => SetProperty(ref _idAgrupacionInvestigada, value);
    }

    private string? _emailInfractor;
    [JsonPropertyName("email_infractor")]
    public string? EmailInfractor
    {
        get => _emailInfractor;
        set => SetProperty(ref _emailInfractor, value);
    }

    private int? _puntoIndiceInvestigado;
    [JsonPropertyName("punto_indice_investigado")]
    public int? PuntoIndiceInvestigado
    {
        get => _puntoIndiceInvestigado;
        set
        {
            if (SetProperty(ref _puntoIndiceInvestigado, value))
            {
                OnPropertyChanged(nameof(PuntoIndiceTexto));
            }
        }
    }

    private string? _accionAplicada;
    [JsonPropertyName("accion_aplicada")]
    public string? AccionAplicada
    {
        get => _accionAplicada;
        set => SetProperty(ref _accionAplicada, value);
    }

    private string? _notasInvestigacion;
    [JsonPropertyName("notas_investigacion")]
    public string? NotasInvestigacion
    {
        get => _notasInvestigacion;
        set => SetProperty(ref _notasInvestigacion, value);
    }

    private string? _atendidoPor;
    [JsonPropertyName("atendido_por")]
    public string? AtendidoPor
    {
        get => _atendidoPor;
        set => SetProperty(ref _atendidoPor, value);
    }

    private bool _notificadoEmail;
    [JsonPropertyName("notificado_email")]
    public bool NotificadoEmail
    {
        get => _notificadoEmail;
        set
        {
            if (SetProperty(ref _notificadoEmail, value))
            {
                OnPropertyChanged(nameof(NotificadoTexto));
            }
        }
    }

    private string? _fechaNotificacion;
    [JsonPropertyName("fecha_notificacion")]
    public string? FechaNotificacion
    {
        get => _fechaNotificacion;
        set => SetProperty(ref _fechaNotificacion, value);
    }

    private string? _fechaRegistro;
    [JsonPropertyName("fecha_registro")]
    public string? FechaRegistro
    {
        get => _fechaRegistro;
        set => SetProperty(ref _fechaRegistro, value);
    }

    private string? _fechaAtencion;
    [JsonPropertyName("fecha_atencion")]
    public string? FechaAtencion
    {
        get => _fechaAtencion;
        set => SetProperty(ref _fechaAtencion, value);
    }

    private string? _fechaSolucion;
    [JsonPropertyName("fecha_solucion")]
    public string? FechaSolucion
    {
        get => _fechaSolucion;
        set => SetProperty(ref _fechaSolucion, value);
    }

    private string? _fupdate;
    [JsonPropertyName("fupdate")]
    public string? Fupdate
    {
        get => _fupdate;
        set => SetProperty(ref _fupdate, value);
    }

    // --- Propiedades calculadas para UI ---

    [JsonIgnore]
    public bool HasEvidencia => EvidenciaImagen != null && EvidenciaImagen.Length > 0;

    [JsonIgnore]
    public string EvidenciaTexto => HasEvidencia ? "📷 Sí" : "—";

    [JsonIgnore]
    public string EvidenciaSizeText => HasEvidencia ? $"{EvidenciaImagen!.Length / 1024.0:F1} KB" : "Sin imagen";

    [JsonIgnore]
    public string PropietarioTexto => EsPropietarioTerreno ? "⚠ Propietario" : "Usuario";

    [JsonIgnore]
    public string PuntoIndiceTexto
    {
        get => PuntoIndiceInvestigado?.ToString() ?? string.Empty;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                PuntoIndiceInvestigado = null;
            }
            else if (int.TryParse(value.Trim(), out int idx) && idx > 0)
            {
                PuntoIndiceInvestigado = idx;
            }
            OnPropertyChanged();
        }
    }

    [JsonIgnore]
    public string EstadoDescripcion => (Estado ?? "R").Trim().ToUpperInvariant() switch
    {
        "R" => "R - Recibido",
        "A" => "A - En Atención",
        "E" => "E - En Evaluación",
        "S" => "S - Solucionado",
        "D" => "D - Descartado",
        _ => Estado ?? "R"
    };

    [JsonIgnore]
    public string EstadoColor => (Estado ?? "R").Trim().ToUpperInvariant() switch
    {
        "R" => "#F59E0B",
        "A" or "E" => "#38BDF8",
        "S" => "#10B981",
        "D" => "#94A3B8",
        _ => "#CBD5E1"
    };

    [JsonIgnore]
    public string PrioridadColor => (Prioridad ?? "NORMAL").Trim().ToUpperInvariant() switch
    {
        "URGENTE" or "CRITICA" => "#EF4444",
        "ALTA" => "#F97316",
        "NORMAL" => "#38BDF8",
        "BAJA" => "#94A3B8",
        _ => "#CBD5E1"
    };

    [JsonIgnore]
    public string NotificadoTexto => NotificadoEmail ? "✉ Enviado" : "⏳ Pendiente";

    public ReporteFalta Clone() => new()
    {
        IdReporte = IdReporte,
        Folio = Folio,
        ReportanteNombre = ReportanteNombre,
        ReportanteEmail = ReportanteEmail,
        ReportanteTelefono = ReportanteTelefono,
        EsPropietarioTerreno = EsPropietarioTerreno,
        Origen = Origen,
        FechaDescubrimiento = FechaDescubrimiento,
        IdAgrupacionReferencia = IdAgrupacionReferencia,
        AgrupacionReferencia = AgrupacionReferencia,
        RutaReferencia = RutaReferencia,
        PuntoReferencia = PuntoReferencia,
        TipoFalta = TipoFalta,
        DescripcionFalta = DescripcionFalta,
        AccionSolicitada = AccionSolicitada,
        EvidenciaImagen = EvidenciaImagen != null ? (byte[])EvidenciaImagen.Clone() : null,
        Estado = Estado,
        Prioridad = Prioridad,
        IdRutaInvestigada = IdRutaInvestigada,
        IdAgrupacionInvestigada = IdAgrupacionInvestigada,
        EmailInfractor = EmailInfractor,
        PuntoIndiceInvestigado = PuntoIndiceInvestigado,
        AccionAplicada = AccionAplicada,
        NotasInvestigacion = NotasInvestigacion,
        AtendidoPor = AtendidoPor,
        NotificadoEmail = NotificadoEmail,
        FechaNotificacion = FechaNotificacion,
        FechaRegistro = FechaRegistro,
        FechaAtencion = FechaAtencion,
        FechaSolucion = FechaSolucion,
        Fupdate = Fupdate
    };
}

/// <summary>
/// DTO específico para PATCH en PostgREST sobre reporte_falta.
/// Garantiza que los campos limpiados a null se serialicen explícitamente como null
/// y evita sobreescribir evidencia_imagen, fecha_registro o id_reporte.
/// </summary>
public class ReporteFaltaResolutionPatch
{
    [JsonPropertyName("estado")]
    public string Estado { get; set; } = "R";

    [JsonPropertyName("prioridad")]
    public string Prioridad { get; set; } = "NORMAL";

    [JsonPropertyName("id_ruta_investigada")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? IdRutaInvestigada { get; set; }

    [JsonPropertyName("id_agrupacion_investigada")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? IdAgrupacionInvestigada { get; set; }

    [JsonPropertyName("email_infractor")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? EmailInfractor { get; set; }

    [JsonPropertyName("punto_indice_investigado")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? PuntoIndiceInvestigado { get; set; }

    [JsonPropertyName("accion_aplicada")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? AccionAplicada { get; set; }

    [JsonPropertyName("notas_investigacion")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? NotasInvestigacion { get; set; }

    [JsonPropertyName("atendido_por")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? AtendidoPor { get; set; }

    [JsonPropertyName("notificado_email")]
    public bool NotificadoEmail { get; set; }

    [JsonPropertyName("fecha_notificacion")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? FechaNotificacion { get; set; }

    [JsonPropertyName("fecha_atencion")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? FechaAtencion { get; set; }

    [JsonPropertyName("fecha_solucion")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? FechaSolucion { get; set; }

    public static ReporteFaltaResolutionPatch FromModel(ReporteFalta r)
    {
        static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        return new ReporteFaltaResolutionPatch
        {
            Estado = string.IsNullOrWhiteSpace(r.Estado) ? "R" : r.Estado.Trim().Substring(0, 1).ToUpperInvariant(),
            Prioridad = string.IsNullOrWhiteSpace(r.Prioridad) ? "NORMAL" : r.Prioridad.Trim().ToUpperInvariant(),
            IdRutaInvestigada = Clean(r.IdRutaInvestigada),
            IdAgrupacionInvestigada = Clean(r.IdAgrupacionInvestigada),
            EmailInfractor = Clean(r.EmailInfractor),
            PuntoIndiceInvestigado = r.PuntoIndiceInvestigado,
            AccionAplicada = Clean(r.AccionAplicada),
            NotasInvestigacion = Clean(r.NotasInvestigacion),
            AtendidoPor = Clean(r.AtendidoPor),
            NotificadoEmail = r.NotificadoEmail,
            FechaNotificacion = Clean(r.FechaNotificacion),
            FechaAtencion = Clean(r.FechaAtencion),
            FechaSolucion = Clean(r.FechaSolucion)
        };
    }
}
