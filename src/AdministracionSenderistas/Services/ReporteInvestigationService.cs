using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using AdministracionSenderistas.Models;

namespace AdministracionSenderistas.Services;

public enum InvestigationEventKind
{
    LinkRuta,
    LinkPunto,
    LinkInfractor,
    DeletePunto,
    ReplacePhoto,
    HideRuta,
    DeleteRuta,
    BlockSenderista,
    DegradeSenderistaRole,
    DeleteSenderista
}

public class InvestigationEvent
{
    public InvestigationEventKind Kind { get; set; }
    public string? IdRuta { get; set; }
    public string? IdAgrupacion { get; set; }
    public string? EmailInfractor { get; set; }
    public int? PuntoIndice { get; set; }
    public string? AccionAplicada { get; set; }
    public string NotaBitacora { get; set; } = string.Empty;
    public bool ClearRutaFk { get; set; }
    public bool ClearInfractorFk { get; set; }
    public bool DataMutated { get; set; }
}

public class RutaCandidateMatch
{
    public Ruta Ruta { get; set; } = new();
    public string CreadorNombre { get; set; } = string.Empty;
    public string CreadorEmail { get; set; } = string.Empty;
    public string CreadorTelefono { get; set; } = string.Empty;
    public string AgrupacionNombre { get; set; } = string.Empty;
    public int Score { get; set; }
    public string MotivosResumen { get; set; } = string.Empty;
    public int? PuntoSugeridoIndice { get; set; }
    public string? PuntoSugeridoTexto { get; set; }
    public int PuntosCount { get; set; }

    public string CreadorResumen => !string.IsNullOrWhiteSpace(CreadorNombre)
        ? $"{CreadorNombre} ({CreadorEmail})"
        : (!string.IsNullOrWhiteSpace(CreadorEmail) ? CreadorEmail : "Sin creador registrado");

    public string PuntoSugeridoBadge => PuntoSugeridoIndice.HasValue
        ? $"Faro #{PuntoSugeridoIndice}: {PuntoSugeridoTexto}"
        : $"{PuntosCount} faro(s)";
}

