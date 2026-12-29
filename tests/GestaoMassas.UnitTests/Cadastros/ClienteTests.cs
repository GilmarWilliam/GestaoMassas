using GestaoMassas.Domain.Cadastros;
using GestaoMassas.Domain.Comum;

namespace GestaoMassas.UnitTests.Cadastros;

public class ClienteTests
{
    [Fact]
    public void Novo_NasceAtivo_ELimpaEspacosECamposVazios()
    {
        var cliente = new Cliente("  Padaria São João ", " (19) 99999-1234 ", "  ", null);

        Assert.True(cliente.Ativo);
        Assert.Equal("Padaria São João", cliente.Nome);
        Assert.Equal("(19) 99999-1234", cliente.Telefone);
        Assert.Null(cliente.Endereco);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void NomeVazio_ERecusado(string nome) =>
        Assert.Throws<RegraNegocioException>(() => new Cliente(nome, null, null, null));

    [Fact]
    public void TextoBusca_AcompanhaAlteracoes()
    {
        var cliente = new Cliente("Padaria São João", "(19) 99999-1234", null, null);
        Assert.Equal("PADARIA SAO JOAO 19999991234", cliente.TextoBusca);

        cliente.Alterar("Mercearia Conceição", null, null, null, ativo: false);
        Assert.Equal("MERCEARIA CONCEICAO", cliente.TextoBusca);
    }
}
