using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InfMen.Api.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class ReportePorOrden : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Reportes_EmpresaId_Mes",
                table: "Reportes");

            migrationBuilder.AddColumn<int>(
                name: "OrdenId",
                table: "Reportes",
                type: "int",
                nullable: true);

            // Cada reporte ya guardaba el número de su orden. Si ese número se corrigió después, le toca la última orden que había empezado ese mes.
            // Va en EXEC para que el script de la migración no busque la columna antes de crearla.
            migrationBuilder.Sql(
                """
                EXEC('UPDATE r SET OrdenId = (
                    SELECT TOP 1 o.Id FROM OrdenesServicio o WHERE o.EmpresaId = r.EmpresaId
                    ORDER BY CASE WHEN o.Numero = r.OrdenNumero THEN 0 ELSE 1 END,
                             CASE WHEN o.FechaContratacion <= EOMONTH(CONVERT(date, r.Mes + ''-01'')) THEN 0 ELSE 1 END,
                             o.FechaContratacion DESC)
                FROM Reportes r')
                """);

            migrationBuilder.AlterColumn<int>(
                name: "OrdenId",
                table: "Reportes",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Reportes_EmpresaId",
                table: "Reportes",
                column: "EmpresaId");

            migrationBuilder.CreateIndex(
                name: "IX_Reportes_OrdenId_Mes",
                table: "Reportes",
                columns: new[] { "OrdenId", "Mes" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Reportes_OrdenesServicio_OrdenId",
                table: "Reportes",
                column: "OrdenId",
                principalTable: "OrdenesServicio",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <summary>Solo se puede volver atrás si ninguna empresa tiene dos reportes en el mismo mes.</summary>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Reportes_OrdenesServicio_OrdenId",
                table: "Reportes");

            migrationBuilder.DropIndex(
                name: "IX_Reportes_EmpresaId",
                table: "Reportes");

            migrationBuilder.DropIndex(
                name: "IX_Reportes_OrdenId_Mes",
                table: "Reportes");

            migrationBuilder.DropColumn(
                name: "OrdenId",
                table: "Reportes");

            migrationBuilder.CreateIndex(
                name: "IX_Reportes_EmpresaId_Mes",
                table: "Reportes",
                columns: new[] { "EmpresaId", "Mes" },
                unique: true);
        }
    }
}
