using System.ComponentModel.DataAnnotations;
using ARJE.Api.Entidades.Enums;

namespace ARJE.Api.Entidades;

public class HistorialMotivoEnProceso : IId
{
    public int Id { get; set; }

    [Required]
    public int IdReporte { get; set; }
    public Reporte? Reporte { get; set; }

    [Required]
    public MotivoEnProceso Motivo { get; set; }

    [StringLength(500)]
    public string? Detalle { get; set; }

    [Required]
    public DateTime FechaRegistro { get; set; } = DateTime.UtcNow;
}
