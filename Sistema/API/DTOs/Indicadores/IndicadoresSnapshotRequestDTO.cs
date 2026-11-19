namespace ARJE.Api.DTOs.Indicadores;

public class IndicadoresSnapshotRequestDTO
{
    public string Periodo { get; set; } = "mes";
    public KpisSnapshotDTO Kpis { get; set; } = new();
    public List<PuntoTemporalSnapshotDTO> ReportesPorPeriodo { get; set; } = new();
    public List<EtiquetaTotalDTO> EstadoGeneral { get; set; } = new();
    public List<EtiquetaTotalDTO> Categorias { get; set; } = new();
    public List<CuadrillaSnapshotDTO> Cuadrillas { get; set; } = new();
    public List<EtiquetaTotalDTO> MotivosProceso { get; set; } = new();
    public List<EtiquetaTotalDTO> MotivosResolucion { get; set; } = new();
}

public class KpisSnapshotDTO
{
    public int ReportesHoy { get; set; }
    public int EnProceso { get; set; }
    public int Pendientes { get; set; }
    public int Completados { get; set; }
    public int EfectividadPorcentaje { get; set; }
}

public class PuntoTemporalSnapshotDTO
{
    public string Etiqueta { get; set; } = string.Empty;
    public int Recibidos { get; set; }
    public int Resueltos { get; set; }
}

public class EtiquetaTotalDTO
{
    public string Etiqueta { get; set; } = string.Empty;
    public int Total { get; set; }
}

public class CuadrillaSnapshotDTO
{
    public string Nombre { get; set; } = string.Empty;
    public int ReportesAtendidos { get; set; }
}
