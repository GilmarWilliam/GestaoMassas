using GestaoMassas.Domain.Cadastros;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GestaoMassas.Infrastructure.Persistencia.Configuracoes;

public class ProdutoConfiguration : IEntityTypeConfiguration<Produto>
{
    public void Configure(EntityTypeBuilder<Produto> builder)
    {
        builder.Property(x => x.Nome).HasMaxLength(Produto.TamanhoNome);
        builder.Property(x => x.PrecoVenda).HasPrecision(10, 2);
        builder.HasIndex(x => x.NomeNormalizado).IsUnique();

        builder.ToTable(tabela =>
        {
            tabela.HasCheckConstraint("CK_Produtos_PesoGramas", "\"PesoGramas\" > 0");
            tabela.HasCheckConstraint("CK_Produtos_PrecoVenda", "\"PrecoVenda\" > 0");
            tabela.HasCheckConstraint("CK_Produtos_EstoqueSeguranca", "\"EstoqueSeguranca\" >= 0");
        });
    }
}
