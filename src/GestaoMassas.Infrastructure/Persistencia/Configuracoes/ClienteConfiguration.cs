using GestaoMassas.Domain.Cadastros;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GestaoMassas.Infrastructure.Persistencia.Configuracoes;

public class ClienteConfiguration : IEntityTypeConfiguration<Cliente>
{
    public void Configure(EntityTypeBuilder<Cliente> builder)
    {
        builder.Property(x => x.Nome).HasMaxLength(Cliente.TamanhoNome);
        builder.Property(x => x.Telefone).HasMaxLength(Cliente.TamanhoTelefone);
        builder.Property(x => x.Endereco).HasMaxLength(Cliente.TamanhoEndereco);
        builder.Property(x => x.Observacoes).HasMaxLength(Cliente.TamanhoObservacoes);
    }
}
