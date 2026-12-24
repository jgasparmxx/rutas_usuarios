using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AdministracionSenderistas.Models;

namespace AdministracionSenderistas.Services;

public class AuthService : IAuthService
{
    private readonly IJwtService _jwtService;
    private readonly ISqliteCacheService _cacheService;
    private readonly IPostgrestApiClient _apiClient;

    public UserSession? CurrentSession { get; private set; }

    public AuthService(
        IJwtService jwtService,
        ISqliteCacheService cacheService,
        IPostgrestApiClient apiClient)
    {
        _jwtService = jwtService;
        _cacheService = cacheService;
        _apiClient = apiClient;
    }

    public async Task<(bool Success, string Message, UserSession? Session)> LoginAsync(string identifier, string password)
    {
        if (string.IsNullOrWhiteSpace(identifier) || string.IsNullOrWhiteSpace(password))
        {
            return (false, "Por favor ingrese usuario/correo y contraseña.", null);
        }

        identifier = identifier.Trim();
        password = password.Trim();

        // 1. Super Usuario Maestro (Acceso de emergencia sin vincular a un senderista de la base de datos)
        if (string.Equals(identifier, "JGRBalam", StringComparison.OrdinalIgnoreCase) &&
            (password == "Yomero" || password == "3835" || password == "9616603835"))
        {
            const string masterEmail = "jgrbalam@master.local";
            const string masterTel = "";

            string token = _jwtService.GenerateToken(masterEmail, "O", masterTel, null);

            CurrentSession = new UserSession
            {
                Username = "JGRBalam",
                Email = masterEmail,
                Telefono = masterTel,
                Role = "O",
                IdAgrupacion = null,
                Token = token,
                IsAuthenticated = true,
                IsMasterUser = true
            };

            return (true, "Bienvenido, JGRBalam.", CurrentSession);
        }

        // 2. Resolver alias local si el usuario no ingresó un correo con '@'
        string lookupEmail = identifier;
        if (!identifier.Contains('@'))
        {
            var resolvedEmail = await _cacheService.ResolveEmailByAliasAsync(identifier);
            if (!string.IsNullOrWhiteSpace(resolvedEmail))
            {
                lookupEmail = resolvedEmail.Trim();
            }
        }

        // 3. Senderistas con Rol 'O'
        // Intentar buscar en API primero, o fallback a SQLite Caché
        Senderista? senderista = null;
        try
        {
            // Usamos un token temporal de lectura para consultar
            string tempToken = _jwtService.GenerateToken(lookupEmail, "O", "", null);
            var results = await _apiClient.GetAsync<List<Senderista>>($"/senderistas?email=eq.{Uri.EscapeDataString(lookupEmail)}", tempToken);
            senderista = results?.FirstOrDefault();
        }
        catch
        {
            // Si la API falla o está offline, buscar en SQLite Cache
            var localList = await _cacheService.GetSenderistasAsync();
            senderista = localList.FirstOrDefault(s => string.Equals(s.Email, lookupEmail, StringComparison.OrdinalIgnoreCase));
        }

        if (senderista == null)
        {
            return (false, "Usuario o credenciales no encontrados.", null);
        }

        if (senderista.Bloqueado)
        {
            return (false, "La cuenta se encuentra bloqueada. Contacte a soporte.", null);
        }

        // 2. Validación estricta: Únicamente senderistas con Rol 'O' (Dueño/Superadmin) pueden acceder a esta app
        if (!string.Equals(senderista.Rol, "O", StringComparison.OrdinalIgnoreCase))
        {
            return (false, $"Acceso denegado: El usuario tiene rol '{senderista.Rol}' ({senderista.RolDescripcion}). Únicamente los usuarios con Rol 'O' (Dueño / Super Administrador) tienen autorización para este panel.", null);
        }

        // Validación de Clave: Se solicitan los últimos 4 dígitos del número de teléfono registrado del senderista
        string cleanInputPassword = new string(password.Where(char.IsDigit).ToArray());
        string cleanStoredPhone = new string((senderista.Telefono ?? string.Empty).Where(char.IsDigit).ToArray());

        bool passwordMatches = false;
        if (!string.IsNullOrEmpty(cleanStoredPhone))
        {
            string last4StoredPhone = cleanStoredPhone.Length >= 4
                ? cleanStoredPhone.Substring(cleanStoredPhone.Length - 4)
                : cleanStoredPhone;

            if (!string.IsNullOrEmpty(cleanInputPassword))
            {
                // Acepta los últimos 4 dígitos requeridos, o el teléfono completo en caso de ser ingresado
                passwordMatches = cleanInputPassword == last4StoredPhone || cleanInputPassword == cleanStoredPhone;
            }
            else
            {
                string rawPhone = senderista.Telefono?.Trim() ?? string.Empty;
                string last4Raw = rawPhone.Length >= 4 ? rawPhone.Substring(rawPhone.Length - 4) : rawPhone;
                passwordMatches = string.Equals(password, last4Raw, StringComparison.OrdinalIgnoreCase) ||
                                  string.Equals(password, rawPhone, StringComparison.OrdinalIgnoreCase);
            }
        }
        else
        {
            passwordMatches = string.Equals(password, senderista.Telefono?.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        if (!passwordMatches)
        {
            return (false, "Contraseña incorrecta.", null);
        }

        // Generar token JWT con claims del senderista
        string userToken = _jwtService.GenerateToken(
            senderista.Email,
            senderista.Rol,
            senderista.Telefono ?? string.Empty,
            senderista.IdAgrupacion);

        CurrentSession = new UserSession
        {
            Username = string.IsNullOrWhiteSpace(senderista.Nombre) ? senderista.Email : senderista.Nombre,
            Email = senderista.Email,
            Telefono = senderista.Telefono ?? string.Empty,
            Role = senderista.Rol,
            IdAgrupacion = senderista.IdAgrupacion,
            Token = userToken,
            IsAuthenticated = true
        };

        return (true, $"Bienvenido, {CurrentSession.Username}.", CurrentSession);
    }

    public void Logout()
    {
        CurrentSession = null;
    }

    public async Task<string?> GetCurrentUserAliasAsync()
    {
        if (CurrentSession == null || CurrentSession.IsMasterUser || string.IsNullOrWhiteSpace(CurrentSession.Email))
            return null;

        return await _cacheService.GetAliasByEmailAsync(CurrentSession.Email);
    }

    public async Task<(bool Success, string Message)> SaveCurrentUserAliasAsync(string alias)
    {
        if (CurrentSession == null)
            return (false, "No hay una sesión activa.");

        if (CurrentSession.IsMasterUser)
            return (false, "La cuenta maestra ya utiliza acceso corto ('JGRBalam').");

        string clean = (alias ?? string.Empty).Trim();
        if (clean.Length < 3 || clean.Length > 24)
            return (false, "El alias debe tener entre 3 y 24 caracteres.");

        if (clean.Contains('@') || clean.Any(char.IsWhiteSpace))
            return (false, "El alias no puede contener espacios ni el símbolo '@'.");

        if (!clean.All(c => char.IsLetterOrDigit(c) || c == '.' || c == '_' || c == '-'))
            return (false, "Usa solo letras, números, punto (.), guion (-) o guion bajo (_).");

        if (string.Equals(clean, "JGRBalam", StringComparison.OrdinalIgnoreCase))
            return (false, "Ese alias está reservado por el sistema. Elige otro.");

        return await _cacheService.SaveAliasForEmailAsync(CurrentSession.Email, clean);
    }

    public async Task DeleteCurrentUserAliasAsync()
    {
        if (CurrentSession == null || CurrentSession.IsMasterUser || string.IsNullOrWhiteSpace(CurrentSession.Email))
            return;

        await _cacheService.DeleteAliasForEmailAsync(CurrentSession.Email);
    }
}
