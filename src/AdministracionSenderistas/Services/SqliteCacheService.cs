using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AdministracionSenderistas.Models;
using Microsoft.Data.Sqlite;

namespace AdministracionSenderistas.Services;

public class SqliteCacheService : ISqliteCacheService
{
    private readonly string _connectionString;
    public string DatabasePath { get; }

    public SqliteCacheService(string? customDbPath = null)
    {
        if (!string.IsNullOrWhiteSpace(customDbPath))
        {
            DatabasePath = customDbPath;
        }
        else
        {
            string baseFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data");
            try
            {
                if (!Directory.Exists(baseFolder))
                    Directory.CreateDirectory(baseFolder);
            }
            catch
            {
                baseFolder = AppDomain.CurrentDomain.BaseDirectory;
            }

            DatabasePath = Path.Combine(baseFolder, "senderistas_cache.db");
        }

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        }.ToString();
    }

    private SqliteConnection CreateConnection() => new(_connectionString);

    public async Task InitializeAsync()
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();

        string sql = @"
            PRAGMA journal_mode = WAL;

            CREATE TABLE IF NOT EXISTS cache_senderistas (
                email TEXT PRIMARY KEY,
                nombre TEXT NOT NULL,
                telefono TEXT,
                rol TEXT NOT NULL,
                id_agrupacion TEXT,
                sexo TEXT,
                fecha_nacimiento TEXT,
                a_quienes_avisar TEXT,
                a_quien_avisar_telefono1 TEXT,
                tiene_enfermedad_cronica TEXT,
                bloqueado INTEGER NOT NULL DEFAULT 0,
                nivel_senderista TEXT,
                minimo_longitud REAL DEFAULT 0,
                updated_at TEXT,
                fupdate TEXT
            );

            CREATE TABLE IF NOT EXISTS cache_rutas (
                id TEXT PRIMARY KEY,
                nombre TEXT NOT NULL,
                fecha TEXT,
                distancia_gps REAL,
                distancia_beacons REAL,
                latitud_orig REAL,
                longitud_orig REAL,
                email_creador TEXT,
                telefono_creador TEXT,
                publico INTEGER NOT NULL DEFAULT 1,
                agrupacion TEXT,
                dificultad TEXT,
                duracion_estimada TEXT,
                duracion_segundos INTEGER,
                desnivel_positivo REAL,
                desnivel_negativo REAL,
                contador_subidas INTEGER,
                contador_bajadas INTEGER,
                conectividad REAL,
                codigo TEXT,
                fecha_hora_inicio TEXT,
                fecha_hora_fin TEXT,
                fecha_registro_nube TEXT,
                datos_encriptados TEXT,
                descripcion TEXT,
                updated_at TEXT,
                fupdate TEXT
            );

            CREATE TABLE IF NOT EXISTS cache_agrupaciones (
                id_agrupacion TEXT PRIMARY KEY,
                nombre TEXT NOT NULL,
                responsable TEXT,
                telefono TEXT,
                email TEXT,
                fecha_creacion TEXT,
                descripcion TEXT,
                ciudad TEXT,
                contacto TEXT,
                clave TEXT,
                logo BLOB,
                updated_at TEXT,
                fupdate TEXT
            );

            CREATE TABLE IF NOT EXISTS cache_invitaciones (
                id_invitacion TEXT PRIMARY KEY,
                titulo TEXT NOT NULL,
                id_ruta TEXT,
                fecha_salida TEXT,
                punto_encuentro TEXT,
                id_agrupacion TEXT,
                email_organizador TEXT,
                cupo_maximo INTEGER,
                estado TEXT,
                telefono TEXT,
                updated_at TEXT,
                fupdate TEXT
            );

            CREATE TABLE IF NOT EXISTS cache_participantes (
                id_invitacion TEXT NOT NULL,
                email_senderista TEXT NOT NULL,
                estado TEXT,
                fecha_registro TEXT,
                telefono_senderista TEXT,
                updated_at TEXT,
                PRIMARY KEY (id_invitacion, email_senderista)
            );

            CREATE TABLE IF NOT EXISTS cache_frases_dificultad (
                id TEXT PRIMARY KEY,
                dificultad TEXT NOT NULL,
                frase TEXT NOT NULL,
                autor TEXT,
                activa INTEGER NOT NULL DEFAULT 1,
                updated_at TEXT,
                fupdate TEXT
            );

            CREATE TABLE IF NOT EXISTS cache_requisitos_senderismo (
                id TEXT PRIMARY KEY,
                nivel_codigo TEXT NOT NULL DEFAULT '',
                nivel_nombre TEXT NOT NULL DEFAULT '',
                descripcion_terreno TEXT,
                equipo_requerido TEXT,
                updated_at TEXT,
                fupdate TEXT
            );

            CREATE TABLE IF NOT EXISTS cache_reportes_falta (
                id_reporte INTEGER PRIMARY KEY,
                folio TEXT NOT NULL,
                reportante_nombre TEXT,
                reportante_email TEXT,
                reportante_telefono TEXT,
                es_propietario_terreno INTEGER NOT NULL DEFAULT 0,
                origen TEXT,
                fecha_descubrimiento TEXT,
                id_agrupacion_referencia TEXT,
                agrupacion_referencia TEXT,
                ruta_referencia TEXT,
                punto_referencia TEXT,
                tipo_falta TEXT,
                descripcion_falta TEXT,
                accion_solicitada TEXT,
                evidencia_imagen BLOB,
                estado TEXT NOT NULL DEFAULT 'R',
                prioridad TEXT NOT NULL DEFAULT 'NORMAL',
                id_ruta_investigada TEXT,
                id_agrupacion_investigada TEXT,
                email_infractor TEXT,
                punto_indice_investigado INTEGER,
                accion_aplicada TEXT,
                notas_investigacion TEXT,
                atendido_por TEXT,
                notificado_email INTEGER NOT NULL DEFAULT 0,
                fecha_notificacion TEXT,
                fecha_registro TEXT,
                fecha_atencion TEXT,
                fecha_solucion TEXT,
                updated_at TEXT,
                fupdate TEXT
            );

            CREATE TABLE IF NOT EXISTS cache_sync_meta (
                table_name TEXT PRIMARY KEY,
                last_sync_utc TEXT
            );

            CREATE TABLE IF NOT EXISTS local_user_aliases (
                alias TEXT PRIMARY KEY COLLATE NOCASE,
                email TEXT NOT NULL UNIQUE COLLATE NOCASE,
                updated_at TEXT
            );

            CREATE TABLE IF NOT EXISTS local_app_prefs (
                pref_key TEXT PRIMARY KEY,
                pref_value TEXT,
                updated_at TEXT
            );
        ";

        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync();

        // Migración segura para bases de datos existentes
        try
        {
            using var idxCmd = conn.CreateCommand();
            idxCmd.CommandText = @"
                CREATE INDEX IF NOT EXISTS idx_senderistas_nombre ON cache_senderistas (nombre COLLATE NOCASE);
                CREATE INDEX IF NOT EXISTS idx_senderistas_nivel ON cache_senderistas (nivel_senderista COLLATE NOCASE);
                CREATE INDEX IF NOT EXISTS idx_senderistas_sexo ON cache_senderistas (sexo COLLATE NOCASE);
                CREATE INDEX IF NOT EXISTS idx_senderistas_rol ON cache_senderistas (rol COLLATE NOCASE);
                CREATE INDEX IF NOT EXISTS idx_senderistas_agrupacion ON cache_senderistas (id_agrupacion COLLATE NOCASE);
                CREATE INDEX IF NOT EXISTS idx_senderistas_nivel_sexo ON cache_senderistas (nivel_senderista COLLATE NOCASE, sexo COLLATE NOCASE);
                CREATE INDEX IF NOT EXISTS idx_senderistas_agrup_nivel ON cache_senderistas (id_agrupacion COLLATE NOCASE, nivel_senderista COLLATE NOCASE);
            ";
            await idxCmd.ExecuteNonQueryAsync();
        }
        catch { }
        try
        {
            using var alterCmd = conn.CreateCommand();
            alterCmd.CommandText = "ALTER TABLE cache_senderistas ADD COLUMN minimo_longitud REAL DEFAULT 0;";
            await alterCmd.ExecuteNonQueryAsync();
        }
        catch { }

        try
        {
            using var alterCmd2 = conn.CreateCommand();
            alterCmd2.CommandText = "ALTER TABLE cache_agrupaciones ADD COLUMN clave TEXT;";
            await alterCmd2.ExecuteNonQueryAsync();
        }
        catch { }

        try
        {
            using var alterCmdLogo = conn.CreateCommand();
            alterCmdLogo.CommandText = "ALTER TABLE cache_agrupaciones ADD COLUMN logo BLOB;";
            await alterCmdLogo.ExecuteNonQueryAsync();
        }
        catch { }

        string[] agrupacionesMigrations = new[]
        {
            "ALTER TABLE cache_agrupaciones ADD COLUMN responsable TEXT;",
            "ALTER TABLE cache_agrupaciones ADD COLUMN telefono TEXT;",
            "ALTER TABLE cache_agrupaciones ADD COLUMN email TEXT;",
            "ALTER TABLE cache_agrupaciones ADD COLUMN fecha_creacion TEXT;"
        };
        foreach (var sqlCol in agrupacionesMigrations)
        {
            try
            {
                using var cmdCol = conn.CreateCommand();
                cmdCol.CommandText = sqlCol;
                await cmdCol.ExecuteNonQueryAsync();
            }
            catch { }
        }

        try
        {
            using var alterCmd3 = conn.CreateCommand();
            alterCmd3.CommandText = "ALTER TABLE cache_invitaciones ADD COLUMN telefono TEXT;";
            await alterCmd3.ExecuteNonQueryAsync();
        }
        catch { }

        try
        {
            using var alterCmd4 = conn.CreateCommand();
            alterCmd4.CommandText = "ALTER TABLE cache_participantes ADD COLUMN telefono_senderista TEXT;";
            await alterCmd4.ExecuteNonQueryAsync();
        }
        catch { }

                // Migracion para fupdate en todas las tablas
        string[] fupdateMigrations = new[]
        {
            "ALTER TABLE cache_senderistas ADD COLUMN fupdate TEXT;",
            "ALTER TABLE cache_rutas ADD COLUMN fupdate TEXT;",
            "ALTER TABLE cache_agrupaciones ADD COLUMN fupdate TEXT;",
            "ALTER TABLE cache_invitaciones ADD COLUMN fupdate TEXT;",
            "ALTER TABLE cache_participantes ADD COLUMN fupdate TEXT;",
            "ALTER TABLE cache_frases_dificultad ADD COLUMN fupdate TEXT;",
            "ALTER TABLE cache_requisitos_senderismo ADD COLUMN fupdate TEXT;"
        };
        foreach (var sqlCol in fupdateMigrations)
        {
            try
            {
                using var cmdCol = conn.CreateCommand();
                cmdCol.CommandText = sqlCol;
                await cmdCol.ExecuteNonQueryAsync();
            }
            catch { }
        }
        // Migraciones para cache_rutas
        string[] rutaColMigrations = new[]
        {
            "ALTER TABLE cache_rutas ADD COLUMN distancia_beacons REAL;",
            "ALTER TABLE cache_rutas ADD COLUMN latitud_orig REAL;",
            "ALTER TABLE cache_rutas ADD COLUMN longitud_orig REAL;",
            "ALTER TABLE cache_rutas ADD COLUMN duracion_segundos INTEGER;",
            "ALTER TABLE cache_rutas ADD COLUMN desnivel_positivo REAL;",
            "ALTER TABLE cache_rutas ADD COLUMN desnivel_negativo REAL;",
            "ALTER TABLE cache_rutas ADD COLUMN contador_subidas INTEGER;",
            "ALTER TABLE cache_rutas ADD COLUMN contador_bajadas INTEGER;",
            "ALTER TABLE cache_rutas ADD COLUMN conectividad REAL;",
            "ALTER TABLE cache_rutas ADD COLUMN codigo TEXT;",
            "ALTER TABLE cache_rutas ADD COLUMN fecha_hora_inicio TEXT;",
            "ALTER TABLE cache_rutas ADD COLUMN fecha_hora_fin TEXT;",
            "ALTER TABLE cache_rutas ADD COLUMN fecha_registro_nube TEXT;",
            "ALTER TABLE cache_rutas ADD COLUMN datos_encriptados TEXT;"
        };
        foreach (var sqlCol in rutaColMigrations)
        {
            try
            {
                using var cmdCol = conn.CreateCommand();
                cmdCol.CommandText = sqlCol;
                await cmdCol.ExecuteNonQueryAsync();
            }
            catch { }
        }

        // Índices de alto rendimiento para cache_rutas y cálculo inicial de dificultad oficial
        try
        {
            using var idxRutasCmd = conn.CreateCommand();
            idxRutasCmd.CommandText = @"
                CREATE INDEX IF NOT EXISTS idx_rutas_nombre ON cache_rutas (nombre COLLATE NOCASE);
                CREATE INDEX IF NOT EXISTS idx_rutas_dificultad ON cache_rutas (dificultad COLLATE NOCASE);
                CREATE INDEX IF NOT EXISTS idx_rutas_agrupacion ON cache_rutas (agrupacion COLLATE NOCASE);
                CREATE INDEX IF NOT EXISTS idx_rutas_publico ON cache_rutas (publico);
                CREATE INDEX IF NOT EXISTS idx_rutas_fecha_inicio ON cache_rutas (fecha_hora_inicio);
                CREATE INDEX IF NOT EXISTS idx_rutas_agrup_dif ON cache_rutas (agrupacion COLLATE NOCASE, dificultad COLLATE NOCASE);

                UPDATE cache_rutas
                SET dificultad = CASE
                    WHEN (CASE WHEN COALESCE(distancia_gps, 0) > 100.0 THEN COALESCE(distancia_gps, 0) / 1000.0 ELSE COALESCE(distancia_gps, 0) END) < 5.0
                         AND COALESCE(desnivel_positivo, 0) < 150.0 THEN 'Principiante'
                    WHEN (CASE WHEN COALESCE(distancia_gps, 0) > 100.0 THEN COALESCE(distancia_gps, 0) / 1000.0 ELSE COALESCE(distancia_gps, 0) END) < 12.0
                         AND COALESCE(desnivel_positivo, 0) < 500.0 THEN 'Intermedio'
                    WHEN (CASE WHEN COALESCE(distancia_gps, 0) > 100.0 THEN COALESCE(distancia_gps, 0) / 1000.0 ELSE COALESCE(distancia_gps, 0) END) < 25.0
                         AND COALESCE(desnivel_positivo, 0) < 1200.0 THEN 'Experto'
                    ELSE 'Nivel Dios'
                END
                WHERE dificultad IS NULL OR TRIM(dificultad) = '' OR LOWER(TRIM(dificultad)) = 'moderada';
            ";
            await idxRutasCmd.ExecuteNonQueryAsync();
        }
        catch { }

        // Migración automática de cache_requisitos_senderismo al esquema real de PostgreSQL
        // (nivel_codigo, nivel_nombre, descripcion_terreno, equipo_requerido)
        try
        {
            bool hasNivelCodigo = false;
            using (var pragmaCmd = conn.CreateCommand())
            {
                pragmaCmd.CommandText = "PRAGMA table_info(cache_requisitos_senderismo);";
                using var pragmaReader = await pragmaCmd.ExecuteReaderAsync();
                while (await pragmaReader.ReadAsync())
                {
                    if (!pragmaReader.IsDBNull(1) &&
                        string.Equals(pragmaReader.GetString(1), "nivel_codigo", StringComparison.OrdinalIgnoreCase))
                    {
                        hasNivelCodigo = true;
                        break;
                    }
                }
            }

            if (!hasNivelCodigo)
            {
                using var rebuildCmd = conn.CreateCommand();
                rebuildCmd.CommandText = @"
                    DROP TABLE IF EXISTS cache_requisitos_senderismo;
                    CREATE TABLE cache_requisitos_senderismo (
                        id TEXT PRIMARY KEY,
                        nivel_codigo TEXT NOT NULL DEFAULT '',
                        nivel_nombre TEXT NOT NULL DEFAULT '',
                        descripcion_terreno TEXT,
                        equipo_requerido TEXT,
                        updated_at TEXT,
                        fupdate TEXT
                    );
                    DELETE FROM cache_sync_meta WHERE table_name = 'requisitos_senderismo';
                ";
                await rebuildCmd.ExecuteNonQueryAsync();
            }
        }
        catch { }
    }

    public async Task SetLastSyncTimeAsync(string tableName)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO cache_sync_meta (table_name, last_sync_utc)
            VALUES (@table, @time)
            ON CONFLICT(table_name) DO UPDATE SET last_sync_utc = @time;
        ";
        cmd.Parameters.AddWithValue("@table", tableName);
        cmd.Parameters.AddWithValue("@time", DateTime.UtcNow.ToString("o"));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<DateTime?> GetLastSyncTimeAsync(string tableName)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT last_sync_utc FROM cache_sync_meta WHERE table_name = @table;";
        cmd.Parameters.AddWithValue("@table", tableName);

        var result = await cmd.ExecuteScalarAsync();
        if (result is string s && DateTime.TryParse(s, out var dt))
            return dt;

        return null;
    }

    // --- Senderistas ---
    public async Task<List<Senderista>> GetSenderistasAsync()
    {
        var list = new List<Senderista>();
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT email, nombre, telefono, rol, id_agrupacion, sexo,
                   fecha_nacimiento, a_quienes_avisar, a_quien_avisar_telefono1,
                   tiene_enfermedad_cronica, bloqueado, nivel_senderista, minimo_longitud, fupdate
            FROM cache_senderistas
            ORDER BY nombre COLLATE NOCASE ASC;
        ";

        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(ReadSenderista(reader));
        }
        list.Sort((a, b) => TextNormalizationHelper.InternationalComparer.Compare(a.Nombre ?? string.Empty, b.Nombre ?? string.Empty));
        return list;
    }

    private static Senderista ReadSenderista(SqliteDataReader reader) => new()
    {
        Email = reader.GetString(0),
        Nombre = reader.GetString(1),
        Telefono = reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
        Rol = reader.IsDBNull(3) ? "S" : reader.GetString(3),
        IdAgrupacion = reader.IsDBNull(4) ? null : reader.GetString(4),
        Sexo = reader.IsDBNull(5) ? null : reader.GetString(5),
        FechaNacimiento = reader.IsDBNull(6) ? null : reader.GetString(6),
        AQuienesAvisar = reader.IsDBNull(7) ? null : reader.GetString(7),
        AQuienAvisarTelefono1 = reader.IsDBNull(8) ? null : reader.GetString(8),
        TieneEnfermedadCronica = reader.IsDBNull(9) ? null : reader.GetString(9),
        Bloqueado = reader.GetInt32(10) != 0,
        NivelSenderista = reader.IsDBNull(11) ? null : reader.GetString(11),
        MinimoLongitud = reader.IsDBNull(12) ? 0 : reader.GetDouble(12),
        Fupdate = reader.IsDBNull(13) ? null : reader.GetString(13)
    };

    private const string SqlExprAgrupNorm = "CASE WHEN id_agrupacion IS NULL OR TRIM(id_agrupacion) = '' OR id_agrupacion = '@&' THEN '@&' ELSE UPPER(TRIM(id_agrupacion)) END";
    private const string SqlExprNivelNorm = "CASE WHEN nivel_senderista IS NULL OR TRIM(nivel_senderista) = '' THEN '__SIN_NIVEL__' ELSE LOWER(TRIM(nivel_senderista)) END";
    private const string SqlExprSexoNorm = "CASE WHEN sexo IS NULL OR TRIM(sexo) = '' THEN '__SIN_SEXO__' ELSE UPPER(TRIM(sexo)) END";
    private const string SqlExprRolNorm = "CASE WHEN rol IS NULL OR TRIM(rol) = '' THEN '__SIN_ROL__' ELSE UPPER(TRIM(rol)) END";

    private static (string WhereSql, List<(string Name, object Value)> Parameters) BuildSenderistaFacetWhere(SenderistaQueryCriteria c)
    {
        var clauses = new List<string>();
        var parameters = new List<(string, object)>();

        if (!string.IsNullOrWhiteSpace(c.AgrupacionFilter) &&
            !string.Equals(c.AgrupacionFilter, "Todas", StringComparison.OrdinalIgnoreCase))
        {
            if (Agrupacion.IsIndependentCode(c.AgrupacionFilter) ||
                c.AgrupacionFilter.StartsWith("Independiente", StringComparison.OrdinalIgnoreCase))
            {
                clauses.Add("(id_agrupacion IS NULL OR TRIM(id_agrupacion) = '' OR id_agrupacion = '@&')");
            }
            else
            {
                clauses.Add("TRIM(id_agrupacion) = @f_agrup COLLATE NOCASE");
                parameters.Add(("@f_agrup", c.AgrupacionFilter.Trim()));
            }
        }

        if (!string.IsNullOrWhiteSpace(c.NivelFilter) &&
            !string.Equals(c.NivelFilter, "Todos", StringComparison.OrdinalIgnoreCase))
        {
            if (string.Equals(c.NivelFilter, "Sin nivel", StringComparison.OrdinalIgnoreCase))
            {
                clauses.Add("(nivel_senderista IS NULL OR TRIM(nivel_senderista) = '')");
            }
            else
            {
                clauses.Add("TRIM(nivel_senderista) = @f_nivel COLLATE NOCASE");
                parameters.Add(("@f_nivel", c.NivelFilter.Trim()));
            }
        }

        if (!string.IsNullOrWhiteSpace(c.SexoFilter) &&
            !string.Equals(c.SexoFilter, "Todos", StringComparison.OrdinalIgnoreCase))
        {
            if (string.Equals(c.SexoFilter, "Sin especificar", StringComparison.OrdinalIgnoreCase))
            {
                clauses.Add("(sexo IS NULL OR TRIM(sexo) = '')");
            }
            else
            {
                clauses.Add("TRIM(sexo) = @f_sexo COLLATE NOCASE");
                parameters.Add(("@f_sexo", c.SexoFilter.Trim()));
            }
        }

        if (!string.IsNullOrWhiteSpace(c.RolFilter) &&
            !string.Equals(c.RolFilter, "Todos", StringComparison.OrdinalIgnoreCase))
        {
            clauses.Add("TRIM(rol) = @f_rol COLLATE NOCASE");
            parameters.Add(("@f_rol", c.RolFilter.Trim()));
        }

        string whereSql = clauses.Count > 0 ? "WHERE " + string.Join(" AND ", clauses) : string.Empty;
        return (whereSql, parameters);
    }

    private static (string PrimaryExpr, string? SecondaryExpr) GetGroupSqlExpressions(SenderistaGroupMode mode) => mode switch
    {
        SenderistaGroupMode.Nivel => (SqlExprNivelNorm, null),
        SenderistaGroupMode.Sexo => (SqlExprSexoNorm, null),
        SenderistaGroupMode.NivelYSexo => (SqlExprNivelNorm, SqlExprSexoNorm),
        SenderistaGroupMode.Agrupacion => (SqlExprAgrupNorm, null),
        SenderistaGroupMode.AgrupacionYNivel => (SqlExprAgrupNorm, SqlExprNivelNorm),
        SenderistaGroupMode.Rol => (SqlExprRolNorm, null),
        _ => (string.Empty, null)
    };

    private static (string PrimaryKey, string? SecondaryKey) ExtractSenderistaGroupKeys(Senderista s, SenderistaGroupMode mode)
    {
        static string NormAgrup(string? v) => Agrupacion.IsIndependentCode(v) ? Agrupacion.IndependentCode : v!.Trim().ToUpperInvariant();
        static string NormNivel(string? v) => string.IsNullOrWhiteSpace(v) ? "__SIN_NIVEL__" : v.Trim().ToLowerInvariant();
        static string NormSexo(string? v) => string.IsNullOrWhiteSpace(v) ? "__SIN_SEXO__" : v.Trim().ToUpperInvariant();
        static string NormRol(string? v) => string.IsNullOrWhiteSpace(v) ? "__SIN_ROL__" : v.Trim().ToUpperInvariant();

        return mode switch
        {
            SenderistaGroupMode.Nivel => (NormNivel(s.NivelSenderista), null),
            SenderistaGroupMode.Sexo => (NormSexo(s.Sexo), null),
            SenderistaGroupMode.NivelYSexo => (NormNivel(s.NivelSenderista), NormSexo(s.Sexo)),
            SenderistaGroupMode.Agrupacion => (NormAgrup(s.IdAgrupacion), null),
            SenderistaGroupMode.AgrupacionYNivel => (NormAgrup(s.IdAgrupacion), NormNivel(s.NivelSenderista)),
            SenderistaGroupMode.Rol => (NormRol(s.Rol), null),
            _ => (string.Empty, null)
        };
    }

    private static (string Title, string SubLabel) FormatGroupLabels(SenderistaGroupMode mode, string primaryKey, string? secondaryKey)
    {
        static string FmtNivel(string k) => k == "__SIN_NIVEL__" ? "⚪ Sin nivel" : k switch
        {
            "principiante" => "🟢 Principiante",
            "intermedio" => "🔵 Intermedio",
            "avanzado" => "🟠 Avanzado",
            "experto" => "🔴 Experto",
            "nivel_dios" or "nivel dios" => "🟣 Nivel Dios",
            _ => "🏷️ " + TextNormalizationHelper.FormatNivelDisplay(k)
        };

        static string FmtSexo(string k) => k switch
        {
            "M" => "♂ Masculino (M)",
            "F" => "♀ Femenino (F)",
            "__SIN_SEXO__" => "⚪ Sin especificar",
            _ => k
        };

        static string FmtAgrup(string k) => Agrupacion.IsIndependentCode(k)
            ? $"🧭 Independiente ({Agrupacion.IndependentCode})"
            : $"🏕️ {k}";

        static string FmtRol(string k) => k switch
        {
            "O" => "👑 Dueño / Superadmin (O)",
            "A" => "🛡️ Administrador (A)",
            "G" => "🧭 Guía (G)",
            "S" => "🥾 Senderista (S)",
            "__SIN_ROL__" => "⚪ Sin rol",
            _ => $"🏷️ Rol {k}"
        };

        return mode switch
        {
            SenderistaGroupMode.Nivel => (FmtNivel(primaryKey), "Nivel de senderista"),
            SenderistaGroupMode.Sexo => (FmtSexo(primaryKey), "Sexo"),
            SenderistaGroupMode.NivelYSexo => (FmtNivel(primaryKey), FmtSexo(secondaryKey ?? "__SIN_SEXO__")),
            SenderistaGroupMode.Agrupacion => (FmtAgrup(primaryKey), "Agrupación"),
            SenderistaGroupMode.AgrupacionYNivel => (FmtAgrup(primaryKey), FmtNivel(secondaryKey ?? "__SIN_NIVEL__")),
            SenderistaGroupMode.Rol => (FmtRol(primaryKey), "Rol de usuario"),
            _ => (primaryKey, secondaryKey ?? string.Empty)
        };
    }

    private static List<SenderistaGroupSummary> BuildGroupSummaryList(
        SenderistaGroupMode mode,
        IEnumerable<(string Primary, string? Secondary, int Count)> rawGroups,
        int totalCount,
        string? selectedPrimary,
        string? selectedSecondary)
    {
        var result = new List<SenderistaGroupSummary>();
        if (mode == SenderistaGroupMode.Ninguno)
            return result;

        bool allSelected = string.IsNullOrEmpty(selectedPrimary);
        result.Add(new SenderistaGroupSummary
        {
            IsAllItem = true,
            PrimaryKey = string.Empty,
            SecondaryKey = null,
            DisplayLabel = "📋 Todos los grupos",
            SubLabel = "Mostrar toda la selección",
            Count = totalCount,
            Percentage = 100.0,
            IsSelected = allSelected
        });

        foreach (var g in rawGroups
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.Primary, TextNormalizationHelper.InternationalComparer)
            .ThenBy(x => x.Secondary ?? string.Empty, TextNormalizationHelper.InternationalComparer))
        {
            var (title, sub) = FormatGroupLabels(mode, g.Primary, g.Secondary);
            bool isSel = !allSelected &&
                         string.Equals(g.Primary, selectedPrimary, StringComparison.OrdinalIgnoreCase) &&
                         string.Equals(g.Secondary ?? string.Empty, selectedSecondary ?? string.Empty, StringComparison.OrdinalIgnoreCase);

            result.Add(new SenderistaGroupSummary
            {
                IsAllItem = false,
                PrimaryKey = g.Primary,
                SecondaryKey = g.Secondary,
                DisplayLabel = title,
                SubLabel = sub,
                Count = g.Count,
                Percentage = totalCount > 0 ? (g.Count * 100.0 / totalCount) : 0.0,
                IsSelected = isSel
            });
        }

        return result;
    }

    public async Task<SenderistaQueryResult> QuerySenderistasAsync(SenderistaQueryCriteria criteria)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();

        var (facetWhere, facetParams) = BuildSenderistaFacetWhere(criteria);
        string normalizedSearch = TextNormalizationHelper.NormalizeForSearch(criteria.SearchText);
        bool hasSearch = !string.IsNullOrEmpty(normalizedSearch);

        // Ruta ultrarrápida SQLite nativa (sin búsqueda libre): usa índices + GROUP BY directo en SQLite
        if (!hasSearch)
        {
            var rawGroups = new List<(string Primary, string? Secondary, int Count)>();
            int totalMatchingFacets = 0;

            if (criteria.GroupMode != SenderistaGroupMode.Ninguno)
            {
                var (pExpr, sExpr) = GetGroupSqlExpressions(criteria.GroupMode);
                using var grpCmd = conn.CreateCommand();
                grpCmd.CommandText = sExpr == null
                    ? $"SELECT {pExpr} AS g1, COUNT(*) AS cnt FROM cache_senderistas {facetWhere} GROUP BY g1 ORDER BY cnt DESC, g1 ASC;"
                    : $"SELECT {pExpr} AS g1, {sExpr} AS g2, COUNT(*) AS cnt FROM cache_senderistas {facetWhere} GROUP BY g1, g2 ORDER BY cnt DESC, g1 ASC, g2 ASC;";

                foreach (var (name, val) in facetParams)
                    grpCmd.Parameters.AddWithValue(name, val);

                using var grpReader = await grpCmd.ExecuteReaderAsync();
                while (await grpReader.ReadAsync())
                {
                    string g1 = grpReader.IsDBNull(0) ? string.Empty : grpReader.GetString(0);
                    string? g2 = sExpr == null ? null : (grpReader.IsDBNull(1) ? string.Empty : grpReader.GetString(1));
                    int cnt = grpReader.GetInt32(sExpr == null ? 1 : 2);
                    totalMatchingFacets += cnt;
                    rawGroups.Add((g1, g2, cnt));
                }
            }

            // Construir consulta de filas (incluyendo drilldown de grupo si se seleccionó uno)
            var itemClauses = new List<string>();
            if (!string.IsNullOrEmpty(facetWhere))
                itemClauses.Add(facetWhere.Substring("WHERE ".Length));

            var itemParams = new List<(string Name, object Value)>(facetParams);
            if (criteria.GroupMode != SenderistaGroupMode.Ninguno && !string.IsNullOrEmpty(criteria.SelectedGroupPrimaryKey))
            {
                var (pExpr, sExpr) = GetGroupSqlExpressions(criteria.GroupMode);
                itemClauses.Add($"({pExpr}) = @grp1");
                itemParams.Add(("@grp1", criteria.SelectedGroupPrimaryKey));
                if (sExpr != null && criteria.SelectedGroupSecondaryKey != null)
                {
                    itemClauses.Add($"({sExpr}) = @grp2");
                    itemParams.Add(("@grp2", criteria.SelectedGroupSecondaryKey));
                }
            }

            string finalWhere = itemClauses.Count > 0 ? "WHERE " + string.Join(" AND ", itemClauses) : string.Empty;
            var items = new List<Senderista>();
            using (var itemCmd = conn.CreateCommand())
            {
                itemCmd.CommandText = $@"
                    SELECT email, nombre, telefono, rol, id_agrupacion, sexo,
                           fecha_nacimiento, a_quienes_avisar, a_quien_avisar_telefono1,
                           tiene_enfermedad_cronica, bloqueado, nivel_senderista, minimo_longitud, fupdate
                    FROM cache_senderistas
                    {finalWhere}
                    ORDER BY nombre COLLATE NOCASE ASC;
                ";
                foreach (var (name, val) in itemParams)
                    itemCmd.Parameters.AddWithValue(name, val);

                using var reader = await itemCmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    items.Add(ReadSenderista(reader));
                }
            }

            items.Sort((a, b) => TextNormalizationHelper.InternationalComparer.Compare(a.Nombre ?? string.Empty, b.Nombre ?? string.Empty));
            if (criteria.GroupMode == SenderistaGroupMode.Ninguno)
                totalMatchingFacets = items.Count;

            var groups = BuildGroupSummaryList(
                criteria.GroupMode,
                rawGroups,
                totalMatchingFacets,
                criteria.SelectedGroupPrimaryKey,
                criteria.SelectedGroupSecondaryKey);

            return new SenderistaQueryResult
            {
                Items = items,
                Groups = groups,
                TotalMatchingFacets = totalMatchingFacets
            };
        }

        // Ruta con búsqueda libre internacional (insensible a acentos/diacríticos):
        // SQLite primero acota con los índices de facetas y C# filtra Unicode en una sola pasada.
        var facetCandidates = new List<Senderista>();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = $@"
                SELECT email, nombre, telefono, rol, id_agrupacion, sexo,
                       fecha_nacimiento, a_quienes_avisar, a_quien_avisar_telefono1,
                       tiene_enfermedad_cronica, bloqueado, nivel_senderista, minimo_longitud, fupdate
                FROM cache_senderistas
                {facetWhere}
                ORDER BY nombre COLLATE NOCASE ASC;
            ";
            foreach (var (name, val) in facetParams)
                cmd.Parameters.AddWithValue(name, val);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var s = ReadSenderista(reader);
                if (TextNormalizationHelper.ContainsIgnoreDiacritics(s.Nombre, normalizedSearch) ||
                    TextNormalizationHelper.ContainsIgnoreDiacritics(s.Email, normalizedSearch) ||
                    TextNormalizationHelper.ContainsIgnoreDiacritics(s.Telefono, normalizedSearch) ||
                    TextNormalizationHelper.ContainsIgnoreDiacritics(s.AgrupacionDisplay, normalizedSearch) ||
                    TextNormalizationHelper.ContainsIgnoreDiacritics(s.NivelDisplay, normalizedSearch) ||
                    TextNormalizationHelper.ContainsIgnoreDiacritics(s.RolDescripcion, normalizedSearch))
                {
                    facetCandidates.Add(s);
                }
            }
        }

        int totalAfterSearch = facetCandidates.Count;
        var groupsAfterSearch = new List<SenderistaGroupSummary>();
        var finalItems = facetCandidates;

        if (criteria.GroupMode != SenderistaGroupMode.Ninguno)
        {
            var groupCounts = new Dictionary<(string Primary, string? Secondary), int>();
            foreach (var s in facetCandidates)
            {
                var key = ExtractSenderistaGroupKeys(s, criteria.GroupMode);
                groupCounts.TryGetValue(key, out int existing);
                groupCounts[key] = existing + 1;
            }

            groupsAfterSearch = BuildGroupSummaryList(
                criteria.GroupMode,
                groupCounts.Select(kv => (kv.Key.Primary, kv.Key.Secondary, kv.Value)),
                totalAfterSearch,
                criteria.SelectedGroupPrimaryKey,
                criteria.SelectedGroupSecondaryKey);

            if (!string.IsNullOrEmpty(criteria.SelectedGroupPrimaryKey))
            {
                finalItems = facetCandidates.Where(s =>
                {
                    var key = ExtractSenderistaGroupKeys(s, criteria.GroupMode);
                    return string.Equals(key.PrimaryKey, criteria.SelectedGroupPrimaryKey, StringComparison.OrdinalIgnoreCase) &&
                           string.Equals(key.SecondaryKey ?? string.Empty, criteria.SelectedGroupSecondaryKey ?? string.Empty, StringComparison.OrdinalIgnoreCase);
                }).ToList();
            }
        }

        finalItems.Sort((a, b) => TextNormalizationHelper.InternationalComparer.Compare(a.Nombre ?? string.Empty, b.Nombre ?? string.Empty));
        return new SenderistaQueryResult
        {
            Items = finalItems,
            Groups = groupsAfterSearch,
            TotalMatchingFacets = totalAfterSearch
        };
    }

    public async Task UpsertSenderistaAsync(Senderista item)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO cache_senderistas
                (email, nombre, telefono, rol, id_agrupacion, sexo, fecha_nacimiento,
                 a_quienes_avisar, a_quien_avisar_telefono1, tiene_enfermedad_cronica, bloqueado, nivel_senderista, minimo_longitud, updated_at, fupdate)
            VALUES
                (@email, @nombre, @telefono, @rol, @id_agrupacion, @sexo, @fecha_nacimiento,
                 @a_quienes_avisar, @a_quien_avisar_telefono1, @tiene_enfermedad_cronica, @bloqueado, @nivel_senderista, @minimo_longitud, @updated_at, @fupdate)
            ON CONFLICT(email) DO UPDATE SET
                nombre = excluded.nombre,
                telefono = excluded.telefono,
                rol = excluded.rol,
                id_agrupacion = excluded.id_agrupacion,
                sexo = excluded.sexo,
                fecha_nacimiento = excluded.fecha_nacimiento,
                a_quienes_avisar = excluded.a_quienes_avisar,
                a_quien_avisar_telefono1 = excluded.a_quien_avisar_telefono1,
                tiene_enfermedad_cronica = excluded.tiene_enfermedad_cronica,
                bloqueado = excluded.bloqueado,
                nivel_senderista = excluded.nivel_senderista,
                minimo_longitud = excluded.minimo_longitud,
                updated_at = excluded.updated_at,
                fupdate = excluded.fupdate;
        ";

        cmd.Parameters.AddWithValue("@email", item.Email);
        cmd.Parameters.AddWithValue("@nombre", item.Nombre ?? string.Empty);
        cmd.Parameters.AddWithValue("@telefono", (object?)item.Telefono ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@rol", item.Rol ?? "S");
        cmd.Parameters.AddWithValue("@id_agrupacion", (object?)item.IdAgrupacion ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@sexo", (object?)item.Sexo ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@fecha_nacimiento", (object?)item.FechaNacimiento ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@a_quienes_avisar", (object?)item.AQuienesAvisar ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@a_quien_avisar_telefono1", (object?)item.AQuienAvisarTelefono1 ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@tiene_enfermedad_cronica", (object?)item.TieneEnfermedadCronica ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@bloqueado", item.Bloqueado ? 1 : 0);
        cmd.Parameters.AddWithValue("@nivel_senderista", (object?)item.NivelSenderista ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@minimo_longitud", item.MinimoLongitud ?? 0);
        cmd.Parameters.AddWithValue("@updated_at", DateTime.UtcNow.ToString("o"));
        cmd.Parameters.AddWithValue("@fupdate", (object?)item.Fupdate ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync();
    }

    public async Task UpsertManySenderistasAsync(IEnumerable<Senderista> items)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var transaction = conn.BeginTransaction();
        string cmdText = @"
            INSERT INTO cache_senderistas
                (email, nombre, telefono, rol, id_agrupacion, sexo, fecha_nacimiento,
                 a_quienes_avisar, a_quien_avisar_telefono1, tiene_enfermedad_cronica, bloqueado, nivel_senderista, minimo_longitud, updated_at, fupdate)
            VALUES
                (@email, @nombre, @telefono, @rol, @id_agrupacion, @sexo, @fecha_nacimiento,
                 @a_quienes_avisar, @a_quien_avisar_telefono1, @tiene_enfermedad_cronica, @bloqueado, @nivel_senderista, @minimo_longitud, @updated_at, @fupdate)
            ON CONFLICT(email) DO UPDATE SET
                nombre = excluded.nombre,
                telefono = excluded.telefono,
                rol = excluded.rol,
                id_agrupacion = excluded.id_agrupacion,
                sexo = excluded.sexo,
                fecha_nacimiento = excluded.fecha_nacimiento,
                a_quienes_avisar = excluded.a_quienes_avisar,
                a_quien_avisar_telefono1 = excluded.a_quien_avisar_telefono1,
                tiene_enfermedad_cronica = excluded.tiene_enfermedad_cronica,
                bloqueado = excluded.bloqueado,
                nivel_senderista = excluded.nivel_senderista,
                minimo_longitud = excluded.minimo_longitud,
                updated_at = excluded.updated_at,
                fupdate = excluded.fupdate;
        ";
        foreach (var item in items)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = cmdText;
        cmd.CommandText = @"
            INSERT INTO cache_senderistas
                (email, nombre, telefono, rol, id_agrupacion, sexo, fecha_nacimiento,
                 a_quienes_avisar, a_quien_avisar_telefono1, tiene_enfermedad_cronica, bloqueado, nivel_senderista, minimo_longitud, updated_at, fupdate)
            VALUES
                (@email, @nombre, @telefono, @rol, @id_agrupacion, @sexo, @fecha_nacimiento,
                 @a_quienes_avisar, @a_quien_avisar_telefono1, @tiene_enfermedad_cronica, @bloqueado, @nivel_senderista, @minimo_longitud, @updated_at, @fupdate)
            ON CONFLICT(email) DO UPDATE SET
                nombre = excluded.nombre,
                telefono = excluded.telefono,
                rol = excluded.rol,
                id_agrupacion = excluded.id_agrupacion,
                sexo = excluded.sexo,
                fecha_nacimiento = excluded.fecha_nacimiento,
                a_quienes_avisar = excluded.a_quienes_avisar,
                a_quien_avisar_telefono1 = excluded.a_quien_avisar_telefono1,
                tiene_enfermedad_cronica = excluded.tiene_enfermedad_cronica,
                bloqueado = excluded.bloqueado,
                nivel_senderista = excluded.nivel_senderista,
                minimo_longitud = excluded.minimo_longitud,
                updated_at = excluded.updated_at,
                fupdate = excluded.fupdate;
        ";

        cmd.Parameters.AddWithValue("@email", item.Email);
        cmd.Parameters.AddWithValue("@nombre", item.Nombre ?? string.Empty);
        cmd.Parameters.AddWithValue("@telefono", (object?)item.Telefono ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@rol", item.Rol ?? "S");
        cmd.Parameters.AddWithValue("@id_agrupacion", (object?)item.IdAgrupacion ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@sexo", (object?)item.Sexo ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@fecha_nacimiento", (object?)item.FechaNacimiento ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@a_quienes_avisar", (object?)item.AQuienesAvisar ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@a_quien_avisar_telefono1", (object?)item.AQuienAvisarTelefono1 ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@tiene_enfermedad_cronica", (object?)item.TieneEnfermedadCronica ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@bloqueado", item.Bloqueado ? 1 : 0);
        cmd.Parameters.AddWithValue("@nivel_senderista", (object?)item.NivelSenderista ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@minimo_longitud", item.MinimoLongitud ?? 0);
        cmd.Parameters.AddWithValue("@updated_at", DateTime.UtcNow.ToString("o"));
        cmd.Parameters.AddWithValue("@fupdate", (object?)item.Fupdate ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync();
        }
        await transaction.CommitAsync();
        await SetLastSyncTimeAsync("senderistas");
    }

    public async Task DeleteSenderistaAsync(string email)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM cache_senderistas WHERE email = @email;";
        cmd.Parameters.AddWithValue("@email", email);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task ReplaceSenderistasAsync(IEnumerable<Senderista> items)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();
        using var transaction = conn.BeginTransaction();

        using (var deleteCmd = conn.CreateCommand())
        {
            deleteCmd.Transaction = transaction;
            deleteCmd.CommandText = "DELETE FROM cache_senderistas;";
            await deleteCmd.ExecuteNonQueryAsync();
        }

        string insertSql = @"
            INSERT INTO cache_senderistas
                (email, nombre, telefono, rol, id_agrupacion, sexo, fecha_nacimiento,
                 a_quienes_avisar, a_quien_avisar_telefono1, tiene_enfermedad_cronica, bloqueado, nivel_senderista, minimo_longitud, updated_at, fupdate)
            VALUES
                (@email, @nombre, @telefono, @rol, @id_agrupacion, @sexo, @fecha_nacimiento,
                 @a_quienes_avisar, @a_quien_avisar_telefono1, @tiene_enfermedad_cronica, @bloqueado, @nivel_senderista, @minimo_longitud, @updated_at, @fupdate);
        ";

        string now = DateTime.UtcNow.ToString("o");
        foreach (var item in items)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = insertSql;
            cmd.Parameters.AddWithValue("@email", item.Email);
            cmd.Parameters.AddWithValue("@nombre", item.Nombre ?? string.Empty);
            cmd.Parameters.AddWithValue("@telefono", (object?)item.Telefono ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@rol", item.Rol ?? "S");
            cmd.Parameters.AddWithValue("@id_agrupacion", (object?)item.IdAgrupacion ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@sexo", (object?)item.Sexo ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@fecha_nacimiento", (object?)item.FechaNacimiento ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@a_quienes_avisar", (object?)item.AQuienesAvisar ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@a_quien_avisar_telefono1", (object?)item.AQuienAvisarTelefono1 ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@tiene_enfermedad_cronica", (object?)item.TieneEnfermedadCronica ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@bloqueado", item.Bloqueado ? 1 : 0);
            cmd.Parameters.AddWithValue("@nivel_senderista", (object?)item.NivelSenderista ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@minimo_longitud", item.MinimoLongitud ?? 0);
            cmd.Parameters.AddWithValue("@updated_at", now);
            cmd.Parameters.AddWithValue("@fupdate", (object?)item.Fupdate ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
        await SetLastSyncTimeAsync("senderistas");
    }

    // --- Rutas ---
    public async Task<List<Ruta>> GetRutasAsync()
    {
        var list = new List<Ruta>();
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT id, nombre, fecha, distancia_gps, distancia_beacons, latitud_orig, longitud_orig,
                   email_creador, telefono_creador, publico, agrupacion, dificultad, duracion_estimada,
                   duracion_segundos, desnivel_positivo, desnivel_negativo, contador_subidas, contador_bajadas,
                   conectividad, codigo, fecha_hora_inicio, fecha_hora_fin, fecha_registro_nube, datos_encriptados,
                   descripcion, fupdate
            FROM cache_rutas
            ORDER BY nombre COLLATE NOCASE ASC;
        ";

        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(ReadRuta(reader, includeDatosEncriptados: true));
        }
        list.Sort((a, b) => TextNormalizationHelper.InternationalComparer.Compare(a.Nombre ?? string.Empty, b.Nombre ?? string.Empty));
        return list;
    }

    /// <summary>
    /// Carga metadatos de rutas SIN datos_encriptados (~95% menos RAM para grids y conteos).
    /// </summary>
    public async Task<List<Ruta>> GetRutasLightweightAsync()
    {
        var list = new List<Ruta>();
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT id, nombre, fecha, distancia_gps, distancia_beacons, latitud_orig, longitud_orig,
                   email_creador, telefono_creador, publico, agrupacion, dificultad, duracion_estimada,
                   duracion_segundos, desnivel_positivo, desnivel_negativo, contador_subidas, contador_bajadas,
                   conectividad, codigo, fecha_hora_inicio, fecha_hora_fin, fecha_registro_nube, NULL AS datos_encriptados,
                   descripcion, fupdate
            FROM cache_rutas
            ORDER BY COALESCE(NULLIF(TRIM(fecha_hora_inicio), ''), NULLIF(TRIM(fecha_registro_nube), ''), '') DESC, nombre COLLATE NOCASE ASC;
        ";

        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(ReadRuta(reader, includeDatosEncriptados: false));
        }
        return list;
    }

    public async Task<string?> GetRutaDatosEncriptadosAsync(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;

        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT datos_encriptados FROM cache_rutas WHERE id = @id LIMIT 1;";
        cmd.Parameters.AddWithValue("@id", id);
        var result = await cmd.ExecuteScalarAsync();
        return result as string;
    }

    private static Ruta ReadRuta(SqliteDataReader reader, bool includeDatosEncriptados)
    {
        var r = new Ruta
        {
            Id = reader.GetString(0),
            Nombre = reader.GetString(1),
            Fecha = reader.IsDBNull(2) ? null : reader.GetString(2),
            DistanciaGps = reader.IsDBNull(3) ? null : reader.GetDouble(3),
            DistanciaBeacons = reader.IsDBNull(4) ? null : reader.GetDouble(4),
            LatitudOrig = reader.IsDBNull(5) ? null : reader.GetDouble(5),
            LongitudOrig = reader.IsDBNull(6) ? null : reader.GetDouble(6),
            EmailCreador = reader.IsDBNull(7) ? null : reader.GetString(7),
            TelefonoCreador = reader.IsDBNull(8) ? null : reader.GetString(8),
            Publico = reader.GetInt32(9) != 0,
            Agrupacion = reader.IsDBNull(10) ? null : reader.GetString(10),
            DuracionEstimada = reader.IsDBNull(12) ? null : reader.GetString(12),
            DuracionSegundos = reader.IsDBNull(13) ? null : reader.GetInt64(13),
            DesnivelPositivo = reader.IsDBNull(14) ? null : reader.GetDouble(14),
            DesnivelNegativo = reader.IsDBNull(15) ? null : reader.GetDouble(15),
            ContadorSubidas = reader.IsDBNull(16) ? null : reader.GetInt32(16),
            ContadorBajadas = reader.IsDBNull(17) ? null : reader.GetInt32(17),
            Conectividad = reader.IsDBNull(18) ? null : reader.GetDouble(18),
            Codigo = reader.IsDBNull(19) ? null : reader.GetString(19),
            FechaHoraInicio = reader.IsDBNull(20) ? null : reader.GetString(20),
            FechaHoraFin = reader.IsDBNull(21) ? null : reader.GetString(21),
            FechaRegistroNube = reader.IsDBNull(22) ? null : reader.GetString(22),
            DatosEncriptados = includeDatosEncriptados && !reader.IsDBNull(23) ? reader.GetString(23) : null,
            Descripcion = reader.IsDBNull(24) ? null : reader.GetString(24),
            Fupdate = reader.IsDBNull(25) ? null : reader.GetString(25)
        };
        r.Dificultad = r.DificultadCalculada;
        return r;
    }

    private const string SqlRutaAgrupNorm = "CASE WHEN agrupacion IS NULL OR TRIM(agrupacion) = '' OR agrupacion = '@&' THEN '@&' ELSE UPPER(TRIM(agrupacion)) END";
    private const string SqlRutaDifNorm = @"CASE
        WHEN (CASE WHEN COALESCE(distancia_gps, 0) > 100.0 THEN COALESCE(distancia_gps, 0) / 1000.0 ELSE COALESCE(distancia_gps, 0) END) < 5.0
             AND COALESCE(desnivel_positivo, 0) < 150.0 THEN 'Principiante'
        WHEN (CASE WHEN COALESCE(distancia_gps, 0) > 100.0 THEN COALESCE(distancia_gps, 0) / 1000.0 ELSE COALESCE(distancia_gps, 0) END) < 12.0
             AND COALESCE(desnivel_positivo, 0) < 500.0 THEN 'Intermedio'
        WHEN (CASE WHEN COALESCE(distancia_gps, 0) > 100.0 THEN COALESCE(distancia_gps, 0) / 1000.0 ELSE COALESCE(distancia_gps, 0) END) < 25.0
             AND COALESCE(desnivel_positivo, 0) < 1200.0 THEN 'Experto'
        ELSE 'Nivel Dios' END";
    private const string SqlRutaFechaIso = "SUBSTR(COALESCE(NULLIF(TRIM(fecha_hora_inicio), ''), NULLIF(TRIM(fecha_registro_nube), ''), NULLIF(TRIM(fecha), ''), ''), 1, 10)";
    private const string SqlRutaAnioMes = "CASE WHEN LENGTH(" + SqlRutaFechaIso + ") >= 7 THEN SUBSTR(" + SqlRutaFechaIso + ", 1, 7) ELSE '__SIN_FECHA__' END";
    private const string SqlRutaVisNorm = "CASE WHEN publico != 0 THEN 'PUBLICA' ELSE 'PRIVADA' END";

    private static string BuildRutaAntiguedadSql(string d3m, string d6m, string d12m) => $@"CASE
        WHEN {SqlRutaFechaIso} = '' THEN '5_SIN_FECHA'
        WHEN {SqlRutaFechaIso} >= '{d3m}' THEN '1_RECIENTE_3M'
        WHEN {SqlRutaFechaIso} >= '{d6m}' THEN '2_3_A_6M'
        WHEN {SqlRutaFechaIso} >= '{d12m}' THEN '3_6_A_12M'
        ELSE '4_MAS_1_ANIO' END";

    private static string ExtractRutaAntiguedadKey(Ruta r, DateTime now)
    {
        var dt = r.FechaReferenciaDt;
        if (!dt.HasValue) return "5_SIN_FECHA";
        if (dt.Value >= now.AddMonths(-3)) return "1_RECIENTE_3M";
        if (dt.Value >= now.AddMonths(-6)) return "2_3_A_6M";
        if (dt.Value >= now.AddYears(-1)) return "3_6_A_12M";
        return "4_MAS_1_ANIO";
    }

    private static (string PrimaryKey, string? SecondaryKey) ExtractRutaGroupKeys(Ruta r, RutaGroupMode mode, DateTime now)
    {
        static string NormAgrup(string? v) => Agrupacion.IsIndependentCode(v) ? Agrupacion.IndependentCode : v!.Trim().ToUpperInvariant();
        string dif = r.DificultadCalculada;
        string anioMes = r.FechaReferenciaDt.HasValue ? r.FechaReferenciaDt.Value.ToString("yyyy-MM") : "__SIN_FECHA__";
        string vis = r.Publico ? "PUBLICA" : "PRIVADA";

        return mode switch
        {
            RutaGroupMode.Dificultad => (dif, null),
            RutaGroupMode.Agrupacion => (NormAgrup(r.Agrupacion), null),
            RutaGroupMode.AgrupacionYDificultad => (NormAgrup(r.Agrupacion), dif),
            RutaGroupMode.Antiguedad => (ExtractRutaAntiguedadKey(r, now), null),
            RutaGroupMode.AnioMes => (anioMes, null),
            RutaGroupMode.Visibilidad => (vis, null),
            _ => (string.Empty, null)
        };
    }

    private static (string Title, string SubLabel) FormatRutaGroupLabels(RutaGroupMode mode, string primaryKey, string? secondaryKey)
    {
        static string FmtDif(string k) => k switch
        {
            "Principiante" => "🟢 Principiante",
            "Intermedio" => "🔵 Intermedio",
            "Experto" => "🟠 Experto",
            "Nivel Dios" => "🔴 Nivel Dios",
            _ => $"🏷️ {k}"
        };

        static string FmtAgrup(string k) => Agrupacion.IsIndependentCode(k)
            ? $"🧭 Independiente ({Agrupacion.IndependentCode})"
            : $"🏕️ {k}";

        static string FmtAntig(string k) => k switch
        {
            "1_RECIENTE_3M" => "🟢 Recientes (< 3 meses)",
            "2_3_A_6M" => "🔵 De 3 a 6 meses",
            "3_6_A_12M" => "🟠 De 6 a 12 meses (revisar)",
            "4_MAS_1_ANIO" => "🔴 Más de 1 año (obsoleta)",
            _ => "⚪ Sin fecha registrada"
        };

        static string FmtAnioMes(string k)
        {
            if (k == "__SIN_FECHA__" || k.Length < 7) return "⚪ Sin fecha";
            if (DateTime.TryParseExact(k + "-01", "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var dt))
            {
                var cul = System.Globalization.CultureInfo.GetCultureInfo("es-MX");
                return $"📅 {cul.TextInfo.ToTitleCase(dt.ToString("MMMM yyyy", cul))}";
            }
            return $"📅 {k}";
        }

        static string FmtVis(string k) => k == "PUBLICA" ? "🌍 Públicas" : "🔒 Privadas";

        return mode switch
        {
            RutaGroupMode.Dificultad => (FmtDif(primaryKey), "Dificultad oficial"),
            RutaGroupMode.Agrupacion => (FmtAgrup(primaryKey), "Agrupación"),
            RutaGroupMode.AgrupacionYDificultad => (FmtAgrup(primaryKey), FmtDif(secondaryKey ?? string.Empty)),
            RutaGroupMode.Antiguedad => (FmtAntig(primaryKey), "Antigüedad de la ruta"),
            RutaGroupMode.AnioMes => (FmtAnioMes(primaryKey), primaryKey == "__SIN_FECHA__" ? "" : primaryKey),
            RutaGroupMode.Visibilidad => (FmtVis(primaryKey), "Visibilidad"),
            _ => (primaryKey, secondaryKey ?? string.Empty)
        };
    }

    private static List<RutaGroupSummary> BuildRutaGroupSummaryList(
        RutaGroupMode mode,
        IEnumerable<(string Primary, string? Secondary, int Count)> rawGroups,
        int totalCount,
        string? selectedPrimary,
        string? selectedSecondary)
    {
        var result = new List<RutaGroupSummary>();
        if (mode == RutaGroupMode.Ninguno) return result;

        bool allSelected = string.IsNullOrEmpty(selectedPrimary);
        result.Add(new RutaGroupSummary
        {
            IsAllItem = true,
            PrimaryKey = string.Empty,
            SecondaryKey = null,
            DisplayLabel = "📋 Todos los grupos",
            SubLabel = "Mostrar toda la selección",
            Count = totalCount,
            Percentage = 100.0,
            IsSelected = allSelected
        });

        IEnumerable<(string Primary, string? Secondary, int Count)> ordered = mode switch
        {
            RutaGroupMode.AnioMes => rawGroups.OrderByDescending(x => x.Primary, StringComparer.Ordinal),
            RutaGroupMode.Antiguedad => rawGroups.OrderBy(x => x.Primary, StringComparer.Ordinal),
            RutaGroupMode.Dificultad => rawGroups.OrderBy(x => x.Primary switch
            {
                "Principiante" => 1,
                "Intermedio" => 2,
                "Experto" => 3,
                "Nivel Dios" => 4,
                _ => 9
            }),
            _ => rawGroups
                .OrderByDescending(x => x.Count)
                .ThenBy(x => x.Primary, TextNormalizationHelper.InternationalComparer)
                .ThenBy(x => x.Secondary ?? string.Empty, TextNormalizationHelper.InternationalComparer)
        };

        foreach (var g in ordered)
        {
            var (title, sub) = FormatRutaGroupLabels(mode, g.Primary, g.Secondary);
            bool isSel = !allSelected &&
                         string.Equals(g.Primary, selectedPrimary, StringComparison.OrdinalIgnoreCase) &&
                         string.Equals(g.Secondary ?? string.Empty, selectedSecondary ?? string.Empty, StringComparison.OrdinalIgnoreCase);

            result.Add(new RutaGroupSummary
            {
                IsAllItem = false,
                PrimaryKey = g.Primary,
                SecondaryKey = g.Secondary,
                DisplayLabel = title,
                SubLabel = sub,
                Count = g.Count,
                Percentage = totalCount > 0 ? (g.Count * 100.0 / totalCount) : 0.0,
                IsSelected = isSel
            });
        }

        return result;
    }

    public async Task<RutaQueryResult> QueryRutasAsync(RutaQueryCriteria criteria)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();

        var now = DateTime.Now;
        string d30 = now.AddDays(-30).ToString("yyyy-MM-dd");
        string d3m = now.AddMonths(-3).ToString("yyyy-MM-dd");
        string d6m = now.AddMonths(-6).ToString("yyyy-MM-dd");
        string d12m = now.AddYears(-1).ToString("yyyy-MM-dd");
        string sqlAntiguedad = BuildRutaAntiguedadSql(d3m, d6m, d12m);

        // Construir cláusulas WHERE de facetas indexadas
        var clauses = new List<string>();
        var parameters = new List<(string Name, object Value)>();

        if (!string.IsNullOrWhiteSpace(criteria.AgrupacionFilter) &&
            !string.Equals(criteria.AgrupacionFilter, "Todas", StringComparison.OrdinalIgnoreCase))
        {
            if (Agrupacion.IsIndependentCode(criteria.AgrupacionFilter) ||
                criteria.AgrupacionFilter.StartsWith("Independiente", StringComparison.OrdinalIgnoreCase))
            {
                clauses.Add("(agrupacion IS NULL OR TRIM(agrupacion) = '' OR agrupacion = '@&')");
            }
            else
            {
                clauses.Add("TRIM(agrupacion) = @r_agrup COLLATE NOCASE");
                parameters.Add(("@r_agrup", criteria.AgrupacionFilter.Trim()));
            }
        }

        if (!string.IsNullOrWhiteSpace(criteria.DificultadFilter) &&
            !string.Equals(criteria.DificultadFilter, "Todas", StringComparison.OrdinalIgnoreCase))
        {
            clauses.Add($"({SqlRutaDifNorm}) = @r_dif COLLATE NOCASE");
            parameters.Add(("@r_dif", criteria.DificultadFilter.Trim()));
        }

        if (!string.IsNullOrWhiteSpace(criteria.VisibilidadFilter) &&
            !string.Equals(criteria.VisibilidadFilter, "Todas", StringComparison.OrdinalIgnoreCase))
        {
            if (criteria.VisibilidadFilter.StartsWith("Públ", StringComparison.OrdinalIgnoreCase) ||
                criteria.VisibilidadFilter.StartsWith("Publ", StringComparison.OrdinalIgnoreCase))
            {
                clauses.Add("publico != 0");
            }
            else if (criteria.VisibilidadFilter.StartsWith("Priv", StringComparison.OrdinalIgnoreCase))
            {
                clauses.Add("publico = 0");
            }
        }

        switch (criteria.DatePreset)
        {
            case RutaDatePreset.Ultimos30Dias:
                clauses.Add($"{SqlRutaFechaIso} >= @r_date_cut");
                parameters.Add(("@r_date_cut", d30));
                break;
            case RutaDatePreset.Ultimos3Meses:
                clauses.Add($"{SqlRutaFechaIso} >= @r_date_cut");
                parameters.Add(("@r_date_cut", d3m));
                break;
            case RutaDatePreset.Ultimos6Meses:
                clauses.Add($"{SqlRutaFechaIso} >= @r_date_cut");
                parameters.Add(("@r_date_cut", d6m));
                break;
            case RutaDatePreset.MasDe6Meses:
                clauses.Add($"({SqlRutaFechaIso} != '' AND {SqlRutaFechaIso} < @r_date_cut)");
                parameters.Add(("@r_date_cut", d6m));
                break;
            case RutaDatePreset.MasDe1Anio:
                clauses.Add($"({SqlRutaFechaIso} != '' AND {SqlRutaFechaIso} < @r_date_cut)");
                parameters.Add(("@r_date_cut", d12m));
                break;
        }

        string facetWhere = clauses.Count > 0 ? "WHERE " + string.Join(" AND ", clauses) : string.Empty;
        string normalizedSearch = TextNormalizationHelper.NormalizeForSearch(criteria.SearchText);
        bool hasSearch = !string.IsNullOrEmpty(normalizedSearch);

        (string PrimaryExpr, string? SecondaryExpr) GetRutaGroupSql(RutaGroupMode m) => m switch
        {
            RutaGroupMode.Dificultad => (SqlRutaDifNorm, null),
            RutaGroupMode.Agrupacion => (SqlRutaAgrupNorm, null),
            RutaGroupMode.AgrupacionYDificultad => (SqlRutaAgrupNorm, SqlRutaDifNorm),
            RutaGroupMode.Antiguedad => (sqlAntiguedad, null),
            RutaGroupMode.AnioMes => (SqlRutaAnioMes, null),
            RutaGroupMode.Visibilidad => (SqlRutaVisNorm, null),
            _ => (string.Empty, null)
        };

        const string SelectColsLight = @"
            id, nombre, fecha, distancia_gps, distancia_beacons, latitud_orig, longitud_orig,
            email_creador, telefono_creador, publico, agrupacion, dificultad, duracion_estimada,
            duracion_segundos, desnivel_positivo, desnivel_negativo, contador_subidas, contador_bajadas,
            conectividad, codigo, fecha_hora_inicio, fecha_hora_fin, fecha_registro_nube, NULL AS datos_encriptados,
            descripcion, fupdate";

        if (!hasSearch)
        {
            var rawGroups = new List<(string Primary, string? Secondary, int Count)>();
            int totalMatchingFacets = 0;

            if (criteria.GroupMode != RutaGroupMode.Ninguno)
            {
                var (pExpr, sExpr) = GetRutaGroupSql(criteria.GroupMode);
                using var grpCmd = conn.CreateCommand();
                grpCmd.CommandText = sExpr == null
                    ? $"SELECT {pExpr} AS g1, COUNT(*) AS cnt FROM cache_rutas {facetWhere} GROUP BY g1 ORDER BY cnt DESC, g1 ASC;"
                    : $"SELECT {pExpr} AS g1, {sExpr} AS g2, COUNT(*) AS cnt FROM cache_rutas {facetWhere} GROUP BY g1, g2 ORDER BY cnt DESC, g1 ASC, g2 ASC;";

                foreach (var (name, val) in parameters)
                    grpCmd.Parameters.AddWithValue(name, val);

                using var grpReader = await grpCmd.ExecuteReaderAsync();
                while (await grpReader.ReadAsync())
                {
                    string g1 = grpReader.IsDBNull(0) ? string.Empty : grpReader.GetString(0);
                    string? g2 = sExpr == null ? null : (grpReader.IsDBNull(1) ? string.Empty : grpReader.GetString(1));
                    int cnt = grpReader.GetInt32(sExpr == null ? 1 : 2);
                    totalMatchingFacets += cnt;
                    rawGroups.Add((g1, g2, cnt));
                }
            }

            var itemClauses = new List<string>(clauses);
            var itemParams = new List<(string Name, object Value)>(parameters);

            if (criteria.GroupMode != RutaGroupMode.Ninguno && !string.IsNullOrEmpty(criteria.SelectedGroupPrimaryKey))
            {
                var (pExpr, sExpr) = GetRutaGroupSql(criteria.GroupMode);
                itemClauses.Add($"({pExpr}) = @r_grp1");
                itemParams.Add(("@r_grp1", criteria.SelectedGroupPrimaryKey));
                if (sExpr != null && criteria.SelectedGroupSecondaryKey != null)
                {
                    itemClauses.Add($"({sExpr}) = @r_grp2");
                    itemParams.Add(("@r_grp2", criteria.SelectedGroupSecondaryKey));
                }
            }

            string finalWhere = itemClauses.Count > 0 ? "WHERE " + string.Join(" AND ", itemClauses) : string.Empty;
            var items = new List<Ruta>();
            using (var itemCmd = conn.CreateCommand())
            {
                itemCmd.CommandText = $@"
                    SELECT {SelectColsLight}
                    FROM cache_rutas
                    {finalWhere}
                    ORDER BY {SqlRutaFechaIso} DESC, nombre COLLATE NOCASE ASC;
                ";
                foreach (var (name, val) in itemParams)
                    itemCmd.Parameters.AddWithValue(name, val);

                using var reader = await itemCmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    items.Add(ReadRuta(reader, includeDatosEncriptados: false));
                }
            }

            if (criteria.GroupMode == RutaGroupMode.Ninguno)
                totalMatchingFacets = items.Count;

            var groups = BuildRutaGroupSummaryList(
                criteria.GroupMode,
                rawGroups,
                totalMatchingFacets,
                criteria.SelectedGroupPrimaryKey,
                criteria.SelectedGroupSecondaryKey);

            return new RutaQueryResult
            {
                Items = items,
                Groups = groups,
                TotalMatchingFacets = totalMatchingFacets
            };
        }

        // Ruta con búsqueda libre internacional (Nombre, ID, Dificultad, Agrupación, Fecha)
        var candidates = new List<Ruta>();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = $@"
                SELECT {SelectColsLight}
                FROM cache_rutas
                {facetWhere}
                ORDER BY {SqlRutaFechaIso} DESC, nombre COLLATE NOCASE ASC;
            ";
            foreach (var (name, val) in parameters)
                cmd.Parameters.AddWithValue(name, val);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var r = ReadRuta(reader, includeDatosEncriptados: false);
                if (TextNormalizationHelper.ContainsIgnoreDiacritics(r.Nombre, normalizedSearch) ||
                    TextNormalizationHelper.ContainsIgnoreDiacritics(r.Id, normalizedSearch) ||
                    TextNormalizationHelper.ContainsIgnoreDiacritics(r.Dificultad, normalizedSearch) ||
                    TextNormalizationHelper.ContainsIgnoreDiacritics(r.AgrupacionDisplay, normalizedSearch) ||
                    TextNormalizationHelper.ContainsIgnoreDiacritics(r.FechaDisplay, normalizedSearch))
                {
                    candidates.Add(r);
                }
            }
        }

        int totalAfterSearch = candidates.Count;
        var groupsAfterSearch = new List<RutaGroupSummary>();
        var finalItems = candidates;

        if (criteria.GroupMode != RutaGroupMode.Ninguno)
        {
            var groupCounts = new Dictionary<(string Primary, string? Secondary), int>();
            foreach (var r in candidates)
            {
                var key = ExtractRutaGroupKeys(r, criteria.GroupMode, now);
                groupCounts.TryGetValue(key, out int existing);
                groupCounts[key] = existing + 1;
            }

            groupsAfterSearch = BuildRutaGroupSummaryList(
                criteria.GroupMode,
                groupCounts.Select(kv => (kv.Key.Primary, kv.Key.Secondary, kv.Value)),
                totalAfterSearch,
                criteria.SelectedGroupPrimaryKey,
                criteria.SelectedGroupSecondaryKey);

            if (!string.IsNullOrEmpty(criteria.SelectedGroupPrimaryKey))
            {
                finalItems = candidates.Where(r =>
                {
                    var key = ExtractRutaGroupKeys(r, criteria.GroupMode, now);
                    return string.Equals(key.PrimaryKey, criteria.SelectedGroupPrimaryKey, StringComparison.OrdinalIgnoreCase) &&
                           string.Equals(key.SecondaryKey ?? string.Empty, criteria.SelectedGroupSecondaryKey ?? string.Empty, StringComparison.OrdinalIgnoreCase);
                }).ToList();
            }
        }

        return new RutaQueryResult
        {
            Items = finalItems,
            Groups = groupsAfterSearch,
            TotalMatchingFacets = totalAfterSearch
        };
    }

    public async Task UpsertRutaAsync(Ruta item)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO cache_rutas
                (id, nombre, fecha, distancia_gps, distancia_beacons, latitud_orig, longitud_orig,
                 email_creador, telefono_creador, publico, agrupacion, dificultad, duracion_estimada,
                 duracion_segundos, desnivel_positivo, desnivel_negativo, contador_subidas, contador_bajadas,
                 conectividad, codigo, fecha_hora_inicio, fecha_hora_fin, fecha_registro_nube, datos_encriptados,
                 descripcion, updated_at)
            VALUES
                (@id, @nombre, @fecha, @distancia_gps, @distancia_beacons, @latitud_orig, @longitud_orig,
                 @email_creador, @telefono_creador, @publico, @agrupacion, @dificultad, @duracion_estimada,
                 @duracion_segundos, @desnivel_positivo, @desnivel_negativo, @contador_subidas, @contador_bajadas,
                 @conectividad, @codigo, @fecha_hora_inicio, @fecha_hora_fin, @fecha_registro_nube, @datos_encriptados,
                 @descripcion, @updated_at)
            ON CONFLICT(id) DO UPDATE SET
                nombre = excluded.nombre,
                fecha = excluded.fecha,
                distancia_gps = excluded.distancia_gps,
                distancia_beacons = excluded.distancia_beacons,
                latitud_orig = excluded.latitud_orig,
                longitud_orig = excluded.longitud_orig,
                email_creador = excluded.email_creador,
                telefono_creador = excluded.telefono_creador,
                publico = excluded.publico,
                agrupacion = excluded.agrupacion,
                dificultad = excluded.dificultad,
                duracion_estimada = excluded.duracion_estimada,
                duracion_segundos = excluded.duracion_segundos,
                desnivel_positivo = excluded.desnivel_positivo,
                desnivel_negativo = excluded.desnivel_negativo,
                contador_subidas = excluded.contador_subidas,
                contador_bajadas = excluded.contador_bajadas,
                conectividad = excluded.conectividad,
                codigo = excluded.codigo,
                fecha_hora_inicio = excluded.fecha_hora_inicio,
                fecha_hora_fin = excluded.fecha_hora_fin,
                fecha_registro_nube = excluded.fecha_registro_nube,
                datos_encriptados = COALESCE(excluded.datos_encriptados, cache_rutas.datos_encriptados),
                descripcion = excluded.descripcion,
                updated_at = excluded.updated_at,
                fupdate = excluded.fupdate;
        ";

        cmd.Parameters.AddWithValue("@id", item.Id);
        cmd.Parameters.AddWithValue("@nombre", item.Nombre ?? string.Empty);
        cmd.Parameters.AddWithValue("@fecha", (object?)item.Fecha ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@distancia_gps", (object?)item.DistanciaGps ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@distancia_beacons", (object?)item.DistanciaBeacons ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@latitud_orig", (object?)item.LatitudOrig ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@longitud_orig", (object?)item.LongitudOrig ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@email_creador", (object?)item.EmailCreador ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@telefono_creador", (object?)item.TelefonoCreador ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@publico", item.Publico ? 1 : 0);
        cmd.Parameters.AddWithValue("@agrupacion", (object?)item.Agrupacion ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@dificultad", (object?)item.DificultadCalculada ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@duracion_estimada", (object?)item.DuracionEstimada ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@duracion_segundos", (object?)item.DuracionSegundos ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@desnivel_positivo", (object?)item.DesnivelPositivo ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@desnivel_negativo", (object?)item.DesnivelNegativo ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@contador_subidas", (object?)item.ContadorSubidas ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@contador_bajadas", (object?)item.ContadorBajadas ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@conectividad", (object?)item.Conectividad ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@codigo", (object?)item.Codigo ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@fecha_hora_inicio", (object?)item.FechaHoraInicio ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@fecha_hora_fin", (object?)item.FechaHoraFin ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@fecha_registro_nube", (object?)item.FechaRegistroNube ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@datos_encriptados", (object?)item.DatosEncriptados ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@descripcion", (object?)item.Descripcion ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@updated_at", DateTime.UtcNow.ToString("o"));
        cmd.Parameters.AddWithValue("@fupdate", (object?)item.Fupdate ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync();
    }

    public async Task UpsertManyRutasAsync(IEnumerable<Ruta> items)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var transaction = conn.BeginTransaction();
        string cmdText = @"
            INSERT INTO cache_rutas
                (id, nombre, fecha, distancia_gps, distancia_beacons, latitud_orig, longitud_orig,
                 email_creador, telefono_creador, publico, agrupacion, dificultad, duracion_estimada,
                 duracion_segundos, desnivel_positivo, desnivel_negativo, contador_subidas, contador_bajadas,
                 conectividad, codigo, fecha_hora_inicio, fecha_hora_fin, fecha_registro_nube, datos_encriptados,
                 descripcion, updated_at)
            VALUES
                (@id, @nombre, @fecha, @distancia_gps, @distancia_beacons, @latitud_orig, @longitud_orig,
                 @email_creador, @telefono_creador, @publico, @agrupacion, @dificultad, @duracion_estimada,
                 @duracion_segundos, @desnivel_positivo, @desnivel_negativo, @contador_subidas, @contador_bajadas,
                 @conectividad, @codigo, @fecha_hora_inicio, @fecha_hora_fin, @fecha_registro_nube, @datos_encriptados,
                 @descripcion, @updated_at)
            ON CONFLICT(id) DO UPDATE SET
                nombre = excluded.nombre,
                fecha = excluded.fecha,
                distancia_gps = excluded.distancia_gps,
                distancia_beacons = excluded.distancia_beacons,
                latitud_orig = excluded.latitud_orig,
                longitud_orig = excluded.longitud_orig,
                email_creador = excluded.email_creador,
                telefono_creador = excluded.telefono_creador,
                publico = excluded.publico,
                agrupacion = excluded.agrupacion,
                dificultad = excluded.dificultad,
                duracion_estimada = excluded.duracion_estimada,
                duracion_segundos = excluded.duracion_segundos,
                desnivel_positivo = excluded.desnivel_positivo,
                desnivel_negativo = excluded.desnivel_negativo,
                contador_subidas = excluded.contador_subidas,
                contador_bajadas = excluded.contador_bajadas,
                conectividad = excluded.conectividad,
                codigo = excluded.codigo,
                fecha_hora_inicio = excluded.fecha_hora_inicio,
                fecha_hora_fin = excluded.fecha_hora_fin,
                fecha_registro_nube = excluded.fecha_registro_nube,
                datos_encriptados = COALESCE(excluded.datos_encriptados, cache_rutas.datos_encriptados),
                descripcion = excluded.descripcion,
                updated_at = excluded.updated_at,
                fupdate = excluded.fupdate;
        ";
        foreach (var item in items)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = cmdText;
        cmd.CommandText = @"
            INSERT INTO cache_rutas
                (id, nombre, fecha, distancia_gps, distancia_beacons, latitud_orig, longitud_orig,
                 email_creador, telefono_creador, publico, agrupacion, dificultad, duracion_estimada,
                 duracion_segundos, desnivel_positivo, desnivel_negativo, contador_subidas, contador_bajadas,
                 conectividad, codigo, fecha_hora_inicio, fecha_hora_fin, fecha_registro_nube, datos_encriptados,
                 descripcion, updated_at)
            VALUES
                (@id, @nombre, @fecha, @distancia_gps, @distancia_beacons, @latitud_orig, @longitud_orig,
                 @email_creador, @telefono_creador, @publico, @agrupacion, @dificultad, @duracion_estimada,
                 @duracion_segundos, @desnivel_positivo, @desnivel_negativo, @contador_subidas, @contador_bajadas,
                 @conectividad, @codigo, @fecha_hora_inicio, @fecha_hora_fin, @fecha_registro_nube, @datos_encriptados,
                 @descripcion, @updated_at)
            ON CONFLICT(id) DO UPDATE SET
                nombre = excluded.nombre,
                fecha = excluded.fecha,
                distancia_gps = excluded.distancia_gps,
                distancia_beacons = excluded.distancia_beacons,
                latitud_orig = excluded.latitud_orig,
                longitud_orig = excluded.longitud_orig,
                email_creador = excluded.email_creador,
                telefono_creador = excluded.telefono_creador,
                publico = excluded.publico,
                agrupacion = excluded.agrupacion,
                dificultad = excluded.dificultad,
                duracion_estimada = excluded.duracion_estimada,
                duracion_segundos = excluded.duracion_segundos,
                desnivel_positivo = excluded.desnivel_positivo,
                desnivel_negativo = excluded.desnivel_negativo,
                contador_subidas = excluded.contador_subidas,
                contador_bajadas = excluded.contador_bajadas,
                conectividad = excluded.conectividad,
                codigo = excluded.codigo,
                fecha_hora_inicio = excluded.fecha_hora_inicio,
                fecha_hora_fin = excluded.fecha_hora_fin,
                fecha_registro_nube = excluded.fecha_registro_nube,
                datos_encriptados = COALESCE(excluded.datos_encriptados, cache_rutas.datos_encriptados),
                descripcion = excluded.descripcion,
                updated_at = excluded.updated_at,
                fupdate = excluded.fupdate;
        ";

        cmd.Parameters.AddWithValue("@id", item.Id);
        cmd.Parameters.AddWithValue("@nombre", item.Nombre ?? string.Empty);
        cmd.Parameters.AddWithValue("@fecha", (object?)item.Fecha ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@distancia_gps", (object?)item.DistanciaGps ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@distancia_beacons", (object?)item.DistanciaBeacons ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@latitud_orig", (object?)item.LatitudOrig ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@longitud_orig", (object?)item.LongitudOrig ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@email_creador", (object?)item.EmailCreador ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@telefono_creador", (object?)item.TelefonoCreador ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@publico", item.Publico ? 1 : 0);
        cmd.Parameters.AddWithValue("@agrupacion", (object?)item.Agrupacion ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@dificultad", (object?)item.DificultadCalculada ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@duracion_estimada", (object?)item.DuracionEstimada ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@duracion_segundos", (object?)item.DuracionSegundos ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@desnivel_positivo", (object?)item.DesnivelPositivo ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@desnivel_negativo", (object?)item.DesnivelNegativo ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@contador_subidas", (object?)item.ContadorSubidas ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@contador_bajadas", (object?)item.ContadorBajadas ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@conectividad", (object?)item.Conectividad ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@codigo", (object?)item.Codigo ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@fecha_hora_inicio", (object?)item.FechaHoraInicio ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@fecha_hora_fin", (object?)item.FechaHoraFin ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@fecha_registro_nube", (object?)item.FechaRegistroNube ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@datos_encriptados", (object?)item.DatosEncriptados ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@descripcion", (object?)item.Descripcion ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@updated_at", DateTime.UtcNow.ToString("o"));
        cmd.Parameters.AddWithValue("@fupdate", (object?)item.Fupdate ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync();
        }
        await transaction.CommitAsync();
        await SetLastSyncTimeAsync("rutas");
    }

    public async Task DeleteRutaAsync(string id)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM cache_rutas WHERE id = @id;";
        cmd.Parameters.AddWithValue("@id", id);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task ReplaceRutasAsync(IEnumerable<Ruta> items)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();
        using var transaction = conn.BeginTransaction();

        using (var deleteCmd = conn.CreateCommand())
        {
            deleteCmd.Transaction = transaction;
            deleteCmd.CommandText = "DELETE FROM cache_rutas;";
            await deleteCmd.ExecuteNonQueryAsync();
        }

        string insertSql = @"
            INSERT INTO cache_rutas
                (id, nombre, fecha, distancia_gps, distancia_beacons, latitud_orig, longitud_orig,
                 email_creador, telefono_creador, publico, agrupacion, dificultad, duracion_estimada,
                 duracion_segundos, desnivel_positivo, desnivel_negativo, contador_subidas, contador_bajadas,
                 conectividad, codigo, fecha_hora_inicio, fecha_hora_fin, fecha_registro_nube, datos_encriptados,
                 descripcion, updated_at)
            VALUES
                (@id, @nombre, @fecha, @distancia_gps, @distancia_beacons, @latitud_orig, @longitud_orig,
                 @email_creador, @telefono_creador, @publico, @agrupacion, @dificultad, @duracion_estimada,
                 @duracion_segundos, @desnivel_positivo, @desnivel_negativo, @contador_subidas, @contador_bajadas,
                 @conectividad, @codigo, @fecha_hora_inicio, @fecha_hora_fin, @fecha_registro_nube, @datos_encriptados,
                 @descripcion, @updated_at);
        ";

        string now = DateTime.UtcNow.ToString("o");
        foreach (var item in items)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = insertSql;
            cmd.Parameters.AddWithValue("@id", item.Id);
            cmd.Parameters.AddWithValue("@nombre", item.Nombre ?? string.Empty);
            cmd.Parameters.AddWithValue("@fecha", (object?)item.Fecha ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@distancia_gps", (object?)item.DistanciaGps ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@distancia_beacons", (object?)item.DistanciaBeacons ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@latitud_orig", (object?)item.LatitudOrig ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@longitud_orig", (object?)item.LongitudOrig ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@email_creador", (object?)item.EmailCreador ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@telefono_creador", (object?)item.TelefonoCreador ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@publico", item.Publico ? 1 : 0);
            cmd.Parameters.AddWithValue("@agrupacion", (object?)item.Agrupacion ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@dificultad", (object?)item.DificultadCalculada ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@duracion_estimada", (object?)item.DuracionEstimada ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@duracion_segundos", (object?)item.DuracionSegundos ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@desnivel_positivo", (object?)item.DesnivelPositivo ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@desnivel_negativo", (object?)item.DesnivelNegativo ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@contador_subidas", (object?)item.ContadorSubidas ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@contador_bajadas", (object?)item.ContadorBajadas ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@conectividad", (object?)item.Conectividad ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@codigo", (object?)item.Codigo ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@fecha_hora_inicio", (object?)item.FechaHoraInicio ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@fecha_hora_fin", (object?)item.FechaHoraFin ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@fecha_registro_nube", (object?)item.FechaRegistroNube ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@datos_encriptados", (object?)item.DatosEncriptados ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@descripcion", (object?)item.Descripcion ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@updated_at", now);
            cmd.Parameters.AddWithValue("@fupdate", (object?)item.Fupdate ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
        await SetLastSyncTimeAsync("rutas");
    }

    // --- Agrupaciones ---
    public async Task<List<Agrupacion>> GetAgrupacionesAsync()
    {
        var list = new List<Agrupacion>();
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT id_agrupacion, nombre, descripcion, ciudad, contacto, clave, fupdate, logo,
                   responsable, telefono, email, fecha_creacion
            FROM cache_agrupaciones
            ORDER BY nombre ASC;
        ";

        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            byte[]? logoBytes = null;
            if (!reader.IsDBNull(7))
            {
                var val = reader.GetValue(7);
                if (val is byte[] b) logoBytes = b;
                else if (val is string s && !string.IsNullOrWhiteSpace(s))
                {
                    try
                    {
                        string h = s.StartsWith("\\x", StringComparison.OrdinalIgnoreCase) ? s.Substring(2) : s;
                        logoBytes = Convert.FromHexString(h);
                    }
                    catch { }
                }
            }

            list.Add(new Agrupacion
            {
                IdAgrupacion = reader.GetString(0),
                Nombre = reader.GetString(1),
                Descripcion = reader.IsDBNull(2) ? null : reader.GetString(2),
                Ciudad = reader.IsDBNull(3) ? null : reader.GetString(3),
                Contacto = reader.IsDBNull(4) ? null : reader.GetString(4),
                Clave = reader.IsDBNull(5) ? null : reader.GetString(5),
                Fupdate = reader.IsDBNull(6) ? null : reader.GetString(6),
                Logo = logoBytes,
                Responsable = reader.IsDBNull(8) ? null : reader.GetString(8),
                Telefono = reader.IsDBNull(9) ? null : reader.GetString(9),
                Email = reader.IsDBNull(10) ? null : reader.GetString(10),
                FechaCreacion = reader.IsDBNull(11) ? null : reader.GetString(11)
            });
        }
        return list;
    }

    public async Task UpsertAgrupacionAsync(Agrupacion item)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO cache_agrupaciones
                (id_agrupacion, nombre, responsable, telefono, email, fecha_creacion, descripcion, ciudad, contacto, clave, logo, updated_at, fupdate)
            VALUES
                (@id_agrupacion, @nombre, @responsable, @telefono, @email, @fecha_creacion, @descripcion, @ciudad, @contacto, @clave, @logo, @updated_at, @fupdate)
            ON CONFLICT(id_agrupacion) DO UPDATE SET
                nombre = excluded.nombre,
                responsable = excluded.responsable,
                telefono = excluded.telefono,
                email = excluded.email,
                fecha_creacion = excluded.fecha_creacion,
                descripcion = excluded.descripcion,
                ciudad = excluded.ciudad,
                contacto = excluded.contacto,
                clave = excluded.clave,
                logo = excluded.logo,
                updated_at = excluded.updated_at,
                fupdate = excluded.fupdate;
        ";

        cmd.Parameters.AddWithValue("@id_agrupacion", item.IdAgrupacion);
        cmd.Parameters.AddWithValue("@nombre", item.Nombre ?? string.Empty);
        cmd.Parameters.AddWithValue("@responsable", (object?)item.Responsable ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@telefono", (object?)item.Telefono ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@email", (object?)item.Email ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@fecha_creacion", (object?)item.FechaCreacion ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@descripcion", (object?)item.Descripcion ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ciudad", (object?)item.Ciudad ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@contacto", (object?)item.Contacto ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@clave", (object?)item.Clave ?? DBNull.Value);
        var pLogo = cmd.Parameters.Add("@logo", SqliteType.Blob);
        pLogo.Value = (object?)item.Logo ?? DBNull.Value;
        cmd.Parameters.AddWithValue("@updated_at", DateTime.UtcNow.ToString("o"));
        cmd.Parameters.AddWithValue("@fupdate", (object?)item.Fupdate ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync();
    }

    public async Task UpsertManyAgrupacionesAsync(IEnumerable<Agrupacion> items)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var transaction = conn.BeginTransaction();
        string cmdText = @"
            INSERT INTO cache_agrupaciones
                (id_agrupacion, nombre, responsable, telefono, email, fecha_creacion, descripcion, ciudad, contacto, clave, logo, updated_at, fupdate)
            VALUES
                (@id_agrupacion, @nombre, @responsable, @telefono, @email, @fecha_creacion, @descripcion, @ciudad, @contacto, @clave, @logo, @updated_at, @fupdate)
            ON CONFLICT(id_agrupacion) DO UPDATE SET
                nombre = excluded.nombre,
                responsable = excluded.responsable,
                telefono = excluded.telefono,
                email = excluded.email,
                fecha_creacion = excluded.fecha_creacion,
                descripcion = COALESCE(excluded.descripcion, cache_agrupaciones.descripcion),
                ciudad = COALESCE(excluded.ciudad, cache_agrupaciones.ciudad),
                contacto = COALESCE(excluded.contacto, cache_agrupaciones.contacto),
                clave = excluded.clave,
                logo = excluded.logo,
                updated_at = excluded.updated_at,
                fupdate = excluded.fupdate;
        ";
        foreach (var item in items)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = cmdText;

            cmd.Parameters.AddWithValue("@id_agrupacion", item.IdAgrupacion);
            cmd.Parameters.AddWithValue("@nombre", item.Nombre ?? string.Empty);
            cmd.Parameters.AddWithValue("@responsable", (object?)item.Responsable ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@telefono", (object?)item.Telefono ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@email", (object?)item.Email ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@fecha_creacion", (object?)item.FechaCreacion ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@descripcion", (object?)item.Descripcion ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@ciudad", (object?)item.Ciudad ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@contacto", (object?)item.Contacto ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@clave", (object?)item.Clave ?? DBNull.Value);
            var pLogo = cmd.Parameters.Add("@logo", SqliteType.Blob);
            pLogo.Value = (object?)item.Logo ?? DBNull.Value;
            cmd.Parameters.AddWithValue("@updated_at", DateTime.UtcNow.ToString("o"));
            cmd.Parameters.AddWithValue("@fupdate", (object?)item.Fupdate ?? DBNull.Value);

            await cmd.ExecuteNonQueryAsync();
        }
        await transaction.CommitAsync();
        await SetLastSyncTimeAsync("agrupaciones");
    }

    public async Task DeleteAgrupacionAsync(string idAgrupacion)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM cache_agrupaciones WHERE id_agrupacion = @id;";
        cmd.Parameters.AddWithValue("@id", idAgrupacion);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task ReplaceAgrupacionesAsync(IEnumerable<Agrupacion> items)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();
        using var transaction = conn.BeginTransaction();

        var localExtras = new Dictionary<string, (string? Descripcion, string? Ciudad, string? Contacto)>(StringComparer.OrdinalIgnoreCase);
        using (var readCmd = conn.CreateCommand())
        {
            readCmd.Transaction = transaction;
            readCmd.CommandText = "SELECT id_agrupacion, descripcion, ciudad, contacto FROM cache_agrupaciones;";
            using var reader = await readCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                string id = reader.GetString(0);
                string? desc = reader.IsDBNull(1) ? null : reader.GetString(1);
                string? ciudad = reader.IsDBNull(2) ? null : reader.GetString(2);
                string? contacto = reader.IsDBNull(3) ? null : reader.GetString(3);
                localExtras[id] = (desc, ciudad, contacto);
            }
        }

        using (var deleteCmd = conn.CreateCommand())
        {
            deleteCmd.Transaction = transaction;
            deleteCmd.CommandText = "DELETE FROM cache_agrupaciones;";
            await deleteCmd.ExecuteNonQueryAsync();
        }

        string insertSql = @"
            INSERT INTO cache_agrupaciones
                (id_agrupacion, nombre, responsable, telefono, email, fecha_creacion, descripcion, ciudad, contacto, clave, logo, updated_at, fupdate)
            VALUES
                (@id_agrupacion, @nombre, @responsable, @telefono, @email, @fecha_creacion, @descripcion, @ciudad, @contacto, @clave, @logo, @updated_at, @fupdate);
        ";

        string now = DateTime.UtcNow.ToString("o");
        foreach (var item in items)
        {
            localExtras.TryGetValue(item.IdAgrupacion, out var extra);
            using var cmd = conn.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = insertSql;
            cmd.Parameters.AddWithValue("@id_agrupacion", item.IdAgrupacion);
            cmd.Parameters.AddWithValue("@nombre", item.Nombre ?? string.Empty);
            cmd.Parameters.AddWithValue("@responsable", (object?)item.Responsable ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@telefono", (object?)item.Telefono ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@email", (object?)item.Email ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@fecha_creacion", (object?)item.FechaCreacion ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@descripcion", (object?)(item.Descripcion ?? extra.Descripcion) ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@ciudad", (object?)(item.Ciudad ?? extra.Ciudad) ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@contacto", (object?)(item.Contacto ?? extra.Contacto) ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@clave", (object?)item.Clave ?? DBNull.Value);
            var pLogo = cmd.Parameters.Add("@logo", SqliteType.Blob);
            pLogo.Value = (object?)item.Logo ?? DBNull.Value;
            cmd.Parameters.AddWithValue("@updated_at", now);
            cmd.Parameters.AddWithValue("@fupdate", (object?)item.Fupdate ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
        await SetLastSyncTimeAsync("agrupaciones");
    }

    // --- Invitaciones ---
    public async Task<List<InvitacionRuta>> GetInvitacionesAsync()
    {
        var list = new List<InvitacionRuta>();
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT id_invitacion, titulo, id_ruta, fecha_salida, punto_encuentro,
                   id_agrupacion, email_organizador, cupo_maximo, estado, telefono, fupdate
            FROM cache_invitaciones
            ORDER BY fecha_salida ASC;
        ";

        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new InvitacionRuta
            {
                IdInvitacion = reader.GetString(0),
                Titulo = reader.GetString(1),
                IdRuta = reader.IsDBNull(2) ? null : reader.GetString(2),
                FechaSalida = reader.IsDBNull(3) ? null : reader.GetString(3),
                PuntoEncuentro = reader.IsDBNull(4) ? null : reader.GetString(4),
                IdAgrupacion = reader.IsDBNull(5) ? null : reader.GetString(5),
                EmailOrganizador = reader.IsDBNull(6) ? null : reader.GetString(6),
                CupoMaximo = reader.IsDBNull(7) ? null : reader.GetInt32(7),
                Estado = reader.IsDBNull(8) ? "Activa" : reader.GetString(8),
                Telefono = reader.IsDBNull(9) ? null : reader.GetString(9),
                Fupdate = reader.IsDBNull(10) ? null : reader.GetString(10)
            });
        }
        return list;
    }

    public async Task UpsertInvitacionAsync(InvitacionRuta item)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO cache_invitaciones
                (id_invitacion, titulo, id_ruta, fecha_salida, punto_encuentro,
                 id_agrupacion, email_organizador, cupo_maximo, estado, telefono, updated_at)
            VALUES
                (@id_invitacion, @titulo, @id_ruta, @fecha_salida, @punto_encuentro,
                 @id_agrupacion, @email_organizador, @cupo_maximo, @estado, @telefono, @updated_at)
            ON CONFLICT(id_invitacion) DO UPDATE SET
                titulo = excluded.titulo,
                id_ruta = excluded.id_ruta,
                fecha_salida = excluded.fecha_salida,
                punto_encuentro = excluded.punto_encuentro,
                id_agrupacion = excluded.id_agrupacion,
                email_organizador = excluded.email_organizador,
                cupo_maximo = excluded.cupo_maximo,
                estado = excluded.estado,
                telefono = excluded.telefono,
                updated_at = excluded.updated_at,
                fupdate = excluded.fupdate;
        ";

        cmd.Parameters.AddWithValue("@id_invitacion", item.IdInvitacion);
        cmd.Parameters.AddWithValue("@titulo", item.Titulo ?? string.Empty);
        cmd.Parameters.AddWithValue("@id_ruta", (object?)item.IdRuta ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@fecha_salida", (object?)item.FechaSalida ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@punto_encuentro", (object?)item.PuntoEncuentro ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@id_agrupacion", (object?)item.IdAgrupacion ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@email_organizador", (object?)item.EmailOrganizador ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@cupo_maximo", (object?)item.CupoMaximo ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@estado", (object?)item.Estado ?? "Activa");
        cmd.Parameters.AddWithValue("@telefono", (object?)item.Telefono ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@updated_at", DateTime.UtcNow.ToString("o"));
        cmd.Parameters.AddWithValue("@fupdate", (object?)item.Fupdate ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync();
    }

    public async Task UpsertManyInvitacionesAsync(IEnumerable<InvitacionRuta> items)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var transaction = conn.BeginTransaction();
        string cmdText = @"
            INSERT INTO cache_invitaciones
                (id_invitacion, titulo, id_ruta, fecha_salida, punto_encuentro,
                 id_agrupacion, email_organizador, cupo_maximo, estado, telefono, updated_at)
            VALUES
                (@id_invitacion, @titulo, @id_ruta, @fecha_salida, @punto_encuentro,
                 @id_agrupacion, @email_organizador, @cupo_maximo, @estado, @telefono, @updated_at)
            ON CONFLICT(id_invitacion) DO UPDATE SET
                titulo = excluded.titulo,
                id_ruta = excluded.id_ruta,
                fecha_salida = excluded.fecha_salida,
                punto_encuentro = excluded.punto_encuentro,
                id_agrupacion = excluded.id_agrupacion,
                email_organizador = excluded.email_organizador,
                cupo_maximo = excluded.cupo_maximo,
                estado = excluded.estado,
                telefono = excluded.telefono,
                updated_at = excluded.updated_at,
                fupdate = excluded.fupdate;
        ";
        foreach (var item in items)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = cmdText;
        cmd.CommandText = @"
            INSERT INTO cache_invitaciones
                (id_invitacion, titulo, id_ruta, fecha_salida, punto_encuentro,
                 id_agrupacion, email_organizador, cupo_maximo, estado, telefono, updated_at)
            VALUES
                (@id_invitacion, @titulo, @id_ruta, @fecha_salida, @punto_encuentro,
                 @id_agrupacion, @email_organizador, @cupo_maximo, @estado, @telefono, @updated_at)
            ON CONFLICT(id_invitacion) DO UPDATE SET
                titulo = excluded.titulo,
                id_ruta = excluded.id_ruta,
                fecha_salida = excluded.fecha_salida,
                punto_encuentro = excluded.punto_encuentro,
                id_agrupacion = excluded.id_agrupacion,
                email_organizador = excluded.email_organizador,
                cupo_maximo = excluded.cupo_maximo,
                estado = excluded.estado,
                telefono = excluded.telefono,
                updated_at = excluded.updated_at,
                fupdate = excluded.fupdate;
        ";

        cmd.Parameters.AddWithValue("@id_invitacion", item.IdInvitacion);
        cmd.Parameters.AddWithValue("@titulo", item.Titulo ?? string.Empty);
        cmd.Parameters.AddWithValue("@id_ruta", (object?)item.IdRuta ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@fecha_salida", (object?)item.FechaSalida ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@punto_encuentro", (object?)item.PuntoEncuentro ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@id_agrupacion", (object?)item.IdAgrupacion ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@email_organizador", (object?)item.EmailOrganizador ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@cupo_maximo", (object?)item.CupoMaximo ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@estado", (object?)item.Estado ?? "Activa");
        cmd.Parameters.AddWithValue("@telefono", (object?)item.Telefono ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@updated_at", DateTime.UtcNow.ToString("o"));
        cmd.Parameters.AddWithValue("@fupdate", (object?)item.Fupdate ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync();
        }
        await transaction.CommitAsync();
        await SetLastSyncTimeAsync("invitaciones");
    }

    public async Task DeleteInvitacionAsync(string idInvitacion)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM cache_invitaciones WHERE id_invitacion = @id;";
        cmd.Parameters.AddWithValue("@id", idInvitacion);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task ReplaceInvitacionesAsync(IEnumerable<InvitacionRuta> items)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();
        using var transaction = conn.BeginTransaction();

        using (var deleteCmd = conn.CreateCommand())
        {
            deleteCmd.Transaction = transaction;
            deleteCmd.CommandText = "DELETE FROM cache_invitaciones;";
            await deleteCmd.ExecuteNonQueryAsync();
        }

        string insertSql = @"
            INSERT INTO cache_invitaciones
                (id_invitacion, titulo, id_ruta, fecha_salida, punto_encuentro,
                 id_agrupacion, email_organizador, cupo_maximo, estado, telefono, updated_at)
            VALUES
                (@id_invitacion, @titulo, @id_ruta, @fecha_salida, @punto_encuentro,
                 @id_agrupacion, @email_organizador, @cupo_maximo, @estado, @telefono, @updated_at);
        ";

        string now = DateTime.UtcNow.ToString("o");
        foreach (var item in items)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = insertSql;
            cmd.Parameters.AddWithValue("@id_invitacion", item.IdInvitacion);
            cmd.Parameters.AddWithValue("@titulo", item.Titulo ?? string.Empty);
            cmd.Parameters.AddWithValue("@id_ruta", (object?)item.IdRuta ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@fecha_salida", (object?)item.FechaSalida ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@punto_encuentro", (object?)item.PuntoEncuentro ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@id_agrupacion", (object?)item.IdAgrupacion ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@email_organizador", (object?)item.EmailOrganizador ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@cupo_maximo", (object?)item.CupoMaximo ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@estado", (object?)item.Estado ?? "Activa");
            cmd.Parameters.AddWithValue("@telefono", (object?)item.Telefono ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@updated_at", now);
            cmd.Parameters.AddWithValue("@fupdate", (object?)item.Fupdate ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
        await SetLastSyncTimeAsync("invitaciones");
    }

    // --- Participantes ---
    public async Task<List<ParticipanteInvitacion>> GetParticipantesAsync()
    {
        var list = new List<ParticipanteInvitacion>();
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT id_invitacion, email_senderista, estado, fecha_registro, telefono_senderista, fupdate
            FROM cache_participantes
            ORDER BY id_invitacion, email_senderista;
        ";

        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new ParticipanteInvitacion
            {
                IdInvitacion = reader.GetString(0),
                EmailSenderista = reader.GetString(1),
                Estado = reader.IsDBNull(2) ? "Inscrito" : reader.GetString(2),
                FechaRegistro = reader.IsDBNull(3) ? null : reader.GetString(3),
                TelefonoSenderista = reader.IsDBNull(4) ? null : reader.GetString(4),
                Fupdate = reader.IsDBNull(5) ? null : reader.GetString(5)
            });
        }
        return list;
    }

    public async Task UpsertParticipanteAsync(ParticipanteInvitacion item)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO cache_participantes
                (id_invitacion, email_senderista, estado, fecha_registro, telefono_senderista, updated_at)
            VALUES
                (@id_invitacion, @email_senderista, @estado, @fecha_registro, @telefono_senderista, @updated_at)
            ON CONFLICT(id_invitacion, email_senderista) DO UPDATE SET
                estado = excluded.estado,
                fecha_registro = excluded.fecha_registro,
                telefono_senderista = excluded.telefono_senderista,
                updated_at = excluded.updated_at,
                fupdate = excluded.fupdate;
        ";

        cmd.Parameters.AddWithValue("@id_invitacion", item.IdInvitacion);
        cmd.Parameters.AddWithValue("@email_senderista", item.EmailSenderista);
        cmd.Parameters.AddWithValue("@estado", (object?)item.Estado ?? "Inscrito");
        cmd.Parameters.AddWithValue("@fecha_registro", (object?)item.FechaRegistro ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@telefono_senderista", (object?)item.TelefonoSenderista ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@updated_at", DateTime.UtcNow.ToString("o"));
        cmd.Parameters.AddWithValue("@fupdate", (object?)item.Fupdate ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync();
    }

    public async Task UpsertManyParticipantesAsync(IEnumerable<ParticipanteInvitacion> items)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var transaction = conn.BeginTransaction();
        string cmdText = @"
            INSERT INTO cache_participantes
                (id_invitacion, email_senderista, estado, fecha_registro, telefono_senderista, updated_at)
            VALUES
                (@id_invitacion, @email_senderista, @estado, @fecha_registro, @telefono_senderista, @updated_at)
            ON CONFLICT(id_invitacion, email_senderista) DO UPDATE SET
                estado = excluded.estado,
                fecha_registro = excluded.fecha_registro,
                telefono_senderista = excluded.telefono_senderista,
                updated_at = excluded.updated_at,
                fupdate = excluded.fupdate;
        ";
        foreach (var item in items)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = cmdText;
        cmd.CommandText = @"
            INSERT INTO cache_participantes
                (id_invitacion, email_senderista, estado, fecha_registro, telefono_senderista, updated_at)
            VALUES
                (@id_invitacion, @email_senderista, @estado, @fecha_registro, @telefono_senderista, @updated_at)
            ON CONFLICT(id_invitacion, email_senderista) DO UPDATE SET
                estado = excluded.estado,
                fecha_registro = excluded.fecha_registro,
                telefono_senderista = excluded.telefono_senderista,
                updated_at = excluded.updated_at,
                fupdate = excluded.fupdate;
        ";

        cmd.Parameters.AddWithValue("@id_invitacion", item.IdInvitacion);
        cmd.Parameters.AddWithValue("@email_senderista", item.EmailSenderista);
        cmd.Parameters.AddWithValue("@estado", (object?)item.Estado ?? "Inscrito");
        cmd.Parameters.AddWithValue("@fecha_registro", (object?)item.FechaRegistro ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@telefono_senderista", (object?)item.TelefonoSenderista ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@updated_at", DateTime.UtcNow.ToString("o"));
        cmd.Parameters.AddWithValue("@fupdate", (object?)item.Fupdate ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync();
        }
        await transaction.CommitAsync();
        await SetLastSyncTimeAsync("participantes");
    }

    public async Task DeleteParticipanteAsync(string idInvitacion, string emailSenderista)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM cache_participantes WHERE id_invitacion = @id AND email_senderista = @email;";
        cmd.Parameters.AddWithValue("@id", idInvitacion);
        cmd.Parameters.AddWithValue("@email", emailSenderista);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task ReplaceParticipantesAsync(IEnumerable<ParticipanteInvitacion> items)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();
        using var transaction = conn.BeginTransaction();

        using (var deleteCmd = conn.CreateCommand())
        {
            deleteCmd.Transaction = transaction;
            deleteCmd.CommandText = "DELETE FROM cache_participantes;";
            await deleteCmd.ExecuteNonQueryAsync();
        }

        string insertSql = @"
            INSERT INTO cache_participantes
                (id_invitacion, email_senderista, estado, fecha_registro, telefono_senderista, updated_at)
            VALUES
                (@id_invitacion, @email_senderista, @estado, @fecha_registro, @telefono_senderista, @updated_at);
        ";

        string now = DateTime.UtcNow.ToString("o");
        foreach (var item in items)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = insertSql;
            cmd.Parameters.AddWithValue("@id_invitacion", item.IdInvitacion);
            cmd.Parameters.AddWithValue("@email_senderista", item.EmailSenderista);
            cmd.Parameters.AddWithValue("@estado", (object?)item.Estado ?? "Inscrito");
            cmd.Parameters.AddWithValue("@fecha_registro", (object?)item.FechaRegistro ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@telefono_senderista", (object?)item.TelefonoSenderista ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@updated_at", now);
            cmd.Parameters.AddWithValue("@fupdate", (object?)item.Fupdate ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
        await SetLastSyncTimeAsync("participantes");
    }

    // --- Frases Dificultad ---
    public async Task<List<FraseDificultad>> GetFrasesDificultadAsync()
    {
        var list = new List<FraseDificultad>();
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT id, dificultad, frase, autor, activa, fupdate
            FROM cache_frases_dificultad
            ORDER BY dificultad, id;
        ";

        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new FraseDificultad
            {
                Id = reader.GetString(0),
                Dificultad = reader.GetString(1),
                Frase = reader.GetString(2),
                Autor = reader.IsDBNull(3) ? null : reader.GetString(3),
                Activa = reader.GetInt32(4) != 0,
                Fupdate = reader.IsDBNull(5) ? null : reader.GetString(5)
            });
        }
        return list;
    }

    public async Task UpsertFraseDificultadAsync(FraseDificultad item)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO cache_frases_dificultad
                (id, dificultad, frase, autor, activa, updated_at)
            VALUES
                (@id, @dificultad, @frase, @autor, @activa, @updated_at)
            ON CONFLICT(id) DO UPDATE SET
                dificultad = excluded.dificultad,
                frase = excluded.frase,
                autor = excluded.autor,
                activa = excluded.activa,
                updated_at = excluded.updated_at,
                fupdate = excluded.fupdate;
        ";

        cmd.Parameters.AddWithValue("@id", item.Id);
        cmd.Parameters.AddWithValue("@dificultad", item.Dificultad ?? "Moderada");
        cmd.Parameters.AddWithValue("@frase", item.Frase ?? string.Empty);
        cmd.Parameters.AddWithValue("@autor", (object?)item.Autor ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@activa", item.Activa ? 1 : 0);
        cmd.Parameters.AddWithValue("@updated_at", DateTime.UtcNow.ToString("o"));
        cmd.Parameters.AddWithValue("@fupdate", (object?)item.Fupdate ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync();
    }

    public async Task UpsertManyfrases_dificultadAsync(IEnumerable<FraseDificultad> items)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var transaction = conn.BeginTransaction();
        string cmdText = @"
            INSERT INTO cache_frases_dificultad
                (id, dificultad, frase, autor, activa, updated_at)
            VALUES
                (@id, @dificultad, @frase, @autor, @activa, @updated_at)
            ON CONFLICT(id) DO UPDATE SET
                dificultad = excluded.dificultad,
                frase = excluded.frase,
                autor = excluded.autor,
                activa = excluded.activa,
                updated_at = excluded.updated_at,
                fupdate = excluded.fupdate;
        ";
        foreach (var item in items)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = cmdText;
        cmd.CommandText = @"
            INSERT INTO cache_frases_dificultad
                (id, dificultad, frase, autor, activa, updated_at)
            VALUES
                (@id, @dificultad, @frase, @autor, @activa, @updated_at)
            ON CONFLICT(id) DO UPDATE SET
                dificultad = excluded.dificultad,
                frase = excluded.frase,
                autor = excluded.autor,
                activa = excluded.activa,
                updated_at = excluded.updated_at,
                fupdate = excluded.fupdate;
        ";

        cmd.Parameters.AddWithValue("@id", item.Id);
        cmd.Parameters.AddWithValue("@dificultad", item.Dificultad ?? "Moderada");
        cmd.Parameters.AddWithValue("@frase", item.Frase ?? string.Empty);
        cmd.Parameters.AddWithValue("@autor", (object?)item.Autor ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@activa", item.Activa ? 1 : 0);
        cmd.Parameters.AddWithValue("@updated_at", DateTime.UtcNow.ToString("o"));
        cmd.Parameters.AddWithValue("@fupdate", (object?)item.Fupdate ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync();
        }
        await transaction.CommitAsync();
        await SetLastSyncTimeAsync("frases_dificultad");
    }

    public async Task DeleteFraseDificultadAsync(string id)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM cache_frases_dificultad WHERE id = @id;";
        cmd.Parameters.AddWithValue("@id", id);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task ReplaceFrasesDificultadAsync(IEnumerable<FraseDificultad> items)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();
        using var transaction = conn.BeginTransaction();

        using (var deleteCmd = conn.CreateCommand())
        {
            deleteCmd.Transaction = transaction;
            deleteCmd.CommandText = "DELETE FROM cache_frases_dificultad;";
            await deleteCmd.ExecuteNonQueryAsync();
        }

        string insertSql = @"
            INSERT INTO cache_frases_dificultad
                (id, dificultad, frase, autor, activa, updated_at)
            VALUES
                (@id, @dificultad, @frase, @autor, @activa, @updated_at);
        ";

        string now = DateTime.UtcNow.ToString("o");
        foreach (var item in items)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = insertSql;
            cmd.Parameters.AddWithValue("@id", item.Id);
            cmd.Parameters.AddWithValue("@dificultad", item.Dificultad ?? "Moderada");
            cmd.Parameters.AddWithValue("@frase", item.Frase ?? string.Empty);
            cmd.Parameters.AddWithValue("@autor", (object?)item.Autor ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@activa", item.Activa ? 1 : 0);
            cmd.Parameters.AddWithValue("@updated_at", now);
            cmd.Parameters.AddWithValue("@fupdate", (object?)item.Fupdate ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
        await SetLastSyncTimeAsync("frases_dificultad");
    }

    // --- Requisitos Senderismo ---
    public async Task<List<RequisitoSenderismo>> GetRequisitosSenderismoAsync()
    {
        var list = new List<RequisitoSenderismo>();
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT id, nivel_codigo, nivel_nombre, descripcion_terreno, equipo_requerido, fupdate
            FROM cache_requisitos_senderismo
            ORDER BY CAST(id AS INTEGER) ASC, id ASC;
        ";

        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new RequisitoSenderismo
            {
                Id = reader.GetString(0),
                NivelCodigo = reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                NivelNombre = reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                DescripcionTerreno = reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
                EquipoRequerido = reader.IsDBNull(4) ? string.Empty : reader.GetString(4),
                Fupdate = reader.IsDBNull(5) ? null : reader.GetString(5)
            });
        }
        return list;
    }

    public async Task UpsertRequisitoSenderismoAsync(RequisitoSenderismo item)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO cache_requisitos_senderismo
                (id, nivel_codigo, nivel_nombre, descripcion_terreno, equipo_requerido, updated_at, fupdate)
            VALUES
                (@id, @nivel_codigo, @nivel_nombre, @descripcion_terreno, @equipo_requerido, @updated_at, @fupdate)
            ON CONFLICT(id) DO UPDATE SET
                nivel_codigo = excluded.nivel_codigo,
                nivel_nombre = excluded.nivel_nombre,
                descripcion_terreno = excluded.descripcion_terreno,
                equipo_requerido = excluded.equipo_requerido,
                updated_at = excluded.updated_at,
                fupdate = excluded.fupdate;
        ";

        cmd.Parameters.AddWithValue("@id", item.Id);
        cmd.Parameters.AddWithValue("@nivel_codigo", item.NivelCodigo ?? string.Empty);
        cmd.Parameters.AddWithValue("@nivel_nombre", item.NivelNombre ?? string.Empty);
        cmd.Parameters.AddWithValue("@descripcion_terreno", item.DescripcionTerreno ?? string.Empty);
        cmd.Parameters.AddWithValue("@equipo_requerido", item.EquipoRequerido ?? string.Empty);
        cmd.Parameters.AddWithValue("@updated_at", DateTime.UtcNow.ToString("o"));
        cmd.Parameters.AddWithValue("@fupdate", (object?)item.Fupdate ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync();
    }

    public Task UpsertManyrequisitos_senderismoAsync(IEnumerable<RequisitoSenderismo> items)
        => UpsertManyRequisitosSenderismoAsync(items);

    public async Task DeleteRequisitoSenderismoAsync(string id)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM cache_requisitos_senderismo WHERE id = @id;";
        cmd.Parameters.AddWithValue("@id", id);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task ReplaceRequisitosSenderismoAsync(IEnumerable<RequisitoSenderismo> items)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();
        using var transaction = conn.BeginTransaction();

        using (var deleteCmd = conn.CreateCommand())
        {
            deleteCmd.Transaction = transaction;
            deleteCmd.CommandText = "DELETE FROM cache_requisitos_senderismo;";
            await deleteCmd.ExecuteNonQueryAsync();
        }

        string insertSql = @"
            INSERT INTO cache_requisitos_senderismo
                (id, nivel_codigo, nivel_nombre, descripcion_terreno, equipo_requerido, updated_at, fupdate)
            VALUES
                (@id, @nivel_codigo, @nivel_nombre, @descripcion_terreno, @equipo_requerido, @updated_at, @fupdate);
        ";

        string now = DateTime.UtcNow.ToString("o");
        foreach (var item in items)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = insertSql;
            cmd.Parameters.AddWithValue("@id", item.Id);
            cmd.Parameters.AddWithValue("@nivel_codigo", item.NivelCodigo ?? string.Empty);
            cmd.Parameters.AddWithValue("@nivel_nombre", item.NivelNombre ?? string.Empty);
            cmd.Parameters.AddWithValue("@descripcion_terreno", item.DescripcionTerreno ?? string.Empty);
            cmd.Parameters.AddWithValue("@equipo_requerido", item.EquipoRequerido ?? string.Empty);
            cmd.Parameters.AddWithValue("@updated_at", now);
            cmd.Parameters.AddWithValue("@fupdate", (object?)item.Fupdate ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
        await SetLastSyncTimeAsync("requisitos_senderismo");
    }

public async Task UpsertManyFrasesDificultadAsync(IEnumerable<FraseDificultad> items)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var transaction = conn.BeginTransaction();
        string cmdText = @"
            INSERT INTO cache_frases_dificultad
                (id, dificultad, frase, autor, activa, updated_at)
            VALUES
                (@id, @dificultad, @frase, @autor, @activa, @updated_at)
            ON CONFLICT(id) DO UPDATE SET
                dificultad = excluded.dificultad,
                frase = excluded.frase,
                autor = excluded.autor,
                activa = excluded.activa,
                updated_at = excluded.updated_at,
                fupdate = excluded.fupdate;
        ";
        foreach (var item in items)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = cmdText;
            cmd.Parameters.AddWithValue("@id", item.Id);
            cmd.Parameters.AddWithValue("@dificultad", item.Dificultad ?? "Moderada");
            cmd.Parameters.AddWithValue("@frase", item.Frase ?? string.Empty);
            cmd.Parameters.AddWithValue("@autor", (object?)item.Autor ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@activa", item.Activa ? 1 : 0);
            cmd.Parameters.AddWithValue("@updated_at", DateTime.UtcNow.ToString("o"));
            cmd.Parameters.AddWithValue("@fupdate", (object?)item.Fupdate ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
        }
        await transaction.CommitAsync();
        await SetLastSyncTimeAsync("frases_dificultad");
    }

public async Task UpsertManyRequisitosSenderismoAsync(IEnumerable<RequisitoSenderismo> items)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var transaction = conn.BeginTransaction();
        string cmdText = @"
            INSERT INTO cache_requisitos_senderismo
                (id, nivel_codigo, nivel_nombre, descripcion_terreno, equipo_requerido, updated_at, fupdate)
            VALUES
                (@id, @nivel_codigo, @nivel_nombre, @descripcion_terreno, @equipo_requerido, @updated_at, @fupdate)
            ON CONFLICT(id) DO UPDATE SET
                nivel_codigo = excluded.nivel_codigo,
                nivel_nombre = excluded.nivel_nombre,
                descripcion_terreno = excluded.descripcion_terreno,
                equipo_requerido = excluded.equipo_requerido,
                updated_at = excluded.updated_at,
                fupdate = excluded.fupdate;
        ";
        foreach (var item in items)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = cmdText;
            cmd.Parameters.AddWithValue("@id", item.Id);
            cmd.Parameters.AddWithValue("@nivel_codigo", item.NivelCodigo ?? string.Empty);
            cmd.Parameters.AddWithValue("@nivel_nombre", item.NivelNombre ?? string.Empty);
            cmd.Parameters.AddWithValue("@descripcion_terreno", item.DescripcionTerreno ?? string.Empty);
            cmd.Parameters.AddWithValue("@equipo_requerido", item.EquipoRequerido ?? string.Empty);
            cmd.Parameters.AddWithValue("@updated_at", DateTime.UtcNow.ToString("o"));
            cmd.Parameters.AddWithValue("@fupdate", (object?)item.Fupdate ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
        }
        await transaction.CommitAsync();
        await SetLastSyncTimeAsync("requisitos_senderismo");
    }

    // --- Reportes de Falta ---
    public async Task<List<ReporteFalta>> GetReportesFaltaAsync()
    {
        var list = new List<ReporteFalta>();
        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT id_reporte, folio, reportante_nombre, reportante_email, reportante_telefono,
                   es_propietario_terreno, origen, fecha_descubrimiento, id_agrupacion_referencia,
                   agrupacion_referencia, ruta_referencia, punto_referencia, tipo_falta,
                   descripcion_falta, accion_solicitada, evidencia_imagen, estado, prioridad,
                   id_ruta_investigada, id_agrupacion_investigada, email_infractor,
                   punto_indice_investigado, accion_aplicada, notas_investigacion, atendido_por,
                   notificado_email, fecha_notificacion, fecha_registro, fecha_atencion,
                   fecha_solucion, fupdate
            FROM cache_reportes_falta
            ORDER BY id_reporte DESC;
        ";

        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            byte[]? evidenciaBytes = null;
            if (!reader.IsDBNull(15))
            {
                var val = reader.GetValue(15);
                if (val is byte[] b) evidenciaBytes = b;
            }

            list.Add(new ReporteFalta
            {
                IdReporte = reader.GetInt64(0),
                Folio = reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                ReportanteNombre = reader.IsDBNull(2) ? null : reader.GetString(2),
                ReportanteEmail = reader.IsDBNull(3) ? null : reader.GetString(3),
                ReportanteTelefono = reader.IsDBNull(4) ? null : reader.GetString(4),
                EsPropietarioTerreno = !reader.IsDBNull(5) && reader.GetInt32(5) != 0,
                Origen = reader.IsDBNull(6) ? "WEB" : reader.GetString(6),
                FechaDescubrimiento = reader.IsDBNull(7) ? null : reader.GetString(7),
                IdAgrupacionReferencia = reader.IsDBNull(8) ? null : reader.GetString(8),
                AgrupacionReferencia = reader.IsDBNull(9) ? null : reader.GetString(9),
                RutaReferencia = reader.IsDBNull(10) ? null : reader.GetString(10),
                PuntoReferencia = reader.IsDBNull(11) ? null : reader.GetString(11),
                TipoFalta = reader.IsDBNull(12) ? null : reader.GetString(12),
                DescripcionFalta = reader.IsDBNull(13) ? null : reader.GetString(13),
                AccionSolicitada = reader.IsDBNull(14) ? null : reader.GetString(14),
                EvidenciaImagen = evidenciaBytes,
                Estado = reader.IsDBNull(16) ? "R" : reader.GetString(16),
                Prioridad = reader.IsDBNull(17) ? "NORMAL" : reader.GetString(17),
                IdRutaInvestigada = reader.IsDBNull(18) ? null : reader.GetString(18),
                IdAgrupacionInvestigada = reader.IsDBNull(19) ? null : reader.GetString(19),
                EmailInfractor = reader.IsDBNull(20) ? null : reader.GetString(20),
                PuntoIndiceInvestigado = reader.IsDBNull(21) ? null : reader.GetInt32(21),
                AccionAplicada = reader.IsDBNull(22) ? null : reader.GetString(22),
                NotasInvestigacion = reader.IsDBNull(23) ? null : reader.GetString(23),
                AtendidoPor = reader.IsDBNull(24) ? null : reader.GetString(24),
                NotificadoEmail = !reader.IsDBNull(25) && reader.GetInt32(25) != 0,
                FechaNotificacion = reader.IsDBNull(26) ? null : reader.GetString(26),
                FechaRegistro = reader.IsDBNull(27) ? null : reader.GetString(27),
                FechaAtencion = reader.IsDBNull(28) ? null : reader.GetString(28),
                FechaSolucion = reader.IsDBNull(29) ? null : reader.GetString(29),
                Fupdate = reader.IsDBNull(30) ? null : reader.GetString(30)
            });
        }
        return list;
    }

    private const string UpsertReporteFaltaSql = @"
        INSERT INTO cache_reportes_falta
            (id_reporte, folio, reportante_nombre, reportante_email, reportante_telefono,
             es_propietario_terreno, origen, fecha_descubrimiento, id_agrupacion_referencia,
             agrupacion_referencia, ruta_referencia, punto_referencia, tipo_falta,
             descripcion_falta, accion_solicitada, evidencia_imagen, estado, prioridad,
             id_ruta_investigada, id_agrupacion_investigada, email_infractor,
             punto_indice_investigado, accion_aplicada, notas_investigacion, atendido_por,
             notificado_email, fecha_notificacion, fecha_registro, fecha_atencion,
             fecha_solucion, updated_at, fupdate)
        VALUES
            (@id_reporte, @folio, @reportante_nombre, @reportante_email, @reportante_telefono,
             @es_propietario_terreno, @origen, @fecha_descubrimiento, @id_agrupacion_referencia,
             @agrupacion_referencia, @ruta_referencia, @punto_referencia, @tipo_falta,
             @descripcion_falta, @accion_solicitada, @evidencia_imagen, @estado, @prioridad,
             @id_ruta_investigada, @id_agrupacion_investigada, @email_infractor,
             @punto_indice_investigado, @accion_aplicada, @notas_investigacion, @atendido_por,
             @notificado_email, @fecha_notificacion, @fecha_registro, @fecha_atencion,
             @fecha_solucion, @updated_at, @fupdate)
        ON CONFLICT(id_reporte) DO UPDATE SET
            folio = excluded.folio,
            reportante_nombre = excluded.reportante_nombre,
            reportante_email = excluded.reportante_email,
            reportante_telefono = excluded.reportante_telefono,
            es_propietario_terreno = excluded.es_propietario_terreno,
            origen = excluded.origen,
            fecha_descubrimiento = excluded.fecha_descubrimiento,
            id_agrupacion_referencia = excluded.id_agrupacion_referencia,
            agrupacion_referencia = excluded.agrupacion_referencia,
            ruta_referencia = excluded.ruta_referencia,
            punto_referencia = excluded.punto_referencia,
            tipo_falta = excluded.tipo_falta,
            descripcion_falta = excluded.descripcion_falta,
            accion_solicitada = excluded.accion_solicitada,
            evidencia_imagen = COALESCE(excluded.evidencia_imagen, cache_reportes_falta.evidencia_imagen),
            estado = excluded.estado,
            prioridad = excluded.prioridad,
            id_ruta_investigada = excluded.id_ruta_investigada,
            id_agrupacion_investigada = excluded.id_agrupacion_investigada,
            email_infractor = excluded.email_infractor,
            punto_indice_investigado = excluded.punto_indice_investigado,
            accion_aplicada = excluded.accion_aplicada,
            notas_investigacion = excluded.notas_investigacion,
            atendido_por = excluded.atendido_por,
            notificado_email = excluded.notificado_email,
            fecha_notificacion = excluded.fecha_notificacion,
            fecha_registro = excluded.fecha_registro,
            fecha_atencion = excluded.fecha_atencion,
            fecha_solucion = excluded.fecha_solucion,
            updated_at = excluded.updated_at,
            fupdate = excluded.fupdate;
    ";

    private static void BindReporteFaltaParameters(SqliteCommand cmd, ReporteFalta item, string now)
    {
        cmd.Parameters.AddWithValue("@id_reporte", item.IdReporte);
        cmd.Parameters.AddWithValue("@folio", item.Folio ?? string.Empty);
        cmd.Parameters.AddWithValue("@reportante_nombre", (object?)item.ReportanteNombre ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@reportante_email", (object?)item.ReportanteEmail ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@reportante_telefono", (object?)item.ReportanteTelefono ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@es_propietario_terreno", item.EsPropietarioTerreno ? 1 : 0);
        cmd.Parameters.AddWithValue("@origen", (object?)item.Origen ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@fecha_descubrimiento", (object?)item.FechaDescubrimiento ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@id_agrupacion_referencia", (object?)item.IdAgrupacionReferencia ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@agrupacion_referencia", (object?)item.AgrupacionReferencia ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ruta_referencia", (object?)item.RutaReferencia ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@punto_referencia", (object?)item.PuntoReferencia ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@tipo_falta", (object?)item.TipoFalta ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@descripcion_falta", (object?)item.DescripcionFalta ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@accion_solicitada", (object?)item.AccionSolicitada ?? DBNull.Value);
        var pImg = cmd.Parameters.Add("@evidencia_imagen", SqliteType.Blob);
        pImg.Value = (object?)item.EvidenciaImagen ?? DBNull.Value;
        cmd.Parameters.AddWithValue("@estado", string.IsNullOrWhiteSpace(item.Estado) ? "R" : item.Estado);
        cmd.Parameters.AddWithValue("@prioridad", string.IsNullOrWhiteSpace(item.Prioridad) ? "NORMAL" : item.Prioridad);
        cmd.Parameters.AddWithValue("@id_ruta_investigada", (object?)item.IdRutaInvestigada ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@id_agrupacion_investigada", (object?)item.IdAgrupacionInvestigada ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@email_infractor", (object?)item.EmailInfractor ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@punto_indice_investigado", (object?)item.PuntoIndiceInvestigado ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@accion_aplicada", (object?)item.AccionAplicada ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@notas_investigacion", (object?)item.NotasInvestigacion ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@atendido_por", (object?)item.AtendidoPor ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@notificado_email", item.NotificadoEmail ? 1 : 0);
        cmd.Parameters.AddWithValue("@fecha_notificacion", (object?)item.FechaNotificacion ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@fecha_registro", (object?)item.FechaRegistro ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@fecha_atencion", (object?)item.FechaAtencion ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@fecha_solucion", (object?)item.FechaSolucion ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@updated_at", now);
        cmd.Parameters.AddWithValue("@fupdate", (object?)item.Fupdate ?? DBNull.Value);
    }

    public async Task UpsertReporteFaltaAsync(ReporteFalta item)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = UpsertReporteFaltaSql;
        BindReporteFaltaParameters(cmd, item, DateTime.UtcNow.ToString("o"));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task UpsertManyReportesFaltaAsync(IEnumerable<ReporteFalta> items)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();
        using var transaction = conn.BeginTransaction();
        string now = DateTime.UtcNow.ToString("o");
        foreach (var item in items)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = UpsertReporteFaltaSql;
            BindReporteFaltaParameters(cmd, item, now);
            await cmd.ExecuteNonQueryAsync();
        }
        await transaction.CommitAsync();
        await SetLastSyncTimeAsync("reporte_falta");
    }

    public async Task DeleteReporteFaltaAsync(long idReporte)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM cache_reportes_falta WHERE id_reporte = @id;";
        cmd.Parameters.AddWithValue("@id", idReporte);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task ReplaceReportesFaltaAsync(IEnumerable<ReporteFalta> items)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync();
        using var transaction = conn.BeginTransaction();

        using (var del = conn.CreateCommand())
        {
            del.Transaction = transaction;
            del.CommandText = "DELETE FROM cache_reportes_falta;";
            await del.ExecuteNonQueryAsync();
        }

        string now = DateTime.UtcNow.ToString("o");
        foreach (var item in items)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = UpsertReporteFaltaSql;
            BindReporteFaltaParameters(cmd, item, now);
            await cmd.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
        await SetLastSyncTimeAsync("reporte_falta");
    }

    // --- Local Login Aliases & Preferences (solo equipo local, nunca borrados al sincronizar) ---
    public async Task<string?> ResolveEmailByAliasAsync(string alias)
    {
        if (string.IsNullOrWhiteSpace(alias))
            return null;

        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT email FROM local_user_aliases WHERE alias = @alias COLLATE NOCASE LIMIT 1;";
        cmd.Parameters.AddWithValue("@alias", alias.Trim());
        var result = await cmd.ExecuteScalarAsync();
        return result as string;
    }

    public async Task<string?> GetAliasByEmailAsync(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return null;

        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT alias FROM local_user_aliases WHERE email = @email COLLATE NOCASE LIMIT 1;";
        cmd.Parameters.AddWithValue("@email", email.Trim());
        var result = await cmd.ExecuteScalarAsync();
        return result as string;
    }

    public async Task<(bool Success, string Message)> SaveAliasForEmailAsync(string email, string alias)
    {
        email = (email ?? string.Empty).Trim();
        alias = (alias ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(email))
            return (false, "No hay correo activo en la sesión.");

        using var conn = CreateConnection();
        await conn.OpenAsync();
        using var transaction = conn.BeginTransaction();

        // Verificar si otro correo ya usa ese alias en este equipo
        using (var checkCmd = conn.CreateCommand())
        {
            checkCmd.Transaction = transaction;
            checkCmd.CommandText = "SELECT email FROM local_user_aliases WHERE alias = @alias COLLATE NOCASE LIMIT 1;";
            checkCmd.Parameters.AddWithValue("@alias", alias);
            var existingOwner = await checkCmd.ExecuteScalarAsync() as string;
            if (!string.IsNullOrWhiteSpace(existingOwner) &&
                !string.Equals(existingOwner, email, StringComparison.OrdinalIgnoreCase))
            {
                return (false, $"El alias '{alias}' ya está asignado a otra cuenta en este equipo.");
            }
        }

        // Eliminar alias previo del mismo correo (si cambia de alias)
        using (var delCmd = conn.CreateCommand())
        {
            delCmd.Transaction = transaction;
            delCmd.CommandText = "DELETE FROM local_user_aliases WHERE email = @email COLLATE NOCASE;";
            delCmd.Parameters.AddWithValue("@email", email);
            await delCmd.ExecuteNonQueryAsync();
        }

        using (var insCmd = conn.CreateCommand())
        {
            insCmd.Transaction = transaction;
            insCmd.CommandText = @"
                INSERT INTO local_user_aliases (alias, email, updated_at)
                VALUES (@alias, @email, @updated_at);
            ";
            insCmd.Parameters.AddWithValue("@alias", alias);
            insCmd.Parameters.AddWithValue("@email", email);
            insCmd.Parameters.AddWithValue("@updated_at", DateTime.UtcNow.ToString("o"));
            await insCmd.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
        return (true, $"Alias '{alias}' guardado en este equipo.");
    }

    public async Task DeleteAliasForEmailAsync(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return;

        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM local_user_aliases WHERE email = @email COLLATE NOCASE;";
        cmd.Parameters.AddWithValue("@email", email.Trim());
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<string?> GetLocalPrefAsync(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return null;

        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT pref_value FROM local_app_prefs WHERE pref_key = @key LIMIT 1;";
        cmd.Parameters.AddWithValue("@key", key);
        var result = await cmd.ExecuteScalarAsync();
        return result as string;
    }

    public async Task SetLocalPrefAsync(string key, string? value)
    {
        if (string.IsNullOrWhiteSpace(key))
            return;

        using var conn = CreateConnection();
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        if (value == null)
        {
            cmd.CommandText = "DELETE FROM local_app_prefs WHERE pref_key = @key;";
            cmd.Parameters.AddWithValue("@key", key);
        }
        else
        {
            cmd.CommandText = @"
                INSERT INTO local_app_prefs (pref_key, pref_value, updated_at)
                VALUES (@key, @val, @updated_at)
                ON CONFLICT(pref_key) DO UPDATE SET
                    pref_value = excluded.pref_value,
                    updated_at = excluded.updated_at;
            ";
            cmd.Parameters.AddWithValue("@key", key);
            cmd.Parameters.AddWithValue("@val", value);
            cmd.Parameters.AddWithValue("@updated_at", DateTime.UtcNow.ToString("o"));
        }
        await cmd.ExecuteNonQueryAsync();
    }

}







