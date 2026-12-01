using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GestorEquipos.Migrations
{
    /// <inheritdoc />
    public partial class RemoveSalaVirtualReservaModule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SalaVirtualReserva");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SalaVirtualReserva",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CreatedByUsersId = table.Column<int>(type: "int", nullable: false),
                    Asunto = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DurationMinutes = table.Column<int>(type: "int", nullable: false),
                    Estado = table.Column<int>(type: "int", nullable: false),
                    FechaHoraInicio = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Grabar = table.Column<bool>(type: "bit", nullable: false),
                    ZoomAccountEmail = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ZoomJoinUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ZoomMeetingId = table.Column<long>(type: "bigint", nullable: false),
                    ZoomPasscode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalaVirtualReserva", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalaVirtualReserva_Users_CreatedByUsersId",
                        column: x => x.CreatedByUsersId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SalaVirtualReserva_CreatedByUsersId",
                table: "SalaVirtualReserva",
                column: "CreatedByUsersId");
        }
    }
}
