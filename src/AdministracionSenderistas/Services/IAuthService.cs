using System.Threading.Tasks;
using AdministracionSenderistas.Models;

namespace AdministracionSenderistas.Services;

public interface IAuthService
{
    UserSession? CurrentSession { get; }
    Task<(bool Success, string Message, UserSession? Session)> LoginAsync(string identifier, string password);
    void Logout();

    // Alias local de inicio de sesión (solo equipo local, nunca se prellena en pantalla)
    Task<string?> GetCurrentUserAliasAsync();
    Task<(bool Success, string Message)> SaveCurrentUserAliasAsync(string alias);
    Task DeleteCurrentUserAliasAsync();
}
