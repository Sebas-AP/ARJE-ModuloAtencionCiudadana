using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace ARJE.Api.Hubs;

[Authorize(Roles = "Administrador,Supervisor")]
public class UbicacionesHub : Hub
{
    public const string AdminGroup = "admins";

    public static string SectorGroup(string sector) => $"sector:{sector}";

    public override async Task OnConnectedAsync()
    {
        if (Context.User?.IsInRole("Administrador") == true)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, AdminGroup);
        }
        else
        {
            var sector = Context.User?.FindFirst("sector")?.Value;
            if (!string.IsNullOrEmpty(sector))
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, SectorGroup(sector));
            }
        }

        await base.OnConnectedAsync();
    }
}
