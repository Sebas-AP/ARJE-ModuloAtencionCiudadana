using ARJE.Api.Entidades;
using ARJE.Api.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace ARJE.Api.Servicios;

public class UbicacionesPublisher : IUbicacionesPublisher
{
    public const string EventoUbicacionActualizada = "ubicacionCuadrillaActualizada";

    private readonly IUbicacionesCuadrillaService _ubicaciones;
    private readonly ApplicationDbContext _context;
    private readonly IHubContext<UbicacionesHub> _hubContext;
    private readonly ILogger<UbicacionesPublisher> _logger;

    public UbicacionesPublisher(
        IUbicacionesCuadrillaService ubicaciones,
        ApplicationDbContext context,
        IHubContext<UbicacionesHub> hubContext,
        ILogger<UbicacionesPublisher> logger)
    {
        _ubicaciones = ubicaciones;
        _context = context;
        _hubContext = hubContext;
        _logger = logger;
    }

    public async Task PublicarUltimaAsync(int idCuadrilla, CancellationToken ct)
    {
        var ultima = await _ubicaciones.GetUltimaAsync(idCuadrilla, ct);
        if (ultima?.Posicion == null)
        {
            return;
        }

        try
        {
            var sector = await _context.Cuadrillas
                .Where(c => c.Id == idCuadrilla)
                .Select(c => c.Sector)
                .FirstOrDefaultAsync(ct);

            await _hubContext.Clients.Group(UbicacionesHub.AdminGroup).SendAsync(EventoUbicacionActualizada, ultima, ct);
            if (sector.HasValue)
            {
                await _hubContext.Clients.Group(UbicacionesHub.SectorGroup(sector.Value.ToString())).SendAsync(EventoUbicacionActualizada, ultima, ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "No se pudo emitir la ubicación de la cuadrilla {IdCuadrilla}; la persistencia se conserva.",
                idCuadrilla);
        }
    }
}
