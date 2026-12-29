using GestaoMassas.Domain.Entregas;
using GestaoMassas.Domain.Estoque;
using GestaoMassas.Infrastructure.Identidade;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GestaoMassas.Infrastructure.Persistencia.Configuracoes;

public class EntregaConfiguration : IEntityTypeConfiguration<Entrega>, IEntityTypeConfiguration<EntregaItem>
{
    public void Configure(EntityTypeBuilder<Entrega> builder)
    {
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Observacao).HasMaxLength(Entrega.TamanhoObservacao);
        builder.Property(x => x.MotivoEstorno).HasMaxLength(EstoqueMovimentacao.TamanhoMotivo);
        builder.HasIndex(x => x.DataEntrega);

        builder.HasOne(x => x.Pedido).WithMany().HasForeignKey(x => x.PedidoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(x => x.CriadoPorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(x => x.EstornadaPorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.Itens).WithOne().HasForeignKey(x => x.EntregaId);

        builder.ToTable("Entregas", tabela => tabela.HasCheckConstraint("CK_Entregas_Estorno",
            "\"Status\" <> 'Estornada' OR (\"EstornadaEm\" IS NOT NULL AND \"EstornadaPorId\" IS NOT NULL AND \"MotivoEstorno\" IS NOT NULL)"));
    }

    public void Configure(EntityTypeBuilder<EntregaItem> builder)
    {
        builder.HasIndex(x => new { x.EntregaId, x.PedidoItemId }).IsUnique();
        builder.HasOne(x => x.PedidoItem).WithMany().HasForeignKey(x => x.PedidoItemId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable("EntregaItens", tabela =>
            tabela.HasCheckConstraint("CK_EntregaItens_Quantidade", "\"Quantidade\" > 0"));
    }
}
