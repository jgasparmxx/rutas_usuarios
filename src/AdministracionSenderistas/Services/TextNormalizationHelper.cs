using System;
using System.Globalization;
using System.Text;

namespace AdministracionSenderistas.Services;

/// <summary>
/// Utilidades internacionales de texto Unicode (UTF-8, búsqueda sin acentos/diacríticos
/// y ordenamiento alfabético adecuado para español e idiomas latinos).
/// </summary>
public static class TextNormalizationHelper
{
    private static readonly CultureInfo SpanishIntlCulture = CreateCulture();

    private static CultureInfo CreateCulture()
    {
        try { return CultureInfo.GetCultureInfo("es-MX"); }
        catch { return CultureInfo.InvariantCulture; }
    }

    public static readonly StringComparer InternationalComparer =
        StringComparer.Create(SpanishIntlCulture, CompareOptions.IgnoreCase);

    /// <summary>
    /// Convierte a minúsculas y elimina marcas diacríticas (acentos, diéresis, tildes, cedillas)
    /// usando descomposición Unicode FormD para búsqueda internacional insensible a acentos.
    /// </summary>
    public static string NormalizeForSearch(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        string decomposed = text.Trim().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (char c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(char.ToLowerInvariant(c));
            }
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    public static bool ContainsIgnoreDiacritics(string? source, string normalizedNeedle)
    {
        if (string.IsNullOrEmpty(normalizedNeedle))
            return true;
        if (string.IsNullOrEmpty(source))
            return false;

        return NormalizeForSearch(source).Contains(normalizedNeedle, StringComparison.Ordinal);
    }

    /// <summary>
    /// Repara cadenas con doble codificación UTF-8 leída como Latin-1 (ej. "JosÃ©" -> "José", "PeÃ±a" -> "Peña").
    /// Es un no-op seguro para cualquier texto UTF-8 válido.
    /// </summary>
    public static string RepairMojibakeIfNeeded(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        // Solo intentar si existen marcadores típicos de UTF-8 mal decodificado como ISO-8859-1 / Windows-1252
        if (!text.Contains('Ã') && !text.Contains('Â') && !text.Contains('â'))
            return text;

        try
        {
            // Validar que todos los caracteres quepan en Latin-1 (0..255)
            byte[] bytes = new byte[text.Length];
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] > 255)
                    return text;
                bytes[i] = (byte)text[i];
            }

            var strictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
            string decoded = strictUtf8.GetString(bytes);
            return string.IsNullOrEmpty(decoded) ? text : decoded;
        }
        catch
        {
            return text;
        }
    }

    public static string FormatNivelDisplay(string? nivel)
    {
        string clean = (nivel ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(clean)) return "Sin nivel";

        return clean.ToLowerInvariant() switch
        {
            "principiante" => "Principiante",
            "intermedio" => "Intermedio",
            "avanzado" => "Avanzado",
            "experto" => "Experto",
            "nivel_dios" or "nivel dios" => "Nivel Dios",
            _ => SpanishIntlCulture.TextInfo.ToTitleCase(clean.ToLowerInvariant())
        };
    }

    public static string FormatSexoDisplay(string? sexo)
    {
        string clean = (sexo ?? string.Empty).Trim().ToUpperInvariant();
        return clean switch
        {
            "M" => "Masculino (M)",
            "F" => "Femenino (F)",
            "" => "Sin especificar",
            _ => clean
        };
    }
}
