using GestaoMassas.Domain.Cadastros;
using GestaoMassas.Infrastructure.Identidade;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GestaoMassas.Infrastructure.Persistencia.Configuracoes;

public class ConfiguracaoConfiguration : IEntityTypeConfiguration<Configuracao>
{
    public void Configure(EntityTypeBuilder<Configuracao> builder)
    {
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Ignore(x => x.DiasDeProducao);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(x => x.AlteradoPorId).OnDelete(DeleteBehavior.Restrict);

        builder.ToTable("Configuracoes", tabela =>
        {
            tabela.HasCheckConstraint("CK_Configuracoes_LinhaUnica", $"\"Id\" = {Configuracao.IdUnico}");
            tabela.HasCheckConstraint("CK_Configuracoes_Capacidade", "\"CapacidadeDiaGramas\" > 0");
        });

        // Valores iniciais: 64 kg por dia e todos os dias marcados, até a proprietária informar os seus.
        builder.HasData(new
        {
            Id = Configuracao.IdUnico, CapacidadeDiaGramas = 64_000,
            ProduzDomingo = true, ProduzSegunda = true, ProduzTerca = true, ProduzQuarta = true,
            ProduzQuinta = true, ProduzSexta = true, ProduzSabado = true
        });
    }
}
