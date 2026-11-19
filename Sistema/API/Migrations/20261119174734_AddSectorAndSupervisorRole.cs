using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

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
                columns: new[] { "PasswordHash", "Sector" },
                values: new object[] { "$2a$11$s4LKODfT4bAOpfNnvX7Xfuf247uVR/Q.unxxwzsW3tFla3Z8KYbM6", null });

            migrationBuilder.InsertData(
                table: "UsuariosSistema",
                columns: new[] { "Id", "Activo", "Nombre", "PasswordHash", "Rol", "Sector", "Usuario" },
                values: new object[,]
                {
                    { 2, true, "Supervisor Sector Norte", "$2a$11$v7naO2RkY216oBLd1wMGoe3obUspqcBfVQzBe/ofkR1XGBBT79yom", 3, 1, "sup_norte" },
                    { 3, true, "Supervisor Sector Sur", "$2a$11$gw/UvoTZFTStvKGnqqqMduJKeNrgszUjKGIwtg3hzh3w5XkbqsDIS", 3, 3, "sup_sur" },
                    { 4, true, "Supervisor Sector Centro", "$2a$11$PPht7U89wCX.jrJq0Aq4iOQ1d7wKPia9mSNKo4SEzxUPtw.M0mG2m", 3, 2, "sup_centro" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "UsuariosSistema",
                keyColumn: "Id",
                keyValue: 2);

            migrationBuilder.DeleteData(
                table: "UsuariosSistema",
                keyColumn: "Id",
                keyValue: 3);

            migrationBuilder.DeleteData(
                table: "UsuariosSistema",
                keyColumn: "Id",
                keyValue: 4);

            migrationBuilder.DropColumn(
                name: "Sector",
                table: "UsuariosSistema");

            migrationBuilder.DropColumn(
                name: "Sector",
                table: "Cuadrillas");

            migrationBuilder.UpdateData(
                table: "UsuariosSistema",
                keyColumn: "Id",
                keyValue: 1,
                column: "PasswordHash",
                value: "$2a$11$d1aq3bIi7V5kfsjxV5uZSuezczSzJCaALlXRT2k9oEqd/0QrVBnDa");
        }
    }
}
