using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace GestaoMassas.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class Producao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ProducaoId",
                table: "EstoqueMovimentacoes",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Producoes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PlanejamentoDiaId = table.Column<int>(type: "integer", nullable: true),
                    DataProducao = table.Column<DateOnly>(type: "date", nullable: false),
                    CapacidadeDiaGramas = table.Column<int>(type: "integer", nullable: false),
                    PesoTotalGramas = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Observacao = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CriadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CriadoPorId = table.Column<int>(type: "integer", nullable: false),
                    EstornadaEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    EstornadaPorId = table.Column<int>(type: "integer", nullable: true),
                    MotivoEstorno = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Producoes", x => x.Id);
                    table.CheckConstraint("CK_Producoes_Estorno", "\"Status\" <> 'Estornada' OR (\"EstornadaEm\" IS NOT NULL AND \"EstornadaPorId\" IS NOT NULL AND \"MotivoEstorno\" IS NOT NULL)");
                    table.CheckConstraint("CK_Producoes_Peso", "\"CapacidadeDiaGramas\" > 0 AND \"PesoTotalGramas\" = \"CapacidadeDiaGramas\"");
                    table.ForeignKey(
                        name: "FK_Producoes_AspNetUsers_CriadoPorId",
                        column: x => x.CriadoPorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Producoes_AspNetUsers_EstornadaPorId",
                        column: x => x.EstornadaPorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Producoes_PlanejamentoDias_PlanejamentoDiaId",
                        column: x => x.PlanejamentoDiaId,
                        principalTable: "PlanejamentoDias",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "ProducaoItens",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProducaoId = table.Column<int>(type: "integer", nullable: false),
                    ProdutoId = table.Column<int>(type: "integer", nullable: false),
                    PesoUnitarioGramas = table.Column<int>(type: "integer", nullable: false),
                    Quantidade = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProducaoItens", x => x.Id);
                    table.CheckConstraint("CK_ProducaoItens_Quantidade", "\"Quantidade\" > 0");
                    table.ForeignKey(
                        name: "FK_ProducaoItens_Producoes_ProducaoId",
                        column: x => x.ProducaoId,
                        principalTable: "Producoes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ProducaoItens_Produtos_ProdutoId",
                        column: x => x.ProdutoId,
                        principalTable: "Produtos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EstoqueMovimentacoes_ProducaoId_ProdutoId_Origem",
                table: "EstoqueMovimentacoes",
                columns: new[] { "ProducaoId", "ProdutoId", "Origem" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_EstoqueMovimentacoes_Producao",
                table: "EstoqueMovimentacoes",
                sql: "(\"ProducaoId\" IS NOT NULL) = (\"Origem\" IN ('Producao', 'EstornoProducao'))");

            migrationBuilder.CreateIndex(
                name: "IX_ProducaoItens_ProducaoId_ProdutoId",
                table: "ProducaoItens",
                columns: new[] { "ProducaoId", "ProdutoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProducaoItens_ProdutoId",
                table: "ProducaoItens",
                column: "ProdutoId");

            migrationBuilder.CreateIndex(
                name: "IX_Producoes_CriadoPorId",
                table: "Producoes",
                column: "CriadoPorId");

            migrationBuilder.CreateIndex(
                name: "IX_Producoes_DataProducao",
                table: "Producoes",
                column: "DataProducao",
                unique: true,
                filter: "\"Status\" = 'Confirmada'");

            migrationBuilder.CreateIndex(
                name: "IX_Producoes_EstornadaPorId",
                table: "Producoes",
                column: "EstornadaPorId");

            migrationBuilder.CreateIndex(
                name: "IX_Producoes_PlanejamentoDiaId",
                table: "Producoes",
                column: "PlanejamentoDiaId",
                unique: true,
                filter: "\"Status\" = 'Confirmada'");

            migrationBuilder.AddForeignKey(
                name: "FK_EstoqueMovimentacoes_Producoes_ProducaoId",
                table: "EstoqueMovimentacoes",
                column: "ProducaoId",
                principalTable: "Producoes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_EstoqueMovimentacoes_Producoes_ProducaoId",
                table: "EstoqueMovimentacoes");

            migrationBuilder.DropTable(
                name: "ProducaoItens");

            migrationBuilder.DropTable(
                name: "Producoes");

            migrationBuilder.DropIndex(
                name: "IX_EstoqueMovimentacoes_ProducaoId_ProdutoId_Origem",
                table: "EstoqueMovimentacoes");

            migrationBuilder.DropCheckConstraint(
                name: "CK_EstoqueMovimentacoes_Producao",
                table: "EstoqueMovimentacoes");

            migrationBuilder.DropColumn(
                name: "ProducaoId",
                table: "EstoqueMovimentacoes");
        }
    }
}
