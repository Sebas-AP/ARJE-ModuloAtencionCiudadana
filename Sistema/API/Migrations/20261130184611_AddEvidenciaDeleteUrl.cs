using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ARJE.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddEvidenciaDeleteUrl : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DeleteUrl",
                table: "Evidencias",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.UpdateData(
                table: "UsuariosSistema",
                keyColumn: "Id",
                keyValue: 1,
                column: "PasswordHash",
                value: "$2a$11$TCbcusiO4Sv5WHzH70vSzOxvvAJDf4bITtK6up3pV8X9L7/S7ROWS");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DeleteUrl",
                table: "Evidencias");

            migrationBuilder.UpdateData(
                table: "UsuariosSistema",
                keyColumn: "Id",
                keyValue: 1,
                column: "PasswordHash",
                value: "$2a$11$hzp8UrDEV211s/SdiiDpY.Dye43hC6qWvlC9VIC4B2q2hEfseZXLK");
        }
    }
}
