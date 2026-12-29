using GestaoMassas.Domain.Cadastros;
using GestaoMassas.Domain.Entregas;
using GestaoMassas.Domain.Estoque;
using GestaoMassas.Domain.Producoes;
using GestaoMassas.Infrastructure.Identidade;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GestaoMassas.Infrastructure.Persistencia.Configuracoes;

public class EstoqueConfiguration
    : IEntityTypeConfiguration<EstoqueSaldo>, IEntityTypeConfiguration<EstoqueMovimentacao>
{
    public void Configure(EntityTypeBuilder<EstoqueSaldo> builder)
    {
        builder.HasKey(x => x.ProdutoId);

        // A gravação só vale se o saldo ainda for o que foi lido.
        builder.Property(x => x.Quantidade).IsConcurrencyToken();
        builder.HasOne<Produto>().WithOne().HasForeignKey<EstoqueSaldo>(x => x.ProdutoId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(tabela => tabela.HasCheckConstraint("CK_EstoqueSaldos_Quantidade", "\"Quantidade\" >= 0"));
    }

    public void Configure(EntityTypeBuilder<EstoqueMovimentacao> builder)
    {
        builder.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(10);
        builder.Property(x => x.Origem).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.Motivo).HasMaxLength(EstoqueMovimentacao.TamanhoMotivo);

        builder.HasIndex(x => x.ProdutoId);
        builder.HasIndex(x => x.ProdutoId, "IX_EstoqueMovimentacoes_EstoqueInicialUnico").IsUnique()
            .HasFilter("\"Origem\" = 'EstoqueInicial'");

        // Mesmo com uma falha no código, a mesma produção ou entrega não movimenta duas vezes.
        builder.HasIndex(x => new { x.ProducaoId, x.ProdutoId, x.Origem }).IsUnique();
        builder.HasIndex(x => new { x.EntregaId, x.ProdutoId, x.Origem }).IsUnique();
        builder.HasOne<Entrega>().WithMany().HasForeignKey(x => x.EntregaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Producao>().WithMany().HasForeignKey(x => x.ProducaoId).OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Produto).WithMany().HasForeignKey(x => x.ProdutoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(tabela => tabela.HasCheckConstraint(
            "CK_EstoqueMovimentacoes_Quantidades", "\"Quantidade\" > 0 AND \"SaldoApos\" >= 0"));
        builder.ToTable(tabela => tabela.HasCheckConstraint("CK_EstoqueMovimentacoes_Producao",
            "(\"ProducaoId\" IS NOT NULL) = (\"Origem\" IN ('Producao', 'EstornoProducao'))"));
        builder.ToTable(tabela => tabela.HasCheckConstraint("CK_EstoqueMovimentacoes_Entrega",
            "(\"EntregaId\" IS NOT NULL) = (\"Origem\" IN ('Entrega', 'EstornoEntrega', 'VendaBalcao', 'EstornoVendaBalcao'))"));
    }
}
