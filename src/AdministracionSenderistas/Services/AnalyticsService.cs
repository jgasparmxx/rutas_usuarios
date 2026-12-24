using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using AdministracionSenderistas.Models;
using Microsoft.Data.Sqlite;

namespace AdministracionSenderistas.Services;

public interface IAnalyticsService
{
    Task<SenderistasAnalyticsSnapshot> ComputeSenderistasAnalyticsAsync(SenderistaQueryCriteria? activeFilters = null);
    Task<RutasAnalyticsSnapshot> ComputeRutasAnalyticsAsync(RutaQueryCriteria? activeFilters = null);
    Task<AgrupacionesAnalyticsSnapshot> ComputeAgrupacionesAnalyticsAsync();
}

/// <summary>
/// Motor analítico de alto rendimiento sobre SQLite local.
/// Jamás carga BLOBs ni datos_encriptados; calcula agregaciones en milisegundos.
/// </summary>
public sealed class AnalyticsService : IAnalyticsService
{
    private readonly ISqliteCacheService _cacheService;
    private readonly string _connectionString;

    public AnalyticsService(ISqliteCacheService cacheService)
    {
        _cacheService = cacheService;
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = cacheService.DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        }.ToString();
    }

    private SqliteConnection CreateConnection() => new(_connectionString);

    private static double Pct(int part, int total) => total > 0 ? Math.Round(part * 100.0 / total, 1) : 0.0;

    private static string FormatShortMonth(string yyyyMm)
    {
        if (DateTime.TryParseExact(yyyyMm + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
        {
            var cul = CultureInfo.GetCultureInfo("es-MX");
            string m = dt.ToString("MMM", cul).TrimEnd('.');
            return $"{char.ToUpperInvariant(m[0])}{m.Substring(1)} {dt:yy}";
        }
        return yyyyMm;
    }

    private static int? ComputeAgeYears(string? fechaNacimiento, DateTime today)
    {
        if (string.IsNullOrWhiteSpace(fechaNacimiento)) return null;
        if (!DateTime.TryParse(fechaNacimiento, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var dob))
            return null;
        if (dob.Year < 1900 || dob > today) return null;
        int age = today.Year - dob.Year;
        if (dob.Date > today.AddYears(-age)) age--;
        return age is >= 5 and <= 110 ? age : null;
    }

    // =========================================================================
    // 1. ESTADÍSTICAS DE SENDERISTAS
    // =========================================================================
    public async Task<SenderistasAnalyticsSnapshot> ComputeSenderistasAnalyticsAsync(SenderistaQueryCriteria? activeFilters = null)
    {
        var sw = Stopwatch.StartNew();
        var today = DateTime.Today;

        List<Senderista> rows = activeFilters != null
            ? (await _cacheService.QuerySenderistasAsync(activeFilters)).Items
            : await _cacheService.GetSenderistasAsync();

        // Cruces agregados en SQLite (participaciones por email + rutas creadas por email)
        var participacionesByEmail = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var rutasByCreator = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        using (var conn = CreateConnection())
        {
            await conn.OpenAsync();

            using (var cmdPart = conn.CreateCommand())
            {
                cmdPart.CommandText = @"
                    SELECT LOWER(TRIM(email_senderista)), COUNT(*)
                    FROM cache_participantes
                    WHERE email_senderista IS NOT NULL AND TRIM(email_senderista) != ''
                    GROUP BY LOWER(TRIM(email_senderista));
                ";
                using var r = await cmdPart.ExecuteReaderAsync();
                while (await r.ReadAsync())
                    participacionesByEmail[r.GetString(0)] = r.GetInt32(1);
            }

            using (var cmdRutas = conn.CreateCommand())
            {
                cmdRutas.CommandText = @"
                    SELECT LOWER(TRIM(email_creador)), COUNT(*)
                    FROM cache_rutas
                    WHERE email_creador IS NOT NULL AND TRIM(email_creador) != ''
                    GROUP BY LOWER(TRIM(email_creador));
                ";
                using var r = await cmdRutas.ExecuteReaderAsync();
                while (await r.ReadAsync())
                    rutasByCreator[r.GetString(0)] = r.GetInt32(1);
            }
        }

        int total = rows.Count;
        int bloqueados = rows.Count(s => s.Bloqueado);
        int activos = total - bloqueados;
        int independientes = rows.Count(s => Agrupacion.IsIndependentCode(s.IdAgrupacion));
        int enAgrupacion = total - independientes;

        var ages = rows.Select(s => ComputeAgeYears(s.FechaNacimiento, today)).Where(a => a.HasValue).Select(a => a!.Value).ToList();
        double avgAge = ages.Count > 0 ? ages.Average() : 0.0;

        int conParticipacion = 0;
        int conRutasCreadas = 0;
        int conEnfermedad = 0;
        int sinContactoEmergencia = 0;
        int rolesAtipicos = 0;

        var rankingCandidates = new List<(Senderista S, int Salidas, int Rutas)>();
        foreach (var s in rows)
        {
            string em = (s.Email ?? string.Empty).Trim().ToLowerInvariant();
            participacionesByEmail.TryGetValue(em, out int pCnt);
            rutasByCreator.TryGetValue(em, out int rCnt);
            if (pCnt > 0) conParticipacion++;
            if (rCnt > 0) conRutasCreadas++;
            if (pCnt > 0 || rCnt > 0) rankingCandidates.Add((s, pCnt, rCnt));

            if (string.Equals(s.TieneEnfermedadCronica?.Trim(), "S", StringComparison.OrdinalIgnoreCase))
                conEnfermedad++;

            if (string.IsNullOrWhiteSpace(s.AQuienesAvisar) || string.IsNullOrWhiteSpace(s.AQuienAvisarTelefono1))
                sinContactoEmergencia++;

            string rolUp = (s.Rol ?? string.Empty).Trim().ToUpperInvariant();
            if (rolUp is not ("O" or "A" or "G" or "S"))
                rolesAtipicos++;
        }

        var kpis = new List<KpiCardItem>
        {
            new()
            {
                Icon = "🥾",
                Title = "Total Senderistas",
                Value = total.ToString("N0"),
                Subtitle = $"{activos:N0} activos · {bloqueados:N0} bloqueados",
                AccentColor = "#34D399"
            },
            new()
            {
                Icon = "🏕️",
                Title = "En Agrupación",
                Value = $"{Pct(enAgrupacion, total):0.#}%",
                Subtitle = $"{enAgrupacion:N0} en grupo · {independientes:N0} indep. (@&)",
                AccentColor = "#38BDF8"
            },
            new()
            {
                Icon = "🎂",
                Title = "Edad Promedio",
                Value = ages.Count > 0 ? $"{avgAge:0.0} años" : "—",
                Subtitle = $"{ages.Count:N0} con fecha de nacimiento",
                AccentColor = "#A78BFA"
            },
            new()
            {
                Icon = "🎟️",
                Title = "Con Salidas",
                Value = $"{Pct(conParticipacion, total):0.#}%",
                Subtitle = $"{conParticipacion:N0} inscritos · {total - conParticipacion:N0} sin salidas",
                AccentColor = "#FBBF24"
            },
            new()
            {
                Icon = "🗺️",
                Title = "Creadores de Rutas",
                Value = conRutasCreadas.ToString("N0"),
                Subtitle = $"{Pct(conRutasCreadas, total):0.#}% han aportado rutas",
                AccentColor = "#FB923C"
            }
        };

        // Distribución por Nivel
        var byNivel = rows
            .GroupBy(s => string.IsNullOrWhiteSpace(s.NivelSenderista) ? "Sin nivel" : TextNormalizationHelper.FormatNivelDisplay(s.NivelSenderista), StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .Select(g => new BarMetricItem
            {
                Label = g.Key,
                Count = g.Count(),
                Percentage = Pct(g.Count(), total),
                BarColor = g.Key.ToLowerInvariant() switch
                {
                    "principiante" => "#34D399",
                    "intermedio" => "#38BDF8",
                    "avanzado" => "#FB923C",
                    "experto" => "#F87171",
                    "nivel dios" => "#C084FC",
                    _ => "#94A3B8"
                }
            }).ToList();

        // Distribución por Sexo
        var bySexo = rows
            .GroupBy(s => TextNormalizationHelper.FormatSexoDisplay(s.Sexo), StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .Select(g => new BarMetricItem
            {
                Label = g.Key,
                Count = g.Count(),
                Percentage = Pct(g.Count(), total),
                BarColor = g.Key.StartsWith("Masculino") ? "#38BDF8" : g.Key.StartsWith("Femenino") ? "#F472B6" : "#94A3B8"
            }).ToList();

        // Distribución por Rangos de Edad
        string[] ageOrder = { "< 25 años", "25 – 34 años", "35 – 44 años", "45 – 54 años", "55 – 64 años", "65+ años", "Sin fecha" };
        var ageBuckets = ageOrder.ToDictionary(k => k, _ => 0);
        foreach (var s in rows)
        {
            int? age = ComputeAgeYears(s.FechaNacimiento, today);
            string bucket = age switch
            {
                null => "Sin fecha",
                < 25 => "< 25 años",
                <= 34 => "25 – 34 años",
                <= 44 => "35 – 44 años",
                <= 54 => "45 – 54 años",
                <= 64 => "55 – 64 años",
                _ => "65+ años"
            };
            ageBuckets[bucket]++;
        }
        var byEdad = ageOrder
            .Where(k => ageBuckets[k] > 0)
            .Select(k => new BarMetricItem
            {
                Label = k,
                Count = ageBuckets[k],
                Percentage = Pct(ageBuckets[k], total),
                BarColor = k == "Sin fecha" ? "#64748B" : "#A78BFA"
            }).ToList();

        // Distribución por Rol
        var byRol = rows
            .GroupBy(s => string.IsNullOrWhiteSpace(s.Rol) ? "Sin rol" : s.Rol.Trim().ToUpperInvariant())
            .OrderByDescending(g => g.Count())
            .Select(g => new BarMetricItem
            {
                Label = g.Key switch
                {
                    "O" => "👑 Dueño / Superadmin (O)",
                    "A" => "🛡️ Administrador (A)",
                    "G" => "🧭 Guía (G)",
                    "S" => "🥾 Senderista (S)",
                    _ => $"⚠️ Rol atípico ({g.Key})"
                },
                Count = g.Count(),
                Percentage = Pct(g.Count(), total),
                BarColor = g.Key switch
                {
                    "O" => "#FBBF24",
                    "A" => "#38BDF8",
                    "G" => "#34D399",
                    "S" => "#94A3B8",
                    _ => "#F87171"
                }
            }).ToList();

        // Top Agrupaciones por miembros
        var byAgrupacion = rows
            .GroupBy(s => Agrupacion.IsIndependentCode(s.IdAgrupacion) ? $"Independiente ({Agrupacion.IndependentCode})" : s.IdAgrupacion!.Trim().ToUpperInvariant())
            .OrderByDescending(g => g.Count())
            .Take(10)
            .Select(g => new BarMetricItem
            {
                Label = g.Key,
                Count = g.Count(),
                Percentage = Pct(g.Count(), total),
                BarColor = g.Key.StartsWith("Independiente") ? "#94A3B8" : "#10B981"
            }).ToList();

        // Preferencia de distancia mínima
        string[] distOrder = { "< 3 km", "3 – 6 km", "6 – 12 km", "> 12 km" };
        var distBuckets = distOrder.ToDictionary(k => k, _ => 0);
        foreach (var s in rows)
        {
            double km = s.MinimoLongitud ?? 0.0;
            string b = km < 3 ? "< 3 km" : km <= 6 ? "3 – 6 km" : km <= 12 ? "6 – 12 km" : "> 12 km";
            distBuckets[b]++;
        }
        var byMinDist = distOrder
            .Where(k => distBuckets[k] > 0)
            .Select(k => new BarMetricItem
            {
                Label = k,
                Count = distBuckets[k],
                Percentage = Pct(distBuckets[k], total),
                BarColor = "#2DD4BF"
            }).ToList();

        // Top 10 más activos
        var topActivos = rankingCandidates
            .OrderByDescending(x => x.Salidas + x.Rutas * 2)
            .ThenByDescending(x => x.Salidas)
            .Take(10)
            .Select((x, idx) => new RankingRowItem
            {
                Rank = idx + 1,
                Title = string.IsNullOrWhiteSpace(x.S.Nombre) ? x.S.Email : x.S.Nombre,
                Subtitle = $"{x.S.AgrupacionDisplay} · {x.S.NivelDisplay}",
                PrimaryMetric = $"{x.Salidas} salidas",
                SecondaryMetric = $"{x.Rutas} rutas",
                BadgeColor = "#34D399"
            }).ToList();

        // Alertas operativas y de calidad de datos
        var alerts = new List<AlertNoticeItem>();
        if (rolesAtipicos > 0)
            alerts.Add(new AlertNoticeItem { Icon = "⚠️", Message = $"{rolesAtipicos} senderista(s) tienen un código de rol no estándar (ej. '?'). Conviene normalizarlos a O/A/G/S.", AccentColor = "#F87171", BackgroundColor = "#2E1216" });
        if (sinContactoEmergencia > 0)
            alerts.Add(new AlertNoticeItem { Icon = "🚑", Message = $"{sinContactoEmergencia} de {total} senderistas ({Pct(sinContactoEmergencia, total):0.#}%) no tienen contacto o teléfono de emergencia completo.", AccentColor = "#FBBF24", BackgroundColor = "#2A2008" });
        if (conEnfermedad > 0)
            alerts.Add(new AlertNoticeItem { Icon = "🩺", Message = $"{conEnfermedad} senderista(s) ({Pct(conEnfermedad, total):0.#}%) reportan enfermedad crónica registrada.", AccentColor = "#38BDF8", BackgroundColor = "#0D2238" });
        if (bloqueados > 0)
            alerts.Add(new AlertNoticeItem { Icon = "🚫", Message = $"{bloqueados} cuenta(s) bloqueada(s) actualmente.", AccentColor = "#F87171", BackgroundColor = "#2E1216" });
        if (alerts.Count == 0 && total > 0)
            alerts.Add(new AlertNoticeItem { Icon = "✅", Message = "Sin alertas de calidad de datos en esta selección.", AccentColor = "#34D399", BackgroundColor = "#063628" });

        sw.Stop();
        return new SenderistasAnalyticsSnapshot
        {
            ScopeLabel = activeFilters != null ? "Solo filtros actuales" : "Todo el catálogo",
            ComputedMs = sw.ElapsedMilliseconds,
            TotalCount = total,
            Kpis = kpis,
            ByNivel = byNivel,
            BySexo = bySexo,
            ByEdad = byEdad,
            ByRol = byRol,
            ByAgrupacion = byAgrupacion,
            ByMinDistancia = byMinDist,
            TopActivos = topActivos,
            Alerts = alerts
        };
    }

    // =========================================================================
    // 2. ESTADÍSTICAS DE RUTAS (SIN LEER datos_encriptados)
    // =========================================================================
    public async Task<RutasAnalyticsSnapshot> ComputeRutasAnalyticsAsync(RutaQueryCriteria? activeFilters = null)
    {
        var sw = Stopwatch.StartNew();
        var now = DateTime.Now;

        List<Ruta> rows = activeFilters != null
            ? (await _cacheService.QueryRutasAsync(activeFilters)).Items
            : await _cacheService.GetRutasLightweightAsync();

        // Cruces agregados en SQLite: invitaciones + participantes por ruta, y reportes por ruta
        var invByRuta = new Dictionary<string, (int Salidas, int Asistentes)>(StringComparer.OrdinalIgnoreCase);
        var reportesByRuta = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var senderistaNameByEmail = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        using (var conn = CreateConnection())
        {
            await conn.OpenAsync();

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
                    SELECT i.id_ruta,
                           COUNT(DISTINCT i.id_invitacion) AS salidas,
                           COUNT(p.email_senderista) AS asistentes
                    FROM cache_invitaciones i
                    LEFT JOIN cache_participantes p ON p.id_invitacion = i.id_invitacion
                    WHERE i.id_ruta IS NOT NULL AND TRIM(i.id_ruta) != ''
                    GROUP BY i.id_ruta;
                ";
                using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                    invByRuta[r.GetString(0).Trim()] = (r.GetInt32(1), r.GetInt32(2));
            }

            using (var cmdRep = conn.CreateCommand())
            {
                cmdRep.CommandText = @"
                    SELECT id_ruta_investigada, COUNT(*)
                    FROM cache_reportes_falta
                    WHERE id_ruta_investigada IS NOT NULL AND TRIM(id_ruta_investigada) != ''
                    GROUP BY id_ruta_investigada;
                ";
                using var r = await cmdRep.ExecuteReaderAsync();
                while (await r.ReadAsync())
                    reportesByRuta[r.GetString(0).Trim()] = r.GetInt32(1);
            }

            using (var cmdNames = conn.CreateCommand())
            {
                cmdNames.CommandText = "SELECT LOWER(TRIM(email)), nombre FROM cache_senderistas;";
                using var r = await cmdNames.ExecuteReaderAsync();
                while (await r.ReadAsync())
                    senderistaNameByEmail[r.GetString(0)] = TextNormalizationHelper.RepairMojibakeIfNeeded(r.GetString(1));
            }
        }

        int total = rows.Count;
        int publicas = rows.Count(r => r.Publico);
        int privadas = total - publicas;
        double totalKm = rows.Sum(r => Ruta.ToKilometers(r.DistanciaGps));
        double avgKm = total > 0 ? totalKm / total : 0.0;
        double avgElev = total > 0 ? rows.Average(r => r.DesnivelPositivo ?? 0.0) : 0.0;

        int mas6m = 0;
        int mas1a = 0;
        int convocadas = 0;
        int conReportes = 0;

        var antBuckets = new Dictionary<string, int>
        {
            ["🟢 Recientes (< 3 meses)"] = 0,
            ["🔵 De 3 a 6 meses"] = 0,
            ["🟠 De 6 a 12 meses (revisar)"] = 0,
            ["🔴 Más de 1 año (obsoleta)"] = 0,
            ["⚪ Sin fecha registrada"] = 0
        };

        var conBuckets = new Dictionary<string, int>
        {
            ["📶 Alta (> 75%)"] = 0,
            ["📶 Media (40 – 75%)"] = 0,
            ["📶 Baja (1 – 39%)"] = 0,
            ["📵 Sin señal (0%)"] = 0,
            ["⚪ Sin dato"] = 0
        };

        var monthCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var topConvocadasRaw = new List<(Ruta R, int Salidas, int Asistentes)>();

        foreach (var r in rows)
        {
            var dt = r.FechaReferenciaDt;
            if (!dt.HasValue)
            {
                antBuckets["⚪ Sin fecha registrada"]++;
            }
            else
            {
                string mk = dt.Value.ToString("yyyy-MM");
                monthCounts[mk] = monthCounts.TryGetValue(mk, out int mc) ? mc + 1 : 1;

                if (dt.Value >= now.AddMonths(-3)) antBuckets["🟢 Recientes (< 3 meses)"]++;
                else if (dt.Value >= now.AddMonths(-6)) antBuckets["🔵 De 3 a 6 meses"]++;
                else if (dt.Value >= now.AddYears(-1)) { antBuckets["🟠 De 6 a 12 meses (revisar)"]++; mas6m++; }
                else { antBuckets["🔴 Más de 1 año (obsoleta)"]++; mas6m++; mas1a++; }
            }

            if (!r.Conectividad.HasValue) conBuckets["⚪ Sin dato"]++;
            else if (r.Conectividad.Value <= 0.01) conBuckets["📵 Sin señal (0%)"]++;
            else if (r.Conectividad.Value < 40.0) conBuckets["📶 Baja (1 – 39%)"]++;
            else if (r.Conectividad.Value <= 75.0) conBuckets["📶 Media (40 – 75%)"]++;
            else conBuckets["📶 Alta (> 75%)"]++;

            if (invByRuta.TryGetValue(r.Id.Trim(), out var invInfo) && invInfo.Salidas > 0)
            {
                convocadas++;
                topConvocadasRaw.Add((r, invInfo.Salidas, invInfo.Asistentes));
            }

            if (reportesByRuta.ContainsKey(r.Id.Trim()))
                conReportes++;
        }

        var kpis = new List<KpiCardItem>
        {
            new()
            {
                Icon = "🗺️",
                Title = "Total Rutas",
                Value = total.ToString("N0"),
                Subtitle = $"{publicas:N0} públicas · {privadas:N0} privadas",
                AccentColor = "#38BDF8"
            },
            new()
            {
                Icon = "📏",
                Title = "Distancia Promedio",
                Value = $"{avgKm:0.1} km",
                Subtitle = $"Acumulado: {totalKm:N0} km · Desnivel+ {avgElev:0} m",
                AccentColor = "#34D399"
            },
            new()
            {
                Icon = "⏳",
                Title = "Riesgo Obsolescencia",
                Value = mas6m.ToString("N0"),
                Subtitle = $"{mas6m:N0} > 6 meses · {mas1a:N0} > 1 año",
                AccentColor = mas1a > 0 ? "#F87171" : "#FBBF24"
            },
            new()
            {
                Icon = "📣",
                Title = "Rutas Usadas",
                Value = $"{Pct(convocadas, total):0.#}%",
                Subtitle = $"{convocadas:N0} convocadas · {total - convocadas:N0} sin salidas",
                AccentColor = "#A78BFA"
            },
            new()
            {
                Icon = "🚩",
                Title = "Con Reportes",
                Value = conReportes.ToString("N0"),
                Subtitle = "Vinculadas a reportes de falta",
                AccentColor = conReportes > 0 ? "#FB923C" : "#64748B"
            }
        };

        string[] difOrder = { "Principiante", "Intermedio", "Experto", "Nivel Dios" };
        var byDificultad = difOrder
            .Select(d =>
            {
                int cnt = rows.Count(r => string.Equals(r.DificultadCalculada, d, StringComparison.OrdinalIgnoreCase));
                return new BarMetricItem
                {
                    Label = d switch
                    {
                        "Principiante" => "🟢 Principiante",
                        "Intermedio" => "🔵 Intermedio",
                        "Experto" => "🟠 Experto",
                        _ => "🔴 Nivel Dios"
                    },
                    Count = cnt,
                    Percentage = Pct(cnt, total),
                    BarColor = d switch
                    {
                        "Principiante" => "#34D399",
                        "Intermedio" => "#38BDF8",
                        "Experto" => "#FB923C",
                        _ => "#F87171"
                    }
                };
            })
            .Where(x => x.Count > 0)
            .ToList();

        var byAntiguedad = antBuckets
            .Where(kv => kv.Value > 0)
            .Select(kv => new BarMetricItem
            {
                Label = kv.Key,
                Count = kv.Value,
                Percentage = Pct(kv.Value, total),
                BarColor = kv.Key.StartsWith("🟢") ? "#34D399" : kv.Key.StartsWith("🔵") ? "#38BDF8" : kv.Key.StartsWith("🟠") ? "#FB923C" : kv.Key.StartsWith("🔴") ? "#F87171" : "#64748B"
            }).ToList();

        var byConectividad = conBuckets
            .Where(kv => kv.Value > 0)
            .Select(kv => new BarMetricItem
            {
                Label = kv.Key,
                Count = kv.Value,
                Percentage = Pct(kv.Value, total),
                BarColor = kv.Key.Contains("Alta") ? "#34D399" : kv.Key.Contains("Media") ? "#38BDF8" : kv.Key.Contains("Baja") ? "#FBBF24" : kv.Key.Contains("Sin señal") ? "#F87171" : "#64748B"
            }).ToList();

        var byAgrupacion = rows
            .GroupBy(r => Agrupacion.IsIndependentCode(r.Agrupacion) ? $"Independiente ({Agrupacion.IndependentCode})" : r.Agrupacion!.Trim().ToUpperInvariant())
            .OrderByDescending(g => g.Count())
            .Take(10)
            .Select(g => new BarMetricItem
            {
                Label = g.Key,
                Count = g.Count(),
                Percentage = Pct(g.Count(), total),
                BarColor = g.Key.StartsWith("Independiente") ? "#94A3B8" : "#38BDF8"
            }).ToList();

        // Evolución mensual (últimos 12 meses con datos)
        var recentMonths = monthCounts
            .OrderByDescending(kv => kv.Key, StringComparer.Ordinal)
            .Take(12)
            .Reverse()
            .ToList();
        int maxMonthVal = recentMonths.Count > 0 ? Math.Max(1, recentMonths.Max(x => x.Value)) : 1;
        var monthlyTrend = recentMonths.Select(kv => new MonthlyColumnItem
        {
            MonthKey = kv.Key,
            ShortLabel = FormatShortMonth(kv.Key),
            PrimaryValue = kv.Value,
            BarHeightPx = Math.Max(8.0, kv.Value * 105.0 / maxMonthVal),
            TooltipText = $"{FormatShortMonth(kv.Key)}: {kv.Value} ruta(s) registrada(s)",
            BarColor = "#38BDF8"
        }).ToList();

        var topConvocadas = topConvocadasRaw
            .OrderByDescending(x => x.Salidas)
            .ThenByDescending(x => x.Asistentes)
            .Take(10)
            .Select((x, idx) => new RankingRowItem
            {
                Rank = idx + 1,
                Title = x.R.Nombre,
                Subtitle = $"{x.R.DificultadBadge} · {x.R.DistanciaKmFormateada}",
                PrimaryMetric = $"{x.Salidas} salidas",
                SecondaryMetric = $"{x.Asistentes} asistentes",
                BadgeColor = "#38BDF8"
            }).ToList();

        var topCreadores = rows
            .Where(r => !string.IsNullOrWhiteSpace(r.EmailCreador))
            .GroupBy(r => r.EmailCreador!.Trim().ToLowerInvariant())
            .OrderByDescending(g => g.Count())
            .Take(10)
            .Select((g, idx) =>
            {
                string displayName = senderistaNameByEmail.TryGetValue(g.Key, out var n) && !string.IsNullOrWhiteSpace(n) ? n : g.Key;
                double kmSum = g.Sum(x => Ruta.ToKilometers(x.DistanciaGps));
                return new RankingRowItem
                {
                    Rank = idx + 1,
                    Title = displayName,
                    Subtitle = g.Key,
                    PrimaryMetric = $"{g.Count()} rutas",
                    SecondaryMetric = $"{kmSum:0.#} km",
                    BadgeColor = "#34D399"
                };
            }).ToList();

        var alerts = new List<AlertNoticeItem>();
        if (mas1a > 0)
            alerts.Add(new AlertNoticeItem { Icon = "🔴", Message = $"{mas1a} ruta(s) tienen más de 1 año de antigüedad; conviene revisar si el camino sigue vigente.", AccentColor = "#F87171", BackgroundColor = "#2E1216" });
        if (conBuckets["📵 Sin señal (0%)"] > 0)
            alerts.Add(new AlertNoticeItem { Icon = "📵", Message = $"{conBuckets["📵 Sin señal (0%)"]} ruta(s) tienen 0% de conectividad celular (recomendar mapa offline / radio).", AccentColor = "#FBBF24", BackgroundColor = "#2A2008" });
        if (conReportes > 0)
            alerts.Add(new AlertNoticeItem { Icon = "🚩", Message = $"{conReportes} ruta(s) tienen al menos un reporte de falta vinculado.", AccentColor = "#FB923C", BackgroundColor = "#2D180A" });
        if (alerts.Count == 0 && total > 0)
            alerts.Add(new AlertNoticeItem { Icon = "✅", Message = "Catálogo de rutas saludable y actualizado.", AccentColor = "#34D399", BackgroundColor = "#063628" });

        sw.Stop();
        return new RutasAnalyticsSnapshot
        {
            ScopeLabel = activeFilters != null ? "Solo filtros actuales" : "Todo el catálogo",
            ComputedMs = sw.ElapsedMilliseconds,
            TotalCount = total,
            Kpis = kpis,
            ByDificultad = byDificultad,
            ByAntiguedad = byAntiguedad,
            ByConectividad = byConectividad,
            ByAgrupacion = byAgrupacion,
            MonthlyRegistrations = monthlyTrend,
            TopConvocadas = topConvocadas,
            TopCreadores = topCreadores,
            Alerts = alerts
        };
    }

    // =========================================================================
    // 3. ESTADÍSTICAS DE AGRUPACIONES
    // =========================================================================
    public async Task<AgrupacionesAnalyticsSnapshot> ComputeAgrupacionesAnalyticsAsync()
    {
        var sw = Stopwatch.StartNew();
        var cutoff90d = DateTime.Now.AddDays(-90);

        var agrupaciones = await _cacheService.GetAgrupacionesAsync();
        var senderistas = await _cacheService.GetSenderistasAsync();
        var rutas = await _cacheService.GetRutasLightweightAsync();
        var invitaciones = await _cacheService.GetInvitacionesAsync();
        var participantes = await _cacheService.GetParticipantesAsync();

        var partCountByInv = participantes
            .GroupBy(p => p.IdInvitacion, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

        var perfRows = new List<AgrupacionPerformanceRow>();
        int activas90d = 0;
        int conRutasPropias = 0;
        int totalMiembrosEnGrupos = 0;
        int totalGuiasEnGrupos = 0;

        foreach (var ag in agrupaciones)
        {
            var members = senderistas.Where(s => Agrupacion.MatchesAgrupacion(s.IdAgrupacion, ag)).ToList();
            int guias = members.Count(s => string.Equals(s.Rol, "G", StringComparison.OrdinalIgnoreCase));
            int rutasCount = rutas.Count(r => Agrupacion.MatchesAgrupacion(r.Agrupacion, ag));
            var agInvs = invitaciones.Where(i => Agrupacion.MatchesAgrupacion(i.IdAgrupacion, ag)).ToList();

            int asistentesTotal = agInvs.Sum(i => partCountByInv.TryGetValue(i.IdInvitacion, out int c) ? c : 0);
            double avgAsist = agInvs.Count > 0 ? (double)asistentesTotal / agInvs.Count : 0.0;

            DateTime? ultimaFecha = null;
            foreach (var inv in agInvs)
            {
                string? raw = inv.FechaSalida ?? inv.FechaHoraSalida;
                if (!string.IsNullOrWhiteSpace(raw) &&
                    DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var dt))
                {
                    if (!ultimaFecha.HasValue || dt > ultimaFecha.Value)
                        ultimaFecha = dt;
                }
            }

            bool isActive = ultimaFecha.HasValue && ultimaFecha.Value >= cutoff90d;
            if (isActive) activas90d++;
            if (rutasCount > 0) conRutasPropias++;
            totalMiembrosEnGrupos += members.Count;
            totalGuiasEnGrupos += guias;

            perfRows.Add(new AgrupacionPerformanceRow
            {
                IdAgrupacion = ag.IdAgrupacion,
                Nombre = ag.Nombre,
                Miembros = members.Count,
                Guias = guias,
                Rutas = rutasCount,
                Salidas = agInvs.Count,
                AsistentesTotal = asistentesTotal,
                PromedioAsistentes = avgAsist,
                UltimaSalidaDisplay = ultimaFecha.HasValue ? ultimaFecha.Value.ToString("dd/MM/yyyy") : "Sin salidas",
                EstadoBadge = isActive ? "🟢 Activa" : (agInvs.Count > 0 ? "🟠 Inactiva >90d" : "⚪ Sin salidas"),
                EstadoColor = isActive ? "#34D399" : (agInvs.Count > 0 ? "#FB923C" : "#94A3B8"),
                EstadoFondo = isActive ? "#064E3B" : (agInvs.Count > 0 ? "#431407" : "#1E293B")
            });
        }

        perfRows = perfRows
            .OrderByDescending(x => x.Salidas)
            .ThenByDescending(x => x.Miembros)
            .ThenBy(x => x.Nombre, TextNormalizationHelper.InternationalComparer)
            .ToList();

        int totalAgrups = agrupaciones.Count;
        int totalSalidas = invitaciones.Count;
        int totalParticipaciones = participantes.Count;
        double avgAsistGlobal = totalSalidas > 0 ? (double)totalParticipaciones / totalSalidas : 0.0;
        double avgMiembros = totalAgrups > 0 ? (double)totalMiembrosEnGrupos / totalAgrups : 0.0;
        double guiasPor10 = totalMiembrosEnGrupos > 0 ? (totalGuiasEnGrupos * 10.0 / totalMiembrosEnGrupos) : 0.0;

        var kpis = new List<KpiCardItem>
        {
            new()
            {
                Icon = "🏕️",
                Title = "Total Agrupaciones",
                Value = totalAgrups.ToString("N0"),
                Subtitle = $"{activas90d:N0} activas (<90d) · {totalAgrups - activas90d:N0} sin actividad reciente",
                AccentColor = "#34D399"
            },
            new()
            {
                Icon = "👥",
                Title = "Miembros Promedio",
                Value = $"{avgMiembros:0.1}",
                Subtitle = $"{totalMiembrosEnGrupos:N0} miembros en grupos · {guiasPor10:0.1} guías c/10",
                AccentColor = "#38BDF8"
            },
            new()
            {
                Icon = "📅",
                Title = "Salidas Convocadas",
                Value = totalSalidas.ToString("N0"),
                Subtitle = $"{totalParticipaciones:N0} asistencias · {avgAsistGlobal:0.1} prom./salida",
                AccentColor = "#A78BFA"
            },
            new()
            {
                Icon = "🗺️",
                Title = "Con Rutas Propias",
                Value = $"{conRutasPropias:N0} / {totalAgrups:N0}",
                Subtitle = $"{Pct(conRutasPropias, totalAgrups):0.#}% aportan rutas al catálogo",
                AccentColor = "#FB923C"
            }
        };

        // Comparativa Agrupaciones vs Independientes
        int totalSend = senderistas.Count;
        int indepSend = senderistas.Count(s => Agrupacion.IsIndependentCode(s.IdAgrupacion));
        int grupSend = totalSend - indepSend;
        var miembrosSplit = new List<BarMetricItem>
        {
            new() { Label = "🏕️ En Agrupación", Count = grupSend, Percentage = Pct(grupSend, totalSend), BarColor = "#34D399" },
            new() { Label = $"🧭 Independientes ({Agrupacion.IndependentCode})", Count = indepSend, Percentage = Pct(indepSend, totalSend), BarColor = "#94A3B8" }
        };

        int totalRutas = rutas.Count;
        int indepRutas = rutas.Count(r => Agrupacion.IsIndependentCode(r.Agrupacion));
        int grupRutas = totalRutas - indepRutas;
        var rutasSplit = new List<BarMetricItem>
        {
            new() { Label = "🏕️ De Agrupaciones", Count = grupRutas, Percentage = Pct(grupRutas, totalRutas), BarColor = "#38BDF8" },
            new() { Label = $"🧭 Independientes ({Agrupacion.IndependentCode})", Count = indepRutas, Percentage = Pct(indepRutas, totalRutas), BarColor = "#94A3B8" }
        };

        // Tendencia mensual de salidas (invitaciones + participantes)
        var salidasByMonth = new Dictionary<string, (int Salidas, int Asistentes)>(StringComparer.Ordinal);
        foreach (var inv in invitaciones)
        {
            string? raw = inv.FechaSalida ?? inv.FechaHoraSalida;
            if (!string.IsNullOrWhiteSpace(raw) &&
                DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var dt))
            {
                string mk = dt.ToString("yyyy-MM");
                int pCnt = partCountByInv.TryGetValue(inv.IdInvitacion, out int c) ? c : 0;
                salidasByMonth.TryGetValue(mk, out var cur);
                salidasByMonth[mk] = (cur.Salidas + 1, cur.Asistentes + pCnt);
            }
        }
        var recentSalidas = salidasByMonth
            .OrderByDescending(kv => kv.Key, StringComparer.Ordinal)
            .Take(12)
            .Reverse()
            .ToList();
        int maxSalidas = recentSalidas.Count > 0 ? Math.Max(1, recentSalidas.Max(x => x.Value.Salidas)) : 1;
        var monthlySalidas = recentSalidas.Select(kv => new MonthlyColumnItem
        {
            MonthKey = kv.Key,
            ShortLabel = FormatShortMonth(kv.Key),
            PrimaryValue = kv.Value.Salidas,
            SecondaryValue = kv.Value.Asistentes,
            BarHeightPx = Math.Max(8.0, kv.Value.Salidas * 105.0 / maxSalidas),
            TooltipText = $"{FormatShortMonth(kv.Key)}: {kv.Value.Salidas} salida(s) · {kv.Value.Asistentes} asistente(s)",
            BarColor = "#A78BFA"
        }).ToList();

        var alerts = new List<AlertNoticeItem>();
        int sinGuias = perfRows.Count(p => p.Miembros > 0 && p.Guias == 0);
        int inactivas = totalAgrups - activas90d;
        if (sinGuias > 0)
            alerts.Add(new AlertNoticeItem { Icon = "🧭", Message = $"{sinGuias} agrupación(es) con miembros no tienen ningún Guía ('G') asignado.", AccentColor = "#FBBF24", BackgroundColor = "#2A2008" });
        if (inactivas > 0)
            alerts.Add(new AlertNoticeItem { Icon = "⏳", Message = $"{inactivas} agrupación(es) no registran salidas en los últimos 90 días.", AccentColor = "#FB923C", BackgroundColor = "#2D180A" });
        if (alerts.Count == 0 && totalAgrups > 0)
            alerts.Add(new AlertNoticeItem { Icon = "✅", Message = "Todas las agrupaciones registran actividad reciente y guías asignados.", AccentColor = "#34D399", BackgroundColor = "#063628" });

        sw.Stop();
        return new AgrupacionesAnalyticsSnapshot
        {
            ScopeLabel = "Todas las agrupaciones",
            ComputedMs = sw.ElapsedMilliseconds,
            TotalCount = totalAgrups,
            Kpis = kpis,
            PerformanceRows = perfRows,
            MiembrosAgrupVsIndep = miembrosSplit,
            RutasAgrupVsIndep = rutasSplit,
            MonthlySalidas = monthlySalidas,
            Alerts = alerts
        };
    }
}
