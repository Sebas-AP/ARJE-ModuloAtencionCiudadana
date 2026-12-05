using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;
using AutoMapper;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using ARJE.Api.Entidades;
using ARJE.Api.DTOs.Reporte;
using ARJE.Api.DTOs.Evidencia;
using ARJE.Api.Servicios;
using ARJE.Api.Entidades.Enums;
using ARJE.Api.Utilidades;

namespace ARJE.Api.Controllers;

[ApiController]
[Route("api/reportes")]
[Authorize]
public class ReportesController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly IMapper _mapper;
    private readonly IOutputCacheStore _outputCacheStore;
    private readonly IAlmacenadorArchivos _almacenadorArchivos;
    private readonly IClasificadorService _clasificador;
    private readonly IJwtService _jwtService;
    private readonly FieldOperationPolicy _fieldOperationPolicy = new();
    private const string ContenedorEvidencias = "evidencias";

    public ReportesController(
        ApplicationDbContext context,
        IMapper mapper,
        IOutputCacheStore outputCacheStore,
        IAlmacenadorArchivos almacenadorArchivos,
        IClasificadorService clasificador,
        IJwtService jwtService)
    {
        _context = context;
        _mapper = mapper;
        _outputCacheStore = outputCacheStore;
        _almacenadorArchivos = almacenadorArchivos;
        _clasificador = clasificador;
        _jwtService = jwtService;
    }

    [HttpGet]
    [OutputCache(Tags = new[] { "reportes" })]
    public async Task<ActionResult<List<ReporteDTO>>> Get(
        [FromQuery] int pagina = 1,
        [FromQuery] int registrosPorPagina = 10,
        [FromQuery] EstatusReporte? estatus = null,
        [FromQuery] string? estatusGrupo = null,
        [FromQuery] TipoProblema? tipoProblema = null,
        [FromQuery] string? categoria = null,
        [FromQuery] PrioridadReporte? prioridad = null,
        [FromQuery] bool ordenarPorPrioridad = false,
        [FromQuery] string? ordenarPor = null,
        [FromQuery] int? idCuadrillaAsignada = null,
        [FromQuery] int? idCuadrillaSupervisora = null,
        [FromQuery] DateTime? fechaDesde = null,
        [FromQuery] DateTime? fechaHasta = null,
        [FromQuery] string? numeroContrato = null,
        [FromQuery] string? busqueda = null)
    {
        var queryable = _context.Reportes
            .Include(r => r.CuadrillaAsignada)
            .Include(r => r.Evidencias)
            .AsQueryable();

        if (_fieldOperationPolicy.IsCuadrilla(User))
        {
            int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var authenticatedId);
            if (authenticatedId > 0)
            {
                queryable = queryable.Where(r => r.IdCuadrillaAsignada == authenticatedId);
            }
            else
            {
                return Forbid();
            }
        }

        if (_fieldOperationPolicy.IsSupervisor(User))
        {
            var sector = _fieldOperationPolicy.GetSupervisorSector(User);
            if (sector == null)
            {
                return Forbid();
            }

            queryable = queryable.Where(r => r.CuadrillaAsignada != null && r.CuadrillaAsignada.Sector == sector);
        }

        if (estatus.HasValue)
            queryable = queryable.Where(r => r.Estatus == estatus.Value);

        var grupo = (estatusGrupo ?? string.Empty).Trim().ToLowerInvariant();
        if (grupo == "pendiente")
            queryable = queryable.Where(r => r.Estatus == EstatusReporte.Nuevo);
        else if (grupo is "en proceso" or "en_proceso" or "enproceso")
            queryable = queryable.Where(r => r.Estatus == EstatusReporte.Asignado
                || r.Estatus == EstatusReporte.LevantandoInformacion
                || r.Estatus == EstatusReporte.EnProceso);
        else if (grupo == "resuelto")
            queryable = queryable.Where(r => r.Estatus == EstatusReporte.Completado
                || r.Estatus == EstatusReporte.EnSupervision
                || r.Estatus == EstatusReporte.Cerrado);

        if (tipoProblema.HasValue)
            queryable = queryable.Where(r => r.TipoProblema == tipoProblema.Value);

        if (prioridad.HasValue)
            queryable = queryable.Where(r => r.Prioridad == prioridad.Value);

        if (!string.IsNullOrWhiteSpace(categoria))
        {
            var cat = categoria.Trim();
            queryable = queryable.Where(r => r.Categoria != null && EF.Functions.Like(r.Categoria, $"%{cat}%"));
        }

        if (idCuadrillaAsignada.HasValue)
        {
            if (!_fieldOperationPolicy.IsCuadrilla(User))
            {
                queryable = queryable.Where(r => r.IdCuadrillaAsignada == idCuadrillaAsignada.Value);
            }
        }

        if (idCuadrillaSupervisora.HasValue)
            queryable = queryable.Where(r => r.IdCuadrillaSupervisora == idCuadrillaSupervisora.Value);

        if (fechaDesde.HasValue)
            queryable = queryable.Where(r => r.FechaRecibido >= fechaDesde.Value);

        if (fechaHasta.HasValue)
            queryable = queryable.Where(r => r.FechaRecibido <= fechaHasta.Value);

        if (!string.IsNullOrWhiteSpace(numeroContrato))
        {
            var nc = numeroContrato.Trim();
            queryable = queryable.Where(r => r.NumeroContrato != null &&
                EF.Functions.Like(r.NumeroContrato, $"%{nc}%"));
        }

        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var q = busqueda.Trim();
            queryable = queryable.Where(r =>
                EF.Functions.Like(r.Id.ToString(), $"%{q}%") ||
                EF.Functions.Like(r.Descripcion, $"%{q}%") ||
                (r.Categoria != null && EF.Functions.Like(r.Categoria, $"%{q}%")) ||
                (r.Direccion != null && EF.Functions.Like(r.Direccion, $"%{q}%")) ||
                (r.NumeroContrato != null && EF.Functions.Like(r.NumeroContrato, $"%{q}%")) ||
                (r.NombreCiudadano != null && EF.Functions.Like(r.NombreCiudadano, $"%{q}%")));
        }

        var ordenar = (ordenarPor ?? string.Empty).Trim().ToLowerInvariant();
        if (ordenarPorPrioridad || ordenar == "prioridad")
            queryable = queryable.OrderByDescending(r => r.Prioridad).ThenByDescending(r => r.FechaRecibido);
        else if (ordenar == "fecha_asc" || ordenar == "antiguos")
            queryable = queryable.OrderBy(r => r.FechaRecibido);
        else
            queryable = queryable.OrderByDescending(r => r.FechaRecibido);

        var totalRegistros = await queryable.CountAsync();
        HttpContext.AgregarHeaderCantidadTotalRegistros(totalRegistros);

        var reportes = await queryable.Paginar(pagina, registrosPorPagina).ToListAsync();
        var dtos = _mapper.Map<List<ReporteDTO>>(reportes);
        return Ok(dtos);
    }

    [HttpGet("landing")]
    [AllowAnonymous]
    [OutputCache(Tags = new[] { "reportes" })]
    public async Task<ActionResult<LandingPageDTO>> GetLanding()
    {
        var enProceso = await _context.Reportes
            .Include(r => r.CuadrillaAsignada)
            .Include(r => r.Evidencias)
            .Where(r => r.Estatus == EstatusReporte.EnProceso || r.Estatus == EstatusReporte.LevantandoInformacion)
            .OrderByDescending(r => r.FechaRecibido)
            .Take(6)
            .ToListAsync();

        var nuevos = await _context.Reportes
            .Include(r => r.CuadrillaAsignada)
            .Include(r => r.Evidencias)
            .Where(r => r.Estatus == EstatusReporte.Nuevo || r.Estatus == EstatusReporte.Asignado)
            .OrderByDescending(r => r.FechaRecibido)
            .Take(6)
            .ToListAsync();

        var resultado = new LandingPageDTO
        {
            EnProceso = _mapper.Map<List<ReporteDTO>>(enProceso),
            Nuevos = _mapper.Map<List<ReporteDTO>>(nuevos)
        };

        return Ok(resultado);
    }

    [HttpGet("consulta")]
    [AllowAnonymous]
    [OutputCache(Tags = new[] { "reportes" }, VaryByQueryKeys = new[] { "numeroContrato", "pagina", "registrosPorPagina" })]
    public async Task<ActionResult<ReporteConsultaPaginadoDTO>> ConsultaPublica(
        [FromQuery] string numeroContrato,
        [FromQuery] int pagina = 1,
        [FromQuery] int registrosPorPagina = 10)
    {
        if (string.IsNullOrWhiteSpace(numeroContrato))
        {
            return BadRequest(new { mensaje = "El número de contrato es obligatorio" });
        }

        var contratoNormalizado = numeroContrato.Trim();

        var queryable = _context.Reportes
            .Include(r => r.CuadrillaAsignada)
            .Include(r => r.Evidencias)
            .Where(r => r.NumeroContrato != null && r.NumeroContrato == contratoNormalizado)
            .OrderByDescending(r => r.FechaRecibido);

        var totalRegistros = await queryable.CountAsync();

        var reportes = await queryable
            .Paginar(pagina, registrosPorPagina)
            .ToListAsync();

        var dtos = _mapper.Map<List<ReportePublicoDTO>>(reportes);

        var resultado = new ReporteConsultaPaginadoDTO
        {
            Data = dtos,
            TotalRegistros = totalRegistros,
            Pagina = pagina,
            RegistrosPorPagina = registrosPorPagina,
            TotalPaginas = (int)Math.Ceiling((double)totalRegistros / registrosPorPagina)
        };

        return Ok(resultado);
    }

    [HttpGet("{id:int}", Name = "ObtenerReporte")]
    [OutputCache(Tags = new[] { "reportes" })]
    public async Task<ActionResult<ReporteDetalleDTO>> Get(int id)
    {
        var reporte = await _context.Reportes
            .Include(r => r.CuadrillaAsignada)
            .Include(r => r.CuadrillaSupervisora)
            .Include(r => r.Evidencias)
            .Include(r => r.SeguimientosUbicacion)
                .ThenInclude(s => s.Cuadrilla)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (reporte == null)
        {
            return NotFound();
        }

        if (_fieldOperationPolicy.IsSupervisor(User))
        {
            var sector = _fieldOperationPolicy.GetSupervisorSector(User);
            if (sector == null || reporte.CuadrillaAsignada?.Sector != sector)
            {
                return Forbid();
            }
        }

        var dto = _mapper.Map<ReporteDetalleDTO>(reporte);
        return Ok(dto);
    }

    [HttpGet("{id:int}/publico")]
    [AllowAnonymous]
    [OutputCache(Tags = new[] { "reportes" }, VaryByQueryKeys = new[] { "numeroContrato" })]
    public async Task<ActionResult<ReportePublicoDTO>> GetPublico(int id, [FromQuery] string numeroContrato)
    {
        if (string.IsNullOrWhiteSpace(numeroContrato))
        {
            return BadRequest(new { mensaje = "El número de contrato es obligatorio" });
        }

        var contratoNormalizado = numeroContrato.Trim();

        var reporte = await _context.Reportes
            .Include(r => r.CuadrillaAsignada)
            .Include(r => r.Evidencias)
            .FirstOrDefaultAsync(r => r.Id == id && r.NumeroContrato != null && r.NumeroContrato == contratoNormalizado);

        if (reporte == null)
        {
            return NotFound();
        }

        var dto = _mapper.Map<ReportePublicoDTO>(reporte);
        return Ok(dto);
    }

    [HttpPost]
    [AllowAnonymous]
    public async Task<ActionResult> Post([FromBody] ReporteCreacionDTO creacionDTO)
    {
        if (string.IsNullOrWhiteSpace(creacionDTO.NumeroContrato))
        {
            return BadRequest(new { mensaje = "El número de contrato es obligatorio" });
        }

        if (string.IsNullOrWhiteSpace(creacionDTO.NombreCiudadano))
        {
            return BadRequest(new { mensaje = "El nombre es obligatorio" });
        }

        if (string.IsNullOrWhiteSpace(creacionDTO.TelefonoCiudadano) ||
            creacionDTO.TelefonoCiudadano.Length != 10 ||
            !creacionDTO.TelefonoCiudadano.All(char.IsDigit))
        {
            return BadRequest(new { mensaje = "El teléfono debe ser un número válido de 10 dígitos" });
        }

        var tieneCoordenadas = creacionDTO.Latitud is >= -90 and <= 90 && creacionDTO.Longitud is >= -180 and <= 180
            && !(creacionDTO.Latitud == 0 && creacionDTO.Longitud == 0);
        var direccion = creacionDTO.Direccion?.Trim();
        if (!tieneCoordenadas && string.IsNullOrWhiteSpace(direccion))
        {
            return BadRequest(new { mensaje = "Proporciona una ubicación en el mapa o una dirección de referencia." });
        }

        creacionDTO.Direccion = string.IsNullOrWhiteSpace(direccion) ? null : direccion;

        var reporte = _mapper.Map<Reporte>(creacionDTO);
        reporte.FechaRecibido = DateTime.UtcNow;
        reporte.Estatus = EstatusReporte.Nuevo;

        // Priorizar automáticamente mediante Agente de IA (la categoría ya la elige el ciudadano en la app)
        try
        {
            var clasif = await _clasificador.ClasificarReporteAsync(reporte.Descripcion);
            reporte.ConfianzaIA = clasif.Confianza;
            reporte.RazonamientoIA = clasif.Razonamiento;
            reporte.Prioridad = clasif.Prioridad;
            reporte.ScorePrioridad = clasif.ScorePrioridad;
            reporte.JustificacionPrioridad = clasif.JustificacionPrioridad;
        }
        catch
        {
            reporte.Prioridad = PrioridadReporte.Media;
            reporte.ScorePrioridad = 0.50;
            reporte.JustificacionPrioridad = "Prioridad asignada automáticamente por seguridad";
        }

        _context.Add(reporte);
        await _context.SaveChangesAsync();
        await _outputCacheStore.EvictByTagAsync("reportes", default);

        var uploadToken = _jwtService.GenerarTokenSubidaEvidencia(reporte.Id, 60);

        var dto = new ReporteCiudadanoRespuestaDTO
        {
            Id = reporte.Id,
            TipoProblema = reporte.TipoProblema,
            Categoria = reporte.Categoria,
            Descripcion = reporte.Descripcion,
            Latitud = reporte.Latitud,
            Longitud = reporte.Longitud,
            Direccion = reporte.Direccion,
            FechaRecibido = reporte.FechaRecibido,
            Estatus = reporte.Estatus,
            NumeroContrato = reporte.NumeroContrato,
            NombreCiudadano = reporte.NombreCiudadano,
            UploadToken = uploadToken,
            UploadTokenExpiraEnMinutos = 60
        };
        return CreatedAtRoute("ObtenerReporte", new { id = reporte.Id }, dto);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Administrador")]
    public async Task<ActionResult> Put(int id, [FromBody] ReporteCreacionDTO creacionDTO)
    {
        var reporte = await _context.Reportes.FindAsync(id);
        if (reporte == null)
        {
            return NotFound();
        }

        _mapper.Map(creacionDTO, reporte);
        await _context.SaveChangesAsync();
        await _outputCacheStore.EvictByTagAsync("reportes", default);

        return NoContent();
    }

    [HttpPut("{id:int}/categoria")]
    [Authorize(Roles = "Administrador")]
    public async Task<ActionResult> PutCategoria(int id, [FromBody] ActualizarCategoriaDTO dto)
    {
        var reporte = await _context.Reportes.FindAsync(id);
        if (reporte == null)
        {
            return NotFound();
        }

        if (!string.IsNullOrWhiteSpace(dto.Categoria))
        {
            reporte.Categoria = dto.Categoria.Trim();
        }

        if (dto.TipoProblema.HasValue)
        {
            reporte.TipoProblema = dto.TipoProblema.Value;
        }

        if (!string.IsNullOrWhiteSpace(dto.Razonamiento))
        {
            reporte.RazonamientoIA = dto.Razonamiento.Trim();
        }

        await _context.SaveChangesAsync();
        await _outputCacheStore.EvictByTagAsync("reportes", default);

        return NoContent();
    }

    [HttpPut("{id:int}/prioridad")]
    [Authorize(Roles = "Administrador")]
    public async Task<ActionResult> PutPrioridad(int id, [FromBody] ActualizarPrioridadDTO dto)
    {
        var reporte = await _context.Reportes.FindAsync(id);
        if (reporte == null)
        {
            return NotFound();
        }

        reporte.Prioridad = dto.Prioridad;
        if (!string.IsNullOrWhiteSpace(dto.Justificacion))
        {
            reporte.JustificacionPrioridad = dto.Justificacion.Trim();
        }

        await _context.SaveChangesAsync();
        await _outputCacheStore.EvictByTagAsync("reportes", default);

        return NoContent();
    }

    [HttpPost("{id:int}/revaluar-prioridad")]
    [Authorize(Roles = "Administrador")]
    public async Task<ActionResult<ReporteDetalleDTO>> RevaluarPrioridad(int id)
    {
        var reporte = await _context.Reportes
            .Include(r => r.CuadrillaAsignada)
            .Include(r => r.CuadrillaSupervisora)
            .Include(r => r.Evidencias)
            .Include(r => r.SeguimientosUbicacion)
                .ThenInclude(s => s.Cuadrilla)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (reporte == null)
        {
            return NotFound();
        }

        var clasif = await _clasificador.ClasificarReporteAsync(reporte.Descripcion);
        reporte.Prioridad = clasif.Prioridad;
        reporte.ScorePrioridad = clasif.ScorePrioridad;
        reporte.JustificacionPrioridad = clasif.JustificacionPrioridad;
        reporte.ConfianzaIA = clasif.Confianza;
        reporte.RazonamientoIA = clasif.Razonamiento;

        await _context.SaveChangesAsync();
        await _outputCacheStore.EvictByTagAsync("reportes", default);

        var dto = _mapper.Map<ReporteDetalleDTO>(reporte);
        return Ok(dto);
    }

    [HttpPut("{id:int}/asignar")]
    [Authorize(Roles = "Administrador")]
    public async Task<ActionResult> AsignarCuadrilla(int id, [FromBody] AsignarCuadrillaDTO dto)
    {
        var reporte = await _context.Reportes.FindAsync(id);
        if (reporte == null)
        {
            return NotFound();
        }

        var cuadrilla = await _context.Cuadrillas.FindAsync(dto.IdCuadrilla);
        if (cuadrilla == null)
        {
            return BadRequest(new { mensaje = "La cuadrilla seleccionada no existe." });
        }

        if (dto.LimpiarFechaProgramada)
        {
            reporte.FechaProgramada = null;
        }
        else if (dto.FechaProgramada.HasValue)
        {
            var fechaProgramadaUtc = dto.FechaProgramada.Value.Kind switch
            {
                DateTimeKind.Utc => dto.FechaProgramada.Value,
                DateTimeKind.Local => dto.FechaProgramada.Value.ToUniversalTime(),
                // Los clientes que envían una fecha sin zona la expresan en la hora
                // local de operación (centro de México, UTC-6).
                _ => DateTime.SpecifyKind(dto.FechaProgramada.Value.AddHours(6), DateTimeKind.Utc)
            };

            var hoyLocal = DateTime.UtcNow.AddHours(-6).Date;
            if (fechaProgramadaUtc.AddHours(-6).Date < hoyLocal)
            {
                return BadRequest(new { mensaje = "La fecha de atención no puede ser anterior a hoy." });
            }

            reporte.FechaProgramada = fechaProgramadaUtc;
        }

        if (dto.TiempoEstimado.HasValue)
        {
            var unidad = dto.Unidad ?? UnidadTiempoEstimado.Horas;
            var limiteMaximo = unidad == UnidadTiempoEstimado.Dias ? 30 : 720;
            if (dto.TiempoEstimado.Value < 1 || dto.TiempoEstimado.Value > limiteMaximo)
            {
                return BadRequest(new { mensaje = $"El tiempo estimado debe estar entre 1 y {limiteMaximo} {(unidad == UnidadTiempoEstimado.Dias ? "días" : "horas")}." });
            }

            reporte.TiempoEstimado = dto.TiempoEstimado.Value;
            reporte.TiempoEstimadoUnidad = unidad;
        }

        reporte.IdCuadrillaAsignada = dto.IdCuadrilla;
        reporte.Estatus = EstatusReporte.Asignado;

        cuadrilla.EstatusDisponibilidad = EstatusCuadrilla.Ocupada;

        await _context.SaveChangesAsync();
        await _outputCacheStore.EvictByTagAsync("reportes", default);
        await _outputCacheStore.EvictByTagAsync("cuadrillas", default);

        return NoContent();
    }

    [HttpPut("{id:int}/supervision")]
    [Authorize(Roles = "Administrador,Supervisor")]
    public async Task<ActionResult> ProgramarSupervision(int id, [FromBody] ProgramarSupervisionDTO dto)
    {
        var reporte = await _context.Reportes
            .Include(r => r.CuadrillaAsignada)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (reporte == null)
        {
            return NotFound();
        }

        if (_fieldOperationPolicy.IsSupervisor(User))
        {
            var sector = _fieldOperationPolicy.GetSupervisorSector(User);
            if (sector == null || reporte.CuadrillaAsignada?.Sector != sector)
            {
                return Forbid();
            }
        }

        if (reporte.IdCuadrillaAsignada.HasValue && reporte.IdCuadrillaAsignada == dto.IdCuadrillaSupervisora)
        {
            return BadRequest(new { mensaje = "La visita de supervisión debe asignarse a una cuadrilla distinta a la que atendió el reporte (RF-13)." });
        }

        reporte.IdCuadrillaSupervisora = dto.IdCuadrillaSupervisora;
        reporte.FechaSupervision = dto.FechaSupervision;
        reporte.NotasSupervision = string.IsNullOrWhiteSpace(dto.NotasSupervision)
            ? null
            : dto.NotasSupervision.Trim();
        reporte.Estatus = EstatusReporte.EnSupervision;

        await _context.SaveChangesAsync();
        await _outputCacheStore.EvictByTagAsync("reportes", default);
        await _outputCacheStore.EvictByTagAsync("cuadrillas", default);

        return NoContent();
    }

    [HttpPut("{id:int}/tiempo-estimado")]
    [Authorize(Roles = "Administrador,Cuadrilla")]
    public async Task<ActionResult> PutTiempoEstimado(int id, [FromBody] ActualizarTiempoEstimadoDTO dto)
    {
        var limiteMaximo = dto.Unidad == UnidadTiempoEstimado.Dias ? 30 : 240;
        if (dto.TiempoEstimado < 1 || dto.TiempoEstimado > limiteMaximo)
        {
            return BadRequest(new { mensaje = $"El tiempo estimado debe estar entre 1 y {limiteMaximo} {(dto.Unidad == UnidadTiempoEstimado.Dias ? "días" : "horas")}." });
        }

        var reporte = await _context.Reportes.FindAsync(id);
        if (reporte == null)
        {
            return NotFound();
        }

        if (_fieldOperationPolicy.IsCuadrilla(User) && !_fieldOperationPolicy.CanAccessAssignedReport(reporte, User))
        {
            return Forbid();
        }

        reporte.TiempoEstimado = dto.TiempoEstimado;
        reporte.TiempoEstimadoUnidad = dto.Unidad;
        await _context.SaveChangesAsync();
        await _outputCacheStore.EvictByTagAsync("reportes", default);

        return NoContent();
    }

    [HttpPut("{id:int}/motivo-proceso")]
    [Authorize(Roles = "Administrador,Cuadrilla")]
    public async Task<ActionResult> PutMotivoEnProceso(int id, [FromBody] ActualizarMotivoEnProcesoDTO dto)
    {
        if (dto.Motivo == MotivoEnProceso.Otro && string.IsNullOrWhiteSpace(dto.Detalle))
        {
            return BadRequest(new { mensaje = "Debes especificar el motivo cuando seleccionas \"Otro\"." });
        }

        if (dto.Detalle?.Length > 500)
        {
            return BadRequest(new { mensaje = "El detalle del motivo no puede superar los 500 caracteres." });
        }

        var reporte = await _context.Reportes.FindAsync(id);
        if (reporte == null)
        {
            return NotFound();
        }

        if (_fieldOperationPolicy.IsCuadrilla(User) && !_fieldOperationPolicy.CanAccessAssignedReport(reporte, User))
        {
            return Forbid();
        }

        if (reporte.Estatus is not (EstatusReporte.LevantandoInformacion or EstatusReporte.EnProceso))
        {
            return BadRequest(new { mensaje = "El motivo de atención solo puede registrarse mientras el reporte está en proceso." });
        }

        reporte.MotivoEnProceso = dto.Motivo;
        reporte.MotivoEnProcesoDetalle = dto.Motivo == MotivoEnProceso.Otro ? dto.Detalle!.Trim() : null;
        _context.HistorialMotivosEnProceso.Add(new HistorialMotivoEnProceso
        {
            IdReporte = id,
            Motivo = reporte.MotivoEnProceso.Value,
            Detalle = reporte.MotivoEnProcesoDetalle
        });
        await _context.SaveChangesAsync();
        await _outputCacheStore.EvictByTagAsync("reportes", default);

        return NoContent();
    }

    [HttpGet("motivo-proceso/historial")]
    [Authorize(Roles = "Administrador,Supervisor")]
    public async Task<ActionResult<List<HistorialMotivoEnProcesoDTO>>> GetHistorialMotivoEnProcesoGlobal()
    {
        var queryable = _context.HistorialMotivosEnProceso.AsQueryable();

        // El Supervisor solo puede consultar los motivos de los reportes de su sector.
        if (_fieldOperationPolicy.IsSupervisor(User))
        {
            var sector = _fieldOperationPolicy.GetSupervisorSector(User);
            if (sector == null)
            {
                return Forbid();
            }

            queryable = queryable.Where(h => h.Reporte != null
                && h.Reporte.CuadrillaAsignada != null
                && h.Reporte.CuadrillaAsignada.Sector == sector);
        }

        var historial = await queryable
            .OrderBy(h => h.FechaRegistro)
            .ToListAsync();

        return Ok(_mapper.Map<List<HistorialMotivoEnProcesoDTO>>(historial));
    }

    [HttpGet("{id:int}/motivo-proceso/historial")]
    [Authorize(Roles = "Administrador,Supervisor")]
    public async Task<ActionResult<List<HistorialMotivoEnProcesoDTO>>> GetHistorialMotivoEnProceso(int id)
    {
        var reporte = await _context.Reportes
            .Include(r => r.CuadrillaAsignada)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (reporte == null)
        {
            return NotFound();
        }

        if (_fieldOperationPolicy.IsSupervisor(User))
        {
            var sector = _fieldOperationPolicy.GetSupervisorSector(User);
            if (sector == null || reporte.CuadrillaAsignada?.Sector != sector)
            {
                return Forbid();
            }
        }

        var historial = await _context.HistorialMotivosEnProceso
            .Where(h => h.IdReporte == id)
            .OrderBy(h => h.FechaRegistro)
            .ToListAsync();

        return Ok(_mapper.Map<List<HistorialMotivoEnProcesoDTO>>(historial));
    }

    [HttpPut("{id:int}/comentarios-resolucion")]
    [Authorize(Roles = "Administrador,Cuadrilla")]
    public async Task<ActionResult> PutComentariosResolucion(int id, [FromBody] ActualizarComentariosResolucionDTO dto)
    {
        if (dto.Motivo == MotivoResolucion.Otro
            && (string.IsNullOrWhiteSpace(dto.ComentariosResolucion) || dto.ComentariosResolucion.Length > 2000))
        {
            return BadRequest(new { mensaje = "Los comentarios de resolución deben contener entre 1 y 2000 caracteres cuando el motivo es \"Otro\"." });
        }

        var reporte = await _context.Reportes.FindAsync(id);
        if (reporte == null)
        {
            return NotFound();
        }

        if (_fieldOperationPolicy.IsCuadrilla(User) && !_fieldOperationPolicy.CanAccessAssignedReport(reporte, User))
        {
            return Forbid();
        }

        reporte.MotivoResolucion = dto.Motivo;
        reporte.ComentariosResolucion = dto.Motivo == MotivoResolucion.Otro ? dto.ComentariosResolucion!.Trim() : null;
        await _context.SaveChangesAsync();
        await _outputCacheStore.EvictByTagAsync("reportes", default);

        return NoContent();
    }

    [HttpPut("{id:int}/supervision/resultado")]
    [Authorize(Roles = "Administrador,Cuadrilla")]
    public async Task<ActionResult> PutResultadoSupervision(int id, [FromBody] ResolverSupervisionDTO dto)
    {
        var reporte = await _context.Reportes.FindAsync(id);
        if (reporte == null)
        {
            return NotFound();
        }

        if (_fieldOperationPolicy.IsCuadrilla(User) && !_fieldOperationPolicy.CanAccessSupervisedReport(reporte, User))
        {
            return Forbid();
        }

        if (reporte.Estatus != EstatusReporte.EnSupervision)
        {
            return BadRequest(new { mensaje = "El reporte no está pendiente de supervisión." });
        }

        reporte.NotasSupervision = string.IsNullOrWhiteSpace(dto.Observaciones)
            ? reporte.NotasSupervision
            : dto.Observaciones.Trim();
        reporte.Estatus = dto.ConfirmaReparacion ? EstatusReporte.Cerrado : EstatusReporte.EnProceso;

        if (!dto.ConfirmaReparacion && reporte.IdCuadrillaAsignada.HasValue)
        {
            var cuadrilla = await _context.Cuadrillas.FindAsync(reporte.IdCuadrillaAsignada.Value);
            if (cuadrilla != null && cuadrilla.EstatusDisponibilidad != EstatusCuadrilla.FueraServicio)
            {
                cuadrilla.EstatusDisponibilidad = EstatusCuadrilla.Ocupada;
            }
        }

        await _context.SaveChangesAsync();
        await _outputCacheStore.EvictByTagAsync("reportes", default);
        await _outputCacheStore.EvictByTagAsync("cuadrillas", default);

        return NoContent();
    }

    [HttpPut("{id:int}/estatus")]
    [Authorize(Roles = "Administrador,Cuadrilla")]
    public async Task<ActionResult> PutEstatus(int id, [FromBody] EstatusReporte nuevoEstatus)
    {
        var reporte = await _context.Reportes
            .Include(r => r.Evidencias)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (reporte == null)
        {
            return NotFound();
        }

        if (_fieldOperationPolicy.IsCuadrilla(User))
        {
            if (!_fieldOperationPolicy.CanAccessAssignedReport(reporte, User))
            {
                return Forbid();
            }

            if (reporte.Estatus != nuevoEstatus && !_fieldOperationPolicy.IsAllowedTransition(reporte.Estatus, nuevoEstatus))
            {
                return BadRequest(new { mensaje = "La transición de estatus solicitada no está permitida." });
            }
        }

        if (nuevoEstatus == EstatusReporte.EnProceso && !_fieldOperationPolicy.EnsureHasInProcessReason(reporte).IsAllowed)
        {
            return BadRequest(new { mensaje = "Se requiere registrar el motivo por el que el reporte está en proceso." });
        }

        if (nuevoEstatus == EstatusReporte.Completado && !_fieldOperationPolicy.EnsureCanComplete(reporte).IsAllowed)
        {
            return BadRequest(new { mensaje = "Se requiere evidencia de resolución y el motivo de resolución para completar el reporte." });
        }

        if (reporte.Estatus == nuevoEstatus)
        {
            return NoContent();
        }

        reporte.Estatus = nuevoEstatus;

        // Establecer fecha de resolución al completar
        if (nuevoEstatus == EstatusReporte.Completado)
        {
            reporte.FechaResolucion = DateTime.UtcNow;
        }

        if (reporte.IdCuadrillaAsignada.HasValue)
        {
            var cuadrilla = await _context.Cuadrillas.FindAsync(reporte.IdCuadrillaAsignada.Value);
            if (cuadrilla != null)
            {
                var otrosEstatus = await _context.Reportes
                    .Where(r => r.IdCuadrillaAsignada == reporte.IdCuadrillaAsignada && r.Id != id)
                    .Select(r => r.Estatus)
                    .ToListAsync();
                cuadrilla.EstatusDisponibilidad = _fieldOperationPolicy.ResolveAvailability(
                    cuadrilla.EstatusDisponibilidad == EstatusCuadrilla.FueraServicio
                        ? EstatusCuadrilla.FueraServicio
                        : EstatusCuadrilla.Disponible,
                    otrosEstatus.Append(nuevoEstatus));
            }
        }

        await _context.SaveChangesAsync();
        await _outputCacheStore.EvictByTagAsync("reportes", default);
        await _outputCacheStore.EvictByTagAsync("cuadrillas", default);

        return NoContent();
    }

    [HttpPost("{id:int}/evidencias")]
    [Authorize(Roles = "Administrador,Cuadrilla")]
    public async Task<ActionResult<EvidenciaDTO>> PostEvidencia(int id, [FromForm] EvidenciaCreacionDTO creacionDTO)
    {
        var reporte = await _context.Reportes.FindAsync(id);
        if (reporte == null)
        {
            return NotFound();
        }

        if (_fieldOperationPolicy.IsCuadrilla(User) && !_fieldOperationPolicy.CanAccessAssignedReport(reporte, User))
        {
            return Forbid();
        }

        // Validar archivo antes de guardar
        var validacion = await _almacenadorArchivos.ValidarArchivo(creacionDTO.Archivo);
        if (!validacion.EsValido)
        {
            return BadRequest(new { mensaje = validacion.ErrorMessage });
        }

        var resultadoGuardado = await _almacenadorArchivos.GuardarArchivo(ContenedorEvidencias, creacionDTO.Archivo);
        if (!resultadoGuardado.Exitoso)
        {
            return BadRequest(new { mensaje = resultadoGuardado.ErrorMessage });
        }

        var evidencia = new Evidencia
        {
            IdReporte = id,
            Tipo = creacionDTO.Tipo,
            Archivo = resultadoGuardado.Url!,
            DeleteUrl = resultadoGuardado.DeleteUrl,
            FechaCaptura = DateTime.UtcNow
        };

        try
        {
            _context.Add(evidencia);
            await _context.SaveChangesAsync();
            await _outputCacheStore.EvictByTagAsync("reportes", default);

            var dto = _mapper.Map<EvidenciaDTO>(evidencia);
            dto.ArchivoUrl = resultadoGuardado.Url!;

            return CreatedAtRoute("ObtenerReporte", new { id = reporte.Id }, dto);
        }
        catch
        {
            // Rollback: borrar archivo si falla la BD
            await _almacenadorArchivos.BorrarArchivo(ContenedorEvidencias, resultadoGuardado.DeleteUrl ?? resultadoGuardado.Url!);
            throw;
        }
    }

    [HttpPost("{id:int}/evidencias/audio")]
    [Authorize(Roles = "Administrador,Cuadrilla")]
    public async Task<ActionResult<EvidenciaDTO>> PostEvidenciaAudio(int id, [FromBody] EvidenciaAudioCreacionDTO dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Texto))
        {
            return BadRequest(new { mensaje = "La transcripción no puede estar vacía." });
        }

        var reporte = await _context.Reportes.FindAsync(id);
        if (reporte == null)
        {
            return NotFound();
        }

        if (_fieldOperationPolicy.IsCuadrilla(User) && !_fieldOperationPolicy.CanAccessAssignedReport(reporte, User))
        {
            return Forbid();
        }

        var evidencia = new Evidencia
        {
            IdReporte = id,
            Tipo = TipoEvidencia.Audio,
            Transcripcion = dto.Texto.Trim(),
            FechaCaptura = DateTime.UtcNow
        };

        _context.Add(evidencia);
        await _context.SaveChangesAsync();
        await _outputCacheStore.EvictByTagAsync("reportes", default);

        var resultado = _mapper.Map<EvidenciaDTO>(evidencia);
        return CreatedAtRoute("ObtenerReporte", new { id = reporte.Id }, resultado);
    }

    [HttpPost("{id:int}/evidencias/ciudadano")]
    [AllowAnonymous]
    public async Task<ActionResult<EvidenciaPublicoDTO>> PostEvidenciaCiudadano(int id, [FromForm] EvidenciaCreacionDTO creacionDTO, [FromQuery] string uploadToken)
    {
        if (string.IsNullOrWhiteSpace(uploadToken))
        {
            return BadRequest(new { mensaje = "Token de subida requerido" });
        }

        var (esValido, reporteIdToken) = _jwtService.ValidarTokenSubidaEvidencia(uploadToken);
        if (!esValido || reporteIdToken != id)
        {
            return Unauthorized(new { mensaje = "Token de subida inválido o expirado" });
        }

        var reporte = await _context.Reportes.FindAsync(id);
        if (reporte == null)
        {
            return NotFound();
        }

        if (creacionDTO.Tipo != TipoEvidencia.Inicial)
        {
            return BadRequest(new { mensaje = "Solo se permite evidencia inicial para ciudadano" });
        }

        // Validar archivo antes de guardar
        var validacion = await _almacenadorArchivos.ValidarArchivo(creacionDTO.Archivo);
        if (!validacion.EsValido)
        {
            return BadRequest(new { mensaje = validacion.ErrorMessage });
        }

        var resultadoGuardado = await _almacenadorArchivos.GuardarArchivo(ContenedorEvidencias, creacionDTO.Archivo);
        if (!resultadoGuardado.Exitoso)
        {
            return BadRequest(new { mensaje = resultadoGuardado.ErrorMessage });
        }

        var evidencia = new Evidencia
        {
            IdReporte = id,
            Tipo = creacionDTO.Tipo,
            Archivo = resultadoGuardado.Url!,
            DeleteUrl = resultadoGuardado.DeleteUrl,
            FechaCaptura = DateTime.UtcNow
        };

        try
        {
            _context.Add(evidencia);
            await _context.SaveChangesAsync();
            await _outputCacheStore.EvictByTagAsync("reportes", default);

            var dto = _mapper.Map<EvidenciaPublicoDTO>(evidencia);
            return CreatedAtRoute("ObtenerReporte", new { id = reporte.Id }, dto);
        }
        catch
        {
            // Rollback: borrar archivo si falla la BD
            await _almacenadorArchivos.BorrarArchivo(ContenedorEvidencias, resultadoGuardado.DeleteUrl ?? resultadoGuardado.Url!);
            throw;
        }
    }

    [HttpGet("{id:int}/evidencias")]
    [Authorize(Roles = "Administrador,Cuadrilla")]
    [OutputCache(Tags = new[] { "reportes" })]
    public async Task<ActionResult<List<EvidenciaDTO>>> GetEvidencias(int id)
    {
        var reporte = await _context.Reportes.FindAsync(id);
        if (reporte == null)
        {
            return NotFound();
        }

        if (_fieldOperationPolicy.IsCuadrilla(User) && !_fieldOperationPolicy.CanAccessAssignedReport(reporte, User))
        {
            return Forbid();
        }

        var evidencias = await _context.Evidencias
            .Where(e => e.IdReporte == id)
            .ToListAsync();

        var dtos = _mapper.Map<List<EvidenciaDTO>>(evidencias);
        return Ok(dtos);
    }

    [HttpGet("{id:int}/evidencias/publico")]
    [AllowAnonymous]
    [OutputCache(Tags = new[] { "reportes" }, VaryByQueryKeys = new[] { "numeroContrato" })]
    public async Task<ActionResult<List<EvidenciaPublicoDTO>>> GetEvidenciasPublico(int id, [FromQuery] string numeroContrato)
    {
        if (string.IsNullOrWhiteSpace(numeroContrato))
        {
            return BadRequest(new { mensaje = "El número de contrato es obligatorio" });
        }

        var contratoNormalizado = numeroContrato.Trim();

        var reporte = await _context.Reportes
            .FirstOrDefaultAsync(r => r.Id == id && r.NumeroContrato != null && r.NumeroContrato == contratoNormalizado);

        if (reporte == null)
        {
            return NotFound();
        }

        var evidencias = await _context.Evidencias
            .Where(e => e.IdReporte == id)
            .ToListAsync();

        var dtos = _mapper.Map<List<EvidenciaPublicoDTO>>(evidencias);
        return Ok(dtos);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Administrador")]
    public async Task<ActionResult> Delete(int id)
    {
        var reporte = await _context.Reportes
            .Include(r => r.Evidencias)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (reporte == null)
        {
            return NotFound();
        }

        foreach (var evidencia in reporte.Evidencias)
        {
            await _almacenadorArchivos.BorrarArchivo(ContenedorEvidencias, evidencia.DeleteUrl ?? evidencia.Archivo);
        }

        _context.Remove(reporte);
        await _context.SaveChangesAsync();
        await _outputCacheStore.EvictByTagAsync("reportes", default);

        return NoContent();
    }
}

