using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ARJE.Api.Controllers;
using ARJE.Api.DTOs.Indicadores;
using ARJE.Api.Entidades;
using ARJE.Api.Entidades.Enums;
using ARJE.Api.Servicios;
using ARJE.Api.Utilidades;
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
using Xunit;

namespace ARJE.Api.Tests;

public class SupervisorSectorFilteringTests : IAsyncLifetime
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private WebApplication app = null!;
    private HttpClient client = null!;
    private JwtService jwt = null!;
    private const string TestKey = "test-only-supervisor-sector-filtering-key-123456789";

    public async Task InitializeAsync()
    {
        await connection.OpenAsync();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = TestKey,
            ["Jwt:Issuer"] = "SupervisorSectorTests",
            ["Jwt:Audience"] = "SupervisorSectorTests"
        });
        jwt = new JwtService(builder.Configuration);
        builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connection));
        builder.Services.AddAutoMapper(_ => { }, typeof(AutoMapperProfiles));
        builder.Services.AddOutputCache();
        builder.Services.AddScoped<IUbicacionesCuadrillaService, UbicacionesCuadrillaService>();
        builder.Services.AddSingleton<IClasificadorService, TestClassifier>();
        builder.Services.AddSingleton<IAlmacenadorArchivos, TestFileStorage>();
        builder.Services.AddSingleton<IJwtService>(jwt);
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(CuadrillasController).Assembly);
        builder.Services.AddArjeJwtAuthentication(builder.Configuration);
        builder.Services.AddAuthorization();
        app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();

        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.EnsureCreatedAsync();
            var norte = new Cuadrilla { Id = 1, Nombre = "Norte 1", UsuarioApp = "norte1", Sector = Sector.Norte };
            var sur = new Cuadrilla { Id = 2, Nombre = "Sur 1", UsuarioApp = "sur1", Sector = Sector.Sur };
            db.Cuadrillas.AddRange(norte, sur);
            db.Reportes.AddRange(
                new Reporte { Id = 1, Descripcion = "Fuga Norte", TipoProblema = TipoProblema.Fuga, Estatus = EstatusReporte.Asignado, IdCuadrillaAsignada = 1 },
                new Reporte { Id = 2, Descripcion = "Fuga Sur", TipoProblema = TipoProblema.Fuga, Estatus = EstatusReporte.Asignado, IdCuadrillaAsignada = 2 },
                new Reporte { Id = 3, Descripcion = "Nuevo sin asignar", TipoProblema = TipoProblema.Fuga, Estatus = EstatusReporte.Nuevo });
            await db.SaveChangesAsync();

            db.SeguimientosUbicacion.AddRange(
                new SeguimientoUbicacion { IdReporte = 1, IdCuadrilla = 1, Latitud = 1, Longitud = 1, FechaHora = DateTime.UtcNow },
                new SeguimientoUbicacion { IdReporte = 2, IdCuadrilla = 2, Latitud = 2, Longitud = 2, FechaHora = DateTime.UtcNow });
            await db.SaveChangesAsync();

            db.HistorialMotivosEnProceso.AddRange(
                new HistorialMotivoEnProceso
                {
                    IdReporte = 1,
                    Motivo = MotivoEnProceso.PidiendoHerramientasYMateriales,
                    FechaRegistro = DateTime.UtcNow.AddMinutes(-20),
                },
                new HistorialMotivoEnProceso
                {
                    IdReporte = 1,
                    Motivo = MotivoEnProceso.LlegandoAlLugar,
                    FechaRegistro = DateTime.UtcNow.AddMinutes(-10),
                },
                new HistorialMotivoEnProceso
                {
                    IdReporte = 2,
                    Motivo = MotivoEnProceso.Otro,
                    Detalle = "Motivo del sector Sur",
                    FechaRegistro = DateTime.UtcNow.AddMinutes(-5),
                });
            await db.SaveChangesAsync();
        }

        await app.StartAsync();
        var addresses = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses;
        client = new HttpClient { BaseAddress = new Uri(addresses.First()) };
    }

    [Fact]
    public async Task Supervisor_solo_ve_las_cuadrillas_de_su_sector()
    {
        using var request = Authorized(HttpMethod.Get, "/api/cuadrillas?registrosPorPagina=100", SupervisorToken(Sector.Norte));
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        var cuadrillas = await response.Content.ReadFromJsonAsync<List<CuadrillaDtoShape>>();
        var nombre = Assert.Single(cuadrillas!);
        Assert.Equal("Norte 1", nombre.Nombre);
    }

    [Fact]
    public async Task Supervisor_solo_ve_reportes_asignados_a_cuadrillas_de_su_sector_y_nunca_reportes_nuevos()
    {
        using var request = Authorized(HttpMethod.Get, "/api/reportes?registrosPorPagina=100", SupervisorToken(Sector.Norte));
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        var reportes = await response.Content.ReadFromJsonAsync<List<ReporteDtoShape>>();
        var unico = Assert.Single(reportes!);
        Assert.Equal(1, unico.Id);
    }

    [Fact]
    public async Task Supervisor_puede_filtrar_reportes_de_su_sector_por_estatus_y_prioridad()
    {
        using var enProcesoReq = Authorized(HttpMethod.Get, "/api/reportes?registrosPorPagina=100&estatusGrupo=en%20proceso", SupervisorToken(Sector.Norte));
        using var enProcesoRes = await client.SendAsync(enProcesoReq);
        enProcesoRes.EnsureSuccessStatusCode();
        var enProceso = await enProcesoRes.Content.ReadFromJsonAsync<List<ReporteDtoShape>>();
        Assert.Single(enProceso!);

        using var resueltoReq = Authorized(HttpMethod.Get, "/api/reportes?registrosPorPagina=100&estatusGrupo=resuelto", SupervisorToken(Sector.Norte));
        using var resueltoRes = await client.SendAsync(resueltoReq);
        resueltoRes.EnsureSuccessStatusCode();
        var resueltos = await resueltoRes.Content.ReadFromJsonAsync<List<ReporteDtoShape>>();
        Assert.Empty(resueltos!);

        using var prioridadReq = Authorized(HttpMethod.Get, "/api/reportes?registrosPorPagina=100&prioridad=2", SupervisorToken(Sector.Norte));
        using var prioridadRes = await client.SendAsync(prioridadReq);
        prioridadRes.EnsureSuccessStatusCode();
        var porPrioridad = await prioridadRes.Content.ReadFromJsonAsync<List<ReporteDtoShape>>();
        Assert.Single(porPrioridad!);
    }

    [Fact]
    public async Task Supervisor_no_puede_ver_el_reporte_de_otro_sector_ni_con_filtro_explicito()
    {
        using var request = Authorized(HttpMethod.Get, "/api/reportes?registrosPorPagina=100&idCuadrillaAsignada=2", SupervisorToken(Sector.Norte));
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        var reportes = await response.Content.ReadFromJsonAsync<List<ReporteDtoShape>>();
        Assert.Empty(reportes!);
    }

    [Fact]
    public async Task Supervisor_sin_claim_de_sector_recibe_403()
    {
        var tokenSinSector = jwt.GenerarTokenUsuario(new UsuarioSistema { Id = 99, Usuario = "sup_roto", Rol = RolUsuario.Supervisor, Sector = null });
        using var request = Authorized(HttpMethod.Get, "/api/cuadrillas?registrosPorPagina=100", tokenSinSector);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Administrador_sigue_viendo_todas_las_cuadrillas_y_reportes()
    {
        var adminToken = jwt.GenerarTokenUsuario(new UsuarioSistema { Id = 1, Usuario = "admin", Rol = RolUsuario.Administrador });

        using var cuadrillasReq = Authorized(HttpMethod.Get, "/api/cuadrillas?registrosPorPagina=100", adminToken);
        using var cuadrillasRes = await client.SendAsync(cuadrillasReq);
        var cuadrillas = await cuadrillasRes.Content.ReadFromJsonAsync<List<CuadrillaDtoShape>>();
        Assert.Equal(2, cuadrillas!.Count);

        using var reportesReq = Authorized(HttpMethod.Get, "/api/reportes?registrosPorPagina=100", adminToken);
        using var reportesRes = await client.SendAsync(reportesReq);
        var reportes = await reportesRes.Content.ReadFromJsonAsync<List<ReporteDtoShape>>();
        Assert.Equal(3, reportes!.Count);
    }

    [Fact]
    public async Task Supervisor_solo_ve_la_ultima_ubicacion_de_cuadrillas_de_su_sector()
    {
        using var request = Authorized(HttpMethod.Get, "/api/cuadrillas/ubicaciones/ultimas", SupervisorToken(Sector.Norte));
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        var ubicaciones = await response.Content.ReadFromJsonAsync<List<UltimaUbicacionDtoShape>>();
        var unica = Assert.Single(ubicaciones!);
        Assert.Equal(1, unica.IdCuadrilla);

        var adminToken = jwt.GenerarTokenUsuario(new UsuarioSistema { Id = 1, Usuario = "admin", Rol = RolUsuario.Administrador });
        using var adminRequest = Authorized(HttpMethod.Get, "/api/cuadrillas/ubicaciones/ultimas", adminToken);
        using var adminResponse = await client.SendAsync(adminRequest);
        adminResponse.EnsureSuccessStatusCode();
        var todas = await adminResponse.Content.ReadFromJsonAsync<List<UltimaUbicacionDtoShape>>();
        Assert.Equal(2, todas!.Count);
    }

    [Fact]
    public async Task Supervisor_puede_ver_el_detalle_del_reporte_de_su_propio_sector()
    {
        using var request = Authorized(HttpMethod.Get, "/api/reportes/1", SupervisorToken(Sector.Norte));
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Supervisor_no_puede_ver_el_detalle_del_reporte_de_otro_sector()
    {
        using var request = Authorized(HttpMethod.Get, "/api/reportes/2", SupervisorToken(Sector.Norte));
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Supervisor_puede_programar_supervision_de_un_reporte_de_su_propio_sector()
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, "/api/reportes/1/supervision")
        {
            Content = JsonContent.Create(new { IdCuadrillaSupervisora = 2 }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", SupervisorToken(Sector.Norte));
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Supervisor_no_puede_programar_supervision_de_un_reporte_de_otro_sector()
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, "/api/reportes/2/supervision")
        {
            Content = JsonContent.Create(new { IdCuadrillaSupervisora = 1 }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", SupervisorToken(Sector.Norte));
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Supervisor_puede_ver_el_historial_de_motivos_del_reporte_de_su_sector()
    {
        using var request = Authorized(HttpMethod.Get, "/api/reportes/1/motivo-proceso/historial", SupervisorToken(Sector.Norte));
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();

        var historial = await response.Content.ReadFromJsonAsync<List<HistorialMotivoShape>>();
        Assert.Equal(2, historial!.Count);
        Assert.Equal(MotivoEnProceso.LlegandoAlLugar, (MotivoEnProceso)historial[1].Motivo);
    }

    [Fact]
    public async Task Supervisor_no_puede_ver_el_historial_de_motivos_de_otro_sector()
    {
        using var request = Authorized(HttpMethod.Get, "/api/reportes/2/motivo-proceso/historial", SupervisorToken(Sector.Norte));
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Supervisor_solo_agrega_los_motivos_de_su_sector_en_el_historial_global()
    {
        using var request = Authorized(HttpMethod.Get, "/api/reportes/motivo-proceso/historial", SupervisorToken(Sector.Norte));
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();

        var historial = await response.Content.ReadFromJsonAsync<List<HistorialMotivoShape>>();
        Assert.Equal(2, historial!.Count);
        Assert.All(historial, h => Assert.NotEqual(MotivoEnProceso.Otro, (MotivoEnProceso)h.Motivo));

        var adminToken = jwt.GenerarTokenUsuario(new UsuarioSistema { Id = 1, Usuario = "admin", Rol = RolUsuario.Administrador });
        using var adminRequest = Authorized(HttpMethod.Get, "/api/reportes/motivo-proceso/historial", adminToken);
        using var adminResponse = await client.SendAsync(adminRequest);
        adminResponse.EnsureSuccessStatusCode();
        var historialAdmin = await adminResponse.Content.ReadFromJsonAsync<List<HistorialMotivoShape>>();
        Assert.Equal(3, historialAdmin!.Count);
    }

    private string SupervisorToken(Sector sector) =>
        jwt.GenerarTokenUsuario(new UsuarioSistema { Id = 50, Usuario = $"sup_{sector}", Rol = RolUsuario.Supervisor, Sector = sector });

    private static HttpRequestMessage Authorized(HttpMethod method, string url, string token)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    private sealed class CuadrillaDtoShape { public int Id { get; set; } public string Nombre { get; set; } = ""; public int? Sector { get; set; } }
    private sealed class ReporteDtoShape { public int Id { get; set; } }
    private sealed class HistorialMotivoShape { public int Id { get; set; } public int Motivo { get; set; } public string? Detalle { get; set; } }
    private sealed class UltimaUbicacionDtoShape { public int IdCuadrilla { get; set; } }

    // Duplicated from ReportAdministrationAuthorizationTests.cs, which declares its own copies
    // as `private sealed class` — not visible from this file, so this test keeps its own.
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

    public async Task DisposeAsync()
    {
        client?.Dispose();
        if (app != null) await app.DisposeAsync();
        await connection.DisposeAsync();
    }
}
