using System.ComponentModel.DataAnnotations;
using ARJE.Api.Entidades.Enums;

namespace ARJE.Api.DTOs.Reporte;

public class ReporteCreacionDTO
{
    [Required]
    public TipoProblema TipoProblema { get; set; }

    [StringLength(100)]
    public string? Categoria { get; set; }

    public double? ConfianzaIA { get; set; }

    [StringLength(500)]
    public string? RazonamientoIA { get; set; }

    [Required]
    [StringLength(2000)]
    public string Descripcion { get; set; } = string.Empty;

    [Range(-90, 90)]
    public decimal Latitud { get; set; }

    [Range(-180, 180)]
    public decimal Longitud { get; set; }

    [StringLength(50)]
    public string? NumeroContrato { get; set; }

    [StringLength(100)]
    public string? NombreCiudadano { get; set; }

    [RegularExpression(@"^\d{10}$")]
    public string? TelefonoCiudadano { get; set; }

    [StringLength(300)]
    public string? Direccion { get; set; }
}
