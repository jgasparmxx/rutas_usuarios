using System;
using System.Threading.Tasks;
using AdministracionSenderistas.Models;
using AdministracionSenderistas.Services;

namespace AdministracionSenderistas.Tests;

class Program
{
    static void Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--reportes")
        {
            TestReporteFaltaModuleAsync().GetAwaiter().GetResult();
            return;
        }
        if (args.Length > 0 && args[0] == "--rotation")
        {
            TestRotationAndOwnerEdit();
            return;
        }
        if (args.Length > 0 && args[0] == "--agrupacion-cascade")
        {
            TestAgrupacionCascadeDeleteAsync().GetAwaiter().GetResult();
            return;
        }
        if (args.Length > 0 && args[0] == "--frases")
        {
            TestFrasesDificultadAsync().GetAwaiter().GetResult();
            return;
        }
        if (args.Length > 0 && args[0] == "--requisitos")
        {
            TestRequisitosSenderismoAsync().GetAwaiter().GetResult();
            return;
        }
        if (args.Length > 0 && args[0] == "--alias")
        {
            TestLocalLoginAliasAsync().GetAwaiter().GetResult();
            return;
        }
        if (args.Length > 0 && args[0] == "--senderistas-filter")
        {
            TestSenderistasFilterAndGroupingAsync().GetAwaiter().GetResult();
            return;
        }
        if (args.Length > 0 && args[0] == "--rutas-filter")
        {
            TestRutasFilterAndGroupingAsync().GetAwaiter().GetResult();
            return;
        }
        if (args.Length > 0 && args[0] == "--analytics")
        {
            TestEntityAnalyticsAsync().GetAwaiter().GetResult();
            return;
        }

        Console.WriteLine("Testing ImageGeneratorService...");
        byte[] bytes = ImageGeneratorService.GenerateMotiveJpgBytes("Fotografía no representativa del camino o sendero", "Punto #3 (25.123, -100.456)");
        if (bytes != null && bytes.Length > 0 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
        {
            Console.WriteLine($"[PASS] JPG successfully generated! Size: {bytes.Length} bytes. Header: FF D8 FF");
        }
        else
        {
            Console.WriteLine("[FAIL] Invalid JPG output.");
        }

        string dataUrl = ImageGeneratorService.GenerateMotiveJpgDataUrl("Contenido inapropiado reportado");
        if (dataUrl.StartsWith("data:image/jpeg;base64,"))
        {
            Console.WriteLine($"[PASS] Data URL generated successfully! Length: {dataUrl.Length}");
        }
        else
        {
            Console.WriteLine("[FAIL] Invalid Data URL.");
        }

        Console.WriteLine("\nTesting Punto removal while keeping Traza intact...");
        var details = new DetallesRuta();
        details.Puntos.Add(new PuntoRuta { Latitud = 10, Longitud = 10, Descripcion = "Punto 1" });
        details.Puntos.Add(new PuntoRuta { Latitud = 20, Longitud = 20, Descripcion = "Punto 2" });
        details.Traza.Add(new TrazaPunto { Latitud = 10, Longitud = 10, Orden = 1 });
        details.Traza.Add(new TrazaPunto { Latitud = 15, Longitud = 15, Orden = 2 });
        details.Traza.Add(new TrazaPunto { Latitud = 20, Longitud = 20, Orden = 3 });

        int initialTrazaCount = details.Traza.Count;
        details.Puntos.RemoveAt(0);
        if (details.Puntos.Count == 1 && details.Traza.Count == initialTrazaCount)
        {
            Console.WriteLine($"[PASS] Punto removed: Remaining Puntos={details.Puntos.Count}, Traza intact={details.Traza.Count}");
        }
        else
        {
            Console.WriteLine("[FAIL] Traza was unexpectedly altered.");
        }

        Console.WriteLine("\nTesting Ruta serialization for PostgREST schema compatibility...");
        var ruta = new Ruta { Id = "test-id", Nombre = "Ruta Test", Dificultad = "Moderada", DuracionEstimada = "01:00:00" };
        string json = System.Text.Json.JsonSerializer.Serialize(ruta);
        if (!json.Contains("\"dificultad\"") && !json.Contains("\"duracion_estimada\""))
        {
            Console.WriteLine("[PASS] 'dificultad' and 'duracion_estimada' are properly ignored for PostgREST!");
        }
        else
        {
            Console.WriteLine("[FAIL] Ruta serialization still includes columns not present in PostgreSQL!");
        }
        Console.WriteLine("\nTesting AuthService Last 4 Digits login...");
        var authService = new AuthService(new JwtService(), new SqliteCacheService(), new PostgrestApiClient());
        var res1 = authService.LoginAsync("JGRBalam", "3835").GetAwaiter().GetResult();
        var res2 = authService.LoginAsync("JGRBalam", "Yomero").GetAwaiter().GetResult();
        var res3 = authService.LoginAsync("JGRBalam", "0000").GetAwaiter().GetResult();
        if (res1.Success && res2.Success && !res3.Success)
        {
            Console.WriteLine("[PASS] AuthService accepts both '3835' (last 4 digits) and 'Yomero', rejects invalid '0000'!");
        }
        else
        {
            Console.WriteLine($"[FAIL] Auth test failed: res1={res1.Success}, res2={res2.Success}, res3={res3.Success}");
        }

        Console.WriteLine("\nTesting Agrupacion cache and persistence of all fields...");
        TestAgrupacionPersistenceAsync().GetAwaiter().GetResult();

        Console.WriteLine("\n--- REPAIRING AND VERIFYING COMALA ROUTE ---");
        RepairAndVerifyComalaAsync().GetAwaiter().GetResult();
    }

