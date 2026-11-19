using ARJE.Api.Entidades;
using ARJE.Api.Entidades.Enums;
using ARJE.Api.Servicios;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace ARJE.Api.Tests;

public class UsuarioSistemaSeedTests
{
    [Fact]
    public async Task Seeder_registra_un_supervisor_por_sector_una_sola_vez_sin_reemplazar_existentes()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
        await using var context = new ApplicationDbContext(options);
        await context.Database.EnsureCreatedAsync();
        // Un usuario ajeno ocupando el Id 2 ya no provoca colisión de llave primaria.
        context.UsuariosSistema.Add(new UsuarioSistema
        {
            Id = 2,
            Nombre = "Usuario registrado antes",
            Usuario = "otro_usuario",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Otro123!"),
            Rol = RolUsuario.Administrador
        });
        await context.SaveChangesAsync();

        await SupervisoresIniciales.AsegurarRegistradasAsync(context);
        await SupervisoresIniciales.AsegurarRegistradasAsync(context);

        Assert.True(await context.UsuariosSistema.AnyAsync(u => u.Usuario == "admin" && u.Rol == RolUsuario.Administrador));
        Assert.True(await context.UsuariosSistema.AnyAsync(u => u.Id == 2 && u.Usuario == "otro_usuario"));

        var supervisores = await context.UsuariosSistema
            .Where(u => u.Rol == RolUsuario.Supervisor)
            .ToListAsync();

        Assert.Equal(3, supervisores.Count);

        var norte = Assert.Single(supervisores, s => s.Usuario == "sup_norte");
        Assert.Equal(Sector.Norte, norte.Sector);
        Assert.True(BCrypt.Net.BCrypt.Verify("SPnorte123!", norte.PasswordHash));

        var sur = Assert.Single(supervisores, s => s.Usuario == "sup_sur");
        Assert.Equal(Sector.Sur, sur.Sector);
        Assert.True(BCrypt.Net.BCrypt.Verify("SPsur123!", sur.PasswordHash));

        var centro = Assert.Single(supervisores, s => s.Usuario == "sup_centro");
        Assert.Equal(Sector.Centro, centro.Sector);
        Assert.True(BCrypt.Net.BCrypt.Verify("SPcentro123!", centro.PasswordHash));
    }

    [Fact]
    public async Task Seeder_no_reemplaza_un_supervisor_modificado_por_un_administrador()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
        await using var context = new ApplicationDbContext(options);
        await context.Database.EnsureCreatedAsync();
        context.UsuariosSistema.Add(new UsuarioSistema
        {
            Nombre = "Supervisor renombrado",
            Usuario = "sup_norte",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Rotada123!"),
            Rol = RolUsuario.Supervisor,
            Sector = Sector.Norte
        });
        await context.SaveChangesAsync();

        await SupervisoresIniciales.AsegurarRegistradasAsync(context);

        var norte = Assert.Single(await context.UsuariosSistema.Where(u => u.Usuario == "sup_norte").ToListAsync());
        Assert.Equal("Supervisor renombrado", norte.Nombre);
        Assert.True(BCrypt.Net.BCrypt.Verify("Rotada123!", norte.PasswordHash));
    }

    [Fact]
    public async Task Migracion_asigna_sector_a_las_cuadrillas_demo_existentes_sin_sector()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"arje-migracion-sector-{Guid.NewGuid():N}.db");
        try
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite($"Data Source={dbPath};Pooling=False").Options;
            await using (var context = new ApplicationDbContext(options))
            {
                var migrator = context.Database.GetService<IMigrator>();
                await migrator.MigrateAsync("AddHistorialMotivoEnProceso");
                // Cuadrillas como las dejaba una instalación previa a la columna Sector.
                await context.Database.ExecuteSqlRawAsync(
                    "INSERT INTO Cuadrillas (Nombre, Integrantes, UsuarioApp, PasswordHash, EstatusDisponibilidad) VALUES " +
                    "('Cuadrilla Norte', '', 'cuadrilla_norte', 'x', 1), " +
                    "('Cuadrilla Centro', '', 'cuadrilla_centro', 'x', 1), " +
                    "('Cuadrilla Sur', '', 'cuadrilla_sur', 'x', 1), " +
                    "('Cuadrilla Admin', '', 'cuadrilla_admin', 'x', 1)");

                await context.Database.MigrateAsync();
            }

            await using (var context = new ApplicationDbContext(options))
            {
                var sectores = await context.Cuadrillas.ToDictionaryAsync(c => c.UsuarioApp, c => c.Sector);
                Assert.Equal(Sector.Norte, sectores["cuadrilla_norte"]);
                Assert.Equal(Sector.Centro, sectores["cuadrilla_centro"]);
                Assert.Equal(Sector.Sur, sectores["cuadrilla_sur"]);
                Assert.Null(sectores["cuadrilla_admin"]);
            }
        }
        finally
        {
            File.Delete(dbPath);
        }
    }
}
