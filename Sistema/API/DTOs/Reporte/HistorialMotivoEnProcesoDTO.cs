using ARJE.Api.Entidades.Enums;

namespace ARJE.Api.DTOs.Reporte;

public class HistorialMotivoEnProcesoDTO
{
    public int Id { get; set; }
    public MotivoEnProceso Motivo { get; set; }
    public string? Detalle { get; set; }
    public DateTime FechaRegistro { get; set; }
}
