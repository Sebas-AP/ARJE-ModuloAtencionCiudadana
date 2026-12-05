using ARJE.Api.Entidades.Enums;

namespace ARJE.Api.DTOs.Reporte;

public class ReporteDTO
{
    public int Id { get; set; }
    public string Folio => $"FOL-{Id}-{NumeroContrato}";
    public TipoProblema TipoProblema { get; set; }
    public string? Categoria { get; set; }
    public double? ConfianzaIA { get; set; }
    public string? RazonamientoIA { get; set; }
    public PrioridadReporte Prioridad { get; set; } = PrioridadReporte.Media;
    public double? ScorePrioridad { get; set; }
    public string? JustificacionPrioridad { get; set; }
    public string Descripcion { get; set; } = string.Empty;
    public decimal Latitud { get; set; }
    public decimal Longitud { get; set; }
    public DateTime FechaRecibido { get; set; }
    public EstatusReporte Estatus { get; set; }
    public decimal? TiempoEstimado { get; set; }
    public UnidadTiempoEstimado? TiempoEstimadoUnidad { get; set; }
    public DateTime? FechaProgramada { get; set; }
    public MotivoEnProceso? MotivoEnProceso { get; set; }
    public string? MotivoEnProcesoDetalle { get; set; }
    public MotivoResolucion? MotivoResolucion { get; set; }
    public DateTime? FechaSupervision { get; set; }
    public string? NotasSupervision { get; set; }
    public string? ComentariosResolucion { get; set; }
    public int? IdCuadrillaAsignada { get; set; }
    public string? CuadrillaAsignadaNombre { get; set; }
    public Sector? Sector { get; set; }
    public int? IdCuadrillaSupervisora { get; set; }
    public string? NumeroContrato { get; set; }
    public string? NombreCiudadano { get; set; }
    public string? Direccion { get; set; }
    public int TotalEvidencias { get; set; }
}
