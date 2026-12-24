using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AdministracionSenderistas.Models;

namespace AdministracionSenderistas.Services;

public class DataRepository : IDataRepository
{
    private readonly IPostgrestApiClient _apiClient;
    private readonly ISqliteCacheService _cacheService;
    private readonly IAuthService _authService;

    public event Action<string>? OnSyncStatusChanged;
    public bool IsOnline { get; private set; } = true;

    public DataRepository(
        IPostgrestApiClient apiClient,
        ISqliteCacheService cacheService,
        IAuthService authService)
    {
        _apiClient = apiClient;
        _cacheService = cacheService;
        _authService = authService;
    }

    private string CurrentToken => _authService.CurrentSession?.Token ?? string.Empty;

    private void NotifyStatus(string message)
    {
        OnSyncStatusChanged?.Invoke(message);
    }

    // --- SENDERISTAS ---
    public async Task<List<Senderista>> GetSenderistasAsync(bool forceRefresh = false)
    {
        try
        {
            var lastSync = await _cacheService.GetLastSyncTimeAsync("senderistas");
            string endpoint = "/senderistas?order=nombre.asc";
            if (lastSync.HasValue && !forceRefresh)
            {
                endpoint = $"/senderistas?fupdate=gt.{lastSync.Value.ToString("yyyy-MM-ddTHH:mm:ss.ffffffZ")}&order=nombre.asc";
            }

            var apiData = await _apiClient.GetAsync<List<Senderista>>(
                endpoint,
                CurrentToken);

            if (apiData != null && apiData.Count >= 0)
            {
                IsOnline = true;
                if (lastSync.HasValue && !forceRefresh && apiData.Count > 0)
                {
                    await _cacheService.UpsertManySenderistasAsync(apiData);
                    NotifyStatus($"Senderistas actualizados (incremental: {apiData.Count} registros sincronizados)");
                }
                else if (apiData.Count > 0 || !lastSync.HasValue || forceRefresh)
                {
                    await _cacheService.ReplaceSenderistasAsync(apiData);
                    NotifyStatus($"Senderistas actualizados desde API ({apiData.Count} registros completos)");
                }
            }
        }
        catch (Exception ex)
        {
            IsOnline = false;
            NotifyStatus($"Modo sin conexión API: {ex.Message}. Mostrando datos locales de SQLite.");
        }

        return await _cacheService.GetSenderistasAsync();
    }

    public Task<SenderistaQueryResult> QuerySenderistasLocalAsync(SenderistaQueryCriteria criteria)
        => _cacheService.QuerySenderistasAsync(criteria);

    public async Task<bool> SaveSenderistaAsync(Senderista senderista)
    {
        // 1. Siempre persistir en SQLite local como caché inmediata
        await _cacheService.UpsertSenderistaAsync(senderista);
        NotifyStatus($"Guardado en caché SQLite local.");

        // 2. Disparar a la API de forma asincrónica (en un hilo de fondo)
        _ = Task.Run(async () =>
        {
            try
            {
                senderista.Fupdate = null; // No mandar Fupdate, Postgres lo asigna con el trigger
                var patchPayload = new
                {
                    rol = senderista.Rol,
                    bloqueado = senderista.Bloqueado,
                    minimo_longitud = senderista.MinimoLongitud ?? 0,
                    id_agrupacion = senderista.IdAgrupacion
                };
                string patchEndpoint = $"/senderistas?email=eq.{Uri.EscapeDataString(senderista.Email)}";
                bool apiSuccess = await _apiClient.PatchAsync(patchEndpoint, patchPayload, CurrentToken);

                if (!apiSuccess)
                {
                    await _apiClient.PostAsync<List<Senderista>>("/senderistas", senderista, CurrentToken, upsert: true);
                }
                IsOnline = true;
                NotifyStatus($"Senderista '{senderista.Email}' sincronizado en background con API.");
            }
            catch (Exception ex)
            {
                IsOnline = false;
                NotifyStatus($"Error de sincronización background para Senderista '{senderista.Email}': {ex.Message}");
            }
        });

        return true;
    }

