using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace GestaoMassas.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class Planejamento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Configuracoes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    CapacidadeDiaGramas = table.Column<int>(type: "integer", nullable: false),
                    ProduzDomingo = table.Column<bool>(type: "boolean", nullable: false),
                    ProduzSegunda = table.Column<bool>(type: "boolean", nullable: false),
                    ProduzTerca = table.Column<bool>(type: "boolean", nullable: false),
                    ProduzQuarta = table.Column<bool>(type: "boolean", nullable: false),
                    ProduzQuinta = table.Column<bool>(type: "boolean", nullable: false),
                    ProduzSexta = table.Column<bool>(type: "boolean", nullable: false),
                    ProduzSabado = table.Column<bool>(type: "boolean", nullable: false),
                    AlteradoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AlteradoPorId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Configuracoes", x => x.Id);
                    table.CheckConstraint("CK_Configuracoes_Capacidade", "\"CapacidadeDiaGramas\" > 0");
                    table.CheckConstraint("CK_Configuracoes_LinhaUnica", "\"Id\" = 1");
                    table.ForeignKey(
                        name: "FK_Configuracoes_AspNetUsers_AlteradoPorId",
                        column: x => x.AlteradoPorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Planejamentos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DataLimite = table.Column<DateOnly>(type: "date", nullable: false),
                    CapacidadeDiaGramas = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Observacao = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CriadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CriadoPorId = table.Column<int>(type: "integer", nullable: false),
                    RevisadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Versao = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Planejamentos", x => x.Id);
                    table.CheckConstraint("CK_Planejamentos_Capacidade", "\"CapacidadeDiaGramas\" > 0");
                    table.ForeignKey(
                        name: "FK_Planejamentos_AspNetUsers_CriadoPorId",
                        column: x => x.CriadoPorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PlanejamentoDias",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PlanejamentoId = table.Column<int>(type: "integer", nullable: false),
                    DataPrevista = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlanejamentoDias", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlanejamentoDias_Planejamentos_PlanejamentoId",
                        column: x => x.PlanejamentoId,
                        principalTable: "Planejamentos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PlanejamentoItens",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PlanejamentoId = table.Column<int>(type: "integer", nullable: false),
                    ProdutoId = table.Column<int>(type: "integer", nullable: false),
                    PesoUnitarioGramas = table.Column<int>(type: "integer", nullable: false),
                    NecessidadeObrigatoria = table.Column<int>(type: "integer", nullable: false),
                    ReposicaoDesejada = table.Column<int>(type: "integer", nullable: false),
                    QuantidadeMeta = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlanejamentoItens", x => x.Id);
                    table.CheckConstraint("CK_PlanejamentoItens_Quantidades", "\"NecessidadeObrigatoria\" >= 0 AND \"ReposicaoDesejada\" >= 0 AND \"QuantidadeMeta\" >= 0");
                    table.ForeignKey(
                        name: "FK_PlanejamentoItens_Planejamentos_PlanejamentoId",
                        column: x => x.PlanejamentoId,
                        principalTable: "Planejamentos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PlanejamentoItens_Produtos_ProdutoId",
                        column: x => x.ProdutoId,
                        principalTable: "Produtos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PlanejamentoPedidos",
                columns: table => new
                {
                    PlanejamentoId = table.Column<int>(type: "integer", nullable: false),
                    PedidoId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlanejamentoPedidos", x => new { x.PlanejamentoId, x.PedidoId });
                    table.ForeignKey(
                        name: "FK_PlanejamentoPedidos_Pedidos_PedidoId",
                        column: x => x.PedidoId,
                        principalTable: "Pedidos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlanejamentoPedidos_Planejamentos_PlanejamentoId",
                        column: x => x.PlanejamentoId,
                        principalTable: "Planejamentos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PlanejamentoDiaItens",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PlanejamentoDiaId = table.Column<int>(type: "integer", nullable: false),
                    ProdutoId = table.Column<int>(type: "integer", nullable: false),
                    Quantidade = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlanejamentoDiaItens", x => x.Id);
                    table.CheckConstraint("CK_PlanejamentoDiaItens_Quantidade", "\"Quantidade\" > 0");
                    table.ForeignKey(
                        name: "FK_PlanejamentoDiaItens_PlanejamentoDias_PlanejamentoDiaId",
                        column: x => x.PlanejamentoDiaId,
                        principalTable: "PlanejamentoDias",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PlanejamentoDiaItens_Produtos_ProdutoId",
                        column: x => x.ProdutoId,
                        principalTable: "Produtos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "Configuracoes",
                columns: new[] { "Id", "AlteradoEm", "AlteradoPorId", "CapacidadeDiaGramas", "ProduzDomingo", "ProduzQuarta", "ProduzQuinta", "ProduzSabado", "ProduzSegunda", "ProduzSexta", "ProduzTerca" },
                values: new object[] { 1, null, null, 64000, true, true, true, true, true, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_Configuracoes_AlteradoPorId",
                table: "Configuracoes",
                column: "AlteradoPorId");

            migrationBuilder.CreateIndex(
                name: "IX_PlanejamentoDiaItens_PlanejamentoDiaId_ProdutoId",
                table: "PlanejamentoDiaItens",
                columns: new[] { "PlanejamentoDiaId", "ProdutoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlanejamentoDiaItens_ProdutoId",
                table: "PlanejamentoDiaItens",
                column: "ProdutoId");

            migrationBuilder.CreateIndex(
                name: "IX_PlanejamentoDias_DataPrevista",
                table: "PlanejamentoDias",
                column: "DataPrevista",
                unique: true,
                filter: "\"Status\" = 'Previsto'");

            migrationBuilder.CreateIndex(
                name: "IX_PlanejamentoDias_PlanejamentoId",
                table: "PlanejamentoDias",
                column: "PlanejamentoId");

            migrationBuilder.CreateIndex(
                name: "IX_PlanejamentoItens_PlanejamentoId_ProdutoId",
                table: "PlanejamentoItens",
                columns: new[] { "PlanejamentoId", "ProdutoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlanejamentoItens_ProdutoId",
                table: "PlanejamentoItens",
                column: "ProdutoId");

            migrationBuilder.CreateIndex(
                name: "IX_PlanejamentoPedidos_PedidoId",
                table: "PlanejamentoPedidos",
                column: "PedidoId");

            migrationBuilder.CreateIndex(
                name: "IX_Planejamentos_CriadoPorId",
                table: "Planejamentos",
                column: "CriadoPorId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Configuracoes");

            migrationBuilder.DropTable(
                name: "PlanejamentoDiaItens");

            migrationBuilder.DropTable(
                name: "PlanejamentoItens");

            migrationBuilder.DropTable(
                name: "PlanejamentoPedidos");

            migrationBuilder.DropTable(
                name: "PlanejamentoDias");

            migrationBuilder.DropTable(
                name: "Planejamentos");
        }
    }
}
