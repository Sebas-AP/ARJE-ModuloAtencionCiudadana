using ARJE.Api.Entidades;
using ARJE.Api.Entidades.Enums;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ARJE.Api.Tests;

public class UsuarioSistemaSeedTests
{
    [Fact]
    public async Task Seed_incluye_un_supervisor_por_sector_con_credenciales_correctas()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
        await using var context = new ApplicationDbContext(options);
        await context.Database.EnsureCreatedAsync();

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
}
