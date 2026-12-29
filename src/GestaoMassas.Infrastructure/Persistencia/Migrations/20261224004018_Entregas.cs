using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace GestaoMassas.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class Entregas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PedidoItens_Quantidades",
                table: "PedidoItens");

            migrationBuilder.AlterColumn<int>(
                name: "ClienteId",
                table: "Pedidos",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AddColumn<string>(
                name: "IdentificacaoComprador",
                table: "Pedidos",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tipo",
                table: "Pedidos",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Encomenda");

            migrationBuilder.AddColumn<int>(
                name: "QuantidadeEntregue",
                table: "PedidoItens",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "EntregaId",
                table: "EstoqueMovimentacoes",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Entregas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PedidoId = table.Column<int>(type: "integer", nullable: false),
                    DataEntrega = table.Column<DateOnly>(type: "date", nullable: false),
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
                    table.PrimaryKey("PK_Entregas", x => x.Id);
                    table.CheckConstraint("CK_Entregas_Estorno", "\"Status\" <> 'Estornada' OR (\"EstornadaEm\" IS NOT NULL AND \"EstornadaPorId\" IS NOT NULL AND \"MotivoEstorno\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_Entregas_AspNetUsers_CriadoPorId",
                        column: x => x.CriadoPorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Entregas_AspNetUsers_EstornadaPorId",
                        column: x => x.EstornadaPorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Entregas_Pedidos_PedidoId",
                        column: x => x.PedidoId,
                        principalTable: "Pedidos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EntregaItens",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    EntregaId = table.Column<int>(type: "integer", nullable: false),
                    PedidoItemId = table.Column<int>(type: "integer", nullable: false),
                    Quantidade = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EntregaItens", x => x.Id);
                    table.CheckConstraint("CK_EntregaItens_Quantidade", "\"Quantidade\" > 0");
                    table.ForeignKey(
                        name: "FK_EntregaItens_Entregas_EntregaId",
                        column: x => x.EntregaId,
                        principalTable: "Entregas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EntregaItens_PedidoItens_PedidoItemId",
                        column: x => x.PedidoItemId,
                        principalTable: "PedidoItens",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Pedidos_Cliente",
                table: "Pedidos",
                sql: "\"Tipo\" = 'Balcao' OR \"ClienteId\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PedidoItens_Quantidades",
                table: "PedidoItens",
                sql: "\"QuantidadeSolicitada\" > 0 AND \"QuantidadeEntregue\" >= 0 AND \"QuantidadeCancelada\" >= 0 AND \"QuantidadeEntregue\" + \"QuantidadeCancelada\" <= \"QuantidadeSolicitada\"");

            migrationBuilder.CreateIndex(
                name: "IX_EstoqueMovimentacoes_EntregaId_ProdutoId_Origem",
                table: "EstoqueMovimentacoes",
                columns: new[] { "EntregaId", "ProdutoId", "Origem" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_EstoqueMovimentacoes_Entrega",
                table: "EstoqueMovimentacoes",
                sql: "(\"EntregaId\" IS NOT NULL) = (\"Origem\" IN ('Entrega', 'EstornoEntrega', 'VendaBalcao', 'EstornoVendaBalcao'))");

            migrationBuilder.CreateIndex(
                name: "IX_EntregaItens_EntregaId_PedidoItemId",
                table: "EntregaItens",
                columns: new[] { "EntregaId", "PedidoItemId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EntregaItens_PedidoItemId",
                table: "EntregaItens",
                column: "PedidoItemId");

            migrationBuilder.CreateIndex(
                name: "IX_Entregas_CriadoPorId",
                table: "Entregas",
                column: "CriadoPorId");

            migrationBuilder.CreateIndex(
                name: "IX_Entregas_DataEntrega",
                table: "Entregas",
                column: "DataEntrega");

            migrationBuilder.CreateIndex(
                name: "IX_Entregas_EstornadaPorId",
                table: "Entregas",
                column: "EstornadaPorId");

            migrationBuilder.CreateIndex(
                name: "IX_Entregas_PedidoId",
                table: "Entregas",
                column: "PedidoId");

            migrationBuilder.AddForeignKey(
                name: "FK_EstoqueMovimentacoes_Entregas_EntregaId",
                table: "EstoqueMovimentacoes",
                column: "EntregaId",
                principalTable: "Entregas",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_EstoqueMovimentacoes_Entregas_EntregaId",
                table: "EstoqueMovimentacoes");

            migrationBuilder.DropTable(
                name: "EntregaItens");

            migrationBuilder.DropTable(
                name: "Entregas");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Pedidos_Cliente",
                table: "Pedidos");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PedidoItens_Quantidades",
                table: "PedidoItens");

            migrationBuilder.DropIndex(
                name: "IX_EstoqueMovimentacoes_EntregaId_ProdutoId_Origem",
                table: "EstoqueMovimentacoes");

            migrationBuilder.DropCheckConstraint(
                name: "CK_EstoqueMovimentacoes_Entrega",
                table: "EstoqueMovimentacoes");

            migrationBuilder.DropColumn(
                name: "IdentificacaoComprador",
                table: "Pedidos");

            migrationBuilder.DropColumn(
                name: "Tipo",
                table: "Pedidos");

            migrationBuilder.DropColumn(
                name: "QuantidadeEntregue",
                table: "PedidoItens");

            migrationBuilder.DropColumn(
                name: "EntregaId",
                table: "EstoqueMovimentacoes");

            migrationBuilder.AlterColumn<int>(
                name: "ClienteId",
                table: "Pedidos",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_PedidoItens_Quantidades",
                table: "PedidoItens",
                sql: "\"QuantidadeSolicitada\" > 0 AND \"QuantidadeCancelada\" BETWEEN 0 AND \"QuantidadeSolicitada\"");
        }
    }
}
