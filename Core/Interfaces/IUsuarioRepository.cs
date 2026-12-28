// Core/Interfaces/IUsuarioRepository.cs
using ApiRespaldoDocumental.Domain.Entities;

namespace ApiRespaldoDocumental.Core.Interfaces;

public interface IUsuarioRepository
{
    Task<Usuario?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<Usuario?> GetByTokenAsync(string usernameOrEmail);
    Task<Usuario?> GetByUsernameAsync(string username, CancellationToken cancellationToken = default);
    Task<Usuario?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task<int> CreateAsync(Usuario usuario, CancellationToken cancellationToken = default);
    Task<bool> UpdateAsync(Usuario usuario, CancellationToken cancellationToken = default);
    /// <summary>Actualiza solo la foto de perfil (ruta en disco, o null para quitarla). No pasa por auditoría.</summary>
    Task<bool> UpdateFotoPerfilAsync(int id, string? fotoPerfilRuta, CancellationToken cancellationToken = default);
    Task<IEnumerable<Usuario>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<string>> GetUserPermissionsAsync(int usuarioId, CancellationToken cancellationToken = default);
    Task<IEnumerable<string>> GetUserRolesAsync(int usuarioId, CancellationToken cancellationToken = default);
}
