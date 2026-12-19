using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InfMen.Api.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class OrdenesPorMedico : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "TitularId",
                table: "OrdenesServicio",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.CreateTable(
                name: "AsignacionOrdenes",
                columns: table => new
                {
                    AsignacionId = table.Column<int>(type: "int", nullable: false),
                    OrdenId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AsignacionOrdenes", x => new { x.AsignacionId, x.OrdenId });
                    table.ForeignKey(
                        name: "FK_AsignacionOrdenes_Asignaciones_AsignacionId",
                        column: x => x.AsignacionId,
                        principalTable: "Asignaciones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AsignacionOrdenes_OrdenesServicio_OrdenId",
                        column: x => x.OrdenId,
                        principalTable: "OrdenesServicio",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AsignacionOrdenes_OrdenId",
                table: "AsignacionOrdenes",
                column: "OrdenId");
        }

        /// <summary>Solo se puede volver atrás si todas las órdenes tienen titular.</summary>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AsignacionOrdenes");

            migrationBuilder.AlterColumn<int>(
                name: "TitularId",
                table: "OrdenesServicio",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);
        }
    }
}
