using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GestorEquipos.Migrations
{
    /// <inheritdoc />
    public partial class AddCasoTITipoCasoCatalogoExpandido : Migration
    {
        // Inserciones guardadas por nombre (WHERE NOT EXISTS) en vez de HasData con Id fijo:
        // TipoCaso.Id es identity y cada entorno (local, servidor de pruebas) puede tener filas
        // previas con Ids distintos — este guard hace la migración idempotente sin pelear con
        // Ids ya ocupados.
        // Público para que el test de la Fase 1 pueda verificar la lista exacta sin duplicar
        // el literal de 23 strings en el proyecto de pruebas.
        public static readonly string[] NuevasCategorias =
        {
            "Soporte correo Outlook",
            "Problemas de sincronización OneDrive",
            "Configuración de firma de correo",
            "Creación de usuario en plataforma",
            "Preparación de equipo para nuevo ingreso",
            "Creación de credenciales nuevo colaborador",
            "Bloqueo y respaldo por retiro de personal",
            "Reasignación de equipo de cómputo",
            "Solicitud de insumos de impresión",
            "Configuración de impresora",
            "Error de impresora",
            "Restablecimiento de contraseña",
            "Equipo lento o bloqueo de sistema",
            "Falla de acceso Remoto",
            "Instalación de programa autorizado",
            "Soporte Office",
            "Acceso o permisos a carpetas compartidas",
            "Recuperación de archivo eliminado o versión anterior",
            "Sin conexión a internet o Wi-Fi",
            "Falla de periféricos",
            "Solicitud de periféricos o accesorios",
            "Reporte de correo sospechoso",
            "Actualización de sistema o aplicaciones"
        };

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var nombre in NuevasCategorias)
            {
                var escaped = nombre.Replace("'", "''");
                migrationBuilder.Sql(
                    $"INSERT INTO [TipoCaso] ([Nombre]) " +
                    $"SELECT N'{escaped}' " +
                    $"WHERE NOT EXISTS (SELECT 1 FROM [TipoCaso] WHERE [Nombre] = N'{escaped}');");
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var nombre in NuevasCategorias)
            {
                var escaped = nombre.Replace("'", "''");
                migrationBuilder.Sql($"DELETE FROM [TipoCaso] WHERE [Nombre] = N'{escaped}';");
            }
        }
    }
}
