using GestaoMassas.Domain.Cadastros;
using GestaoMassas.Domain.Pedidos;
using GestaoMassas.Domain.Planejamentos;
using GestaoMassas.Infrastructure.Identidade;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GestaoMassas.Infrastructure.Persistencia.Configuracoes;

public class PlanejamentoConfiguration :
    IEntityTypeConfiguration<Planejamento>, IEntityTypeConfiguration<PlanejamentoItem>,
    IEntityTypeConfiguration<PlanejamentoDia>, IEntityTypeConfiguration<PlanejamentoDiaItem>,
    IEntityTypeConfiguration<PlanejamentoPedido>
{
    public void Configure(EntityTypeBuilder<Planejamento> builder)
    {
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Observacao).HasMaxLength(Planejamento.TamanhoObservacao);
        builder.Property(x => x.Versao).IsConcurrencyToken();

        builder.HasOne<Usuario>().WithMany().HasForeignKey(x => x.CriadoPorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.Itens).WithOne().HasForeignKey(x => x.PlanejamentoId);
        builder.HasMany(x => x.Dias).WithOne().HasForeignKey(x => x.PlanejamentoId);
        builder.Ignore(x => x.Previstos);
        builder.HasMany(x => x.Pedidos).WithOne().HasForeignKey(x => x.PlanejamentoId);

        builder.ToTable("Planejamentos", tabela =>
            tabela.HasCheckConstraint("CK_Planejamentos_Capacidade", "\"CapacidadeDiaGramas\" > 0"));
    }

    public void Configure(EntityTypeBuilder<PlanejamentoItem> builder)
    {
        builder.HasIndex(x => new { x.PlanejamentoId, x.ProdutoId }).IsUnique();
        builder.HasOne<Produto>().WithMany().HasForeignKey(x => x.ProdutoId).OnDelete(DeleteBehavior.Restrict);

        builder.ToTable("PlanejamentoItens", tabela => tabela.HasCheckConstraint("CK_PlanejamentoItens_Quantidades",
            "\"NecessidadeObrigatoria\" >= 0 AND \"ReposicaoDesejada\" >= 0 AND \"QuantidadeMeta\" >= 0"));
    }

    public void Configure(EntityTypeBuilder<PlanejamentoDia> builder)
    {
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);

        // Uma data só pode estar prevista em um dia, considerando todos os planos.
        builder.HasIndex(x => x.DataPrevista).IsUnique().HasFilter("\"Status\" = 'Previsto'");
        builder.HasMany(x => x.Itens).WithOne().HasForeignKey(x => x.PlanejamentoDiaId);
        builder.ToTable("PlanejamentoDias");
    }

    public void Configure(EntityTypeBuilder<PlanejamentoDiaItem> builder)
    {
        builder.HasIndex(x => new { x.PlanejamentoDiaId, x.ProdutoId }).IsUnique();
        builder.HasOne<Produto>().WithMany().HasForeignKey(x => x.ProdutoId).OnDelete(DeleteBehavior.Restrict);

        builder.ToTable("PlanejamentoDiaItens", tabela =>
            tabela.HasCheckConstraint("CK_PlanejamentoDiaItens_Quantidade", "\"Quantidade\" > 0"));
    }

    public void Configure(EntityTypeBuilder<PlanejamentoPedido> builder)
    {
        builder.HasKey(x => new { x.PlanejamentoId, x.PedidoId });
        builder.HasOne<Pedido>().WithMany().HasForeignKey(x => x.PedidoId).OnDelete(DeleteBehavior.Restrict);
        builder.ToTable("PlanejamentoPedidos");
    }
}
