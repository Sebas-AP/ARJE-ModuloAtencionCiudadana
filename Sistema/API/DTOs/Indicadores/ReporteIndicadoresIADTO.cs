namespace ARJE.Api.DTOs.Indicadores;

public class ReporteIndicadoresIADTO
{
    public string ResumenEjecutivo { get; set; } = string.Empty;
    public List<SeccionExplicacionDTO> Secciones { get; set; } = new();
    public List<string> Recomendaciones { get; set; } = new();
    public bool GeneradoConIA { get; set; }
    public DateTime FechaGeneracion { get; set; } = DateTime.UtcNow;
}

public class SeccionExplicacionDTO
{
    public string Id { get; set; } = string.Empty;
    public string Titulo { get; set; } = string.Empty;
    public string Explicacion { get; set; } = string.Empty;
}
