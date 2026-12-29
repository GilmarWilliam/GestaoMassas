using GestaoMassas.Application.Comum;
using GestaoMassas.Infrastructure.Identidade;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GestaoMassas.Infrastructure.Persistencia.Configuracoes;

public class OperacaoProcessadaConfiguration : IEntityTypeConfiguration<OperacaoProcessada>
{
    public void Configure(EntityTypeBuilder<OperacaoProcessada> builder)
    {
        builder.HasKey(x => x.Chave);
        builder.Property(x => x.Chave).ValueGeneratedNever();
        builder.Property(x => x.Operacao).HasMaxLength(50);
        builder.Property(x => x.HashRequisicao).HasMaxLength(64);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
    }
}
