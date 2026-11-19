using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ARJE.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddSectorAndSupervisorRole : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Sector",
                table: "UsuariosSistema",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Sector",
                table: "Cuadrillas",
                type: "int",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "UsuariosSistema",
                keyColumn: "Id",
                keyValue: 1,
                column: "Sector",
                value: null);

            // Las cuadrillas demo ya existentes nunca reciben sector de CuadrillasIniciales
            // (no toca filas existentes), así que se asigna aquí una única vez.
            migrationBuilder.Sql("UPDATE Cuadrillas SET Sector = 1 WHERE UsuarioApp = 'cuadrilla_norte' AND Sector IS NULL");
            migrationBuilder.Sql("UPDATE Cuadrillas SET Sector = 2 WHERE UsuarioApp = 'cuadrilla_centro' AND Sector IS NULL");
            migrationBuilder.Sql("UPDATE Cuadrillas SET Sector = 3 WHERE UsuarioApp = 'cuadrilla_sur' AND Sector IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Sector",
                table: "UsuariosSistema");

            migrationBuilder.DropColumn(
                name: "Sector",
                table: "Cuadrillas");
        }
    }
}
