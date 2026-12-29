using GestaoMassas.Domain.Pedidos;
using GestaoMassas.Infrastructure.Identidade;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GestaoMassas.Infrastructure.Persistencia.Configuracoes;

public class PedidoConfiguration : IEntityTypeConfiguration<Pedido>, IEntityTypeConfiguration<PedidoItem>
{
    public void Configure(EntityTypeBuilder<Pedido> builder)
    {
        builder.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.IdentificacaoComprador).HasMaxLength(Pedido.TamanhoComprador);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Observacoes).HasMaxLength(Pedido.TamanhoObservacoes);
        builder.Property(x => x.Versao).IsConcurrencyToken();

        builder.HasOne(x => x.Cliente).WithMany().HasForeignKey(x => x.ClienteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(x => x.CriadoPorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.Itens).WithOne().HasForeignKey(x => x.PedidoId);

        builder.ToTable(tabela =>
        {
            tabela.HasCheckConstraint("CK_Pedidos_Datas", "\"DataEntregaPrevista\" >= \"DataPedido\"");
            tabela.HasCheckConstraint("CK_Pedidos_Cliente", "\"Tipo\" = 'Balcao' OR \"ClienteId\" IS NOT NULL");
        });
    }

    public void Configure(EntityTypeBuilder<PedidoItem> builder)
    {
        builder.Property(x => x.PrecoUnitario).HasPrecision(10, 2);
        builder.Ignore(x => x.Saldo);
        builder.HasIndex(x => new { x.PedidoId, x.ProdutoId }).IsUnique();
        builder.HasOne(x => x.Produto).WithMany().HasForeignKey(x => x.ProdutoId).OnDelete(DeleteBehavior.Restrict);

        builder.ToTable("PedidoItens", tabela =>
        {
            tabela.HasCheckConstraint("CK_PedidoItens_PrecoUnitario", "\"PrecoUnitario\" >= 0");
            tabela.HasCheckConstraint("CK_PedidoItens_Quantidades",
                "\"QuantidadeSolicitada\" > 0 AND \"QuantidadeEntregue\" >= 0 AND \"QuantidadeCancelada\" >= 0 AND \"QuantidadeEntregue\" + \"QuantidadeCancelada\" <= \"QuantidadeSolicitada\"");
        });
    }
}