    public async Task<bool> DeleteSenderistaAsync(string email)
    {
        await _cacheService.DeleteSenderistaAsync(email);
        _ = Task.Run(async () =>
        {
            try
            {
                await _apiClient.DeleteAsync($"/senderistas?email=eq.{Uri.EscapeDataString(email)}", CurrentToken);
                IsOnline = true;
                NotifyStatus($"Senderista '{email}' eliminado en API.");
            }
            catch
            {
                IsOnline = false;
            }
        });
        return true;
    }

    // --- RUTAS ---
    private async Task SyncRutasToCacheAsync(bool forceRefresh)
    {
        try
        {
            var lastSync = await _cacheService.GetLastSyncTimeAsync("rutas");
            string endpoint = "/rutas?order=id.desc";
            if (lastSync.HasValue && !forceRefresh)
            {
                endpoint = $"/rutas?fupdate=gt.{lastSync.Value.ToString("yyyy-MM-ddTHH:mm:ss.ffffffZ")}&order=id.desc";
            }

            var apiData = await _apiClient.GetAsync<List<Ruta>>(endpoint, CurrentToken);

            if (apiData != null)
            {
                IsOnline = true;
                if (lastSync.HasValue && !forceRefresh && apiData.Count > 0)
                {
                    await _cacheService.UpsertManyRutasAsync(apiData);
                    NotifyStatus($"Rutas actualizadas (incremental: {apiData.Count} registros sincronizados)");
                }
                else if (apiData.Count > 0 || !lastSync.HasValue || forceRefresh)
                {
                    await _cacheService.ReplaceRutasAsync(apiData);
                    NotifyStatus($"Rutas actualizadas desde API ({apiData.Count} registros completos)");
                }
            }
        }
        catch (Exception ex)
        {
            IsOnline = false;
            NotifyStatus($"Modo sin conexión API en Rutas: {ex.Message}. Cargado desde SQLite.");
        }
    }

    public async Task<List<Ruta>> GetRutasAsync(bool forceRefresh = false)
    {
        await SyncRutasToCacheAsync(forceRefresh);
        return await _cacheService.GetRutasAsync();
    }

    public async Task<List<Ruta>> GetRutasLightweightAsync(bool forceRefresh = false)
    {
        await SyncRutasToCacheAsync(forceRefresh);
        return await _cacheService.GetRutasLightweightAsync();
    }

    public Task<RutaQueryResult> QueryRutasLocalAsync(RutaQueryCriteria criteria)
        => _cacheService.QueryRutasAsync(criteria);

    public Task<string?> GetRutaDatosEncriptadosAsync(string id)
        => _cacheService.GetRutaDatosEncriptadosAsync(id);

    public async Task<bool> SaveRutaAsync(Ruta ruta)
    {
        await _cacheService.UpsertRutaAsync(ruta);
        NotifyStatus($"Ruta guardada en caché local.");

        _ = Task.Run(async () =>
        {
            try
            {
                ruta.Fupdate = null; // No mandar Fupdate
                bool patchOk = await _apiClient.PatchAsync($"/rutas?id=eq.{Uri.EscapeDataString(ruta.Id)}", ruta, CurrentToken);
                if (!patchOk)
                {
                    await _apiClient.PostAsync<List<Ruta>>("/rutas", ruta, CurrentToken, upsert: true);
                }
                IsOnline = true;
                NotifyStatus($"Ruta '{ruta.Nombre}' sincronizada en background con API.");
            }
            catch (Exception ex)
            {
                IsOnline = false;
                NotifyStatus($"Error de sincronización background para Ruta '{ruta.Nombre}': {ex.Message}");
            }
        });

        return true;
    }

    public async Task<bool> DeleteRutaAsync(string id)
    {
        await _cacheService.DeleteRutaAsync(id);
        _ = Task.Run(async () =>
        {
            try
            {
                await _apiClient.DeleteAsync($"/rutas?id=eq.{Uri.EscapeDataString(id)}", CurrentToken);
                IsOnline = true;
                NotifyStatus($"Ruta '{id}' eliminada en API.");
            }
            catch
            {
                IsOnline = false;
            }
        });
        return true;
    }

