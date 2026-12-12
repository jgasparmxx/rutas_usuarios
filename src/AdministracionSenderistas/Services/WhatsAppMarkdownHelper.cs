using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace AdministracionSenderistas.Services;

public sealed record WhatsAppTextSegment(string Text, bool IsBold, bool IsItalic, bool IsStrikethrough);

/// <summary>
/// Utilidades compatibles con HtmlUtils.kt de rutas_admon para formatear
/// y previsualizar texto en formato nativo de WhatsApp (*negrita*, _cursiva_, ~tachado~).
/// </summary>
public static partial class WhatsAppMarkdownHelper
{
    private static readonly Regex WhatsAppTokenRegex = new(
        @"(?<!\w)([*_~])([^\r\n]+?)\1(?!\w)",
        RegexOptions.Compiled);

    public static string HtmlToWhatsAppMarkdown(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return string.Empty;

        string text = html;

        text = Regex.Replace(text, @"<br\s*/?>", "\n", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"</p>", "\n\n", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"<p\b[^>]*>", string.Empty, RegexOptions.IgnoreCase);

        text = Regex.Replace(text, @"<li\b[^>]*>", "- ", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"</li>", "\n", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"</?(ul|ol)\b[^>]*>", "\n", RegexOptions.IgnoreCase);

        text = Regex.Replace(text, @"</?(b|strong)\b[^>]*>", "*", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"</?(i|em)\b[^>]*>", "_", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"</?(s|strike|del)\b[^>]*>", "~", RegexOptions.IgnoreCase);

        text = Regex.Replace(text, @"<[^>]+>", string.Empty);

        text = text.Replace("&nbsp;", " ")
                   .Replace("&amp;", "&")
                   .Replace("&lt;", "<")
                   .Replace("&gt;", ">")
                   .Replace("&quot;", "\"")
                   .Replace("&#39;", "'");

        text = Regex.Replace(text, @"\n{3,}", "\n\n");

        return text.Trim();
    }

    public static List<WhatsAppTextSegment> ParseSegments(string? text)
    {
        var result = new List<WhatsAppTextSegment>();
        if (string.IsNullOrEmpty(text))
            return result;

        string normalized = text.Replace("\r\n", "\n");
        int currentIndex = 0;

        foreach (Match match in WhatsAppTokenRegex.Matches(normalized))
        {
            if (match.Index > currentIndex)
            {
                result.Add(new WhatsAppTextSegment(
                    normalized.Substring(currentIndex, match.Index - currentIndex),
                    false, false, false));
            }

            string marker = match.Groups[1].Value;
            string content = match.Groups[2].Value;
            result.Add(new WhatsAppTextSegment(
                content,
                IsBold: marker == "*",
                IsItalic: marker == "_",
                IsStrikethrough: marker == "~"));

            currentIndex = match.Index + match.Length;
        }

        if (currentIndex < normalized.Length)
        {
            result.Add(new WhatsAppTextSegment(
                normalized.Substring(currentIndex),
                false, false, false));
        }

        return result;
    }

    /// <summary>
    /// Envuelve una selección con un marcador (*, _, ~) o inserta un placeholder listo para escribir.
    /// </summary>
    public static (string NewText, int SelectStart, int SelectLength) WrapSelection(
        string currentText, int selStart, int selEnd, string marker, string placeholder)
    {
        currentText ??= string.Empty;
        int start = System.Math.Clamp(System.Math.Min(selStart, selEnd), 0, currentText.Length);
        int end = System.Math.Clamp(System.Math.Max(selStart, selEnd), 0, currentText.Length);

        string selected = currentText.Substring(start, end - start);
        if (string.IsNullOrEmpty(selected))
        {
            string inserted = $"{marker}{placeholder}{marker}";
            string updated = currentText.Insert(start, inserted);
            return (updated, start + marker.Length, placeholder.Length);
        }

        // Toggle 1: la selección incluye los marcadores (ej. "*agua*")
        if (selected.Length >= marker.Length * 2 &&
            selected.StartsWith(marker) &&
            selected.EndsWith(marker))
        {
            string unwrapped = selected.Substring(marker.Length, selected.Length - marker.Length * 2);
            string updated = currentText.Remove(start, end - start).Insert(start, unwrapped);
            return (updated, start, unwrapped.Length);
        }

        // Toggle 2: los marcadores rodean inmediatamente a la selección (ej. al pulsar B dos veces seguidas)
        if (start >= marker.Length &&
            end + marker.Length <= currentText.Length &&
            currentText.Substring(start - marker.Length, marker.Length) == marker &&
            currentText.Substring(end, marker.Length) == marker)
        {
            string updated = currentText.Remove(end, marker.Length).Remove(start - marker.Length, marker.Length);
            return (updated, start - marker.Length, selected.Length);
        }

        string wrapped = $"{marker}{selected}{marker}";
        string result = currentText.Remove(start, end - start).Insert(start, wrapped);
        return (result, start + marker.Length, selected.Length);
    }

    /// <summary>
    /// Aplica prefijo de viñeta ("- ") a cada línea seleccionada o inserta una nueva viñeta en el cursor.
    /// </summary>
    public static (string NewText, int CaretPos) ToggleBulletLines(string currentText, int selStart, int selEnd)
    {
        currentText ??= string.Empty;
        int start = System.Math.Clamp(System.Math.Min(selStart, selEnd), 0, currentText.Length);
        int end = System.Math.Clamp(System.Math.Max(selStart, selEnd), 0, currentText.Length);

        // Expandir al inicio de la primera línea seleccionada
        int lineStart = start > 0 ? currentText.LastIndexOf('\n', start - 1) + 1 : 0;
        int lineEnd = currentText.IndexOf('\n', end);
        if (lineEnd < 0) lineEnd = currentText.Length;

        string block = currentText.Substring(lineStart, lineEnd - lineStart);
        var lines = block.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string trimmed = lines[i].TrimStart();
            if (trimmed.StartsWith("- ") || trimmed.StartsWith("• "))
                lines[i] = trimmed.Substring(2);
            else if (!string.IsNullOrWhiteSpace(lines[i]) || lines.Length == 1)
                lines[i] = "- " + lines[i];
        }

        string replaced = string.Join("\n", lines);
        string updated = currentText.Remove(lineStart, lineEnd - lineStart).Insert(lineStart, replaced);
        return (updated, lineStart + replaced.Length);
    }

    /// <summary>
    /// Inserta un encabezado de sección en formato estándar (*SECCIÓN:* + primera viñeta).
    /// </summary>
    public static (string NewText, int SelectStart, int SelectLength) InsertSectionHeader(string currentText, int caretPos)
    {
        currentText ??= string.Empty;
        int pos = System.Math.Clamp(caretPos, 0, currentText.Length);
        string prefix = pos > 0 && !currentText.Substring(0, pos).EndsWith("\n\n")
            ? (currentText[pos - 1] == '\n' ? "\n" : "\n\n")
            : string.Empty;

        const string title = "NUEVA SECCIÓN";
        string snippet = $"{prefix}*{title}:*\n- ";
        string updated = currentText.Insert(pos, snippet);
        return (updated, pos + prefix.Length + 1, title.Length);
    }
}