    static async Task RepairAndVerifyComalaAsync()
    {
        try
        {
            string dbPath = @"C:\GASPAR\baches\rutas_usuarios\src\AdministracionSenderistas\bin\Debug\net9.0\data\senderistas_cache.db";
            var cache = new SqliteCacheService(dbPath);
            await cache.InitializeAsync();
            var rutas = await cache.GetRutasAsync();
            var comala = rutas.FirstOrDefault(r => r.Id == "COMALWZP79");
            if (comala == null)
            {
                Console.WriteLine("[FAIL] Comala route COMALWZP79 not found in SQLite.");
                return;
            }

            Console.WriteLine($"Found Comala route: ID={comala.Id}, Nombre={comala.Nombre}");
            string decrypted = CryptoService.DecryptString(comala.DatosEncriptados);
            var details = CryptoService.ParseRouteDetails(decrypted);

            Console.WriteLine($"Current details: Puntos={details.Puntos.Count}, Traza={details.Traza.Count}");

            // Serialize with comala route context to generate complete senderista schema
            string newJson = CryptoService.SerializeRouteDetails(details, comala);
            Console.WriteLine($"Generated new JSON length: {newJson.Length}");

            // Verify with JsonDocument
            using var doc = System.Text.Json.JsonDocument.Parse(newJson);
            var root = doc.RootElement;
            if (!root.TryGetProperty("ruta", out var rProp))
            {
                Console.WriteLine("[FAIL] 'ruta' property missing from serialized payload!");
                return;
            }
            if (!root.TryGetProperty("puntos", out var pProp) || pProp.GetArrayLength() != 7)
            {
                Console.WriteLine($"[FAIL] 'puntos' property invalid or count != 7! Count: {pProp.GetArrayLength()}");
                return;
            }
            if (!root.TryGetProperty("traza", out var tProp) || tProp.GetArrayLength() != 520)
            {
                Console.WriteLine($"[FAIL] 'traza' property invalid or count != 520! Count: {tProp.GetArrayLength()}");
                return;
            }

            Console.WriteLine("[PASS] Verified 'ruta', 'puntos' (7) and 'traza' (520) in payload!");
            Console.WriteLine($"Sample Punto 1: {pProp[0].GetRawText()}");
            Console.WriteLine($"Sample Punto 7 (Fin): {pProp[6].GetRawText()}");

            // Encrypt and update SQLite
            string newEncrypted = CryptoService.EncryptString(newJson);
            comala.DatosEncriptados = newEncrypted;
            await cache.UpsertRutaAsync(comala);
            Console.WriteLine("[PASS] Updated COMALWZP79 in local SQLite cache.");

            // Try saving to PostgREST via DataRepository
            try
            {
                var authService = new AuthService(new JwtService(), cache, new PostgrestApiClient());
                var repo = new DataRepository(new PostgrestApiClient(), cache, authService);
                bool saved = await repo.SaveRutaAsync(comala);
                Console.WriteLine($"PostgREST save result: {saved}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"PostgREST sync notice: {ex.Message}");
            }

            Console.WriteLine("\n[SUCCESS] Comala route COMALWZP79 successfully repaired and verified!");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[FAIL] Error repairing Comala: {ex}");
        }
    }

    static async Task TestAgrupacionPersistenceAsync()
    {
        try
        {
            string testDb = Path.Combine(AppContext.BaseDirectory, "test_agrupacion.db");
            if (File.Exists(testDb)) File.Delete(testDb);
            var cache = new SqliteCacheService(testDb);
            await cache.InitializeAsync();

            var ag = new Agrupacion
            {
                IdAgrupacion = "AGRUP_TEST",
                Nombre = "Club Senderista Volcanes",
                Responsable = "Juan Perez",
                Telefono = "3129876543",
                Email = "contacto@volcanes.org",
                FechaCreacion = "2026-01-15",
                Descripcion = "Club oficial de senderismo",
                Ciudad = "Colima",
                Contacto = "Lic. Maria Lopez",
                Clave = "admin1@test.com, admin2@test.com",
                Fupdate = "2026-10-23T10:00:00Z"
            };

            await cache.UpsertAgrupacionAsync(ag);
            var list = await cache.GetAgrupacionesAsync();
            var retrieved = list.FirstOrDefault(a => a.IdAgrupacion == "AGRUP_TEST");

            if (retrieved != null &&
                retrieved.Nombre == ag.Nombre &&
                retrieved.Responsable == ag.Responsable &&
                retrieved.Telefono == ag.Telefono &&
                retrieved.Email == ag.Email &&
                retrieved.FechaCreacion == ag.FechaCreacion &&
                retrieved.Descripcion == ag.Descripcion &&
                retrieved.Ciudad == ag.Ciudad &&
                retrieved.Contacto == ag.Contacto &&
                retrieved.Clave == ag.Clave)
            {
                Console.WriteLine("[PASS] All Agrupacion fields correctly stored and retrieved from SQLite!");
            }
            else
            {
                Console.WriteLine("[FAIL] Agrupacion fields mismatch in SQLite cache!");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[FAIL] TestAgrupacionPersistenceAsync exception: {ex}");
        }
    }

    static async Task TestReporteFaltaModuleAsync()
    {
        Console.WriteLine("=== Testing ReporteFalta Cache, Serialization, Suggestions & PostgREST Read ===");

        // 1. SQLite Cache round-trip
        string testDb = Path.Combine(AppContext.BaseDirectory, "test_reportes_falta.db");
        if (File.Exists(testDb)) File.Delete(testDb);
        var cache = new SqliteCacheService(testDb);
        await cache.InitializeAsync();

        var sample = new ReporteFalta
        {
            IdReporte = 999,
            Folio = "REP-TEST-001",
            ReportanteNombre = "Test Quejoso",
            ReportanteEmail = "quejoso@test.com",
            EsPropietarioTerreno = true,
            FechaDescubrimiento = "2026-12-01",
            RutaReferencia = "la campana altura de los cerdos",
            PuntoReferencia = "entrada por la av de la madrid",
            TipoFalta = "FILTROS_ENGANO",
            DescripcionFalta = "terreno particular",
            AccionSolicitada = "ELIMINAR_PUNTO",
            EvidenciaImagen = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 },
            Estado = "A",
            Prioridad = "ALTA",
            IdRutaInvestigada = "CAMP01",
            PuntoIndiceInvestigado = 2,
            EmailInfractor = "creador@test.com",
            AccionAplicada = "ELIMINAR_PUNTO",
            NotasInvestigacion = "[2026-12-05] Faro #2 verificado y eliminado."
        };

        await cache.UpsertReporteFaltaAsync(sample);
        var loaded = (await cache.GetReportesFaltaAsync()).FirstOrDefault(r => r.IdReporte == 999);
        if (loaded != null && loaded.Folio == sample.Folio && loaded.HasEvidencia && loaded.PuntoIndiceInvestigado == 2 && loaded.EsPropietarioTerreno)
        {
            Console.WriteLine("[PASS] SQLite cache round-trip for ReporteFalta (incl. BLOB evidencia) succeeded!");
        }
        else
        {
            Console.WriteLine("[FAIL] SQLite cache round-trip for ReporteFalta failed!");
            Environment.ExitCode = 1;
        }

        // 2. PATCH DTO serialization (null FKs preserved, evidencia_imagen omitted)
        var cleared = sample.Clone();
        cleared.IdRutaInvestigada = null;
        cleared.EmailInfractor = "";
        var patch = ReporteFaltaResolutionPatch.FromModel(cleared);
        var opts = new System.Text.Json.JsonSerializerOptions
        {
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };
        string patchJson = System.Text.Json.JsonSerializer.Serialize(patch, opts);
        if (patchJson.Contains("\"id_ruta_investigada\":null") &&
            patchJson.Contains("\"email_infractor\":null") &&
            !patchJson.Contains("evidencia_imagen") &&
            !patchJson.Contains("id_reporte"))
        {
            Console.WriteLine("[PASS] ReporteFaltaResolutionPatch serializes explicit nulls for cleared FKs and omits immutable columns!");
        }
        else
        {
            Console.WriteLine($"[FAIL] Unexpected PATCH JSON: {patchJson}");
            Environment.ExitCode = 1;
        }

        // 3. Omnichannel Suggestion Engine (fuzzy name + decrypted faro + invitation date)
        var details = new DetallesRuta();
        details.Puntos.Add(new PuntoRuta { Id = 1, Descripcion = "Inicio del sendero" });
        details.Puntos.Add(new PuntoRuta { Id = 2, Descripcion = "Entrada por Av. de la Madrid junto a cerca" });
        var ruta1 = new Ruta
        {
            Id = "CAMP01",
            Nombre = "Sendero La Campana Norte",
            EmailCreador = "creador@test.com",
            Agrupacion = "CL1",
            DatosEncriptados = CryptoService.EncryptString(CryptoService.SerializeRouteDetails(details))
        };
        var ruta2 = new Ruta
        {
            Id = "VOLC99",
            Nombre = "Volcán de Fuego",
            EmailCreador = "otro@test.com"
        };
        var senderistas = new List<Senderista>
        {
            new() { Email = "creador@test.com", Nombre = "Carlos Creador", Telefono = "3121112222" },
            new() { Email = "otro@test.com", Nombre = "Ana Otra", Telefono = "3123334444" }
        };
        var invitaciones = new List<InvitacionRuta>
        {
            new() { IdInvitacion = "10", IdRuta = "CAMP01", Titulo = "Caminata Campana", FechaSalida = "2026-12-02" }
        };
        var invService = new ReporteInvestigationService();
        var suggestions = invService.SuggestCandidates(
            sample,
            new List<Ruta> { ruta1, ruta2 },
            senderistas,
            new List<Agrupacion>(),
            invitaciones,
            new List<ParticipanteInvitacion>());

        if (suggestions.Count > 0 && suggestions[0].Ruta.Id == "CAMP01" && suggestions[0].PuntoSugeridoIndice == 2)
        {
            Console.WriteLine($"[PASS] Suggestion engine ranked CAMP01 #1 (Score={suggestions[0].Score}, Faro=#{suggestions[0].PuntoSugeridoIndice}, Motivos='{suggestions[0].MotivosResumen}')!");
        }
        else
        {
            Console.WriteLine("[FAIL] Suggestion engine did not rank expected route/faro!");
            Environment.ExitCode = 1;
        }

        // 4. Live read-only deserialization from PostgREST
        try
        {
            var api = new PostgrestApiClient();
            var liveRows = await api.GetAsync<List<ReporteFalta>>("/reporte_falta?order=id_reporte.desc&limit=5", string.Empty);
            Console.WriteLine($"[PASS] Live PostgREST deserialized {liveRows?.Count ?? 0} reporte_falta row(s). First folio: {liveRows?.FirstOrDefault()?.Folio ?? "none"}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[WARN] Live PostgREST read skipped/failed: {ex.Message}");
        }
    }

    static void TestRotationAndOwnerEdit()
    {
        Console.WriteLine("=== Testing Photo Rotation (SkiaSharp) & Owner-Only Punto Description Edit ===");

        // 1. Generate 800x600 JPEG and rotate +90° -> should become 600x800 valid JPEG
        byte[] srcJpg = ImageGeneratorService.GenerateMotiveJpgBytes("Prueba de rotación", "Faro #1", 800, 600);
        byte[]? rot90 = ImageGeneratorService.RotateImageBytes(srcJpg, 90);
        if (rot90 == null || rot90.Length < 4 || rot90[0] != 0xFF || rot90[1] != 0xD8)
        {
            Console.WriteLine("[FAIL] Rotated bytes are not a valid JPEG!");
            Environment.ExitCode = 1;
            return;
        }
        using (var bmp90 = SkiaSharp.SKBitmap.Decode(rot90))
        {
            if (bmp90.Width == 600 && bmp90.Height == 800)
                Console.WriteLine($"[PASS] +90° rotation swapped dimensions 800x600 -> {bmp90.Width}x{bmp90.Height}!");
            else
            {
                Console.WriteLine($"[FAIL] Unexpected +90° dimensions: {bmp90.Width}x{bmp90.Height}");
                Environment.ExitCode = 1;
            }
        }

        byte[]? rotLeft = ImageGeneratorService.RotateImageBytes(rot90, -90);
        using (var bmpBack = SkiaSharp.SKBitmap.Decode(rotLeft))
        {
            if (bmpBack != null && bmpBack.Width == 800 && bmpBack.Height == 600)
                Console.WriteLine($"[PASS] -90° rotation restored dimensions to {bmpBack.Width}x{bmpBack.Height}!");
            else
            {
                Console.WriteLine("[FAIL] -90° rotation did not restore 800x600!");
                Environment.ExitCode = 1;
            }
        }

        // 2. Owner-only editing enforcement on PuntoRutaItem
        var puntoNonOwner = new PuntoRuta { Id = 1, Descripcion = "Original" };
        var itemNonOwner = new AdministracionSenderistas.ViewModels.PuntoRutaItem(puntoNonOwner, 1, canEditAsOwner: false);
        itemNonOwner.DescripcionEditable = "Intento no autorizado";
        if (puntoNonOwner.Descripcion == "Original" && !itemNonOwner.HasPendingDescriptionChange)
        {
            Console.WriteLine("[PASS] Non-owner cannot modify PuntoRutaItem.DescripcionEditable!");
        }
        else
        {
            Console.WriteLine("[FAIL] Non-owner was able to modify DescripcionEditable!");
            Environment.ExitCode = 1;
        }

        var puntoOwner = new PuntoRuta { Id = 2, Descripcion = "Original" };
        var itemOwner = new AdministracionSenderistas.ViewModels.PuntoRutaItem(puntoOwner, 2, canEditAsOwner: true);
        itemOwner.DescripcionEditable = "Mirador principal actualizado";
        if (puntoOwner.Descripcion == "Mirador principal actualizado" && itemOwner.HasPendingDescriptionChange)
        {
            Console.WriteLine("[PASS] Owner modified PuntoRutaItem.DescripcionEditable and flagged pending cloud sync!");
        }
        else
        {
            Console.WriteLine("[FAIL] Owner edit failed!");
            Environment.ExitCode = 1;
        }
    }

    private sealed class FakePostgrestApiClient : IPostgrestApiClient
    {
        public string BaseUrl => "http://local-test";
        public Task<bool> PingAsync() => Task.FromResult(false);
        public Task<T?> GetAsync<T>(string endpointAndQuery, string token) => throw new InvalidOperationException("offline test");
        public Task<T?> PostAsync<T>(string endpoint, object data, string token, bool upsert = true) => Task.FromResult<T?>(default);
        public Task<bool> PatchAsync(string endpointAndQuery, object data, string token) => Task.FromResult(true);
        public Task<bool> DeleteAsync(string endpointAndQuery, string token) => Task.FromResult(true);
    }

    static async Task TestAgrupacionCascadeDeleteAsync()
    {
        Console.WriteLine("=== Testing InvitacionRuta Mapping & Agrupacion Cascade Delete ===");

        // 1. JSON deserialization of real PostgREST invitaciones_ruta payload
        string invJson = "{\"id_invitacion\":44,\"id_ruta\":\"COLOMXPZFZ\",\"fecha_hora_salida\":\"2026-10-27T12:11:00\",\"nombre_agrupacion\":\"Miguel Hidalgo\",\"punto_reunion\":\"Av Rey Coliman\"}";
        var opts = new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        opts.Converters.Add(new FlexibleStringConverter());
        var invParsed = System.Text.Json.JsonSerializer.Deserialize<InvitacionRuta>(invJson, opts);
        if (invParsed != null && invParsed.IdAgrupacion == "Miguel Hidalgo" && invParsed.PuntoEncuentro == "Av Rey Coliman" && invParsed.FechaSalida == "2026-10-27T12:11:00")
        {
            Console.WriteLine("[PASS] InvitacionRuta correctly deserializes nombre_agrupacion, punto_reunion, and fecha_hora_salida!");
        }
        else
        {
            Console.WriteLine("[FAIL] InvitacionRuta deserialization failed!");
            Environment.ExitCode = 1;
            return;
        }

        // 2. Full cascade delete in isolated SQLite DB
        string testDb = Path.Combine(AppContext.BaseDirectory, "test_agrupacion_cascade.db");
        if (File.Exists(testDb)) File.Delete(testDb);
        var cache = new SqliteCacheService(testDb);
        await cache.InitializeAsync();

        var agTarget = new Agrupacion { IdAgrupacion = "MH", Nombre = "Miguel Hidalgo" };
        var agOther = new Agrupacion { IdAgrupacion = "CL1", Nombre = "COLIBRI" };
        await cache.UpsertAgrupacionAsync(agTarget);
        await cache.UpsertAgrupacionAsync(agOther);

        await cache.UpsertInvitacionAsync(new InvitacionRuta { IdInvitacion = "101", Titulo = "Salida 1", IdRuta = "R1", IdAgrupacion = "MH" });
        await cache.UpsertInvitacionAsync(new InvitacionRuta { IdInvitacion = "102", Titulo = "Salida 2", IdRuta = "R1", IdAgrupacion = "Miguel Hidalgo" });
        await cache.UpsertInvitacionAsync(new InvitacionRuta { IdInvitacion = "201", Titulo = "Otra", IdRuta = "R2", IdAgrupacion = "CL1" });

        await cache.UpsertParticipanteAsync(new ParticipanteInvitacion { IdInvitacion = "101", EmailSenderista = "a@test.com" });
        await cache.UpsertParticipanteAsync(new ParticipanteInvitacion { IdInvitacion = "102", EmailSenderista = "g@test.com" });
        await cache.UpsertParticipanteAsync(new ParticipanteInvitacion { IdInvitacion = "201", EmailSenderista = "other@test.com" });

        await cache.UpsertSenderistaAsync(new Senderista { Email = "a@test.com", Nombre = "Admin", Rol = "A", IdAgrupacion = "MH" });
        await cache.UpsertSenderistaAsync(new Senderista { Email = "g@test.com", Nombre = "Guia", Rol = "G", IdAgrupacion = "MH" });
        await cache.UpsertSenderistaAsync(new Senderista { Email = "o@test.com", Nombre = "Owner", Rol = "O", IdAgrupacion = "MH" });
        await cache.UpsertSenderistaAsync(new Senderista { Email = "other@test.com", Nombre = "Colibri", Rol = "A", IdAgrupacion = "CL1" });

        await cache.UpsertRutaAsync(new Ruta { Id = "R1", Nombre = "Ruta MH", Agrupacion = "MH", EmailCreador = "g@test.com" });
        await cache.UpsertRutaAsync(new Ruta { Id = "R2", Nombre = "Ruta CL1", Agrupacion = "CL1", EmailCreador = "other@test.com" });

        var fakeApi = new FakePostgrestApiClient();
        var auth = new AuthService(new JwtService(), cache, fakeApi);
        var repo = new DataRepository(fakeApi, cache, auth);

        var res = await repo.DeleteAgrupacionWithCascadeAsync(agTarget);

        var remAgs = await cache.GetAgrupacionesAsync();
        var remInvs = await cache.GetInvitacionesAsync();
        var remParts = await cache.GetParticipantesAsync();
        var remSenders = await cache.GetSenderistasAsync();
        var remRutas = await cache.GetRutasAsync();

        var sAdmin = remSenders.First(s => s.Email == "a@test.com");
        var sGuia = remSenders.First(s => s.Email == "g@test.com");
        var sOwner = remSenders.First(s => s.Email == "o@test.com");
        var sOther = remSenders.First(s => s.Email == "other@test.com");
        var r1 = remRutas.FirstOrDefault(r => r.Id == "R1");
        var r2 = remRutas.FirstOrDefault(r => r.Id == "R2");

        bool ok = res.Success &&
                  res.DeletedInvitaciones == 2 &&
                  res.DeletedParticipantes == 2 &&
                  res.UpdatedSenderistas == 3 &&
                  res.DemotedRoles == 2 &&
                  res.UpdatedRutas == 1 &&
                  remAgs.Count == 1 && remAgs[0].IdAgrupacion == "CL1" &&
                  remInvs.Count == 1 && remInvs[0].IdInvitacion == "201" &&
                  remParts.Count == 1 && remParts[0].IdInvitacion == "201" &&
                  sAdmin.IdAgrupacion == "@&" && sAdmin.Rol == "S" &&
                  sGuia.IdAgrupacion == "@&" && sGuia.Rol == "S" &&
                  sOwner.IdAgrupacion == "@&" && sOwner.Rol == "O" &&
                  sOther.IdAgrupacion == "CL1" && sOther.Rol == "A" &&
                  r1 != null && r1.Agrupacion == "@&" &&
                  r2 != null && r2.Agrupacion == "CL1";

        if (ok)
        {
            Console.WriteLine($"[PASS] Cascade delete verified: {res.Message}");
        }
        else
        {
            Console.WriteLine($"[FAIL] Cascade delete assertions failed! Message: {res.Message}");
            Environment.ExitCode = 1;
        }
    }

    static async Task TestFrasesDificultadAsync()
    {
        Console.WriteLine("=== Testing FrasesDificultad Schema Mapping & Live PostgREST Read ===");

        var sample = new FraseDificultad { Id = "p9", Dificultad = "Principiante", Frase = "Frase de prueba", Autor = "IgnoreMe", Activa = true };
        string json = System.Text.Json.JsonSerializer.Serialize(sample);
        if (json.Contains("\"categoria\":\"Principiante\"") &&
            !json.Contains("\"dificultad\"") &&
            !json.Contains("\"autor\"") &&
            !json.Contains("\"activa\""))
        {
            Console.WriteLine($"[PASS] FraseDificultad JSON strictly matches PostgreSQL schema: {json}");
        }
        else
        {
            Console.WriteLine($"[FAIL] Unexpected FraseDificultad JSON: {json}");
            Environment.ExitCode = 1;
        }

        try
        {
            var api = new PostgrestApiClient();
            var rows = await api.GetAsync<List<FraseDificultad>>("/frases_dificultad?order=id.asc", string.Empty);
            int total = rows?.Count ?? 0;
            int moderadaCount = rows?.Count(r => string.Equals(r.Dificultad, "Moderada", StringComparison.OrdinalIgnoreCase)) ?? 0;
            var cats = rows?.GroupBy(r => r.Dificultad).Select(g => $"{g.Key}={g.Count()}").ToList() ?? new();
            if (total > 0 && moderadaCount == 0)
            {
                Console.WriteLine($"[PASS] Live PostgREST loaded {total} frases with real categories: {string.Join(", ", cats)}");
            }
            else
            {
                Console.WriteLine($"[FAIL] Live PostgREST frases check failed: total={total}, moderada={moderadaCount}");
                Environment.ExitCode = 1;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[WARN] Live PostgREST skipped/failed: {ex.Message}");
        }
    }

    static async Task TestRequisitosSenderismoAsync()
    {
        Console.WriteLine("=== Testing RequisitosSenderismo Schema, SQLite Migration & Live PostgREST Read ===");

        // 1. JSON schema check
        var sample = new RequisitoSenderismo
        {
            Id = "1",
            NivelCodigo = "PRINCIPIANTE",
            NivelNombre = "Principiante / Iniciación",
            DescripcionTerreno = "Senderos bien marcados",
            EquipoRequerido = "CALZADO Y VESTIMENTA:\n- Tenis deportivos\n\nHIDRATACIÓN:\n- 2 litros de agua"
        };
        string json = System.Text.Json.JsonSerializer.Serialize(sample);
        if (json.Contains("\"nivel_codigo\":\"PRINCIPIANTE\"") &&
            json.Contains("\"nivel_nombre\":") &&
            json.Contains("\"descripcion_terreno\":") &&
            json.Contains("\"equipo_requerido\":") &&
            !json.Contains("\"categoria\"") &&
            !json.Contains("\"es_obligatorio\"") &&
            !json.Contains("\"activo\""))
        {
            Console.WriteLine($"[PASS] RequisitoSenderismo JSON strictly matches PostgreSQL schema.");
            Console.WriteLine($"       Badge={sample.NivelBadge} | Secciones={sample.EquipoSeccionesResumen} | Conteo={sample.EquipoConteoResumen}");
        }
        else
        {
            Console.WriteLine($"[FAIL] Unexpected RequisitoSenderismo JSON: {json}");
            Environment.ExitCode = 1;
        }

        // 2. Legacy SQLite schema migration test
        string tempDb = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"test_req_mig_{Guid.NewGuid():N}.db");
        try
        {
            using (var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={tempDb}"))
            {
                await conn.OpenAsync();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    CREATE TABLE cache_requisitos_senderismo (
                        id TEXT PRIMARY KEY,
                        categoria TEXT NOT NULL,
                        requisito TEXT NOT NULL,
                        descripcion TEXT,
                        es_obligatorio INTEGER NOT NULL DEFAULT 1,
                        activo INTEGER NOT NULL DEFAULT 1,
                        updated_at TEXT,
                        fupdate TEXT
                    );
                    INSERT INTO cache_requisitos_senderismo (id, categoria, requisito) VALUES ('1', 'Equipo Básico', '');
                ";
                await cmd.ExecuteNonQueryAsync();
            }

            var cache = new SqliteCacheService(tempDb);
            await cache.InitializeAsync();
            await cache.ReplaceRequisitosSenderismoAsync(new[] { sample });
            var cached = await cache.GetRequisitosSenderismoAsync();
            if (cached.Count == 1 && cached[0].NivelCodigo == "PRINCIPIANTE" && cached[0].EquipoRequerido.Contains("HIDRATACIÓN"))
            {
                Console.WriteLine($"[PASS] Legacy SQLite cache_requisitos_senderismo migrated and round-tripped cleanly.");
            }
            else
            {
                Console.WriteLine($"[FAIL] SQLite migration/round-trip failed (count={cached.Count}).");
                Environment.ExitCode = 1;
            }
        }
        finally
        {
            try { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); } catch { }
            try { if (System.IO.File.Exists(tempDb)) System.IO.File.Delete(tempDb); } catch { }
        }

        // 3. WhatsApp Markdown helper & button captions check
        var reqAvanzado = new RequisitoSenderismo { Id = "3", NivelCodigo = "AVANZADO", NivelNombre = "Avanzado / Con Mucha Experiencia" };
        var reqExperto = new RequisitoSenderismo { Id = "4", NivelCodigo = "EXPERTO", NivelNombre = "Experto" };
        var (wrapped, wStart, wLen) = WhatsAppMarkdownHelper.WrapSelection("Llevar agua", 7, 11, "*", "texto");
        var (toggled, _, _) = WhatsAppMarkdownHelper.WrapSelection(wrapped, wStart, wStart + wLen, "*", "texto");
        var cleaned = WhatsAppMarkdownHelper.HtmlToWhatsAppMarkdown("<p><b>CALZADO:</b><br/><ul><li>Botas</li></ul></p>");
        var segs = WhatsAppMarkdownHelper.ParseSegments("*Negrita* _cursiva_ ~tachado~ NIVEL_DIOS");
        bool waOk = reqAvanzado.NivelButtonCaption == "🔴 Experto / Nivel Dios" &&
                    reqExperto.NivelButtonCaption == "🔴 Experto / Nivel Dios" &&
                    wrapped == "Llevar *agua*" &&
                    toggled == "Llevar agua" &&
                    cleaned.Contains("*CALZADO:*") && cleaned.Contains("- Botas") &&
                    segs.Any(s => s.Text == "Negrita" && s.IsBold) &&
                    segs.Any(s => s.Text == "cursiva" && s.IsItalic) &&
                    segs.Any(s => s.Text == "tachado" && s.IsStrikethrough) &&
                    segs.Any(s => s.Text.Contains("NIVEL_DIOS") && !s.IsItalic);
        if (waOk)
        {
            Console.WriteLine($"[PASS] WhatsAppMarkdownHelper + button captions verified ('{reqAvanzado.NivelButtonCaption}').");
        }
        else
        {
            Console.WriteLine($"[FAIL] WhatsAppMarkdownHelper / caption check failed! caption='{reqAvanzado.NivelButtonCaption}', wrapped='{wrapped}', cleaned='{cleaned}'");
            Environment.ExitCode = 1;
        }

        // 4. Live read-only PostgREST fetch
        try
        {
            var api = new PostgrestApiClient();
            var rows = await api.GetAsync<System.Collections.Generic.List<RequisitoSenderismo>>("/requisitos_senderismo?order=id.asc", string.Empty);
            if (rows != null && rows.Count >= 3 && rows.All(r =>
                !string.IsNullOrWhiteSpace(r.NivelCodigo) &&
                !string.IsNullOrWhiteSpace(r.NivelNombre) &&
                !string.IsNullOrWhiteSpace(r.DescripcionTerreno) &&
                !string.IsNullOrWhiteSpace(r.EquipoRequerido)))
            {
                Console.WriteLine($"[PASS] Live PostgREST loaded {rows.Count} niveles:");
                foreach (var r in rows)
                {
                    Console.WriteLine($"       [{r.Id}] {r.NivelBadge} ({r.NivelNombre}) -> {r.EquipoConteoResumen} | {r.EquipoSeccionesResumen}");
                }
            }
            else
            {
                Console.WriteLine($"[FAIL] Live PostgREST requisitos_senderismo returned incomplete data (count={rows?.Count ?? 0}).");
                Environment.ExitCode = 1;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[WARN] Live PostgREST skipped/failed: {ex.Message}");
        }
    }

    static async Task TestLocalLoginAliasAsync()
    {
        Console.WriteLine("=== Testing Local Login Alias & Remember Last Identifier ===");

        string tempDb = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"test_alias_{Guid.NewGuid():N}.db");
        try
        {
            var cache = new SqliteCacheService(tempDb);
            await cache.InitializeAsync();

            // Seed two Role 'O' senderistas in local cache + offline API stub
            await cache.UpsertSenderistaAsync(new Senderista
            {
                Email = "owner1@test.com",
                Nombre = "Gaspar Admin",
                Telefono = "9611234567",
                Rol = "O",
                Bloqueado = false
            });
            await cache.UpsertSenderistaAsync(new Senderista
            {
                Email = "owner2@test.com",
                Nombre = "Otro Admin",
                Telefono = "9617654321",
                Rol = "O",
                Bloqueado = false
            });

            var offlineApi = new OfflineApiClientStub();
            var auth = new AuthService(new JwtService(), cache, offlineApi);

            // 1. Login con email normal
            var loginEmail = await auth.LoginAsync("owner1@test.com", "4567");
            bool step1 = loginEmail.Success && loginEmail.Session?.Username == "Gaspar Admin" && !loginEmail.Message.Contains("Superadmin");

            // 2. Validaciones negativas de alias
            var badShort = await auth.SaveCurrentUserAliasAsync("ab");
            var badAt = await auth.SaveCurrentUserAliasAsync("gas@par");
            var badSpace = await auth.SaveCurrentUserAliasAsync("gas par");
            var badMaster = await auth.SaveCurrentUserAliasAsync("JGRBalam");
            bool step2 = !badShort.Success && !badAt.Success && !badSpace.Success && !badMaster.Success;

            // 3. Guardar alias válido (sin prellenar login)
            var saveOk = await auth.SaveCurrentUserAliasAsync("gaspar");
            var currentAlias = await auth.GetCurrentUserAliasAsync();
            var loginVm = new AdministracionSenderistas.ViewModels.LoginViewModel(auth, () => { });
            bool step3 = saveOk.Success && currentAlias == "gaspar" && string.IsNullOrEmpty(loginVm.Identifier);

            // 4. Logout y volver a entrar usando alias en mayúsculas (case-insensitive)
            auth.Logout();
            var loginAlias = await auth.LoginAsync("GASPAR", "4567");
            var loginAliasBadPass = await auth.LoginAsync("gaspar", "0000");
            bool step4 = loginAlias.Success && loginAlias.Session?.Email == "owner1@test.com" && !loginAliasBadPass.Success;

            // 5. Verificar que otro usuario no pueda robar el mismo alias en el mismo equipo
            await auth.LoginAsync("owner2@test.com", "4321");
            var collision = await auth.SaveCurrentUserAliasAsync("GASPAR");
            bool step5 = !collision.Success;

            // 6. Quitar alias del usuario 1 y verificar que ya no resuelve
            await auth.LoginAsync("owner1@test.com", "4567");
            await auth.DeleteCurrentUserAliasAsync();
            var aliasAfterDel = await auth.GetCurrentUserAliasAsync();
            auth.Logout();
            var loginAfterDel = await auth.LoginAsync("gaspar", "4567");
            bool step6 = aliasAfterDel == null && !loginAfterDel.Success;

            if (step1 && step2 && step3 && step4 && step5 && step6)
            {
                Console.WriteLine("[PASS] All 6 local alias privacy & login checks passed!");
            }
            else
            {
                Console.WriteLine($"[FAIL] Checks: step1={step1}, step2={step2}, step3={step3}, step4={step4}, step5={step5}, step6={step6}");
                Environment.ExitCode = 1;
            }
        }
        finally
        {
            try { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); } catch { }
            try { if (System.IO.File.Exists(tempDb)) System.IO.File.Delete(tempDb); } catch { }
        }
    }

