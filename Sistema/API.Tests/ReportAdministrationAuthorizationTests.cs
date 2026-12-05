using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using ARJE.Api.Controllers;
using ARJE.Api.DTOs.Indicadores;
using ARJE.Api.Entidades;
using ARJE.Api.Entidades.Enums;
using ARJE.Api.Servicios;
using ARJE.Api.Utilidades;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace ARJE.Api.Tests;

public class ReportAdministrationAuthorizationTests : IAsyncLifetime
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private WebApplication app = null!;
    private HttpClient client = null!;
    private JwtService jwt = null!;
    private const string TestKey = "test-only-report-authorization-signing-key-123456789";

    public async Task InitializeAsync()
    {
        await connection.OpenAsync();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = TestKey,
            ["Jwt:Issuer"] = "ReportAuthorizationTests",
            ["Jwt:Audience"] = "ReportAuthorizationTests"
        });
        jwt = new JwtService(builder.Configuration);
        builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connection));
        builder.Services.AddAutoMapper(_ => { }, typeof(AutoMapperProfiles));
        builder.Services.AddOutputCache();
        builder.Services.AddSingleton<IClasificadorService, TestClassifier>();
        builder.Services.AddSingleton<IAlmacenadorArchivos, TestFileStorage>();
        builder.Services.AddSingleton<IJwtService>(jwt);
        builder.Services.AddControllers().AddApplicationPart(typeof(ReportesController).Assembly);
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = "ReportAuthorizationTests",
                ValidAudience = "ReportAuthorizationTests",
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestKey)),
                ClockSkew = TimeSpan.Zero
            };
        });
        builder.Services.AddAuthorization();
        app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.EnsureCreatedAsync();
            db.Cuadrillas.AddRange(
                new Cuadrilla { Id = 1, Nombre = "One", UsuarioApp = "one", PasswordHash = BCrypt.Net.BCrypt.HashPassword("OnePassword123!") },
                new Cuadrilla { Id = 2, Nombre = "Two", UsuarioApp = "two", PasswordHash = BCrypt.Net.BCrypt.HashPassword("TwoPassword123!") });
            db.Reportes.Add(new Reporte
            {
                Id = 1, Descripcion = "Original", Categoria = "Original", TipoProblema = TipoProblema.Fuga,
                IdCuadrillaAsignada = 2, Estatus = EstatusReporte.EnProceso, Prioridad = PrioridadReporte.Media
            });
            await db.SaveChangesAsync();
        }
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        client = new HttpClient { BaseAddress = new Uri(address) };
    }

    [Theory]
    [InlineData("update")]
    [InlineData("category")]
    [InlineData("priority")]
    [InlineData("reevaluate")]
    [InlineData("assign")]
    [InlineData("supervise")]
    [InlineData("delete")]
    public async Task Cuadrilla_jwt_cannot_mutate_administrative_report_fields(string operation)
    {
        AuthenticateCuadrilla();
        using var response = await SendMutation(operation);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        using var scope = app.Services.CreateScope();
        var report = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Reportes.FindAsync(1);
        Assert.NotNull(report);
        Assert.Equal("Original", report.Descripcion);
        Assert.Equal("Original", report.Categoria);
        Assert.Equal(PrioridadReporte.Media, report.Prioridad);
        Assert.Equal(2, report.IdCuadrillaAsignada);
        Assert.Null(report.IdCuadrillaSupervisora);
        Assert.Equal(EstatusReporte.EnProceso, report.Estatus);

        // A denied assignment must not enable the subsequent ownership-protected field write.
        using var statusResponse = await client.PutAsJsonAsync("api/reportes/1/estatus", EstatusReporte.Completado);
        Assert.Equal(HttpStatusCode.Forbidden, statusResponse.StatusCode);
    }

    [Theory]
    [InlineData("update")]
    [InlineData("category")]
    [InlineData("priority")]
    [InlineData("reevaluate")]
    [InlineData("assign")]
    [InlineData("supervise")]
    [InlineData("delete")]
    public async Task Administrator_jwt_retains_administrative_report_mutations(string operation)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            jwt.GenerarTokenUsuario(new UsuarioSistema { Id = 7, Usuario = "admin", Rol = RolUsuario.Administrador }));
        using var response = await SendMutation(operation);
        Assert.Equal(operation == "reevaluate" ? HttpStatusCode.OK : HttpStatusCode.NoContent, response.StatusCode);
        using var scope = app.Services.CreateScope();
        var report = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Reportes.FindAsync(1);
        if (operation == "delete")
        {
            Assert.Null(report);
            return;
        }
        Assert.NotNull(report);
        switch (operation)
        {
            case "update": Assert.Equal("Updated", report.Descripcion); break;
            case "category": Assert.Equal("Updated", report.Categoria); break;
            case "priority":
            case "reevaluate": Assert.Equal(PrioridadReporte.Alta, report.Prioridad); break;
            case "assign":
                Assert.Equal(1, report.IdCuadrillaAsignada);
                Assert.Equal(EstatusReporte.Asignado, report.Estatus);
                break;
            case "supervise":
                Assert.Equal(1, report.IdCuadrillaSupervisora);
                Assert.Equal(EstatusReporte.EnSupervision, report.Estatus);
                break;
        }
    }

    [Fact]
    public async Task Administrator_can_assign_a_registered_crew_and_that_crew_only_sees_its_report()
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            jwt.GenerarTokenUsuario(new UsuarioSistema { Id = 7, Usuario = "admin", Rol = RolUsuario.Administrador }));

        using var assignment = await client.PutAsJsonAsync("api/reportes/1/asignar", new { idCuadrilla = 1 });
        Assert.Equal(HttpStatusCode.NoContent, assignment.StatusCode);

        client.DefaultRequestHeaders.Authorization = null;
        using var login = await client.PostAsJsonAsync("api/cuadrillas/login", new { usuario = "one", password = "OnePassword123!" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var session = await login.Content.ReadFromJsonAsync<CuadrillaLoginResponse>();
        Assert.NotNull(session);
        Assert.Equal(1, session!.Cuadrilla.Id);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.Token);
        using var reports = await client.GetAsync("api/reportes?registrosPorPagina=50");
        Assert.Equal(HttpStatusCode.OK, reports.StatusCode);
        var assigned = await reports.Content.ReadFromJsonAsync<List<ReporteResponse>>();
        var report = Assert.Single(assigned!);
        Assert.Equal(1, report.Id);
    }

    [Fact]
    public async Task Administrator_assigning_a_crew_with_estimated_time_persists_the_unit()
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            jwt.GenerarTokenUsuario(new UsuarioSistema { Id = 7, Usuario = "admin", Rol = RolUsuario.Administrador }));

        using var response = await client.PutAsJsonAsync("api/reportes/1/asignar", new { idCuadrilla = 1, tiempoEstimado = 2, unidad = 2 });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        using var scope = app.Services.CreateScope();
        var report = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Reportes.FindAsync(1);
        Assert.NotNull(report);
        Assert.Equal(2, report!.TiempoEstimado);
        Assert.Equal(UnidadTiempoEstimado.Dias, report.TiempoEstimadoUnidad);
    }

    [Fact]
    public async Task Administrator_assigning_a_crew_with_estimated_time_defaults_to_hours_when_unit_is_omitted()
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            jwt.GenerarTokenUsuario(new UsuarioSistema { Id = 7, Usuario = "admin", Rol = RolUsuario.Administrador }));

        using var response = await client.PutAsJsonAsync("api/reportes/1/asignar", new { idCuadrilla = 1, tiempoEstimado = 3 });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        using var scope = app.Services.CreateScope();
        var report = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Reportes.FindAsync(1);
        Assert.NotNull(report);
        Assert.Equal(UnidadTiempoEstimado.Horas, report!.TiempoEstimadoUnidad);
    }

    [Fact]
    public async Task Administrator_puede_asignar_horas_y_fecha_de_atencion_a_la_vez()
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            jwt.GenerarTokenUsuario(new UsuarioSistema { Id = 7, Usuario = "admin", Rol = RolUsuario.Administrador }));
        var fecha = DateTime.UtcNow.Date.AddDays(2).AddHours(15);

        using var response = await client.PutAsJsonAsync("api/reportes/1/asignar", new
        {
            idCuadrilla = 1,
            tiempoEstimado = 4,
            unidad = 1,
            fechaProgramada = fecha,
        });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        using var scope = app.Services.CreateScope();
        var report = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Reportes.FindAsync(1);
        Assert.NotNull(report);
        Assert.Equal(4, report!.TiempoEstimado);
        Assert.Equal(UnidadTiempoEstimado.Horas, report.TiempoEstimadoUnidad);
        Assert.NotNull(report.FechaProgramada);
        Assert.Equal(fecha.Date, report.FechaProgramada!.Value.Date);
    }

    [Fact]
    public async Task Administrator_puede_quitar_la_fecha_de_atencion_sin_perder_las_horas()
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            jwt.GenerarTokenUsuario(new UsuarioSistema { Id = 7, Usuario = "admin", Rol = RolUsuario.Administrador }));
        var fecha = DateTime.UtcNow.Date.AddDays(3).AddHours(15);

        using var conFecha = await client.PutAsJsonAsync("api/reportes/1/asignar", new
        {
            idCuadrilla = 1,
            tiempoEstimado = 6,
            unidad = 1,
            fechaProgramada = fecha,
        });
        Assert.Equal(HttpStatusCode.NoContent, conFecha.StatusCode);

        using var sinFecha = await client.PutAsJsonAsync("api/reportes/1/asignar", new
        {
            idCuadrilla = 1,
            tiempoEstimado = 6,
            unidad = 1,
            limpiarFechaProgramada = true,
        });
        Assert.Equal(HttpStatusCode.NoContent, sinFecha.StatusCode);

        using var scope = app.Services.CreateScope();
        var report = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Reportes.FindAsync(1);
        Assert.NotNull(report);
        Assert.Null(report!.FechaProgramada);
        Assert.Equal(6, report.TiempoEstimado);
    }

    [Fact]
    public async Task Administrator_no_puede_asignar_una_fecha_de_atencion_pasada()
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            jwt.GenerarTokenUsuario(new UsuarioSistema { Id = 7, Usuario = "admin", Rol = RolUsuario.Administrador }));

        using var response = await client.PutAsJsonAsync("api/reportes/1/asignar", new
        {
            idCuadrilla = 1,
            fechaProgramada = DateTime.UtcNow.AddDays(-2),
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Administrator_cannot_assign_a_report_to_a_missing_crew()
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            jwt.GenerarTokenUsuario(new UsuarioSistema { Id = 7, Usuario = "admin", Rol = RolUsuario.Administrador }));

        using var response = await client.PutAsJsonAsync("api/reportes/1/asignar", new { idCuadrilla = 999 });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var scope = app.Services.CreateScope();
        var report = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Reportes.FindAsync(1);
        Assert.NotNull(report);
        Assert.Equal(2, report!.IdCuadrillaAsignada);
        Assert.Equal(EstatusReporte.EnProceso, report.Estatus);
    }

    [Fact]
    public async Task Crew_jwt_cannot_read_the_administrative_crew_catalog()
    {
        AuthenticateCuadrilla();

        using var response = await client.GetAsync("api/cuadrillas?registrosPorPagina=50");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Crew_can_read_only_its_assigned_reports_from_its_dedicated_endpoint()
    {
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Reportes.Add(new Reporte
            {
                Id = 2, Descripcion = "Asignado a One", Categoria = "Prueba", TipoProblema = TipoProblema.Fuga,
                IdCuadrillaAsignada = 1, Estatus = EstatusReporte.Asignado, Prioridad = PrioridadReporte.Media
            });
            await db.SaveChangesAsync();
        }
        AuthenticateCuadrilla();

        using var response = await client.GetAsync("api/cuadrillas/me/reportes");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var reports = await response.Content.ReadFromJsonAsync<List<ReporteResponse>>();
        var report = Assert.Single(reports!);
        Assert.Equal(2, report.Id);
    }

    private void AuthenticateCuadrilla() =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            jwt.GenerarTokenCuadrilla(new Cuadrilla { Id = 1, Nombre = "One", UsuarioApp = "one" }));

    private Task<HttpResponseMessage> SendMutation(string operation) => operation switch
    {
        "update" => client.PutAsJsonAsync("api/reportes/1", new { descripcion = "Updated", tipoProblema = 1, latitud = 25, longitud = -100 }),
        "category" => client.PutAsJsonAsync("api/reportes/1/categoria", new { categoria = "Updated" }),
        "priority" => client.PutAsJsonAsync("api/reportes/1/prioridad", new { prioridad = 3 }),
        "reevaluate" => client.PostAsync("api/reportes/1/revaluar-prioridad", null),
        "assign" => client.PutAsJsonAsync("api/reportes/1/asignar", new { idCuadrilla = 1 }),
        "supervise" => client.PutAsJsonAsync("api/reportes/1/supervision", new { idCuadrillaSupervisora = 1 }),
        "delete" => client.DeleteAsync("api/reportes/1"),
        _ => throw new ArgumentOutOfRangeException(nameof(operation))
    };

    public async Task DisposeAsync()
    {
        client?.Dispose();
        if (app != null) await app.DisposeAsync();
        await connection.DisposeAsync();
    }

    private sealed class TestClassifier : IClasificadorService
    {
        public Task<ClasificacionResult> ClasificarReporteAsync(string descripcion) =>
            Task.FromResult(new ClasificacionResult { Prioridad = PrioridadReporte.Alta });

        public Task<ReporteIndicadoresIADTO> GenerarReporteIndicadoresAsync(IndicadoresSnapshotRequestDTO snapshot) =>
            Task.FromResult(new ReporteIndicadoresIADTO { ResumenEjecutivo = "Resumen de prueba", GeneradoConIA = false });
    }

    private sealed class TestFileStorage : IAlmacenadorArchivos
    {
        public Task<ArchivoValidacionResult> ValidarArchivo(IFormFile archivo) => 
            Task.FromResult(new ArchivoValidacionResult { EsValido = true });
        public Task<ArchivoGuardadoResult> GuardarArchivo(string contenedor, IFormFile archivo) => 
            Task.FromResult(new ArchivoGuardadoResult { Exitoso = true, Url = "/test/evidencia.jpg" });
        public Task<ArchivoGuardadoResult> EditarArchivo(string contenedor, IFormFile archivo, string? rutaArchivoActual) => 
            Task.FromResult(new ArchivoGuardadoResult { Exitoso = true, Url = "/test/evidencia-editada.jpg" });
        public Task BorrarArchivo(string contenedor, string? rutaArchivo) => Task.CompletedTask;
    }

    private sealed class CuadrillaLoginResponse
    {
        public string Token { get; set; } = string.Empty;
        public CuadrillaResponse Cuadrilla { get; set; } = null!;
    }

    private sealed class CuadrillaResponse
    {
        public int Id { get; set; }
    }

    private sealed class ReporteResponse
    {
        public int Id { get; set; }
    }
}
