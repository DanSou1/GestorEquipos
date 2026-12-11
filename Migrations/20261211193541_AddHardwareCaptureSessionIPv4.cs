using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GestorEquipos.Migrations
{
    /// <inheritdoc />
    public partial class AddHardwareCaptureSessionIPv4 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DetectedIPv4",
                table: "HardwareCaptureSession",
                type: "nvarchar(45)",
                maxLength: 45,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "DetectedIPv4EsEstatica",
                table: "HardwareCaptureSession",
                type: "bit",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DetectedIPv4",
                table: "HardwareCaptureSession");

            migrationBuilder.DropColumn(
                name: "DetectedIPv4EsEstatica",
                table: "HardwareCaptureSession");
        }
    }
}
