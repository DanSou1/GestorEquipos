using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GestorEquipos.Migrations
{
    /// <inheritdoc />
    public partial class AddFotosToPeripheralAndPeripheralAssignment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FotoContentType",
                table: "PeripheralAssignment",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FotoFileName",
                table: "PeripheralAssignment",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FotoNovedadContentType",
                table: "PeripheralAssignment",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FotoNovedadFileName",
                table: "PeripheralAssignment",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NovedadDescripcion",
                table: "PeripheralAssignment",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FotoContentType",
                table: "Peripheral",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FotoFileName",
                table: "Peripheral",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FotoNovedadContentType",
                table: "Peripheral",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FotoNovedadFileName",
                table: "Peripheral",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NovedadDescripcion",
                table: "Peripheral",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FotoContentType",
                table: "PeripheralAssignment");

            migrationBuilder.DropColumn(
                name: "FotoFileName",
                table: "PeripheralAssignment");

            migrationBuilder.DropColumn(
                name: "FotoNovedadContentType",
                table: "PeripheralAssignment");

            migrationBuilder.DropColumn(
                name: "FotoNovedadFileName",
                table: "PeripheralAssignment");

            migrationBuilder.DropColumn(
                name: "NovedadDescripcion",
                table: "PeripheralAssignment");

            migrationBuilder.DropColumn(
                name: "FotoContentType",
                table: "Peripheral");

            migrationBuilder.DropColumn(
                name: "FotoFileName",
                table: "Peripheral");

            migrationBuilder.DropColumn(
                name: "FotoNovedadContentType",
                table: "Peripheral");

            migrationBuilder.DropColumn(
                name: "FotoNovedadFileName",
                table: "Peripheral");

            migrationBuilder.DropColumn(
                name: "NovedadDescripcion",
                table: "Peripheral");
        }
    }
}
