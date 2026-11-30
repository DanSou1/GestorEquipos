using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GestorEquipos.Migrations
{
    /// <inheritdoc />
    public partial class AddCitaTIModule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CitaTI",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CasoTIId = table.Column<int>(type: "int", nullable: false),
                    FechaHora = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DurationMinutes = table.Column<int>(type: "int", nullable: false),
                    Estado = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedByUserSystemId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CitaTI", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CitaTI_CasoTI_CasoTIId",
                        column: x => x.CasoTIId,
                        principalTable: "CasoTI",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CitaTI_UserSystem_CreatedByUserSystemId",
                        column: x => x.CreatedByUserSystemId,
                        principalTable: "UserSystem",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CitaTI_CasoTIId",
                table: "CitaTI",
                column: "CasoTIId");

            migrationBuilder.CreateIndex(
                name: "IX_CitaTI_CreatedByUserSystemId",
                table: "CitaTI",
                column: "CreatedByUserSystemId");

            migrationBuilder.CreateIndex(
                name: "IX_CitaTI_FechaHora",
                table: "CitaTI",
                column: "FechaHora",
                unique: true,
                filter: "[Estado] = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CitaTI");
        }
    }
}
