using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AdministracionSenderistas.Models;

public partial class FraseDificultad : ObservableObject
{
    public static readonly IReadOnlyList<string> CategoriasOficiales = new List<string>
    {
        "Principiante",
        "Intermedio",
        "Experto",
        "Nivel Dios"
    };

    public static string GetPrefixForCategoria(string? categoria) =>
        (categoria ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "principiante" => "p",
            "intermedio" => "i",
            "experto" => "e",
            "nivel dios" => "d",
            _ => "f"
        };

    public static string InferCategoriaFromId(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return "Principiante";
        return char.ToLowerInvariant(id.Trim()[0]) switch
        {
            'p' => "Principiante",
            'i' => "Intermedio",
            'e' => "Experto",
            'd' => "Nivel Dios",
            _ => "Principiante"
        };
    }

    private string _id = string.Empty;
    [JsonPropertyName("id")]
    public string Id
    {
        get => _id;
        set => SetProperty(ref _id, value);
    }

    private string _dificultad = "Principiante";
    [JsonPropertyName("categoria")]
    public string Dificultad
    {
        get => _dificultad;
        set
        {
            if (SetProperty(ref _dificultad, value))
            {
                OnPropertyChanged(nameof(Categoria));
                OnPropertyChanged(nameof(CategoriaBadge));
                OnPropertyChanged(nameof(CategoriaColor));
                OnPropertyChanged(nameof(CategoriaFondo));
            }
        }
    }

    [JsonIgnore]
    public string Categoria
    {
        get => Dificultad;
        set => Dificultad = value;
    }

    private string _frase = string.Empty;
    [JsonPropertyName("frase")]
    public string Frase
    {
        get => _frase;
        set => SetProperty(ref _frase, value);
    }

    private string? _autor;
    [JsonIgnore]
    public string? Autor
    {
        get => _autor;
        set => SetProperty(ref _autor, value);
    }

    private bool _activa = true;
    [JsonIgnore]
    public bool Activa
    {
        get => _activa;
        set => SetProperty(ref _activa, value);
    }

    private string? _fupdate;
    [JsonIgnore]
    public string? Fupdate
    {
        get => _fupdate;
        set => SetProperty(ref _fupdate, value);
    }

    [JsonIgnore]
    public string CategoriaBadge => (Dificultad ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "principiante" => "🟢 Principiante",
        "intermedio" => "🔵 Intermedio",
        "experto" => "🟠 Experto",
        "nivel dios" => "🔴 Nivel Dios",
        _ => string.IsNullOrWhiteSpace(Dificultad) ? "—" : Dificultad
    };

    [JsonIgnore]
    public string CategoriaColor => (Dificultad ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "principiante" => "#34D399",
        "intermedio" => "#38BDF8",
        "experto" => "#FB923C",
        "nivel dios" => "#F87171",
        _ => "#CBD5E1"
    };

    [JsonIgnore]
    public string CategoriaFondo => (Dificultad ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "principiante" => "#064E3B",
        "intermedio" => "#0C2D48",
        "experto" => "#431407",
        "nivel dios" => "#450A0A",
        _ => "#1E293B"
    };

    public FraseDificultad Clone() => new()
    {
        Id = Id,
        Dificultad = Dificultad,
        Frase = Frase,
        Autor = Autor,
        Activa = Activa,
        Fupdate = Fupdate
    };
}
