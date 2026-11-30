using System.Security.Claims;
using System.Data;
using System.Data.Common;
using ARJE.Api.Controllers;
using ARJE.Api.DTOs.Cuadrilla;
using ARJE.Api.DTOs.Evidencia;
using ARJE.Api.DTOs.Reporte;
using ARJE.Api.DTOs.SeguimientoUbicacion;
using ARJE.Api.Entidades;
using ARJE.Api.Entidades.Enums;
using ARJE.Api.Servicios;
using ARJE.Api.Utilidades;
using AutoMapper;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace ARJE.Api.Tests;

public class FieldOperationControllerTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly TransactionSpy transactionSpy = new();
    private readonly ApplicationDbContext context;
    private readonly IMapper mapper = new MapperConfiguration(c => c.AddProfile<AutoMapperProfiles>(), NullLoggerFactory.Instance).CreateMapper();
    private readonly ServiceProvider services;
    private readonly IOutputCacheStore cache;
    private readonly Mock<IJwtService> jwtServiceMock = new();

    public FieldOperationControllerTests()
    {
        connection.Open();
        context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .AddInterceptors(transactionSpy)
            .Options);
        context.Database.EnsureCreated();
        context.Cuadrillas.AddRange(
            new Cuadrilla { Id = 1, Nombre = "One", UsuarioApp = "one", EstatusDisponibilidad = EstatusCuadrilla.Ocupada },
            new Cuadrilla { Id = 2, Nombre = "Two", UsuarioApp = "two" });
        context.SaveChanges();
        services = new ServiceCollection().AddLogging().AddOutputCache().BuildServiceProvider();
        cache = services.GetRequiredService<IOutputCacheStore>();
        jwtServiceMock.Setup(x => x.GenerarTokenSubidaEvidencia(It.IsAny<int>(), It.IsAny<int>())).Returns("mock-upload-token");
        jwtServiceMock.Setup(x => x.ValidarTokenSubidaEvidencia(It.IsAny<string>())).Returns((true, 1));
    }

    [Theory]
    [InlineData("2")]
    [InlineData(null)]
    [InlineData("invalid")]
    public async Task Status_rejects_foreign_or_missing_identity_without_mutating_report(string? subject)
    {
        var report = await AddReport(EstatusReporte.Asignado);
        var result = await Reports(subject).PutEstatus(report.Id, EstatusReporte.LevantandoInformacion);
        Assert.IsType<ForbidResult>(result);
        await context.Entry(report).ReloadAsync();
        Assert.Equal(EstatusReporte.Asignado, report.Estatus);
    }

    [Theory]
    [InlineData(EstatusReporte.Asignado)]
    [InlineData(EstatusReporte.LevantandoInformacion)]
    [InlineData(EstatusReporte.EnProceso)]
    [InlineData(EstatusReporte.Completado)]
    public async Task Status_retry_of_current_state_succeeds_for_assigned_cuadrilla(EstatusReporte status)
    {
        var report = await AddReport(status, resolution: true);
        context.ChangeTracker.Clear();
        Assert.IsType<NoContentResult>(await Reports().PutEstatus(report.Id, status));
        context.ChangeTracker.Clear();
        Assert.Equal(status, (await context.Reportes.FindAsync(report.Id))!.Estatus);
    }

    [Fact]
    public async Task Status_retry_still_rejects_foreign_cuadrilla()
    {
        var report = await AddReport(EstatusReporte.EnProceso);
        Assert.IsType<ForbidResult>(await Reports("2").PutEstatus(report.Id, EstatusReporte.EnProceso));
    }

    [Fact]
    public async Task Completion_retry_still_requires_resolution_evidence()
    {
        var report = await AddReport(EstatusReporte.Completado);
        Assert.IsType<BadRequestObjectResult>(await Reports().PutEstatus(report.Id, EstatusReporte.Completado));
    }

    [Theory]
    [InlineData(EstatusReporte.Asignado, EstatusReporte.Completado)]
    [InlineData(EstatusReporte.EnProceso, EstatusReporte.Asignado)]
    [InlineData(EstatusReporte.Completado, EstatusReporte.EnProceso)]
    [InlineData(EstatusReporte.EnProceso, (EstatusReporte)999)]
    public async Task Status_rejects_invalid_field_transition(EstatusReporte from, EstatusReporte to)
    {
        var report = await AddReport(from, resolution: true);
        Assert.IsType<BadRequestObjectResult>(await Reports().PutEstatus(report.Id, to));
        await context.Entry(report).ReloadAsync();
        Assert.Equal(from, report.Estatus);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Completion_requires_persisted_resolution_evidence(bool initialEvidence)
    {
        var report = await AddReport(EstatusReporte.EnProceso);
        if (initialEvidence)
        {
            context.Evidencias.Add(new Evidencia { IdReporte = report.Id, Tipo = TipoEvidencia.Inicial, Archivo = "initial.jpg" });
            await context.SaveChangesAsync();
        }
        Assert.IsType<BadRequestObjectResult>(await Reports().PutEstatus(report.Id, EstatusReporte.Completado));
        await context.Entry(report).ReloadAsync();
        Assert.Equal(EstatusReporte.EnProceso, report.Estatus);
    }

    [Theory]
    [InlineData(EstatusReporte.Asignado, EstatusReporte.LevantandoInformacion, EstatusCuadrilla.Ocupada)]
    [InlineData(EstatusReporte.LevantandoInformacion, EstatusReporte.EnProceso, EstatusCuadrilla.Ocupada)]
    [InlineData(EstatusReporte.EnProceso, EstatusReporte.Completado, EstatusCuadrilla.Disponible)]
    public async Task Forward_transition_persists_and_recalculates_availability(
        EstatusReporte from, EstatusReporte to, EstatusCuadrilla availability)
    {
        var report = await AddReport(from, resolution: true);
        if (to == EstatusReporte.EnProceso)
        {
            // The crew only reaches this transition after registering why the report is in process.
            report.MotivoEnProceso = MotivoEnProceso.ComenzandoReparacion;
            await context.SaveChangesAsync();
        }
        context.ChangeTracker.Clear();
        Assert.IsType<NoContentResult>(await Reports().PutEstatus(report.Id, to));
        context.ChangeTracker.Clear();
        Assert.Equal(to, (await context.Reportes.FindAsync(report.Id))!.Estatus);
        Assert.Equal(availability, (await context.Cuadrillas.FindAsync(1))!.EstatusDisponibilidad);
    }

    [Theory]
    [InlineData(EstatusReporte.Asignado)]
    [InlineData(EstatusReporte.LevantandoInformacion)]
    [InlineData(EstatusReporte.EnProceso)]
    public async Task Completion_keeps_busy_when_another_report_is_active(EstatusReporte otherStatus)
    {
        var report = await AddReport(EstatusReporte.EnProceso, resolution: true);
        await AddReport(otherStatus);
        Assert.IsType<NoContentResult>(await Reports().PutEstatus(report.Id, EstatusReporte.Completado));
        context.ChangeTracker.Clear();
        Assert.Equal(EstatusCuadrilla.Ocupada, (await context.Cuadrillas.FindAsync(1))!.EstatusDisponibilidad);
    }

    [Fact]
    public async Task Administrator_retains_non_field_supervision_transition()
    {
        var report = await AddReport(EstatusReporte.Completado, resolution: true);
        Assert.IsType<NoContentResult>(await Reports("7", "Usuario", "Administrador")
            .PutEstatus(report.Id, EstatusReporte.EnSupervision));
    }

    [Fact]
    public async Task Administrative_supervision_preserves_out_of_service_after_last_report_completion()
    {
        var report = await AddReport(EstatusReporte.EnProceso, resolution: true);
        Assert.IsType<NoContentResult>(await Reports().PutEstatus(report.Id, EstatusReporte.Completado));
        context.ChangeTracker.Clear();
        Assert.Equal(EstatusCuadrilla.Disponible, (await context.Cuadrillas.FindAsync(1))!.EstatusDisponibilidad);

        var cuadrillas = Authenticate(new CuadrillasController(context, mapper, cache, null!));
        Assert.IsType<NoContentResult>(await cuadrillas.PutDisponibilidad(1,
            new CuadrillaDisponibilidadDTO { EstatusDisponibilidad = EstatusCuadrilla.FueraServicio }));
        context.ChangeTracker.Clear();
        Assert.Equal(EstatusCuadrilla.FueraServicio, (await context.Cuadrillas.FindAsync(1))!.EstatusDisponibilidad);

        Assert.IsType<NoContentResult>(await Reports("7", "Usuario", "Administrador")
            .PutEstatus(report.Id, EstatusReporte.EnSupervision));
        context.ChangeTracker.Clear();
        Assert.Equal(EstatusReporte.EnSupervision, (await context.Reportes.FindAsync(report.Id))!.Estatus);
        Assert.Equal(EstatusCuadrilla.FueraServicio, (await context.Cuadrillas.FindAsync(1))!.EstatusDisponibilidad);
    }

    [Fact]
    public async Task Scheduling_supervision_persists_the_requested_date_and_notes()
    {
        var report = await AddReport(EstatusReporte.Completado, resolution: true);
        var scheduledAt = new DateTime(2026, 10, 20, 10, 30, 0, DateTimeKind.Utc);

        var result = await Reports("7", "Usuario", "Administrador").ProgramarSupervision(report.Id,
            new ProgramarSupervisionDTO
            {
                IdCuadrillaSupervisora = 2,
                FechaSupervision = scheduledAt,
                NotasSupervision = "Validar sellado y bacheo"
            });

        Assert.IsType<NoContentResult>(result);
        context.ChangeTracker.Clear();
        var persisted = (await context.Reportes.FindAsync(report.Id))!;
        Assert.Equal(scheduledAt, persisted.FechaSupervision);
        Assert.Equal("Validar sellado y bacheo", persisted.NotasSupervision);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1441)]
    public async Task Estimated_time_rejects_values_outside_one_to_1440_minutes(decimal minutes)
    {
        var report = await AddReport(EstatusReporte.Asignado);

        var result = await Reports().PutTiempoEstimado(report.Id,
            new ActualizarTiempoEstimadoDTO { TiempoEstimado = minutes });

        Assert.IsType<BadRequestObjectResult>(result);
        context.ChangeTracker.Clear();
        Assert.Null((await context.Reportes.FindAsync(report.Id))!.TiempoEstimado);
    }

    [Fact]
    public async Task Resolution_comments_are_saved_without_bypassing_resolution_evidence()
    {
        var report = await AddReport(EstatusReporte.EnProceso);

        Assert.IsType<NoContentResult>(await Reports().PutComentariosResolucion(report.Id,
            new ActualizarComentariosResolucionDTO { Motivo = MotivoResolucion.Otro, ComentariosResolucion = "Se sustituyó la válvula dañada." }));
        Assert.IsType<BadRequestObjectResult>(await Reports().PutEstatus(report.Id, EstatusReporte.Completado));
        context.ChangeTracker.Clear();
        var persisted = (await context.Reportes.FindAsync(report.Id))!;
        Assert.Equal(MotivoResolucion.Otro, persisted.MotivoResolucion);
        Assert.Equal("Se sustituyó la válvula dañada.", persisted.ComentariosResolucion);
    }

    [Fact]
    public async Task Resolution_motivo_other_than_otro_ignores_free_text()
    {
        var report = await AddReport(EstatusReporte.EnProceso);

        Assert.IsType<NoContentResult>(await Reports().PutComentariosResolucion(report.Id,
            new ActualizarComentariosResolucionDTO { Motivo = MotivoResolucion.FugaReparada, ComentariosResolucion = "Texto que debe ignorarse" }));
        context.ChangeTracker.Clear();
        var persisted = (await context.Reportes.FindAsync(report.Id))!;
        Assert.Equal(MotivoResolucion.FugaReparada, persisted.MotivoResolucion);
        Assert.Null(persisted.ComentariosResolucion);
    }

    [Fact]
    public async Task Resolution_motivo_otro_requires_comment_text()
    {
        var report = await AddReport(EstatusReporte.EnProceso);

        Assert.IsType<BadRequestObjectResult>(await Reports().PutComentariosResolucion(report.Id,
            new ActualizarComentariosResolucionDTO { Motivo = MotivoResolucion.Otro }));
    }

    [Theory]
    [InlineData(EstatusReporte.LevantandoInformacion)]
    [InlineData(EstatusReporte.EnProceso)]
    public async Task In_process_motivo_is_saved_while_report_is_active(EstatusReporte status)
    {
        var report = await AddReport(status);

        Assert.IsType<NoContentResult>(await Reports().PutMotivoEnProceso(report.Id,
            new ActualizarMotivoEnProcesoDTO { Motivo = MotivoEnProceso.PidiendoHerramientasYMateriales }));
        context.ChangeTracker.Clear();
        Assert.Equal(MotivoEnProceso.PidiendoHerramientasYMateriales, (await context.Reportes.FindAsync(report.Id))!.MotivoEnProceso);
    }

    [Fact]
    public async Task In_process_motivo_changes_accumulate_in_historial_for_audits()
    {
        var report = await AddReport(EstatusReporte.EnProceso);

        Assert.IsType<NoContentResult>(await Reports().PutMotivoEnProceso(report.Id,
            new ActualizarMotivoEnProcesoDTO { Motivo = MotivoEnProceso.PidiendoHerramientasYMateriales }));
        Assert.IsType<NoContentResult>(await Reports().PutMotivoEnProceso(report.Id,
            new ActualizarMotivoEnProcesoDTO { Motivo = MotivoEnProceso.LlegandoAlLugar }));

        var historial = await context.HistorialMotivosEnProceso
            .Where(h => h.IdReporte == report.Id)
            .OrderBy(h => h.Id)
            .ToListAsync();

        Assert.Equal(2, historial.Count);
        Assert.Equal(MotivoEnProceso.PidiendoHerramientasYMateriales, historial[0].Motivo);
        Assert.Equal(MotivoEnProceso.LlegandoAlLugar, historial[1].Motivo);
    }

    [Fact]
    public async Task In_process_motivo_otro_requires_detalle()
    {
        var report = await AddReport(EstatusReporte.LevantandoInformacion);

        Assert.IsType<BadRequestObjectResult>(await Reports().PutMotivoEnProceso(report.Id,
            new ActualizarMotivoEnProcesoDTO { Motivo = MotivoEnProceso.Otro }));
    }

    [Fact]
    public async Task In_process_motivo_rejected_once_report_is_completed()
    {
        var report = await AddReport(EstatusReporte.Completado, resolution: true);

        Assert.IsType<BadRequestObjectResult>(await Reports().PutMotivoEnProceso(report.Id,
            new ActualizarMotivoEnProcesoDTO { Motivo = MotivoEnProceso.LlegandoAlLugar }));
    }

    [Fact]
    public async Task Status_rejects_transition_to_en_proceso_without_motivo()
    {
        var report = await AddReport(EstatusReporte.LevantandoInformacion);

        Assert.IsType<BadRequestObjectResult>(await Reports().PutEstatus(report.Id, EstatusReporte.EnProceso));
        context.ChangeTracker.Clear();
        Assert.Equal(EstatusReporte.LevantandoInformacion, (await context.Reportes.FindAsync(report.Id))!.Estatus);
    }

    [Theory]
    [InlineData(0, UnidadTiempoEstimado.Horas)]
    [InlineData(241, UnidadTiempoEstimado.Horas)]
    [InlineData(0, UnidadTiempoEstimado.Dias)]
    [InlineData(31, UnidadTiempoEstimado.Dias)]
    public async Task Estimated_time_rejects_values_outside_range_for_unit(decimal valor, UnidadTiempoEstimado unidad)
    {
        var report = await AddReport(EstatusReporte.Asignado);

        var result = await Reports().PutTiempoEstimado(report.Id,
            new ActualizarTiempoEstimadoDTO { TiempoEstimado = valor, Unidad = unidad });

        Assert.IsType<BadRequestObjectResult>(result);
        context.ChangeTracker.Clear();
        Assert.Null((await context.Reportes.FindAsync(report.Id))!.TiempoEstimado);
    }

    [Fact]
    public async Task Estimated_time_accepts_days_and_persists_unit()
    {
        var report = await AddReport(EstatusReporte.Asignado);

        Assert.IsType<NoContentResult>(await Reports().PutTiempoEstimado(report.Id,
            new ActualizarTiempoEstimadoDTO { TiempoEstimado = 2, Unidad = UnidadTiempoEstimado.Dias }));
        context.ChangeTracker.Clear();
        var persisted = (await context.Reportes.FindAsync(report.Id))!;
        Assert.Equal(2, persisted.TiempoEstimado);
        Assert.Equal(UnidadTiempoEstimado.Dias, persisted.TiempoEstimadoUnidad);
    }

    [Fact]
    public async Task Supervising_crew_can_confirm_repair_and_close_the_report()
    {
        var report = await AddReport(EstatusReporte.EnSupervision, resolution: true);
        report.IdCuadrillaSupervisora = 2;
        await context.SaveChangesAsync();

        var result = await Reports("2").PutResultadoSupervision(report.Id,
            new ResolverSupervisionDTO { ConfirmaReparacion = true, Observaciones = "Reparación validada." });

        Assert.IsType<NoContentResult>(result);
        context.ChangeTracker.Clear();
        Assert.Equal(EstatusReporte.Cerrado, (await context.Reportes.FindAsync(report.Id))!.Estatus);
    }

    [Fact]
    public async Task Supervising_crew_sees_the_supervised_report_in_their_own_list()
    {
        var report = await AddReport(EstatusReporte.EnSupervision, resolution: true);
        report.IdCuadrillaSupervisora = 2;
        await context.SaveChangesAsync();

        var controller = Authenticate(new CuadrillasController(context, mapper, cache, null!), "2");
        var result = await controller.GetMisReportes();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var reportes = Assert.IsAssignableFrom<List<ReporteDTO>>(ok.Value);
        var dto = Assert.Single(reportes, r => r.Id == report.Id);
        Assert.Equal(2, dto.IdCuadrillaSupervisora);
        Assert.Equal(1, dto.IdCuadrillaAsignada);
    }

    [Fact]
    public async Task Non_supervising_crew_cannot_decide_supervision()
    {
        var report = await AddReport(EstatusReporte.EnSupervision, resolution: true);
        report.IdCuadrillaSupervisora = 2;
        await context.SaveChangesAsync();

        var result = await Reports().PutResultadoSupervision(report.Id,
            new ResolverSupervisionDTO { ConfirmaReparacion = false });

        Assert.IsType<ForbidResult>(result);
        context.ChangeTracker.Clear();
        Assert.Equal(EstatusReporte.EnSupervision, (await context.Reportes.FindAsync(report.Id))!.Estatus);
    }

    [Fact]
    public async Task Location_rejects_foreign_cuadrilla_without_writing_points()
    {
        var report = await AddReport(EstatusReporte.EnProceso);
        var controller = Authenticate(new SeguimientosUbicacionController(context, mapper, cache), "2");
        Assert.IsType<ForbidResult>(await controller.Post(report.Id, LocationBatch()));
        Assert.Empty(await context.SeguimientosUbicacion.ToListAsync());
    }

    [Fact]
    public async Task Location_records_points_for_authenticated_assigned_cuadrilla()
    {
        var report = await AddReport(EstatusReporte.EnProceso);
        var controller = Authenticate(new SeguimientosUbicacionController(context, mapper, cache));
        Assert.IsType<OkObjectResult>(await controller.Post(report.Id, LocationBatch()));
        context.ChangeTracker.Clear();
        var point = Assert.Single(await context.SeguimientosUbicacion.ToListAsync());
        Assert.Equal(1, point.IdCuadrilla);
        Assert.Equal(report.Id, point.IdReporte);
        Assert.Equal(25m, point.Latitud);
    }

    [Fact]
    public async Task Evidence_rejects_foreign_cuadrilla_without_creating_evidence()
    {
        var report = await AddReport(EstatusReporte.EnProceso);
        var result = await Reports("2").PostEvidencia(report.Id, Evidence());
        Assert.IsType<ForbidResult>(result.Result);
        Assert.Empty(await context.Evidencias.ToListAsync());
    }

    [Fact]
    public async Task Evidence_upload_allows_assigned_cuadrilla_then_completion()
    {
        var report = await AddReport(EstatusReporte.EnProceso);
        Assert.IsType<CreatedAtRouteResult>((await Reports().PostEvidencia(report.Id, Evidence())).Result);
        Assert.IsType<NoContentResult>(await Reports().PutComentariosResolucion(report.Id,
            new ActualizarComentariosResolucionDTO { Motivo = MotivoResolucion.FugaReparada }));
        context.ChangeTracker.Clear();
        Assert.IsType<NoContentResult>(await Reports().PutEstatus(report.Id, EstatusReporte.Completado));
    }

    [Fact]
    public async Task EvidenceAudio_rejects_foreign_cuadrilla_without_creating_evidence()
    {
        var report = await AddReport(EstatusReporte.EnProceso);
        var result = await Reports("2").PostEvidenciaAudio(report.Id, new EvidenciaAudioCreacionDTO { Texto = "Se revisó la fuga." });
        Assert.IsType<ForbidResult>(result.Result);
        Assert.Empty(await context.Evidencias.ToListAsync());
    }

    [Fact]
    public async Task EvidenceAudio_rejects_empty_transcription()
    {
        var report = await AddReport(EstatusReporte.EnProceso);
        var result = await Reports().PostEvidenciaAudio(report.Id, new EvidenciaAudioCreacionDTO { Texto = "   " });
        Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.Empty(await context.Evidencias.ToListAsync());
    }

    [Fact]
    public async Task EvidenceAudio_persists_transcription_without_a_file_and_without_satisfying_resolution()
    {
        var report = await AddReport(EstatusReporte.EnProceso);
        Assert.IsType<CreatedAtRouteResult>((await Reports().PostEvidenciaAudio(report.Id, new EvidenciaAudioCreacionDTO { Texto = "  Se revisó la fuga.  " })).Result);

        var evidencia = Assert.Single(await context.Evidencias.ToListAsync());
        Assert.Equal(TipoEvidencia.Audio, evidencia.Tipo);
        Assert.Equal("Se revisó la fuga.", evidencia.Transcripcion);
        Assert.Equal(string.Empty, evidencia.Archivo);

        // Una evidencia de audio no debe habilitar el cierre del reporte: sigue exigiendo evidencia de Resolucion.
        context.ChangeTracker.Clear();
        var completion = await Reports().PutEstatus(report.Id, EstatusReporte.Completado);
        Assert.IsType<BadRequestObjectResult>(completion);
    }

    [Fact]
    public async Task Availability_rejects_foreign_cuadrilla()
    {
        var controller = Authenticate(new CuadrillasController(context, mapper, cache, null!), "2");
        Assert.IsType<ForbidResult>(await controller.PutDisponibilidad(1,
            new CuadrillaDisponibilidadDTO { EstatusDisponibilidad = EstatusCuadrilla.Disponible }));
        context.ChangeTracker.Clear();
        Assert.Equal(EstatusCuadrilla.Ocupada, (await context.Cuadrillas.FindAsync(1))!.EstatusDisponibilidad);
    }

    [Theory]
    [InlineData(EstatusReporte.Asignado)]
    [InlineData(EstatusReporte.LevantandoInformacion)]
    [InlineData(EstatusReporte.EnProceso)]
    public async Task Availability_cannot_mark_active_cuadrilla_available(EstatusReporte status)
    {
        await AddReport(status);
        var controller = Authenticate(new CuadrillasController(context, mapper, cache, null!));
        Assert.IsType<NoContentResult>(await controller.PutDisponibilidad(1,
            new CuadrillaDisponibilidadDTO { EstatusDisponibilidad = EstatusCuadrilla.Disponible }));
        context.ChangeTracker.Clear();
        Assert.Equal(EstatusCuadrilla.Ocupada, (await context.Cuadrillas.FindAsync(1))!.EstatusDisponibilidad);
    }

    [Theory]
    [InlineData(EstatusCuadrilla.Disponible)]
    [InlineData(EstatusCuadrilla.FueraServicio)]
    public async Task Availability_without_active_reports_accepts_requested_status(EstatusCuadrilla requested)
    {
        await AddReport(EstatusReporte.Completado);
        var controller = Authenticate(new CuadrillasController(context, mapper, cache, null!));
        Assert.IsType<NoContentResult>(await controller.PutDisponibilidad(1,
            new CuadrillaDisponibilidadDTO { EstatusDisponibilidad = requested }));
        context.ChangeTracker.Clear();
        Assert.Equal(requested, (await context.Cuadrillas.FindAsync(1))!.EstatusDisponibilidad);
    }

    [Fact]
    public async Task Availability_check_and_update_run_in_a_serializable_transaction()
    {
        var controller = Authenticate(new CuadrillasController(context, mapper, cache, null!));

        Assert.IsType<NoContentResult>(await controller.PutDisponibilidad(1,
            new CuadrillaDisponibilidadDTO { EstatusDisponibilidad = EstatusCuadrilla.Disponible }));

        Assert.Contains(IsolationLevel.Serializable, transactionSpy.IsolationLevels);
    }

    private async Task<Reporte> AddReport(EstatusReporte status, bool resolution = false)
    {
        var report = new Reporte
        {
            Descripcion = "Water leak", IdCuadrillaAsignada = 1, Estatus = status,
            TipoProblema = TipoProblema.Fuga
        };
        // A report can only ever have reached EnProceso (or beyond) by already having
        // satisfied the in-process-reason gate, so seed that invariant here too.
        if (status is EstatusReporte.EnProceso or EstatusReporte.Completado or EstatusReporte.EnSupervision or EstatusReporte.Cerrado)
        {
            report.MotivoEnProceso = MotivoEnProceso.ComenzandoReparacion;
        }
        if (resolution)
        {
            report.Evidencias.Add(new Evidencia { Tipo = TipoEvidencia.Resolucion, Archivo = "resolution.jpg" });
            report.MotivoResolucion = MotivoResolucion.FugaReparada;
        }
        context.Reportes.Add(report);
        await context.SaveChangesAsync();
        return report;
    }

    private ReportesController Reports(string? subject = "1", string type = "Cuadrilla", string role = "Cuadrilla") =>
        Authenticate(new ReportesController(context, mapper, cache, new TestFileStorage(), null!, jwtServiceMock.Object), subject, type, role);

    private static T Authenticate<T>(T controller, string? subject = "1", string type = "Cuadrilla", string role = "Cuadrilla")
        where T : ControllerBase
    {
        var claims = new List<Claim> { new("tipo", type), new(ClaimTypes.Role, role), new("idCuadrilla", "2") };
        if (subject != null) claims.Add(new(ClaimTypes.NameIdentifier, subject));
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer")) }
        };
        return controller;
    }

    private static SeguimientoUbicacionBatchDTO LocationBatch() => new()
    {
        Ubicaciones = [new SeguimientoUbicacionCreacionDTO { Latitud = 25, Longitud = -100 }]
    };

    private static EvidenciaCreacionDTO Evidence() => new()
    {
        Tipo = TipoEvidencia.Resolucion,
        Archivo = new FormFile(new MemoryStream([1, 2, 3]), 0, 3, "Archivo", "resolution.jpg")
    };

    public void Dispose()
    {
        context.Dispose();
        connection.Dispose();
        services.Dispose();
    }

    private sealed class TestFileStorage : IAlmacenadorArchivos
    {
        public Task<ArchivoValidacionResult> ValidarArchivo(IFormFile archivo) => 
            Task.FromResult(new ArchivoValidacionResult { EsValido = true });
        public Task<ArchivoGuardadoResult> GuardarArchivo(string contenedor, IFormFile archivo) => 
            Task.FromResult(new ArchivoGuardadoResult { Exitoso = true, Url = "/evidencias/resolution.jpg" });
        public Task<ArchivoGuardadoResult> EditarArchivo(string contenedor, IFormFile archivo, string? rutaArchivoActual) => 
            Task.FromResult(new ArchivoGuardadoResult { Exitoso = true, Url = "/evidencias/resolution-editada.jpg" });
        public Task BorrarArchivo(string contenedor, string? rutaArchivo) => Task.CompletedTask;
    }

    private sealed class TransactionSpy : DbTransactionInterceptor
    {
        public List<IsolationLevel> IsolationLevels { get; } = [];

        public override DbTransaction TransactionStarted(
            DbConnection connection,
            TransactionEndEventData eventData,
            DbTransaction result)
        {
            IsolationLevels.Add(result.IsolationLevel);
            return result;
        }
    }
}