public class LandingPageDTO
{
    public List<ReporteDTO> EnProceso { get; set; } = new();
    public List<ReporteDTO> Nuevos { get; set; } = new();
}

public class ActualizarCategoriaDTO
{
    public string? Categoria { get; set; }
    public TipoProblema? TipoProblema { get; set; }
    public string? Razonamiento { get; set; }
}

public class EvidenciaAudioCreacionDTO
{
    [StringLength(2000)]
    public string Texto { get; set; } = string.Empty;
}

public class AsignarCuadrillaDTO
{
    public int IdCuadrilla { get; set; }
    public decimal? TiempoEstimado { get; set; }
    public UnidadTiempoEstimado? Unidad { get; set; }
    public DateTime? FechaProgramada { get; set; }
    public bool LimpiarFechaProgramada { get; set; }
}

public class ProgramarSupervisionDTO
{
    public int IdCuadrillaSupervisora { get; set; }
    public DateTime? FechaSupervision { get; set; }
    public string? NotasSupervision { get; set; }
}

public class ActualizarTiempoEstimadoDTO
{
    public decimal TiempoEstimado { get; set; }
    public UnidadTiempoEstimado Unidad { get; set; } = UnidadTiempoEstimado.Horas;
}

public class ActualizarComentariosResolucionDTO
{
    public MotivoResolucion Motivo { get; set; }
    public string? ComentariosResolucion { get; set; }
}

public class ActualizarMotivoEnProcesoDTO
{
    public MotivoEnProceso Motivo { get; set; }
    public string? Detalle { get; set; }
}

public class ResolverSupervisionDTO
{
    public bool ConfirmaReparacion { get; set; }
    public string? Observaciones { get; set; }
}
