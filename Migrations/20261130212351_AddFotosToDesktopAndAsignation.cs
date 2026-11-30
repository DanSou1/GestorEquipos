using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GestorEquipos.Migrations
{
    /// <inheritdoc />
    public partial class AddFotosToDesktopAndAsignation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FotoContentType",
                table: "Desktop",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FotoFileName",
                table: "Desktop",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FotoNovedadContentType",
                table: "Desktop",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FotoNovedadFileName",
                table: "Desktop",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NovedadDescripcion",
                table: "Desktop",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FotoContentType",
                table: "Asignation",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FotoFileName",
                table: "Asignation",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FotoNovedadContentType",
                table: "Asignation",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FotoNovedadFileName",
                table: "Asignation",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NovedadDescripcion",
                table: "Asignation",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FotoContentType",
                table: "Desktop");

            migrationBuilder.DropColumn(
                name: "FotoFileName",
                table: "Desktop");

            migrationBuilder.DropColumn(
                name: "FotoNovedadContentType",
                table: "Desktop");

            migrationBuilder.DropColumn(
                name: "FotoNovedadFileName",
                table: "Desktop");

            migrationBuilder.DropColumn(
                name: "NovedadDescripcion",
                table: "Desktop");

            migrationBuilder.DropColumn(
                name: "FotoContentType",
                table: "Asignation");

            migrationBuilder.DropColumn(
                name: "FotoFileName",
                table: "Asignation");

            migrationBuilder.DropColumn(
                name: "FotoNovedadContentType",
                table: "Asignation");

            migrationBuilder.DropColumn(
                name: "FotoNovedadFileName",
                table: "Asignation");

            migrationBuilder.DropColumn(
                name: "NovedadDescripcion",
                table: "Asignation");
        }
    }
}
