using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using ARJE.Api.Entidades.Enums;

namespace ARJE.Api.Entidades;

public class Reporte : IId
{
    public int Id { get; set; }

    [Required]
    public TipoProblema TipoProblema { get; set; }

    [StringLength(100)]
    public string? Categoria { get; set; }

    public double? ConfianzaIA { get; set; }

    [StringLength(500)]
    public string? RazonamientoIA { get; set; }

    [Required]
    public PrioridadReporte Prioridad { get; set; } = PrioridadReporte.Media;

    public double? ScorePrioridad { get; set; }

    [StringLength(500)]
    public string? JustificacionPrioridad { get; set; }

    [Required]
    [StringLength(2000)]
    public string Descripcion { get; set; } = string.Empty;

    [Required]
    [Column(TypeName = "decimal(18,15)")]
    public decimal Latitud { get; set; }

    [Required]
    [Column(TypeName = "decimal(18,15)")]
    public decimal Longitud { get; set; }

    [StringLength(300)]
    public string? Direccion { get; set; }

    [Required]
    public DateTime FechaRecibido { get; set; } = DateTime.UtcNow;

    [Required]
    public EstatusReporte Estatus { get; set; } = EstatusReporte.Nuevo;

    public decimal? TiempoEstimado { get; set; }

    public UnidadTiempoEstimado? TiempoEstimadoUnidad { get; set; }

    // Fecha en la que la cuadrilla debe atender el reporte. Es independiente del
    // tiempo estimado de resolución, por lo que un reporte puede tener ambos.
    public DateTime? FechaProgramada { get; set; }

    public MotivoEnProceso? MotivoEnProceso { get; set; }

    [StringLength(500)]
    public string? MotivoEnProcesoDetalle { get; set; }

    public MotivoResolucion? MotivoResolucion { get; set; }

    public DateTime? FechaSupervision { get; set; }

    [StringLength(1000)]
    public string? NotasSupervision { get; set; }

    [StringLength(2000)]
    public string? ComentariosResolucion { get; set; }

    public DateTime? FechaResolucion { get; set; }

    public int? IdCuadrillaAsignada { get; set; }
    public Cuadrilla? CuadrillaAsignada { get; set; }

    public int? IdCuadrillaSupervisora { get; set; }
    public Cuadrilla? CuadrillaSupervisora { get; set; }

    [StringLength(50)]
    public string? NumeroContrato { get; set; }

    [StringLength(100)]
    public string? NombreCiudadano { get; set; }

    [StringLength(20)]
    [RegularExpression(@"^\d{10}$")]
    public string? TelefonoCiudadano { get; set; }

    public List<Evidencia> Evidencias { get; set; } = new();
    public List<SeguimientoUbicacion> SeguimientosUbicacion { get; set; } = new();
    public List<HistorialMotivoEnProceso> HistorialMotivosEnProceso { get; set; } = new();
}
