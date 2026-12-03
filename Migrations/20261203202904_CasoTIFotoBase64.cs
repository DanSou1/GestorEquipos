using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GestorEquipos.Migrations
{
    /// <inheritdoc />
    public partial class CasoTIFotoBase64 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FotoFileName",
                table: "CasoTI");

            migrationBuilder.AddColumn<string>(
                name: "FotoBase64",
                table: "CasoTI",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FotoBase64",
                table: "CasoTI");

            migrationBuilder.AddColumn<string>(
                name: "FotoFileName",
                table: "CasoTI",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);
        }
    }
}
