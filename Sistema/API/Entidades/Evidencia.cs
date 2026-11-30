using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using ARJE.Api.Entidades.Enums;

namespace ARJE.Api.Entidades;

public class Evidencia : IId
{
    public int Id { get; set; }

    [Required]
    public int IdReporte { get; set; }
    public Reporte? Reporte { get; set; }

    [Required]
    public TipoEvidencia Tipo { get; set; }

    // Cadena vacía para TipoEvidencia.Audio, que no tiene archivo asociado (ver Transcripcion).
    // No se vuelve nullable para evitar un ALTER COLUMN de nullability, que SQLite no soporta
    // directamente y obliga a un rebuild de tabla problemático en las pruebas de migraciones.
    [Required]
    [StringLength(500)]
    public string Archivo { get; set; } = string.Empty;

    // Identificador de borrado del almacenador externo (p. ej. delete_url de imgbb), capturado solo al subir.
    [StringLength(500)]
    public string? DeleteUrl { get; set; }

    // Texto transcrito en el dispositivo para TipoEvidencia.Audio; nulo en cualquier otro tipo.
    [StringLength(2000)]
    public string? Transcripcion { get; set; }

    [Required]
    public DateTime FechaCaptura { get; set; } = DateTime.UtcNow;
}