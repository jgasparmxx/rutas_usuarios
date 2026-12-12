using System;
using System.Text.Json.Serialization;
using AdministracionSenderistas.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AdministracionSenderistas.Models;

public partial class Agrupacion : ObservableObject
{
    /// <summary>
    /// Código oficial utilizado en la aplicación Android para "No pertenezco a ninguna agrupación" / Independiente.
    /// </summary>
    public const string IndependentCode = "@&";

    public static bool IsIndependentCode(string? value) =>
        string.IsNullOrWhiteSpace(value) ||
        string.Equals(value.Trim(), IndependentCode, StringComparison.OrdinalIgnoreCase);

    public static bool MatchesAgrupacion(string? candidate, Agrupacion agrupacion)
    {
        if (string.IsNullOrWhiteSpace(candidate) || agrupacion == null) return false;
        string clean = candidate.Trim();
        return (!string.IsNullOrWhiteSpace(agrupacion.IdAgrupacion) &&
                string.Equals(clean, agrupacion.IdAgrupacion.Trim(), StringComparison.OrdinalIgnoreCase)) ||
               (!string.IsNullOrWhiteSpace(agrupacion.Nombre) &&
                string.Equals(clean, agrupacion.Nombre.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    private string _idAgrupacion = string.Empty;
    [JsonPropertyName("id_agrupacion")]
    public string IdAgrupacion
    {
        get => _idAgrupacion;
        set => SetProperty(ref _idAgrupacion, value);
    }

    private string _nombre = string.Empty;
    [JsonPropertyName("nombre")]
    public string Nombre
    {
        get => _nombre;
        set => SetProperty(ref _nombre, value);
    }

    private string? _responsable;
    [JsonPropertyName("responsable")]
    public string? Responsable
    {
        get => _responsable;
        set => SetProperty(ref _responsable, value);
    }

    private string? _telefono;
    [JsonPropertyName("telefono")]
    public string? Telefono
    {
        get => _telefono;
        set => SetProperty(ref _telefono, value);
    }

    private string? _email;
    [JsonPropertyName("email")]
    public string? Email
    {
        get => _email;
        set => SetProperty(ref _email, value);
    }

    private string? _fechaCreacion;
    [JsonPropertyName("fecha_creacion")]
    public string? FechaCreacion
    {
        get => _fechaCreacion;
        set => SetProperty(ref _fechaCreacion, value);
    }

    private string? _descripcion;
    [JsonIgnore]
    public string? Descripcion
    {
        get => _descripcion;
        set => SetProperty(ref _descripcion, value);
    }

    private string? _ciudad;
    [JsonIgnore]
    public string? Ciudad
    {
        get => _ciudad;
        set => SetProperty(ref _ciudad, value);
    }

    private string? _contacto;
    [JsonIgnore]
    public string? Contacto
    {
        get => _contacto;
        set => SetProperty(ref _contacto, value);
    }

    private string? _clave;
    [JsonPropertyName("clave")]
    public string? Clave
    {
        get => _clave;
        set => SetProperty(ref _clave, value);
    }

    private string? _fupdate;
    [JsonPropertyName("fupdate")]
    public string? Fupdate
    {
        get => _fupdate;
        set => SetProperty(ref _fupdate, value);
    }

    private byte[]? _logo;
    [JsonPropertyName("logo")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    [JsonConverter(typeof(PostgresByteaJsonConverter))]
    public byte[]? Logo
    {
        get => _logo;
        set
        {
            if (SetProperty(ref _logo, value))
            {
                OnPropertyChanged(nameof(HasLogo));
                OnPropertyChanged(nameof(TieneLogoTexto));
                OnPropertyChanged(nameof(TieneLogoColor));
                OnPropertyChanged(nameof(LogoSizeText));
            }
        }
    }

    [JsonIgnore]
    public bool HasLogo => Logo != null && Logo.Length > 0;

    [JsonIgnore]
    public string TieneLogoTexto => HasLogo ? "🖼️ Sí" : "—";

    [JsonIgnore]
    public string TieneLogoColor => HasLogo ? "#10B981" : "#64748B";

    [JsonIgnore]
    public string LogoSizeText => HasLogo ? $"{Logo!.Length / 1024.0:F1} KB" : "Sin logo";

    public Agrupacion Clone() => new()
    {
        IdAgrupacion = IdAgrupacion,
        Nombre = Nombre,
        Responsable = Responsable,
        Telefono = Telefono,
        Email = Email,
        FechaCreacion = FechaCreacion,
        Descripcion = Descripcion,
        Ciudad = Ciudad,
        Contacto = Contacto,
        Clave = Clave,
        Fupdate = Fupdate,
        Logo = Logo != null ? (byte[])Logo.Clone() : null
    };
}
