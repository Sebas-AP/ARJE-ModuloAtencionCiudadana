using ARJE.Api.Entidades;
using ARJE.Api.Entidades.Enums;
using Microsoft.EntityFrameworkCore;

namespace ARJE.Api.Servicios;

/// <summary>
/// Registra cuadrillas operativas mínimas para instalaciones nuevas y existentes.
/// Se identifica cada una por su usuario de aplicación, por lo que nunca reemplaza
/// una cuadrilla creada o modificada por un administrador.
/// </summary>
public static class CuadrillasIniciales
{
    private sealed record Definicion(string Nombre, string Integrantes, string UsuarioApp, string Password, Sector Sector);

    private static readonly Definicion[] Definiciones =
    {
        new("Cuadrilla Norte", "Ana Torres, Carlos Rivas", "cuadrilla_norte", "Norte2026!", Sector.Norte),
        new("Cuadrilla Norte 2", "Fernando Ruiz, Paola Nava", "cuadrilla_norte_2", "Norte2Dos2026!", Sector.Norte),
        new("Cuadrilla Centro", "María López, Diego Herrera", "cuadrilla_centro", "Centro2026!", Sector.Centro),
        new("Cuadrilla Centro 2", "Iván Flores, Sofía Reyes", "cuadrilla_centro_2", "Centro2Dos2026!", Sector.Centro),
        new("Cuadrilla Sur", "Lucía García, Roberto Méndez", "cuadrilla_sur", "Sur2026!", Sector.Sur),
        new("Cuadrilla Sur 2", "Hugo Campos, Renata Silva", "cuadrilla_sur_2", "Sur2Dos2026!", Sector.Sur)
    };

    public static async Task AsegurarRegistradasAsync(ApplicationDbContext context)
    {
        var usuariosExistentes = (await context.Cuadrillas
            .Select(c => c.UsuarioApp)
            .ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var faltantes = Definiciones
            .Where(definicion => !usuariosExistentes.Contains(definicion.UsuarioApp))
            .Select(definicion => new Cuadrilla
            {
                Nombre = definicion.Nombre,
                Integrantes = definicion.Integrantes,
                UsuarioApp = definicion.UsuarioApp,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(definicion.Password),
                EstatusDisponibilidad = EstatusCuadrilla.Disponible,
                Sector = definicion.Sector
            })
            .ToList();

        if (faltantes.Count == 0)
        {
            return;
        }

        context.Cuadrillas.AddRange(faltantes);
        await context.SaveChangesAsync();
    }
}