    // --- AGRUPACIONES ---
    public async Task<List<Agrupacion>> GetAgrupacionesAsync(bool forceRefresh = false)
    {
        try
        {
            var lastSync = await _cacheService.GetLastSyncTimeAsync("agrupaciones");
            string endpoint = "/agrupaciones?order=nombre.asc";
            if (lastSync.HasValue && !forceRefresh)
            {
                endpoint = $"/agrupaciones?fupdate=gt.{lastSync.Value.ToString("yyyy-MM-ddTHH:mm:ss.ffffffZ")}&order=nombre.asc";
            }

            var apiData = await _apiClient.GetAsync<List<Agrupacion>>(endpoint, CurrentToken);

            if (apiData != null)
            {
                IsOnline = true;
                if (lastSync.HasValue && !forceRefresh && apiData.Count > 0)
                {
                    await _cacheService.UpsertManyAgrupacionesAsync(apiData);
                    NotifyStatus($"Agrupaciones actualizadas (incremental: {apiData.Count} registros)");
                }
                else if (apiData.Count > 0 || !lastSync.HasValue || forceRefresh)
                {
                    await _cacheService.ReplaceAgrupacionesAsync(apiData);
                    NotifyStatus($"Agrupaciones sincronizadas completas ({apiData.Count} registros)");
                }
            }
        }
        catch (Exception ex)
        {
            IsOnline = false;
            NotifyStatus($"Sin conexión API en Agrupaciones: {ex.Message}. Usando SQLite.");
        }

        return await _cacheService.GetAgrupacionesAsync();
    }

    public async Task<bool> SaveAgrupacionAsync(Agrupacion agrupacion)
    {
        if (string.IsNullOrWhiteSpace(agrupacion.FechaCreacion))
        {
            agrupacion.FechaCreacion = null;
        }

        await _cacheService.UpsertAgrupacionAsync(agrupacion);
        NotifyStatus("Sincronizando agrupación con servidor en la nube...");

        try
        {
            agrupacion.Fupdate = null;
            bool patchOk = await _apiClient.PatchAsync($"/agrupaciones?id_agrupacion=eq.{Uri.EscapeDataString(agrupacion.IdAgrupacion)}", agrupacion, CurrentToken);
            if (!patchOk)
            {
                var created = await _apiClient.PostAsync<List<Agrupacion>>("/agrupaciones", agrupacion, CurrentToken, upsert: true);
                if (created != null && created.Count > 0 && !string.IsNullOrWhiteSpace(created[0].Fupdate))
                {
                    agrupacion.Fupdate = created[0].Fupdate;
                    await _cacheService.UpsertAgrupacionAsync(agrupacion);
                }
            }
            IsOnline = true;
            NotifyStatus($"Agrupación '{agrupacion.Nombre}' sincronizada con éxito en la nube.");
            return true;
        }
        catch (Exception ex)
        {
            IsOnline = false;
            NotifyStatus($"Guardado localmente. Error al sincronizar con el servidor: {ex.Message}");
            return true;
        }
    }

    public async Task<bool> DeleteAgrupacionAsync(string idAgrupacion)
    {
        await _cacheService.DeleteAgrupacionAsync(idAgrupacion);
        try
        {
            await _apiClient.DeleteAsync($"/agrupaciones?id_agrupacion=eq.{Uri.EscapeDataString(idAgrupacion)}", CurrentToken);
            IsOnline = true;
            return true;
        }
        catch
        {
            IsOnline = false;
            return true;
        }
    }

