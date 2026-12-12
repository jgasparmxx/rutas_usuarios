using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace AdministracionSenderistas.Models;

public class PuntoTipoOption
{
    public int Codigo { get; set; }
    public string Icono { get; set; } = "📍";
    public string Nombre { get; set; } = "Punto Normal";
    public string Color { get; set; } = "#38BDF8";
    public string Fondo { get; set; } = "#0C2D48";

    public string Display => $"{Icono} {Nombre}";
    public override string ToString() => Display;
}

public class PuntoRuta
{
    public static readonly IReadOnlyList<PuntoTipoOption> CatalogoTipos = new List<PuntoTipoOption>
    {
        new() { Codigo = 1, Icono = "📍", Nombre = "Punto Normal", Color = "#38BDF8", Fondo = "#0C2D48" },
        new() { Codigo = 2, Icono = "⭐", Nombre = "Sitio de Interés", Color = "#A78BFA", Fondo = "#2E1065" },
        new() { Codigo = 3, Icono = "🔀", Nombre = "Bifurcación", Color = "#F59E0B", Fondo = "#451A03" },
        new() { Codigo = 4, Icono = "⚠️", Nombre = "Suelo Flojo", Color = "#FB923C", Fondo = "#431407" },
        new() { Codigo = 5, Icono = "⚡", Nombre = "Cuidado", Color = "#FACC15", Fondo = "#422006" },
        new() { Codigo = 6, Icono = "🚨", Nombre = "Alerta", Color = "#F87171", Fondo = "#450A0A" },
        new() { Codigo = 7, Icono = "🚗", Nombre = "Vehículo", Color = "#60A5FA", Fondo = "#172554" },
        new() { Codigo = 9, Icono = "🏕️", Nombre = "Refugio", Color = "#34D399", Fondo = "#064E3B" },
        new() { Codigo = 10, Icono = "🍽️", Nombre = "Comida", Color = "#F472B6", Fondo = "#500724" }
    };

    public static PuntoTipoOption GetTipoInfo(int estado)
    {
        foreach (var opt in CatalogoTipos)
        {
            if (opt.Codigo == estado) return opt;
        }
        return new PuntoTipoOption
        {
            Codigo = estado,
            Icono = "📍",
            Nombre = estado <= 0 ? "Punto Normal" : $"Tipo #{estado}",
            Color = "#94A3B8",
            Fondo = "#1E293B"
        };
    }

    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("id_ruta")]
    public string IdRuta { get; set; } = string.Empty;

    [JsonPropertyName("fecha_hora")]
    public string FechaHora { get; set; } = string.Empty;

    [JsonPropertyName("latitud")]
    public double Latitud { get; set; }

    [JsonPropertyName("longitud")]
    public double Longitud { get; set; }

    [JsonPropertyName("altitud")]
    public double Altitud { get; set; }

    [JsonPropertyName("descripcion")]
    public string Descripcion { get; set; } = string.Empty;

    [JsonPropertyName("foto_path")]
    public string? FotoPath { get; set; }

    [JsonPropertyName("es_fin_ruta")]
    public bool EsFinRuta { get; set; }

    [JsonPropertyName("tiene_conectividad")]
    public bool TieneConectividad { get; set; }

    [JsonPropertyName("estado")]
    public int Estado { get; set; } = 1;

    [JsonIgnore]
    public bool TieneFoto => !string.IsNullOrWhiteSpace(FotoPath) && FotoPath != "null";

    [JsonIgnore]
    public string CoordenadasTexto => $"{Latitud:F3}, {Longitud:F3}";

    [JsonIgnore]
    public PuntoTipoOption TipoInfo => GetTipoInfo(Estado);

    [JsonIgnore]
    public string TipoPuntoNombre => TipoInfo.Nombre;

    [JsonIgnore]
    public string TipoPuntoBadge => TipoInfo.Display;

    [JsonIgnore]
    public string TipoPuntoColor => TipoInfo.Color;

    [JsonIgnore]
    public string TipoPuntoFondo => TipoInfo.Fondo;
}