    private sealed class OfflineApiClientStub : IPostgrestApiClient
    {
        public string BaseUrl => "http://offline.local";
        public Task<T?> GetAsync<T>(string endpoint, string token) => throw new System.Net.Http.HttpRequestException("Offline test stub");
        public Task<T?> PostAsync<T>(string endpoint, object payload, string token, bool upsert = false) => throw new System.Net.Http.HttpRequestException("Offline test stub");
        public Task<bool> PatchAsync(string endpoint, object payload, string token) => throw new System.Net.Http.HttpRequestException("Offline test stub");
        public Task<bool> DeleteAsync(string endpoint, string token) => throw new System.Net.Http.HttpRequestException("Offline test stub");
        public Task<bool> PingAsync() => Task.FromResult(false);
    }

    static async Task TestSenderistasFilterAndGroupingAsync()
    {
        Console.WriteLine("=== Testing Senderistas Unicode/Intl Encoding, Faceted Filters & SQLite GROUP BY ===");

        // 1. Mojibake repair & RolDescripcion UTF-8 check
        var sOwner = new Senderista { Rol = "O", Nombre = "JosÃ© PeÃ±a" };
        var sGuia = new Senderista { Rol = "G", Nombre = "María de Lourdes Pérez Díaz" };
        var sIntl = new Senderista { Rol = "S", Nombre = "François Müller São" };
        bool utf8Ok = sOwner.RolDescripcion == "Dueño / Superadmin" &&
                      sGuia.RolDescripcion == "Guía" &&
                      sOwner.Nombre == "José Peña" &&
                      sGuia.Nombre == "María de Lourdes Pérez Díaz" &&
                      sIntl.Nombre == "François Müller São";

        // 2. International diacritic-insensitive search
        bool intlSearchOk =
            TextNormalizationHelper.ContainsIgnoreDiacritics("Teresa López Saucedo", TextNormalizationHelper.NormalizeForSearch("lopez")) &&
            TextNormalizationHelper.ContainsIgnoreDiacritics("norma Leticia Cedeño Ramírez", TextNormalizationHelper.NormalizeForSearch("cedeno")) &&
            TextNormalizationHelper.ContainsIgnoreDiacritics("François Müller São", TextNormalizationHelper.NormalizeForSearch("francois")) &&
            TextNormalizationHelper.ContainsIgnoreDiacritics("François Müller São", TextNormalizationHelper.NormalizeForSearch("muller")) &&
            TextNormalizationHelper.ContainsIgnoreDiacritics("François Müller São", TextNormalizationHelper.NormalizeForSearch("sao"));

        // 3. High-volume SQLite GROUP BY + drilldown + international sort (2,000 rows)
        string tempDb = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"test_send_grp_{Guid.NewGuid():N}.db");
        try
        {
            var cache = new SqliteCacheService(tempDb);
            await cache.InitializeAsync();

            var batch = new System.Collections.Generic.List<Senderista>(2005)
            {
                new() { Email = "a@t.com", Nombre = "alejandro", Sexo = "M", NivelSenderista = "principiante", Rol = "G", IdAgrupacion = "MH" },
                new() { Email = "b@t.com", Nombre = "Ana Laura", Sexo = "F", NivelSenderista = "principiante", Rol = "S", IdAgrupacion = "MH" },
                new() { Email = "c@t.com", Nombre = "norma Leticia Cedeño Ramírez", Sexo = "F", NivelSenderista = "principiante", Rol = "S", IdAgrupacion = "MH" },
                new() { Email = "d@t.com", Nombre = "Teresa López Saucedo", Sexo = "F", NivelSenderista = "experto", Rol = "S", IdAgrupacion = "@&" }
            };

            string[] niveles = { "principiante", "intermedio", "experto" };
            string[] sexos = { "M", "F" };
            string[] agrups = { "MH", "CL1", "@&" };
            string[] roles = { "S", "G", "A" };
            for (int i = 0; i < 2000; i++)
            {
                batch.Add(new Senderista
                {
                    Email = $"user{i}@test.com",
                    Nombre = $"Senderista {i:0000} López",
                    Sexo = sexos[i % 2],
                    NivelSenderista = niveles[i % 3],
                    Rol = roles[i % 3],
                    IdAgrupacion = agrups[i % 3]
                });
            }
            await cache.ReplaceSenderistasAsync(batch);

            var sw = System.Diagnostics.Stopwatch.StartNew();
            var grpRes = await cache.QuerySenderistasAsync(new SenderistaQueryCriteria
            {
                GroupMode = SenderistaGroupMode.NivelYSexo
            });
            sw.Stop();
            long groupMs = sw.ElapsedMilliseconds;

            // Drilldown into principiante + F
            sw.Restart();
            var drillRes = await cache.QuerySenderistasAsync(new SenderistaQueryCriteria
            {
                GroupMode = SenderistaGroupMode.NivelYSexo,
                SelectedGroupPrimaryKey = "principiante",
                SelectedGroupSecondaryKey = "F"
            });
            sw.Stop();
            long drillMs = sw.ElapsedMilliseconds;

            // Search without accents ("cedeno") + check alphabetical order
            var searchRes = await cache.QuerySenderistasAsync(new SenderistaQueryCriteria
            {
                SearchText = "cedeno",
                GroupMode = SenderistaGroupMode.NivelYSexo
            });

            var orderCheck = await cache.QuerySenderistasAsync(new SenderistaQueryCriteria
            {
                AgrupacionFilter = "MH",
                SearchText = "a"
            });
            int idxAle = orderCheck.Items.FindIndex(x => x.Nombre == "alejandro");
            int idxAna = orderCheck.Items.FindIndex(x => x.Nombre == "Ana Laura");
            int idxNorma = orderCheck.Items.FindIndex(x => x.Nombre.StartsWith("norma"));

            bool sqlOk = grpRes.TotalMatchingFacets == 2004 &&
                         grpRes.Groups.Count == 7 && // Todos + 3 niveles * 2 sexos
                         drillRes.Items.Count > 0 &&
                         drillRes.Items.All(x => string.Equals(x.NivelSenderista, "principiante", StringComparison.OrdinalIgnoreCase) && x.Sexo == "F") &&
                         searchRes.Items.Count == 1 &&
                         searchRes.Items[0].Email == "c@t.com" &&
                         idxAle >= 0 && idxAna > idxAle && idxNorma > idxAna;

            if (utf8Ok && intlSearchOk && sqlOk)
            {
                Console.WriteLine($"[PASS] UTF-8/Intl + 2,004-row SQLite GROUP BY ({groupMs}ms) + drilldown ({drillMs}ms, {drillRes.Items.Count} rows) passed!");
            }
            else
            {
                Console.WriteLine($"[FAIL] utf8Ok={utf8Ok}, intlSearchOk={intlSearchOk}, sqlOk={sqlOk} (total={grpRes.TotalMatchingFacets}, groups={grpRes.Groups.Count}, idxAle={idxAle}, idxAna={idxAna}, idxNorma={idxNorma})");
                Environment.ExitCode = 1;
            }
        }
        finally
        {
            try { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); } catch { }
            try { if (System.IO.File.Exists(tempDb)) System.IO.File.Delete(tempDb); } catch { }
        }
    }

    static async Task TestRutasFilterAndGroupingAsync()
    {
        Console.WriteLine("=== Testing Rutas Official Difficulty, Date Obsolescence, Lazy Blob & SQLite GROUP BY ===");

        // 1. Official difficulty formula check
        var rP = new Ruta { Id = "R1", Nombre = "Río San Palmar", DistanciaGps = 4200, DesnivelPositivo = 100 };
        var rI = new Ruta { Id = "R2", Nombre = "La Campana", DistanciaGps = 8000, DesnivelPositivo = 300 };
        var rE = new Ruta { Id = "R3", Nombre = "Colomitos", DistanciaGps = 12000, DesnivelPositivo = 1050 };
        var rD = new Ruta { Id = "R4", Nombre = "Volcán Extremo", DistanciaGps = 28000, DesnivelPositivo = 1500 };
        bool difOk = rP.Dificultad == "Principiante" &&
                     rI.Dificultad == "Intermedio" &&
                     rE.Dificultad == "Experto" &&
                     rD.Dificultad == "Nivel Dios" &&
                     Ruta.DificultadCriterioTooltip.Contains("1,200 m");

        // 2. High-volume SQLite test (1,004 routes) + lazy datos_encriptados + date presets + GROUP BY
        string tempDb = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"test_rutas_grp_{Guid.NewGuid():N}.db");
        try
        {
            var cache = new SqliteCacheService(tempDb);
            await cache.InitializeAsync();

            var now = DateTime.Now;
            var batch = new System.Collections.Generic.List<Ruta>(1004)
            {
                new() { Id = "RIO01", Nombre = "Río San Palmar", DistanciaGps = 4200, DesnivelPositivo = 90, DuracionSegundos = 5400, Agrupacion = "MH", Publico = true, FechaHoraInicio = now.AddDays(-10).ToString("yyyy-MM-ddTHH:mm:ss"), DatosEncriptados = "SECRET_BLOB_RIO01" },
                new() { Id = "OLD01", Nombre = "Sendero Viejo", DistanciaGps = 15000, DesnivelPositivo = 800, DuracionSegundos = 14400, Agrupacion = "MH", Publico = true, FechaHoraInicio = now.AddMonths(-14).ToString("yyyy-MM-ddTHH:mm:ss"), DatosEncriptados = "SECRET_BLOB_OLD01" },
                new() { Id = "MID01", Nombre = "Barranca Media", DistanciaGps = 9500, DesnivelPositivo = 350, DuracionSegundos = 10800, Agrupacion = "@&", Publico = false, FechaHoraInicio = now.AddMonths(-8).ToString("yyyy-MM-ddTHH:mm:ss"), DatosEncriptados = "SECRET_BLOB_MID01" },
                new() { Id = "DIOS1", Nombre = "Cumbre Alta", DistanciaGps = 30000, DesnivelPositivo = 1600, DuracionSegundos = 32000, Agrupacion = "CL1", Publico = true, FechaHoraInicio = now.AddDays(-5).ToString("yyyy-MM-ddTHH:mm:ss"), DatosEncriptados = "SECRET_BLOB_DIOS1" }
            };

            for (int i = 0; i < 1000; i++)
            {
                double dist = (i % 4) switch { 0 => 3500, 1 => 9000, 2 => 18000, _ => 30000 };
                double elev = (i % 4) switch { 0 => 80, 1 => 300, 2 => 900, _ => 1400 };
                batch.Add(new Ruta
                {
                    Id = $"SYN{i:0000}",
                    Nombre = $"Ruta Sintética {i:0000}",
                    DistanciaGps = dist,
                    DesnivelPositivo = elev,
                    DuracionSegundos = 7200,
                    Agrupacion = (i % 2 == 0) ? "MH" : "@&",
                    Publico = (i % 3 != 0),
                    FechaHoraInicio = now.AddDays(-(i % 450)).ToString("yyyy-MM-ddTHH:mm:ss"),
                    DatosEncriptados = "BLOB_" + i
                });
            }
            await cache.ReplaceRutasAsync(batch);

            // Query ligero (NO debe cargar datos_encriptados) + GROUP BY Dificultad
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var grpRes = await cache.QueryRutasAsync(new RutaQueryCriteria
            {
                GroupMode = RutaGroupMode.Dificultad
            });
            sw.Stop();
            long grpMs = sw.ElapsedMilliseconds;

            bool lazyOk = grpRes.Items.Count == 1004 &&
                          grpRes.Items.All(r => r.DatosEncriptados == null) &&
                          grpRes.Groups.Count == 5; // Todos + 4 dificultades

            // Carga perezosa bajo demanda + preservación de blob al hacer Upsert sin blob
            string? loadedBlob = await cache.GetRutaDatosEncriptadosAsync("RIO01");
            var rioLight = grpRes.Items.First(r => r.Id == "RIO01");
            rioLight.Nombre = "Río San Palmar Editado";
            await cache.UpsertRutaAsync(rioLight); // DatosEncriptados es null
            string? preservedBlob = await cache.GetRutaDatosEncriptadosAsync("RIO01");
            bool blobPreservedOk = loadedBlob == "SECRET_BLOB_RIO01" && preservedBlob == "SECRET_BLOB_RIO01";

            // Filtro por antigüedad > 1 año (obsoleta)
            var oldRes = await cache.QueryRutasAsync(new RutaQueryCriteria
            {
                DatePreset = RutaDatePreset.MasDe1Anio,
                GroupMode = RutaGroupMode.Antiguedad
            });
            bool oldOk = oldRes.Items.Any(r => r.Id == "OLD01") &&
                         oldRes.Items.All(r => r.Id != "RIO01" && r.Id != "DIOS1");

            // Búsqueda internacional sin acentos ("rio") y por dificultad ("experto")
            var searchRio = await cache.QueryRutasAsync(new RutaQueryCriteria { SearchText = "rio" });
            var searchExp = await cache.QueryRutasAsync(new RutaQueryCriteria { SearchText = "experto", DatePreset = RutaDatePreset.MasDe1Anio });
            bool searchOk = searchRio.Items.Any(r => r.Id == "RIO01") &&
                            searchExp.Items.Any(r => r.Id == "OLD01");

            if (difOk && lazyOk && blobPreservedOk && oldOk && searchOk)
            {
                Console.WriteLine($"[PASS] Rutas 4-tier difficulty + 1,004-row lightweight SQLite GROUP BY ({grpMs}ms) + lazy blob + obsolescence filter passed!");
            }
            else
            {
                Console.WriteLine($"[FAIL] difOk={difOk}, lazyOk={lazyOk}, blobPreservedOk={blobPreservedOk}, oldOk={oldOk}, searchOk={searchOk}");
                Environment.ExitCode = 1;
            }
        }
        finally
        {
            try { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); } catch { }
            try { if (System.IO.File.Exists(tempDb)) System.IO.File.Delete(tempDb); } catch { }
        }
    }

    static async Task TestEntityAnalyticsAsync()
    {
        Console.WriteLine("=== Testing Entity AnalyticsService (Senderistas, Rutas, Agrupaciones) ===");

        string tempDb = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"test_analytics_{Guid.NewGuid():N}.db");
        try
        {
            var cache = new SqliteCacheService(tempDb);
            await cache.InitializeAsync();

            var now = DateTime.Now;
            await cache.ReplaceAgrupacionesAsync(new[]
            {
                new Agrupacion { IdAgrupacion = "MH", Nombre = "Montañistas Héroes" },
                new Agrupacion { IdAgrupacion = "INACT", Nombre = "Club Inactivo" }
            });

            await cache.ReplaceSenderistasAsync(new[]
            {
                new Senderista { Email = "a@t.com", Nombre = "Ana López", Sexo = "F", FechaNacimiento = "1990-05-10", NivelSenderista = "principiante", Rol = "?", IdAgrupacion = "MH", TieneEnfermedadCronica = "S", MinimoLongitud = 4 },
                new Senderista { Email = "b@t.com", Nombre = "Beto Ruiz", Sexo = "M", FechaNacimiento = "1980-02-15", NivelSenderista = "experto", Rol = "G", IdAgrupacion = "MH", AQuienesAvisar = "Mamá", AQuienAvisarTelefono1 = "3121112222", MinimoLongitud = 10 },
                new Senderista { Email = "c@t.com", Nombre = "Carlos Solís", Sexo = "M", FechaNacimiento = "1972-11-20", NivelSenderista = "intermedio", Rol = "S", IdAgrupacion = "@&", Bloqueado = true, MinimoLongitud = 5 }
            });

            await cache.ReplaceRutasAsync(new[]
            {
                new Ruta { Id = "R1", Nombre = "Río Azul", DistanciaGps = 4500, DesnivelPositivo = 100, DuracionSegundos = 5400, Conectividad = 85, Agrupacion = "MH", EmailCreador = "b@t.com", Publico = true, FechaHoraInicio = now.AddDays(-15).ToString("yyyy-MM-ddTHH:mm:ss"), DatosEncriptados = "HUGE_BLOB_NOT_READ" },
                new Ruta { Id = "R2", Nombre = "Cumbre Vieja", DistanciaGps = 28000, DesnivelPositivo = 1400, DuracionSegundos = 28000, Conectividad = 0, Agrupacion = "@&", EmailCreador = "b@t.com", Publico = false, FechaHoraInicio = now.AddMonths(-15).ToString("yyyy-MM-ddTHH:mm:ss"), DatosEncriptados = "HUGE_BLOB_2" }
            });

            await cache.ReplaceInvitacionesAsync(new[]
            {
                new InvitacionRuta { IdInvitacion = "100", Titulo = "Salida Río Azul", IdRuta = "R1", IdAgrupacion = "MH", FechaSalida = now.AddDays(-5).ToString("yyyy-MM-ddTHH:mm:ss") }
            });

            await cache.ReplaceParticipantesAsync(new[]
            {
                new ParticipanteInvitacion { IdInvitacion = "100", EmailSenderista = "a@t.com" },
                new ParticipanteInvitacion { IdInvitacion = "100", EmailSenderista = "b@t.com" }
            });

            var analytics = new AnalyticsService(cache);

            var sGlobal = await analytics.ComputeSenderistasAnalyticsAsync(null);
            var sFiltered = await analytics.ComputeSenderistasAnalyticsAsync(new SenderistaQueryCriteria { AgrupacionFilter = "MH" });
            var rGlobal = await analytics.ComputeRutasAnalyticsAsync(null);
            var rFiltered = await analytics.ComputeRutasAnalyticsAsync(new RutaQueryCriteria { DatePreset = RutaDatePreset.MasDe1Anio });
            var agStats = await analytics.ComputeAgrupacionesAnalyticsAsync();

            bool okS = sGlobal.TotalCount == 3 &&
                       sGlobal.Kpis.Count == 5 &&
                       sGlobal.Alerts.Any(a => a.Message.Contains("rol no estándar")) &&
                       sGlobal.TopActivos.Count == 2 &&
                       sFiltered.TotalCount == 2 && sFiltered.ScopeLabel == "Solo filtros actuales";

            bool okR = rGlobal.TotalCount == 2 &&
                       rGlobal.Kpis.Count == 5 &&
                       rGlobal.ByDificultad.Count == 2 &&
                       rGlobal.TopConvocadas.Count == 1 &&
                       rGlobal.Alerts.Any(a => a.Message.Contains("más de 1 año")) &&
                       rGlobal.Alerts.Any(a => a.Message.Contains("0% de conectividad")) &&
                       rFiltered.TotalCount == 1;

            bool okA = agStats.TotalCount == 2 &&
                       agStats.Kpis.Count == 4 &&
                       agStats.PerformanceRows.Count == 2 &&
                       agStats.PerformanceRows[0].IdAgrupacion == "MH" &&
                       agStats.PerformanceRows[0].Salidas == 1 &&
                       agStats.PerformanceRows[0].AsistentesTotal == 2 &&
                       agStats.PerformanceRows[0].EstadoBadge.Contains("Activa") &&
                       agStats.PerformanceRows[1].EstadoBadge.Contains("Sin salidas");

            if (okS && okR && okA)
            {
                Console.WriteLine($"[PASS] Analytics verified: Senderistas({sGlobal.ComputedMs}ms), Rutas({rGlobal.ComputedMs}ms), Agrupaciones({agStats.ComputedMs}ms).");
            }
            else
            {
                Console.WriteLine($"[FAIL] okS={okS}, okR={okR}, okA={okA}");
                Environment.ExitCode = 1;
            }
        }
        finally
        {
            try { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); } catch { }
            try { if (System.IO.File.Exists(tempDb)) System.IO.File.Delete(tempDb); } catch { }
        }
    }
}
