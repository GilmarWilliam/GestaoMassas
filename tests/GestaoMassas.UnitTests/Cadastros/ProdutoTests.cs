using GestaoMassas.Domain.Cadastros;
using GestaoMassas.Domain.Comum;

namespace GestaoMassas.UnitTests.Cadastros;

public class ProdutoTests
{
    [Fact]
    public void Novo_NasceAtivo_ELimpaONome()
    {
        var produto = new Produto("  Rolo de 1 kg ", 1000, 12.50m, 0);

        Assert.True(produto.Ativo);
        Assert.Equal("Rolo de 1 kg", produto.Nome);
        Assert.Equal("ROLO DE 1 KG", produto.NomeNormalizado);
    }

    [Theory]
    [InlineData(" ", 500, "10", 0)]
    [InlineData("Rolo", 0, "10", 0)]
    [InlineData("Rolo", -1, "10", 0)]
    [InlineData("Rolo", 1_000_001, "10", 0)]
    [InlineData("Rolo", 500, "0", 0)]
    [InlineData("Rolo", 500, "-1", 0)]
    [InlineData("Rolo", 500, "10.005", 0)]
    [InlineData("Rolo", 500, "1000000", 0)]
    [InlineData("Rolo", 500, "10", -1)]
    [InlineData("Rolo", 500, "10", 100_001)]
    public void ValoresInvalidos_SaoRecusados(string nome, int peso, string preco, int estoque) =>
        Assert.Throws<RegraNegocioException>(() => new Produto(
            nome, peso, decimal.Parse(preco, System.Globalization.CultureInfo.InvariantCulture), estoque));
}
