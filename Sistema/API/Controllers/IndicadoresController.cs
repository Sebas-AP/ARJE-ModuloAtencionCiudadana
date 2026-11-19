using ARJE.Api.DTOs.Indicadores;
using ARJE.Api.Servicios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ARJE.Api.Controllers;

[ApiController]
[Route("api/indicadores")]
[Authorize(Roles = "Administrador,Supervisor")]
public class IndicadoresController : ControllerBase
{
    private readonly IClasificadorService _clasificador;

    public IndicadoresController(IClasificadorService clasificador)
    {
        _clasificador = clasificador;
    }

    [HttpPost("reporte-ia")]
    public async Task<ActionResult<ReporteIndicadoresIADTO>> GenerarReporteIA([FromBody] IndicadoresSnapshotRequestDTO snapshot)
    {
        try
        {
            return Ok(await _clasificador.GenerarReporteIndicadoresAsync(snapshot));
        }
        catch
        {
            return Ok(new ReporteIndicadoresIADTO
            {
                ResumenEjecutivo = "No fue posible generar el análisis con IA en este momento.",
                GeneradoConIA = false,
            });
        }
    }
}
