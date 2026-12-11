using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GestorEquipos.Migrations
{
    /// <inheritdoc />
    public partial class AddHardwareCaptureSession : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "HardwareCaptureSession",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Token = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GeneratedByUserSystemId = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CapturedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ConsumedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DetectedNombreEquipo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    DetectedTipoEquipo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    DetectedMarca = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    DetectedModelo = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    DetectedSerial = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    DetectedProcesador = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DetectedMemoriaRamGB = table.Column<int>(type: "int", nullable: true),
                    DetectedMemoriaRamTipo = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    DetectedAlmacenamientoGB = table.Column<int>(type: "int", nullable: true),
                    DetectedAlmacenamientoMediaType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    DetectedAlmacenamientoBusType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    DetectedSistemaOperativo = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HardwareCaptureSession", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HardwareCaptureSession_UserSystem_GeneratedByUserSystemId",
                        column: x => x.GeneratedByUserSystemId,
                        principalTable: "UserSystem",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_HardwareCaptureSession_GeneratedByUserSystemId",
                table: "HardwareCaptureSession",
                column: "GeneratedByUserSystemId");

            migrationBuilder.CreateIndex(
                name: "IX_HardwareCaptureSession_Token",
                table: "HardwareCaptureSession",
                column: "Token",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "HardwareCaptureSession");
        }
    }
}
