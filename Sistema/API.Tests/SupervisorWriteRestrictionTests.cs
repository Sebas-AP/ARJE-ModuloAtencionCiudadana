using System.Net;
using System.Net.Http.Headers;
using System.Text;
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

/// <summary>
/// El Supervisor es de solo lectura (Cuadrillas/Indicadores/Mapa). Estos endpoints solo
/// validaban "si es Cuadrilla, que sea la suya", asumiendo que cualquier otro rol era
/// Administrador; ahora deben rechazar al Supervisor desde la capa de autorización.
/// </summary>
public class SupervisorWriteRestrictionTests : IAsyncLifetime
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private WebApplication app = null!;
    private HttpClient client = null!;
    private JwtService jwt = null!;
    private const string TestKey = "test-only-supervisor-write-restriction-key-123456789";

    public static TheoryData<string, string, string?> EndpointsRestringidos => new()
    {
        { "PUT", "/api/reportes/1/estatus", "3" },
        { "PUT", "/api/reportes/1/supervision/resultado", "{}" },
        { "PUT", "/api/reportes/1/tiempo-estimado", "{}" },
        { "PUT", "/api/reportes/1/motivo-proceso", "{}" },
        { "PUT", "/api/reportes/1/comentarios-resolucion", "{}" },
        { "POST", "/api/reportes/1/evidencias", null },
        { "GET", "/api/reportes/1/evidencias", null },
        { "GET", "/api/evidencias/1", null },
        { "DELETE", "/api/evidencias/1", null },
        { "GET", "/api/reportes/1/ubicaciones", null },
        { "GET", "/api/reportes/1/ubicaciones/ultima", null },
        { "POST", "/api/reportes/1/ubicaciones", "{}" },
        { "PUT", "/api/cuadrillas/1/disponibilidad", "{}" },
    };

    public async Task InitializeAsync()
    {
        await connection.OpenAsync();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = TestKey,
            ["Jwt:Issuer"] = "SupervisorWriteTests",
            ["Jwt:Audience"] = "SupervisorWriteTests"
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
            db.Cuadrillas.Add(new Cuadrilla { Id = 1, Nombre = "Norte 1", UsuarioApp = "norte1", Sector = Sector.Norte });
            db.Reportes.Add(new Reporte { Id = 1, Descripcion = "Fuga Norte", TipoProblema = TipoProblema.Fuga, Estatus = EstatusReporte.Asignado, IdCuadrillaAsignada = 1 });
            await db.SaveChangesAsync();
            db.Evidencias.Add(new Evidencia { Id = 1, IdReporte = 1, Archivo = "/test/e.jpg" });
            db.SeguimientosUbicacion.Add(new SeguimientoUbicacion { IdReporte = 1, IdCuadrilla = 1, Latitud = 1, Longitud = 1, FechaHora = DateTime.UtcNow });
            await db.SaveChangesAsync();
        }

        await app.StartAsync();
        var addresses = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses;
        client = new HttpClient { BaseAddress = new Uri(addresses.First()) };
    }

    [Theory]
    [MemberData(nameof(EndpointsRestringidos))]
    public async Task Supervisor_de_su_propio_sector_recibe_403(string metodo, string url, string? json)
    {
        using var request = Build(metodo, url, json, SupervisorToken());
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(EndpointsRestringidos))]
    public async Task Administrador_no_es_rechazado_por_la_capa_de_autorizacion(string metodo, string url, string? json)
    {
        var adminToken = jwt.GenerarTokenUsuario(new UsuarioSistema { Id = 1, Usuario = "admin", Rol = RolUsuario.Administrador });
        using var request = Build(metodo, url, json, adminToken);
        using var response = await client.SendAsync(request);
        Assert.NotEqual(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.NotEqual(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Cuadrilla_asignada_sigue_pudiendo_leer_las_evidencias_de_su_reporte()
    {
        var cuadrillaToken = jwt.GenerarTokenCuadrilla(new Cuadrilla { Id = 1, Nombre = "Norte 1", UsuarioApp = "norte1" });
        using var request = Build("GET", "/api/reportes/1/evidencias", null, cuadrillaToken);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private string SupervisorToken() =>
        jwt.GenerarTokenUsuario(new UsuarioSistema { Id = 50, Usuario = "sup_norte", Rol = RolUsuario.Supervisor, Sector = Sector.Norte });

    private static HttpRequestMessage Build(string metodo, string url, string? json, string token)
    {
        var request = new HttpRequestMessage(new HttpMethod(metodo), url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (json != null)
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        else if (metodo == "POST")
            request.Content = new MultipartFormDataContent();
        return request;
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

    public async Task DisposeAsync()
    {
        client?.Dispose();
        if (app != null) await app.DisposeAsync();
        await connection.DisposeAsync();
    }
}
