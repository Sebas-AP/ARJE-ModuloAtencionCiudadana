using ARJE.Api.DTOs.Cuadrilla;
using ARJE.Api.Entidades;
using ARJE.Api.Entidades.Enums;
using ARJE.Api.Utilidades;
using AutoMapper;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ARJE.Api.Tests;

public class CuadrillaCreacionSectorTests
{
    private readonly IMapper mapper = new MapperConfiguration(c => c.AddProfile<AutoMapperProfiles>(), NullLoggerFactory.Instance).CreateMapper();

    [Theory]
    [InlineData(Sector.Sur)]
    [InlineData(null)]
    public void Crear_cuadrilla_conserva_el_sector_opcional(Sector? sector)
    {
        var cuadrilla = mapper.Map<Cuadrilla>(new CuadrillaCreacionDTO
        {
            Nombre = "Nueva",
            UsuarioApp = "nueva",
            Password = "Secreta123!",
            Sector = sector
        });

        Assert.Equal(sector, cuadrilla.Sector);
    }
}
