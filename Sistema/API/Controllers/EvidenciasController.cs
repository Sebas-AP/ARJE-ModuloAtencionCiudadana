using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;
using AutoMapper;
using ARJE.Api.Entidades;
using ARJE.Api.DTOs.Evidencia;
using ARJE.Api.Servicios;
using ARJE.Api.Utilidades;

namespace ARJE.Api.Controllers;

[ApiController]
[Route("api/evidencias")]
[Authorize]
public class EvidenciasController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly IMapper _mapper;
    private readonly IOutputCacheStore _outputCacheStore;
    private readonly IAlmacenadorArchivos _almacenadorArchivos;
    private readonly FieldOperationPolicy _fieldOperationPolicy = new();
    private const string ContenedorEvidencias = "evidencias";

    public EvidenciasController(
        ApplicationDbContext context,
        IMapper mapper,
        IOutputCacheStore outputCacheStore,
        IAlmacenadorArchivos almacenadorArchivos)
    {
        _context = context;
        _mapper = mapper;
        _outputCacheStore = outputCacheStore;
        _almacenadorArchivos = almacenadorArchivos;
    }

    [HttpGet("{id:int}")]
    [Authorize(Roles = "Administrador,Cuadrilla")]
    [OutputCache(Tags = new[] { "evidencias" })]
    public async Task<ActionResult<EvidenciaDTO>> Get(int id)
    {
        var evidencia = await _context.Evidencias
            .Include(e => e.Reporte)
            .FirstOrDefaultAsync(e => e.Id == id);
        if (evidencia == null || evidencia.Reporte == null)
        {
            return NotFound();
        }

        if (_fieldOperationPolicy.IsCuadrilla(User) && !_fieldOperationPolicy.CanAccessAssignedReport(evidencia.Reporte, User))
        {
            return Forbid();
        }

        var dto = _mapper.Map<EvidenciaDTO>(evidencia);
        dto.ArchivoUrl = evidencia.Archivo;
        return Ok(dto);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Administrador,Cuadrilla")]
    public async Task<ActionResult> Delete(int id)
    {
        var evidencia = await _context.Evidencias
            .Include(e => e.Reporte)
            .FirstOrDefaultAsync(e => e.Id == id);

        if (evidencia == null)
        {
            return NotFound();
        }

        await _almacenadorArchivos.BorrarArchivo(ContenedorEvidencias, evidencia.DeleteUrl ?? evidencia.Archivo);
        _context.Remove(evidencia);
        await _context.SaveChangesAsync();
        await _outputCacheStore.EvictByTagAsync("evidencias", default);
        await _outputCacheStore.EvictByTagAsync("reportes", default);

        return NoContent();
    }
}