    public async Task<AgrupacionCascadeDeleteResult> DeleteAgrupacionWithCascadeAsync(Agrupacion agrupacion)
    {
        var result = new AgrupacionCascadeDeleteResult();
        if (agrupacion == null || string.IsNullOrWhiteSpace(agrupacion.IdAgrupacion))
        {
            result.Success = false;
            result.Message = "Agrupación inválida.";
            return result;
        }

        try
        {
            NotifyStatus($"Iniciando eliminación en bloque de agrupación '{agrupacion.Nombre}' ({agrupacion.IdAgrupacion})...");

            // 1. Obtener datos actuales (API + caché SQLite)
            var invitaciones = await GetInvitacionesAsync(forceRefresh: true);
            var participantes = await GetParticipantesAsync(forceRefresh: false);
            var senderistas = await GetSenderistasAsync(forceRefresh: false);
            var rutas = await GetRutasAsync(forceRefresh: false);
            var reportes = await GetReportesFaltaAsync(forceRefresh: false);

            // 2. Identificar y eliminar invitaciones de la agrupación (y sus participantes) en bloque
            var matchingInvitaciones = invitaciones
                .Where(inv => Agrupacion.MatchesAgrupacion(inv.IdAgrupacion, agrupacion))
                .ToList();

            foreach (var inv in matchingInvitaciones)
            {
                var invParts = participantes
                    .Where(p => string.Equals(p.IdInvitacion, inv.IdInvitacion, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                if (invParts.Count > 0)
                {
                    foreach (var p in invParts)
                    {
                        await _cacheService.DeleteParticipanteAsync(p.IdInvitacion, p.EmailSenderista);
                    }
                    try
                    {
                        await _apiClient.DeleteAsync($"/participantes_invitacion?id_invitacion=eq.{Uri.EscapeDataString(inv.IdInvitacion)}", CurrentToken);
                    }
                    catch { }
                    result.DeletedParticipantes += invParts.Count;
                }

                await _cacheService.DeleteInvitacionAsync(inv.IdInvitacion);
                try
                {
                    await _apiClient.DeleteAsync($"/invitaciones_ruta?id_invitacion=eq.{Uri.EscapeDataString(inv.IdInvitacion)}", CurrentToken);
                }
                catch { }
                result.DeletedInvitaciones++;
            }

            // 3. Actualizar miembros de la agrupación -> Independiente ("@&"), bajando roles 'A' y 'G' a 'S'
            var matchingSenderistas = senderistas
                .Where(s => Agrupacion.MatchesAgrupacion(s.IdAgrupacion, agrupacion))
                .ToList();

            foreach (var s in matchingSenderistas)
            {
                s.IdAgrupacion = Agrupacion.IndependentCode;
                if (string.Equals(s.Rol, "A", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(s.Rol, "G", StringComparison.OrdinalIgnoreCase))
                {
                    s.Rol = "S";
                    result.DemotedRoles++;
                }

                await _cacheService.UpsertSenderistaAsync(s);
                try
                {
                    var senderPatch = new
                    {
                        id_agrupacion = Agrupacion.IndependentCode,
                        rol = s.Rol
                    };
                    await _apiClient.PatchAsync($"/senderistas?email=eq.{Uri.EscapeDataString(s.Email)}", senderPatch, CurrentToken);
                }
                catch { }
                result.UpdatedSenderistas++;
            }

            // 4. Conservar TODAS las rutas creadas por miembros, marcándolas como Independiente ("@&")
            var matchingRutas = rutas
                .Where(r => Agrupacion.MatchesAgrupacion(r.Agrupacion, agrupacion))
                .ToList();

            foreach (var r in matchingRutas)
            {
                r.Agrupacion = Agrupacion.IndependentCode;
                await _cacheService.UpsertRutaAsync(r);
                try
                {
                    var rutaPatch = new { agrupacion = Agrupacion.IndependentCode };
                    await _apiClient.PatchAsync($"/rutas?id=eq.{Uri.EscapeDataString(r.Id)}", rutaPatch, CurrentToken);
                }
                catch { }
                result.UpdatedRutas++;
            }

            // 5. Desvincular FK en reporte_falta si algún reporte apuntaba a esta agrupación
            var matchingReportes = reportes
                .Where(rep => string.Equals(rep.IdAgrupacionInvestigada, agrupacion.IdAgrupacion, StringComparison.OrdinalIgnoreCase))
                .ToList();

            foreach (var rep in matchingReportes)
            {
                rep.IdAgrupacionInvestigada = null;
                string note = $"[{DateTime.Now:yyyy-MM-dd HH:mm}] Agrupación '{agrupacion.Nombre}' ({agrupacion.IdAgrupacion}) eliminada del catálogo.";
                rep.NotasInvestigacion = string.IsNullOrWhiteSpace(rep.NotasInvestigacion)
                    ? note
                    : $"{rep.NotasInvestigacion.TrimEnd()}\n{note}";
                await SaveReporteFaltaAsync(rep);
                result.ClearedReportes++;
            }

            // 6. Eliminar finalmente la agrupación
            await DeleteAgrupacionAsync(agrupacion.IdAgrupacion);

            result.Success = true;
            result.Message = $"Agrupación '{agrupacion.Nombre}' ({agrupacion.IdAgrupacion}) eliminada: " +
                             $"{result.DeletedInvitaciones} invitación(es) borradas, " +
                             $"{result.UpdatedSenderistas} miembro(s) pasados a Independiente ({Agrupacion.IndependentCode}) ({result.DemotedRoles} rol(es) A/G bajados a S), " +
                             $"{result.UpdatedRutas} ruta(s) conservadas como Independiente ({Agrupacion.IndependentCode}).";
            NotifyStatus(result.Message);
            return result;
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.Message = $"Error durante la eliminación en bloque de agrupación: {ex.Message}";
            NotifyStatus(result.Message);
            return result;
        }
    }

    // --- INVITACIONES ---
    public async Task<List<InvitacionRuta>> GetInvitacionesAsync(bool forceRefresh = false)
    {
        try
        {
            var lastSync = await _cacheService.GetLastSyncTimeAsync("invitaciones");
            string endpoint = "/invitaciones_ruta?order=id_invitacion.desc";
            if (lastSync.HasValue && !forceRefresh)
            {
                endpoint = $"/invitaciones_ruta?fupdate=gt.{lastSync.Value.ToString("yyyy-MM-ddTHH:mm:ss.ffffffZ")}&order=id_invitacion.desc";
            }

            var apiData = await _apiClient.GetAsync<List<InvitacionRuta>>(endpoint, CurrentToken);

            if (apiData != null)
            {
                IsOnline = true;
                if (lastSync.HasValue && !forceRefresh && apiData.Count > 0)
                {
                    await _cacheService.UpsertManyInvitacionesAsync(apiData);
                }
                else if (apiData.Count > 0 || !lastSync.HasValue || forceRefresh)
                {
                    await _cacheService.ReplaceInvitacionesAsync(apiData);
                }
            }
        }
        catch { IsOnline = false; }

        return await _cacheService.GetInvitacionesAsync();
    }

    public async Task<bool> SaveInvitacionAsync(InvitacionRuta invitacion)
    {
        await _cacheService.UpsertInvitacionAsync(invitacion);
        _ = Task.Run(async () =>
        {
            try
            {
                invitacion.Fupdate = null;
                await _apiClient.PostAsync<List<InvitacionRuta>>("/invitaciones_ruta", invitacion, CurrentToken, upsert: true);
                IsOnline = true;
            }
            catch { IsOnline = false; }
        });
        return true;
    }

    public async Task<bool> DeleteInvitacionAsync(string idInvitacion)
    {
        await _cacheService.DeleteInvitacionAsync(idInvitacion);
        _ = Task.Run(async () =>
        {
            try
            {
                await _apiClient.DeleteAsync($"/invitaciones_ruta?id_invitacion=eq.{Uri.EscapeDataString(idInvitacion)}", CurrentToken);
                IsOnline = true;
            }
            catch { IsOnline = false; }
        });
        return true;
    }

    // --- PARTICIPANTES ---
    public async Task<List<ParticipanteInvitacion>> GetParticipantesAsync(bool forceRefresh = false)
    {
        try
        {
            var lastSync = await _cacheService.GetLastSyncTimeAsync("participantes");
            string endpoint = "/participantes_invitacion?order=fecha_registro.desc";
            if (lastSync.HasValue && !forceRefresh)
            {
                endpoint = $"/participantes_invitacion?fupdate=gt.{lastSync.Value.ToString("yyyy-MM-ddTHH:mm:ss.ffffffZ")}&order=fecha_registro.desc";
            }

            var apiData = await _apiClient.GetAsync<List<ParticipanteInvitacion>>(endpoint, CurrentToken);

            if (apiData != null)
            {
                IsOnline = true;
                if (lastSync.HasValue && !forceRefresh && apiData.Count > 0)
                {
                    await _cacheService.UpsertManyParticipantesAsync(apiData);
                }
                else if (apiData.Count > 0 || !lastSync.HasValue || forceRefresh)
                {
                    await _cacheService.ReplaceParticipantesAsync(apiData);
                }
            }
        }
        catch { IsOnline = false; }

        return await _cacheService.GetParticipantesAsync();
    }

    public async Task<bool> SaveParticipanteAsync(ParticipanteInvitacion participante)
    {
        await _cacheService.UpsertParticipanteAsync(participante);
        _ = Task.Run(async () =>
        {
            try
            {
                participante.Fupdate = null;
                await _apiClient.PostAsync<List<ParticipanteInvitacion>>("/participantes_invitacion", participante, CurrentToken, upsert: true);
                IsOnline = true;
            }
            catch { IsOnline = false; }
        });
        return true;
    }

    public async Task<bool> DeleteParticipanteAsync(string idInvitacion, string emailSenderista)
    {
        await _cacheService.DeleteParticipanteAsync(idInvitacion, emailSenderista);
        _ = Task.Run(async () =>
        {
            try
            {
                await _apiClient.DeleteAsync($"/participantes_invitacion?id_invitacion=eq.{Uri.EscapeDataString(idInvitacion)}&email_senderista=eq.{Uri.EscapeDataString(emailSenderista)}", CurrentToken);
                IsOnline = true;
            }
            catch { IsOnline = false; }
        });
        return true;
    }

    // --- FRASES DIFICULTAD ---
    public async Task<List<FraseDificultad>> GetFrasesDificultadAsync(bool forceRefresh = false)
    {
        try
        {
            // La tabla frases_dificultad en PostgreSQL tiene exactamente (id, categoria, frase) sin columna fupdate
            var apiData = await _apiClient.GetAsync<List<FraseDificultad>>("/frases_dificultad?order=id.asc", CurrentToken);

            if (apiData != null)
            {
                IsOnline = true;
                await _cacheService.ReplaceFrasesDificultadAsync(apiData);
                NotifyStatus($"Frases de dificultad sincronizadas ({apiData.Count} registros)");
            }
        }
        catch (Exception ex)
        {
            IsOnline = false;
            NotifyStatus($"Sin conexión API en Frases: {ex.Message}. Usando SQLite.");
        }

        return await _cacheService.GetFrasesDificultadAsync();
    }

    public async Task<bool> SaveFraseDificultadAsync(FraseDificultad frase)
    {
        await _cacheService.UpsertFraseDificultadAsync(frase);
        NotifyStatus($"Sincronizando frase '{frase.Id}' con el servidor...");

        try
        {
            var patchPayload = new
            {
                categoria = frase.Dificultad,
                frase = frase.Frase
            };
            bool patchOk = await _apiClient.PatchAsync($"/frases_dificultad?id=eq.{Uri.EscapeDataString(frase.Id)}", patchPayload, CurrentToken);
            if (!patchOk)
            {
                var insertPayload = new
                {
                    id = frase.Id,
                    categoria = frase.Dificultad,
                    frase = frase.Frase
                };
                await _apiClient.PostAsync<List<FraseDificultad>>("/frases_dificultad", insertPayload, CurrentToken, upsert: true);
            }
            IsOnline = true;
            NotifyStatus($"Frase '{frase.Id}' ({frase.Dificultad}) guardada con éxito en la nube.");
            return true;
        }
        catch (Exception ex)
        {
            IsOnline = false;
            NotifyStatus($"Frase '{frase.Id}' guardada localmente. Error al sincronizar: {ex.Message}");
            return true;
        }
    }

    public async Task<bool> DeleteFraseDificultadAsync(string id)
    {
        await _cacheService.DeleteFraseDificultadAsync(id);
        _ = Task.Run(async () =>
        {
            try
            {
                await _apiClient.DeleteAsync($"/frases_dificultad?id=eq.{Uri.EscapeDataString(id)}", CurrentToken);
                IsOnline = true;
            }
            catch { IsOnline = false; }
        });
        return true;
    }

    // --- REQUISITOS SENDERISMO ---
    public async Task<List<RequisitoSenderismo>> GetRequisitosSenderismoAsync(bool forceRefresh = false)
    {
        try
        {
            // Catálogo pequeño por nivel de senderismo: sincronización completa ordenada por id
            var apiData = await _apiClient.GetAsync<List<RequisitoSenderismo>>("/requisitos_senderismo?order=id.asc", CurrentToken);

            if (apiData != null)
            {
                IsOnline = true;
                await _cacheService.ReplaceRequisitosSenderismoAsync(apiData);
                NotifyStatus($"Requisitos de senderismo sincronizados ({apiData.Count} niveles)");
            }
        }
        catch (Exception ex)
        {
            IsOnline = false;
            NotifyStatus($"Sin conexión API en Requisitos: {ex.Message}. Usando SQLite.");
        }

        return await _cacheService.GetRequisitosSenderismoAsync();
    }

    public async Task<bool> SaveRequisitoSenderismoAsync(RequisitoSenderismo requisito)
    {
        await _cacheService.UpsertRequisitoSenderismoAsync(requisito);
        NotifyStatus($"Sincronizando requisitos de '{requisito.NivelNombre}' con el servidor...");

        try
        {
            var patchPayload = new
            {
                nivel_codigo = requisito.NivelCodigo?.Trim().ToUpperInvariant() ?? string.Empty,
                nivel_nombre = requisito.NivelNombre?.Trim() ?? string.Empty,
                descripcion_terreno = requisito.DescripcionTerreno ?? string.Empty,
                equipo_requerido = requisito.EquipoRequerido ?? string.Empty
            };

            bool patchOk = await _apiClient.PatchAsync(
                $"/requisitos_senderismo?id=eq.{Uri.EscapeDataString(requisito.Id)}",
                patchPayload,
                CurrentToken);

            if (!patchOk)
            {
                object insertPayload = int.TryParse(requisito.Id, out int intId)
                    ? new
                    {
                        id = intId,
                        nivel_codigo = patchPayload.nivel_codigo,
                        nivel_nombre = patchPayload.nivel_nombre,
                        descripcion_terreno = patchPayload.descripcion_terreno,
                        equipo_requerido = patchPayload.equipo_requerido
                    }
                    : new
                    {
                        nivel_codigo = patchPayload.nivel_codigo,
                        nivel_nombre = patchPayload.nivel_nombre,
                        descripcion_terreno = patchPayload.descripcion_terreno,
                        equipo_requerido = patchPayload.equipo_requerido
                    };
                await _apiClient.PostAsync<List<RequisitoSenderismo>>("/requisitos_senderismo", insertPayload, CurrentToken, upsert: true);
            }

            IsOnline = true;
            NotifyStatus($"Requisitos de '{requisito.NivelNombre}' guardados con éxito en la nube.");
            return true;
        }
        catch (Exception ex)
        {
            IsOnline = false;
            NotifyStatus($"Requisitos de '{requisito.NivelNombre}' guardados localmente. Error al sincronizar: {ex.Message}");
            return true;
        }
    }

    public async Task<bool> DeleteRequisitoSenderismoAsync(string id)
    {
        await _cacheService.DeleteRequisitoSenderismoAsync(id);
        _ = Task.Run(async () =>
        {
            try
            {
                await _apiClient.DeleteAsync($"/requisitos_senderismo?id=eq.{Uri.EscapeDataString(id)}", CurrentToken);
                IsOnline = true;
            }
            catch { IsOnline = false; }
        });
        return true;
    }

    // --- REPORTES DE FALTA ---
    public async Task<List<ReporteFalta>> GetReportesFaltaAsync(bool forceRefresh = false)
    {
        try
        {
            var lastSync = await _cacheService.GetLastSyncTimeAsync("reporte_falta");
            string endpoint = "/reporte_falta?order=id_reporte.desc";
            if (lastSync.HasValue && !forceRefresh)
            {
                endpoint = $"/reporte_falta?fupdate=gt.{lastSync.Value.ToString("yyyy-MM-ddTHH:mm:ss.ffffffZ")}&order=id_reporte.desc";
            }

            var apiData = await _apiClient.GetAsync<List<ReporteFalta>>(endpoint, CurrentToken);

            if (apiData != null)
            {
                IsOnline = true;
                if (lastSync.HasValue && !forceRefresh && apiData.Count > 0)
                {
                    await _cacheService.UpsertManyReportesFaltaAsync(apiData);
                    NotifyStatus($"Reportes de falta actualizados incrementalmente ({apiData.Count} registros)");
                }
                else if (apiData.Count > 0 || !lastSync.HasValue || forceRefresh)
                {
                    await _cacheService.ReplaceReportesFaltaAsync(apiData);
                    NotifyStatus($"Reportes de falta sincronizados ({apiData.Count} registros)");
                }
            }
        }
        catch (Exception ex)
        {
            IsOnline = false;
            NotifyStatus($"Sin conexión API en Reportes de Falta: {ex.Message}. Usando SQLite.");
        }

        return await _cacheService.GetReportesFaltaAsync();
    }

    public async Task<bool> SaveReporteFaltaAsync(ReporteFalta reporte)
    {
        await _cacheService.UpsertReporteFaltaAsync(reporte);
        NotifyStatus($"Sincronizando reporte '{reporte.Folio}' con la nube...");

        try
        {
            var patchPayload = ReporteFaltaResolutionPatch.FromModel(reporte);
            bool patchOk = await _apiClient.PatchAsync($"/reporte_falta?id_reporte=eq.{reporte.IdReporte}", patchPayload, CurrentToken);
            if (!patchOk)
            {
                IsOnline = false;
                NotifyStatus($"Reporte '{reporte.Folio}' guardado localmente en SQLite, pero el servidor no confirmó el PATCH (verifica claves foráneas o conexión).");
                return false;
            }

            IsOnline = true;
            NotifyStatus($"Reporte '{reporte.Folio}' actualizado con éxito en PostgreSQL y SQLite.");
            return true;
        }
        catch (Exception ex)
        {
            IsOnline = false;
            NotifyStatus($"Reporte '{reporte.Folio}' guardado en caché local. Error API: {ex.Message}");
            return false;
        }
    }

    public async Task<bool> DeleteReporteFaltaAsync(long idReporte)
    {
        await _cacheService.DeleteReporteFaltaAsync(idReporte);
        _ = Task.Run(async () =>
        {
            try
            {
                await _apiClient.DeleteAsync($"/reporte_falta?id_reporte=eq.{idReporte}", CurrentToken);
                IsOnline = true;
                NotifyStatus($"Reporte #{idReporte} eliminado en API.");
            }
            catch
            {
                IsOnline = false;
            }
        });
        return true;
    }

    // --- SINCRONIZACIÓN GENERAL ---
    public async Task<(bool Success, string Message)> SyncAllTablesAsync()
    {
        try
        {
            NotifyStatus("Iniciando sincronización con PostgREST (Incremental si es posible)...");

            var s = await GetSenderistasAsync(false);
            var r = await GetRutasAsync(false);
            var a = await GetAgrupacionesAsync(false);
            var i = await GetInvitacionesAsync(false);
            var p = await GetParticipantesAsync(false);
            var f = await GetFrasesDificultadAsync(false);
            var req = await GetRequisitosSenderismoAsync(false);
            var rep = await GetReportesFaltaAsync(false);

            string summary = $"Sincronización exitosa. Total en caché local: {s.Count} senderistas, {r.Count} rutas, {a.Count} agrupaciones, {i.Count} invitaciones, {p.Count} participantes, {f.Count} frases, {req.Count} requisitos, {rep.Count} reportes de falta.";
            NotifyStatus(summary);
            return (true, summary);
        }
        catch (Exception ex)
        {
            string err = $"Error en sincronización: {ex.Message}";
            NotifyStatus(err);
            return (false, err);
        }
    }
}
