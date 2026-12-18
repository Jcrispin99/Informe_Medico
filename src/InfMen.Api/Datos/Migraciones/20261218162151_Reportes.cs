using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InfMen.Api.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class Reportes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Reportes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EmpresaId = table.Column<int>(type: "int", nullable: false),
                    Mes = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: false),
                    OrdenNumero = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    TitularId = table.Column<int>(type: "int", nullable: false),
                    CerradoEl = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CerradoPorId = table.Column<int>(type: "int", nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reportes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Reportes_Empresas_EmpresaId",
                        column: x => x.EmpresaId,
                        principalTable: "Empresas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reportes_Usuarios_CerradoPorId",
                        column: x => x.CerradoPorId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reportes_Usuarios_TitularId",
                        column: x => x.TitularId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Entregas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ReporteId = table.Column<int>(type: "int", nullable: false),
                    MedicoId = table.Column<int>(type: "int", nullable: false),
                    Estado = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    EnviadaEl = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Observacion = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Entregas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Entregas_Reportes_ReporteId",
                        column: x => x.ReporteId,
                        principalTable: "Reportes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Entregas_Usuarios_MedicoId",
                        column: x => x.MedicoId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Movimientos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ReporteId = table.Column<int>(type: "int", nullable: false),
                    Accion = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    UsuarioId = table.Column<int>(type: "int", nullable: true),
                    Cuando = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    MedicoId = table.Column<int>(type: "int", nullable: true),
                    Codigo = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    Antes = table.Column<string>(type: "nvarchar(520)", maxLength: 520, nullable: true),
                    Despues = table.Column<string>(type: "nvarchar(520)", maxLength: 520, nullable: true),
                    Motivo = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Movimientos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Movimientos_Reportes_ReporteId",
                        column: x => x.ReporteId,
                        principalTable: "Reportes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Movimientos_Usuarios_MedicoId",
                        column: x => x.MedicoId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Movimientos_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Explicaciones",
                columns: table => new
                {
                    EntregaId = table.Column<int>(type: "int", nullable: false),
                    Regla = table.Column<string>(type: "nvarchar(5)", maxLength: 5, nullable: false),
                    Texto = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Explicaciones", x => new { x.EntregaId, x.Regla });
                    table.ForeignKey(
                        name: "FK_Explicaciones_Entregas_EntregaId",
                        column: x => x.EntregaId,
                        principalTable: "Entregas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Valores",
                columns: table => new
                {
                    EntregaId = table.Column<int>(type: "int", nullable: false),
                    IndicadorId = table.Column<int>(type: "int", nullable: false),
                    Cantidad = table.Column<int>(type: "int", nullable: false),
                    Detalle = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Valores", x => new { x.EntregaId, x.IndicadorId });
                    table.ForeignKey(
                        name: "FK_Valores_Entregas_EntregaId",
                        column: x => x.EntregaId,
                        principalTable: "Entregas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Valores_Indicadores_IndicadorId",
                        column: x => x.IndicadorId,
                        principalTable: "Indicadores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Entregas_MedicoId",
                table: "Entregas",
                column: "MedicoId");

            migrationBuilder.CreateIndex(
                name: "IX_Entregas_ReporteId_MedicoId",
                table: "Entregas",
                columns: new[] { "ReporteId", "MedicoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Movimientos_MedicoId",
                table: "Movimientos",
                column: "MedicoId");

            migrationBuilder.CreateIndex(
                name: "IX_Movimientos_ReporteId",
                table: "Movimientos",
                column: "ReporteId");

            migrationBuilder.CreateIndex(
                name: "IX_Movimientos_UsuarioId",
                table: "Movimientos",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_Reportes_CerradoPorId",
                table: "Reportes",
                column: "CerradoPorId");

            migrationBuilder.CreateIndex(
                name: "IX_Reportes_EmpresaId_Mes",
                table: "Reportes",
                columns: new[] { "EmpresaId", "Mes" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Reportes_Mes",
                table: "Reportes",
                column: "Mes");

            migrationBuilder.CreateIndex(
                name: "IX_Reportes_TitularId",
                table: "Reportes",
                column: "TitularId");

            migrationBuilder.CreateIndex(
                name: "IX_Valores_IndicadorId",
                table: "Valores",
                column: "IndicadorId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Explicaciones");

            migrationBuilder.DropTable(
                name: "Movimientos");

            migrationBuilder.DropTable(
                name: "Valores");

            migrationBuilder.DropTable(
                name: "Entregas");

            migrationBuilder.DropTable(
                name: "Reportes");
        }
    }
}
