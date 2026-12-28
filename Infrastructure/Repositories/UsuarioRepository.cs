using ApiRespaldoDocumental.Core.Interfaces;
using ApiRespaldoDocumental.Core.Services;
using ApiRespaldoDocumental.Domain.Entities;
using ApiRespaldoDocumental.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace ApiRespaldoDocumental.Infrastructure.Repositories;

public sealed class UsuarioRepository(BlogDbContext db, IAuditHelper auditHelper) : IUsuarioRepository
{
    public Task<Usuario?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        UsersWithOrganization()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<Usuario?> GetByTokenAsync(string usernameOrEmail) =>
        UsersWithOrganization()
            .SingleOrDefaultAsync(x => x.Correo == usernameOrEmail || x.NombreUsuario == usernameOrEmail);

    public Task<Usuario?> GetByUsernameAsync(
        string username, CancellationToken cancellationToken = default) =>
        UsersWithOrganization()
            .SingleOrDefaultAsync(x => x.NombreUsuario == username, cancellationToken);

    public Task<Usuario?> GetByEmailAsync(
        string email, CancellationToken cancellationToken = default) =>
        UsersWithOrganization()
            .SingleOrDefaultAsync(x => x.Correo == email, cancellationToken);

    public async Task<int> CreateAsync(
        Usuario usuario, CancellationToken cancellationToken = default)
    {
        usuario.Area = await db.Areas.AsNoTracking()
            .Where(x => x.Id == usuario.AreaId)
            .Select(x => x.Nombre)
            .SingleOrDefaultAsync(cancellationToken);
        usuario.Cargo = await db.Cargos.AsNoTracking()
            .Where(x => x.Id == usuario.CargoId)
            .Select(x => x.Nombre)
            .SingleOrDefaultAsync(cancellationToken);

        await auditHelper.ExecuteWithAuditAsync(
            "Usuario",
            "0",
            "CREATE",
            null,
            usuario,
            async () =>
            {
                db.Usuarios.Add(usuario);
                await db.SaveChangesAsync(cancellationToken);
            });
        return usuario.Id;
    }

    public async Task<bool> UpdateAsync(Usuario usuario, CancellationToken cancellationToken = default)
    {
        var previous = await GetByIdAsync(usuario.Id, cancellationToken);
        var areaName = await db.Areas.AsNoTracking()
            .Where(x => x.Id == usuario.AreaId)
            .Select(x => x.Nombre)
            .SingleOrDefaultAsync(cancellationToken);
        var cargoName = await db.Cargos.AsNoTracking()
            .Where(x => x.Id == usuario.CargoId)
            .Select(x => x.Nombre)
            .SingleOrDefaultAsync(cancellationToken);
        var updated = false;

        await auditHelper.ExecuteWithAuditAsync(
            "Usuario",
            usuario.Id.ToString(),
            "UPDATE",
            previous,
            usuario,
            async () =>
            {
                var existing = await db.Usuarios
                    .SingleOrDefaultAsync(x => x.Id == usuario.Id, cancellationToken);
                if (existing is null)
                    return;

                existing.NombreUsuario = usuario.NombreUsuario;
                existing.Correo = usuario.Correo;
                existing.PasswordHash = usuario.PasswordHash;
                existing.Activo = usuario.Activo;
                existing.AreaId = usuario.AreaId;
                existing.CargoId = usuario.CargoId;
                existing.Area = areaName;
                existing.Cargo = cargoName;
                await db.SaveChangesAsync(cancellationToken);
                updated = true;
            });

        return updated;
    }

    public async Task<bool> UpdateFotoPerfilAsync(
        int id, string? fotoPerfilRuta, CancellationToken cancellationToken = default)
    {
        var updated = await db.Usuarios
            .Where(x => x.Id == id)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(x => x.FotoPerfilRuta, fotoPerfilRuta),
                cancellationToken);
        return updated > 0;
    }

    public async Task<IEnumerable<Usuario>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await UsersWithOrganization().ToListAsync(cancellationToken);

    public async Task<IEnumerable<string>> GetUserPermissionsAsync(
        int usuarioId, CancellationToken cancellationToken = default) =>
        await db.UsuariosRoles.AsNoTracking()
            .Where(x => x.UsuarioId == usuarioId && x.Usuario.Activo && x.Rol.Activo)
            .SelectMany(x => x.Rol.RolesPermisos.Select(rp => rp.Permiso.Nombre))
            .Distinct()
            .ToListAsync(cancellationToken);

    public async Task<IEnumerable<string>> GetUserRolesAsync(
        int usuarioId, CancellationToken cancellationToken = default) =>
        await db.UsuariosRoles.AsNoTracking()
            .Where(x => x.UsuarioId == usuarioId && x.Usuario.Activo && x.Rol.Activo)
            .Select(x => x.Rol.Nombre)
            .ToListAsync(cancellationToken);

    private IQueryable<Usuario> UsersWithOrganization() =>
        db.Usuarios.AsNoTracking()
            .Include(x => x.AreaCatalogo)
            .Include(x => x.CargoCatalogo);
}