public class ReporteInvestigationService
{
    private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "de", "del", "la", "las", "el", "los", "un", "una", "unos", "unas",
        "por", "para", "con", "sin", "en", "al", "que", "se", "su", "sus",
        "es", "son", "fue", "hay", "como", "mas", "pero", "este", "esta",
        "esto", "eso", "esa", "muy", "nos", "les", "ruta", "punto", "faro",
        "sendero", "senderista", "publica", "especificada", "no"
    };

    private readonly ConcurrentDictionary<string, DetallesRuta> _decryptedCache = new();

    public DetallesRuta GetRouteDetailsCached(Ruta? ruta)
    {
        if (ruta == null || string.IsNullOrWhiteSpace(ruta.DatosEncriptados))
            return new DetallesRuta();

        string key = $"{ruta.Id}|{ruta.DatosEncriptados.Length}|{ruta.DatosEncriptados.GetHashCode()}";
        return _decryptedCache.GetOrAdd(key, _ =>
        {
            try
            {
                string decrypted = CryptoService.DecryptString(ruta.DatosEncriptados);
                return CryptoService.ParseRouteDetails(decrypted);
            }
            catch
            {
                return new DetallesRuta();
            }
        });
    }

    public void InvalidateRouteCache(string? rutaId)
    {
        if (string.IsNullOrWhiteSpace(rutaId)) return;
        foreach (var k in _decryptedCache.Keys.Where(k => k.StartsWith(rutaId + "|", StringComparison.OrdinalIgnoreCase)).ToList())
        {
            _decryptedCache.TryRemove(k, out _);
        }
    }

    public static string Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        string normalized = input.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        foreach (char c in normalized)
        {
            var cat = CharUnicodeInfo.GetUnicodeCategory(c);
            if (cat != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(char.ToLowerInvariant(c));
            }
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    public static List<string> ExtractKeywords(params string?[] sources)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var src in sources)
        {
            if (string.IsNullOrWhiteSpace(src)) continue;
            string norm = Normalize(src);
            var sb = new StringBuilder();
            foreach (char c in norm)
            {
                if (char.IsLetterOrDigit(c) || c == '@' || c == '.' || c == '_' || c == '-')
                    sb.Append(c);
                else
                    sb.Append(' ');
            }

            foreach (var token in sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (token.Length >= 3 && !StopWords.Contains(token))
                {
                    result.Add(token);
                }
            }
        }
        return result.ToList();
    }

    public static DateTime? TryParseDate(string? dateStr)
    {
        if (string.IsNullOrWhiteSpace(dateStr)) return null;
        if (DateTimeOffset.TryParse(dateStr, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dto))
            return dto.Date;
        if (DateTime.TryParse(dateStr, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
            return dt.Date;
        if (DateTime.TryParse(dateStr, CultureInfo.CurrentCulture, DateTimeStyles.None, out dt))
            return dt.Date;
        return null;
    }

    public Senderista? FindCreador(Ruta ruta, IReadOnlyList<Senderista> senderistas)
    {
        if (!string.IsNullOrWhiteSpace(ruta.EmailCreador))
        {
            var byEmail = senderistas.FirstOrDefault(s =>
                string.Equals(s.Email, ruta.EmailCreador, StringComparison.OrdinalIgnoreCase));
            if (byEmail != null) return byEmail;
        }

        if (!string.IsNullOrWhiteSpace(ruta.TelefonoCreador))
        {
            var byTel = senderistas.FirstOrDefault(s =>
                ViewModels.DashboardViewModel.PhonesMatch(s.Telefono, ruta.TelefonoCreador));
            if (byTel != null) return byTel;
        }

        return null;
    }

    public string ResolveAgrupacionNombre(string? idOrName, IReadOnlyList<Agrupacion> agrupaciones)
    {
        if (string.IsNullOrWhiteSpace(idOrName)) return "Pública / Sin agrupación";
        var ag = agrupaciones.FirstOrDefault(a =>
            string.Equals(a.IdAgrupacion, idOrName, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(a.Nombre, idOrName, StringComparison.OrdinalIgnoreCase));
        return ag != null ? $"{ag.Nombre} ({ag.IdAgrupacion})" : idOrName;
    }

    public List<RutaCandidateMatch> SuggestCandidates(
        ReporteFalta reporte,
        IReadOnlyList<Ruta> rutas,
        IReadOnlyList<Senderista> senderistas,
        IReadOnlyList<Agrupacion> agrupaciones,
        IReadOnlyList<InvitacionRuta> invitaciones,
        IReadOnlyList<ParticipanteInvitacion> participantes,
        int maxResults = 15)
    {
        var routeKeywords = ExtractKeywords(reporte.RutaReferencia);
        var pointKeywords = ExtractKeywords(reporte.PuntoReferencia);
        var descKeywords = ExtractKeywords(reporte.DescripcionFalta);
        var allKeywords = ExtractKeywords(reporte.RutaReferencia, reporte.PuntoReferencia, reporte.DescripcionFalta, reporte.AgrupacionReferencia);
        var fechaDesc = TryParseDate(reporte.FechaDescubrimiento);

        var agRefNorm = Normalize(reporte.AgrupacionReferencia);
        var idAgRef = reporte.IdAgrupacionReferencia?.Trim();

        // Map invitaciones by rutaId
        var invByRuta = invitaciones
            .Where(i => !string.IsNullOrWhiteSpace(i.IdRuta))
            .GroupBy(i => i.IdRuta!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        // Map participantes by invitacionId
        var partByInv = participantes
            .Where(p => !string.IsNullOrWhiteSpace(p.IdInvitacion))
            .GroupBy(p => p.IdInvitacion, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var senderistaByEmail = senderistas
            .Where(s => !string.IsNullOrWhiteSpace(s.Email))
            .GroupBy(s => s.Email, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var matches = new List<RutaCandidateMatch>();

        foreach (var ruta in rutas)
        {
            int score = 0;
            var reasons = new List<string>();

            var creador = FindCreador(ruta, senderistas);
            string rutaNombreNorm = Normalize(ruta.Nombre);
            string rutaDescNorm = Normalize(ruta.Descripcion);
            string rutaIdNorm = Normalize(ruta.Id);
            string rutaCodNorm = Normalize(ruta.Codigo);
            string rutaAgNorm = Normalize(ruta.Agrupacion);
            string agFullName = ResolveAgrupacionNombre(ruta.Agrupacion, agrupaciones);
            string agFullNorm = Normalize(agFullName);

            // 0. Si ya está vinculada en el reporte
            if (!string.IsNullOrWhiteSpace(reporte.IdRutaInvestigada) &&
                string.Equals(reporte.IdRutaInvestigada, ruta.Id, StringComparison.OrdinalIgnoreCase))
            {
                score += 100;
                reasons.Add("Vinculada actualmente");
            }

            // 1. Coincidencia directa en nombre/ID/descripción de ruta
            int nameHits = 0;
            foreach (var kw in routeKeywords)
            {
                if (rutaIdNorm == kw || rutaCodNorm == kw)
                {
                    score += 45;
                    nameHits++;
                }
                else if (rutaNombreNorm.Contains(kw))
                {
                    score += 22;
                    nameHits++;
                }
                else if (rutaDescNorm.Contains(kw))
                {
                    score += 10;
                    nameHits++;
                }
            }
            if (nameHits > 0)
            {
                reasons.Add($"Nombre/desc. ruta ({nameHits} coinc.)");
            }

            // 2. Coincidencia en descripción general del reporte contra la ruta
            int descHits = descKeywords.Count(kw => rutaNombreNorm.Contains(kw) || rutaDescNorm.Contains(kw));
            if (descHits > 0)
            {
                score += descHits * 8;
                if (nameHits == 0) reasons.Add($"Descripción falta ({descHits} coinc.)");
            }

            // 3. Coincidencia en Agrupación
            if (!string.IsNullOrWhiteSpace(idAgRef) &&
                string.Equals(ruta.Agrupacion, idAgRef, StringComparison.OrdinalIgnoreCase))
            {
                score += 25;
                reasons.Add("Misma agrupación");
            }
            else if (!string.IsNullOrWhiteSpace(agRefNorm) &&
                     !agRefNorm.Contains("no especificada") &&
                     !string.IsNullOrWhiteSpace(rutaAgNorm) &&
                     (agFullNorm.Contains(agRefNorm) || agRefNorm.Contains(rutaAgNorm)))
            {
                score += 18;
                reasons.Add("Agrupación similar");
            }

            // 4. Coincidencia con el Creador de la ruta
            string creadorNomNorm = Normalize(creador?.Nombre);
            string creadorEmailNorm = Normalize(ruta.EmailCreador ?? creador?.Email);
            if (allKeywords.Any(kw =>
                (!string.IsNullOrEmpty(creadorNomNorm) && creadorNomNorm.Contains(kw)) ||
                (!string.IsNullOrEmpty(creadorEmailNorm) && creadorEmailNorm.Contains(kw))))
            {
                score += 20;
                reasons.Add($"Creador: {creador?.Nombre ?? ruta.EmailCreador}");
            }

            // 5. Coincidencia en Faros desencriptados (puntos de la ruta)
            var details = GetRouteDetailsCached(ruta);
            int? bestPuntoIndex = null;
            string? bestPuntoDesc = null;
            int bestPuntoScore = 0;

            for (int i = 0; i < details.Puntos.Count; i++)
            {
                var p = details.Puntos[i];
                string pDescNorm = Normalize(p.Descripcion);
                if (string.IsNullOrEmpty(pDescNorm)) continue;

                int pScore = 0;
                foreach (var kw in pointKeywords)
                {
                    if (pDescNorm.Contains(kw)) pScore += 20;
                }
                foreach (var kw in routeKeywords)
                {
                    if (pDescNorm.Contains(kw)) pScore += 10;
                }
                foreach (var kw in descKeywords)
                {
                    if (pDescNorm.Contains(kw)) pScore += 8;
                }

                if (pScore > bestPuntoScore)
                {
                    bestPuntoScore = pScore;
                    bestPuntoIndex = i + 1;
                    bestPuntoDesc = p.Descripcion;
                }
            }

            if (bestPuntoScore > 0 && bestPuntoIndex.HasValue)
            {
                score += bestPuntoScore;
                string preview = bestPuntoDesc!.Length > 36 ? bestPuntoDesc.Substring(0, 36) + "…" : bestPuntoDesc;
                reasons.Add($"Faro #{bestPuntoIndex} ('{preview}')");
            }

            // 6. Coincidencia en Invitaciones / Salidas y Participantes (fechas cercanas o nombres)
            if (invByRuta.TryGetValue(ruta.Id, out var rutaInvs))
            {
                bool dateMatched = false;
                bool invTextMatched = false;
                bool partMatched = false;

                foreach (var inv in rutaInvs)
                {
                    if (fechaDesc.HasValue)
                    {
                        var invDate = TryParseDate(inv.FechaSalida);
                        if (invDate.HasValue && Math.Abs((invDate.Value - fechaDesc.Value).TotalDays) <= 10)
                        {
                            dateMatched = true;
                        }
                    }

                    string invBlob = Normalize($"{inv.Titulo} {inv.PuntoEncuentro} {inv.EmailOrganizador} {inv.Telefono}");
                    if (allKeywords.Any(kw => invBlob.Contains(kw)))
                    {
                        invTextMatched = true;
                    }

                    if (partByInv.TryGetValue(inv.IdInvitacion, out var invParts))
                    {
                        foreach (var part in invParts)
                        {
                            string partEmail = part.EmailSenderista ?? string.Empty;
                            senderistaByEmail.TryGetValue(partEmail, out var pSender);
                            string partBlob = Normalize($"{partEmail} {part.TelefonoSenderista} {pSender?.Nombre}");

                            if (!string.IsNullOrWhiteSpace(reporte.ReportanteEmail) &&
                                string.Equals(partEmail, reporte.ReportanteEmail, StringComparison.OrdinalIgnoreCase))
                            {
                                partMatched = true;
                            }
                            else if (allKeywords.Any(kw => partBlob.Contains(kw)))
                            {
                                partMatched = true;
                            }
                        }
                    }
                }

                if (dateMatched)
                {
                    score += 18;
                    reasons.Add("Salida cercana a fecha");
                }
                if (invTextMatched)
                {
                    score += 16;
                    reasons.Add("Coincide en convocatoria");
                }
                if (partMatched)
                {
                    score += 22;
                    reasons.Add("Coincide participante/reportante");
                }
            }

            if (score > 0)
            {
                matches.Add(new RutaCandidateMatch
                {
                    Ruta = ruta,
                    CreadorNombre = creador?.Nombre ?? string.Empty,
                    CreadorEmail = ruta.EmailCreador ?? creador?.Email ?? string.Empty,
                    CreadorTelefono = ruta.TelefonoCreador ?? creador?.Telefono ?? string.Empty,
                    AgrupacionNombre = agFullName,
                    Score = score,
                    MotivosResumen = string.Join(" • ", reasons),
                    PuntoSugeridoIndice = bestPuntoIndex,
                    PuntoSugeridoTexto = bestPuntoDesc,
                    PuntosCount = details.Puntos.Count
                });
            }
        }

        return matches
            .OrderByDescending(m => m.Score)
            .ThenBy(m => m.Ruta.Nombre)
            .Take(maxResults)
            .ToList();
    }

    public bool MatchesRutaDeepQuery(
        Ruta ruta,
        string query,
        IReadOnlyList<Senderista> senderistas,
        IReadOnlyList<Agrupacion> agrupaciones)
    {
        if (string.IsNullOrWhiteSpace(query)) return true;

        var tokens = Normalize(query).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0) return true;

        var creador = FindCreador(ruta, senderistas);
        var details = GetRouteDetailsCached(ruta);
        string agName = ResolveAgrupacionNombre(ruta.Agrupacion, agrupaciones);

        var sb = new StringBuilder();
        sb.Append(ruta.Id).Append(' ')
          .Append(ruta.Nombre).Append(' ')
          .Append(ruta.Codigo).Append(' ')
          .Append(ruta.Descripcion).Append(' ')
          .Append(ruta.Agrupacion).Append(' ')
          .Append(agName).Append(' ')
          .Append(ruta.EmailCreador).Append(' ')
          .Append(ruta.TelefonoCreador).Append(' ')
          .Append(creador?.Nombre).Append(' ')
          .Append(creador?.Email).Append(' ')
          .Append(creador?.Telefono).Append(' ');

        foreach (var p in details.Puntos)
        {
            sb.Append(p.Descripcion).Append(' ');
        }

        string haystack = Normalize(sb.ToString());
        return tokens.All(t => haystack.Contains(t));
    }

    public static int CountReincidencias(string? emailInfractor, long excludeIdReporte, IEnumerable<ReporteFalta> reportes)
    {
        if (string.IsNullOrWhiteSpace(emailInfractor)) return 0;
        return reportes.Count(r =>
            r.IdReporte != excludeIdReporte &&
            string.Equals(r.EmailInfractor, emailInfractor, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(r.Estado, "D", StringComparison.OrdinalIgnoreCase));
    }
}
