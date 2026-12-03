using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GestorEquipos.Migrations
{
    /// <inheritdoc />
    public partial class AddCasoTIEnProgresoAndUpdates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CasoTIUpdate",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CasoTIId = table.Column<int>(type: "int", nullable: false),
                    AuthorUserSystemId = table.Column<int>(type: "int", nullable: false),
                    Mensaje = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CasoTIUpdate", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CasoTIUpdate_CasoTI_CasoTIId",
                        column: x => x.CasoTIId,
                        principalTable: "CasoTI",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CasoTIUpdate_UserSystem_AuthorUserSystemId",
                        column: x => x.AuthorUserSystemId,
                        principalTable: "UserSystem",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CasoTIUpdate_AuthorUserSystemId",
                table: "CasoTIUpdate",
                column: "AuthorUserSystemId");

            migrationBuilder.CreateIndex(
                name: "IX_CasoTIUpdate_CasoTIId",
                table: "CasoTIUpdate",
                column: "CasoTIId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CasoTIUpdate");
        }
    }
}
