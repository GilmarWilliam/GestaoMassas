using GestaoMassas.Domain.Comum;
using GestaoMassas.Domain.Estoque;

namespace GestaoMassas.UnitTests.Estoque;

public class EstoqueSaldoTests
{
    private static EstoqueSaldo Com(int quantidade)
    {
        var saldo = new EstoqueSaldo(7);
        if (quantidade > 0)
            saldo.Movimentar(OrigemMovimentacao.EstoqueInicial, quantidade, "Inicial", 1);
        return saldo;
    }

    [Theory]
    [InlineData(OrigemMovimentacao.EstoqueInicial, TipoMovimentacao.Entrada, 60)]
    [InlineData(OrigemMovimentacao.AjustePositivo, TipoMovimentacao.Entrada, 60)]
    [InlineData(OrigemMovimentacao.AjusteNegativo, TipoMovimentacao.Saida, 40)]
    [InlineData(OrigemMovimentacao.Perda, TipoMovimentacao.Saida, 40)]
    [InlineData(OrigemMovimentacao.Producao, TipoMovimentacao.Entrada, 60)]
    [InlineData(OrigemMovimentacao.EstornoProducao, TipoMovimentacao.Saida, 40)]
    public void Movimentar_MudaOSaldoERegistraOHistorico(
        OrigemMovimentacao origem, TipoMovimentacao tipo, int saldoEsperado)
    {
        var saldo = Com(50);

        var movimentacao = saldo.Movimentar(origem, 10, " Rasgou ", 3);

        Assert.Equal(saldoEsperado, saldo.Quantidade);
        Assert.Equal(
            (7, tipo, origem, 10, saldoEsperado, "Rasgou", 3),
            (movimentacao.ProdutoId, movimentacao.Tipo, movimentacao.Origem, movimentacao.Quantidade,
                movimentacao.SaldoApos, movimentacao.Motivo, movimentacao.UsuarioId));
    }

    [Fact]
    public void Saida_PodeZerar_MasNuncaDeixarNegativo()
    {
        var saldo = Com(5);

        Assert.Throws<RegraNegocioException>(() => saldo.Movimentar(OrigemMovimentacao.Perda, 6, "x", 1));
        Assert.Equal(5, saldo.Quantidade);

        saldo.Movimentar(OrigemMovimentacao.Perda, 5, "x", 1);
        Assert.Equal(0, saldo.Quantidade);
    }

    [Theory]
    [InlineData(0, "x")]
    [InlineData(-1, "x")]
    [InlineData(100_001, "x")]
    [InlineData(1, "  ")]
    public void Movimentar_RecusaQuantidadeInvalidaESemMotivo(int quantidade, string motivo)
    {
        var saldo = Com(5);

        Assert.Throws<RegraNegocioException>(
            () => saldo.Movimentar(OrigemMovimentacao.AjustePositivo, quantidade, motivo, 1));
        Assert.Equal(5, saldo.Quantidade);
    }

    [Theory]
    [InlineData(58, OrigemMovimentacao.AjustePositivo, 8)]
    [InlineData(47, OrigemMovimentacao.AjusteNegativo, 3)]
    [InlineData(0, OrigemMovimentacao.AjusteNegativo, 50)]
    public void Contagem_RegistraSoADiferenca(int contada, OrigemMovimentacao origem, int diferenca)
    {
        var saldo = Com(50);

        var movimentacao = saldo.CorrigirPelaContagem(contada, "Contagem", 1);

        Assert.Equal(contada, saldo.Quantidade);
        Assert.Equal((origem, diferenca), (movimentacao.Origem, movimentacao.Quantidade));
    }

    [Theory]
    [InlineData(50)]
    [InlineData(-1)]
    [InlineData(100_001)]
    public void Contagem_RecusaIgualAoSaldoOuInvalida(int contada) =>
        Assert.Throws<RegraNegocioException>(() => Com(50).CorrigirPelaContagem(contada, "x", 1));
}
