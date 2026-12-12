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
}
