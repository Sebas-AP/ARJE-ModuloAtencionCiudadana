using Microsoft.AspNetCore.Http;

namespace ARJE.Api.Servicios;

public class ArchivoValidacionResult
{
    public bool EsValido { get; set; }
    public string? ErrorMessage { get; set; }
    public string? ContentType { get; set; }
    public long FileSize { get; set; }
}

public class ArchivoGuardadoResult
{
    public bool Exitoso { get; set; }
    public string? Url { get; set; }
    public string? ErrorMessage { get; set; }
    // Identificador que esta implementación necesita para borrar el archivo después (p. ej. el delete_url de imgbb).
    // Las implementaciones que pueden borrar por la misma URL pública (almacenamiento local) la dejan en null.
    public string? DeleteUrl { get; set; }
}

public interface IAlmacenadorArchivos
{
    Task<ArchivoValidacionResult> ValidarArchivo(IFormFile archivo);
    Task<ArchivoGuardadoResult> GuardarArchivo(string contenedor, IFormFile archivo);
    Task<ArchivoGuardadoResult> EditarArchivo(string contenedor, IFormFile archivo, string? rutaArchivoActual);
    // rutaArchivo puede ser null (p. ej. una Evidencia de audio, que nunca tuvo archivo que borrar).
    Task BorrarArchivo(string contenedor, string? rutaArchivo);
}