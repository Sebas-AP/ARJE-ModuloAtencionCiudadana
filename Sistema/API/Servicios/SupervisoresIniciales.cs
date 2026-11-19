using ARJE.Api.Entidades;
using ARJE.Api.Entidades.Enums;
using Microsoft.EntityFrameworkCore;

namespace ARJE.Api.Servicios;

/// <summary>
/// Registra un supervisor por sector para instalaciones nuevas y existentes.
/// Se identifica cada uno por su usuario, por lo que nunca reemplaza un usuario
/// creado o modificado por un administrador ni depende de Ids fijos.
/// </summary>
public static class SupervisoresIniciales
{
    private sealed record Definicion(string Nombre, string Usuario, string Password, Sector Sector);

    private static readonly Definicion[] Definiciones =
    {
        new("Supervisor Sector Norte", "sup_norte", "SPnorte123!", Sector.Norte),
        new("Supervisor Sector Sur", "sup_sur", "SPsur123!", Sector.Sur),
        new("Supervisor Sector Centro", "sup_centro", "SPcentro123!", Sector.Centro)
    };

    public static async Task AsegurarRegistradasAsync(ApplicationDbContext context)
    {
        var usuariosExistentes = (await context.UsuariosSistema
            .Select(u => u.Usuario)
            .ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var faltantes = Definiciones
            .Where(definicion => !usuariosExistentes.Contains(definicion.Usuario))
            .Select(definicion => new UsuarioSistema
            {
                Nombre = definicion.Nombre,
                Usuario = definicion.Usuario,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(definicion.Password),
                Rol = RolUsuario.Supervisor,
                Sector = definicion.Sector
            })
            .ToList();

        if (faltantes.Count == 0)
        {
            return;
        }

        context.UsuariosSistema.AddRange(faltantes);
        await context.SaveChangesAsync();
    }
}
