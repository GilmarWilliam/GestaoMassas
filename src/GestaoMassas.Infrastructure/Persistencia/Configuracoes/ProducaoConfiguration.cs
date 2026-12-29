using GestaoMassas.Domain.Cadastros;
using GestaoMassas.Domain.Estoque;
using GestaoMassas.Domain.Planejamentos;
using GestaoMassas.Domain.Producoes;
using GestaoMassas.Infrastructure.Identidade;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GestaoMassas.Infrastructure.Persistencia.Configuracoes;

public class ProducaoConfiguration : IEntityTypeConfiguration<Producao>, IEntityTypeConfiguration<ProducaoItem>
{
    public void Configure(EntityTypeBuilder<Producao> builder)
    {
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Observacao).HasMaxLength(Producao.TamanhoObservacao);
        builder.Property(x => x.MotivoEstorno).HasMaxLength(EstoqueMovimentacao.TamanhoMotivo);

        // Com o peso fixo por produção, uma confirmada por data garante o limite diário.
        builder.HasIndex(x => x.DataProducao).IsUnique().HasFilter("\"Status\" = 'Confirmada'");
        builder.HasIndex(x => x.PlanejamentoDiaId).IsUnique().HasFilter("\"Status\" = 'Confirmada'");

        // Depois de um estorno, o dia volta a previsto e um ajuste do plano pode removê-lo.
        builder.HasOne<PlanejamentoDia>().WithMany().HasForeignKey(x => x.PlanejamentoDiaId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(x => x.CriadoPorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(x => x.EstornadaPorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.Itens).WithOne().HasForeignKey(x => x.ProducaoId);

        builder.ToTable("Producoes", tabela =>
        {
            tabela.HasCheckConstraint("CK_Producoes_Peso",
                "\"CapacidadeDiaGramas\" > 0 AND \"PesoTotalGramas\" = \"CapacidadeDiaGramas\"");
            tabela.HasCheckConstraint("CK_Producoes_Estorno",
                "\"Status\" <> 'Estornada' OR (\"EstornadaEm\" IS NOT NULL AND \"EstornadaPorId\" IS NOT NULL AND \"MotivoEstorno\" IS NOT NULL)");
        });
    }

    public void Configure(EntityTypeBuilder<ProducaoItem> builder)
    {
        builder.HasIndex(x => new { x.ProducaoId, x.ProdutoId }).IsUnique();
        builder.HasOne<Produto>().WithMany().HasForeignKey(x => x.ProdutoId).OnDelete(DeleteBehavior.Restrict);

        builder.ToTable("ProducaoItens", tabela =>
            tabela.HasCheckConstraint("CK_ProducaoItens_Quantidade", "\"Quantidade\" > 0"));
    }
}
