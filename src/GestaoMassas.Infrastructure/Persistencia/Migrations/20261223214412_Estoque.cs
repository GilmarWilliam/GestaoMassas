using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace GestaoMassas.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class Estoque : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EstoqueMovimentacoes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProdutoId = table.Column<int>(type: "integer", nullable: false),
                    DataHora = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Tipo = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Origem = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Quantidade = table.Column<int>(type: "integer", nullable: false),
                    SaldoApos = table.Column<int>(type: "integer", nullable: false),
                    Motivo = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    UsuarioId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EstoqueMovimentacoes", x => x.Id);
                    table.CheckConstraint("CK_EstoqueMovimentacoes_Quantidades", "\"Quantidade\" > 0 AND \"SaldoApos\" >= 0");
                    table.ForeignKey(
                        name: "FK_EstoqueMovimentacoes_AspNetUsers_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EstoqueMovimentacoes_Produtos_ProdutoId",
                        column: x => x.ProdutoId,
                        principalTable: "Produtos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EstoqueSaldos",
                columns: table => new
                {
                    ProdutoId = table.Column<int>(type: "integer", nullable: false),
                    Quantidade = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EstoqueSaldos", x => x.ProdutoId);
                    table.CheckConstraint("CK_EstoqueSaldos_Quantidade", "\"Quantidade\" >= 0");
                    table.ForeignKey(
                        name: "FK_EstoqueSaldos_Produtos_ProdutoId",
                        column: x => x.ProdutoId,
                        principalTable: "Produtos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OperacoesProcessadas",
                columns: table => new
                {
                    Chave = table.Column<Guid>(type: "uuid", nullable: false),
                    Operacao = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    HashRequisicao = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    RecursoId = table.Column<int>(type: "integer", nullable: false),
                    UsuarioId = table.Column<int>(type: "integer", nullable: false),
                    CriadaEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OperacoesProcessadas", x => x.Chave);
                    table.ForeignKey(
                        name: "FK_OperacoesProcessadas_AspNetUsers_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EstoqueMovimentacoes_EstoqueInicialUnico",
                table: "EstoqueMovimentacoes",
                column: "ProdutoId",
                unique: true,
                filter: "\"Origem\" = 'EstoqueInicial'");

            migrationBuilder.CreateIndex(
                name: "IX_EstoqueMovimentacoes_ProdutoId",
                table: "EstoqueMovimentacoes",
                column: "ProdutoId");

            migrationBuilder.CreateIndex(
                name: "IX_EstoqueMovimentacoes_UsuarioId",
                table: "EstoqueMovimentacoes",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_OperacoesProcessadas_UsuarioId",
                table: "OperacoesProcessadas",
                column: "UsuarioId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EstoqueMovimentacoes");

            migrationBuilder.DropTable(
                name: "EstoqueSaldos");

            migrationBuilder.DropTable(
                name: "OperacoesProcessadas");
        }
    }
}
