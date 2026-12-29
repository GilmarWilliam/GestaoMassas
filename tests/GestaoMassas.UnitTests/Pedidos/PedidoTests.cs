using GestaoMassas.Domain.Comum;
using GestaoMassas.Domain.Pedidos;

namespace GestaoMassas.UnitTests.Pedidos;

public class PedidoTests
{
    private static readonly DateOnly Hoje = new(2026, 12, 23);

    private static Pedido Criar(params ItemSolicitado[] itens) =>
        new(1, Hoje, Hoje, null, itens.Length > 0 ? itens : [new(1, 20, 7.90m), new(2, 10, 12.50m)], 1);

    private static void Alterar(Pedido pedido, params ItemSolicitado[] itens) =>
        pedido.Alterar(1, Hoje, Hoje, null, itens);

    [Fact]
    public void Novo_NascePendente() => Assert.Equal(StatusPedido.Pendente, Criar().Status);

    [Fact]
    public void Confirmar_SoValeParaPendente()
    {
        var pedido = Criar();
        pedido.Confirmar();

        Assert.Equal(StatusPedido.Confirmado, pedido.Status);
        Assert.Throws<RegraNegocioException>(pedido.Confirmar);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Cancelar_CancelaTodaAQuantidade_ETravaOPedido(bool confirmado)
    {
        var pedido = Criar();
        if (confirmado)
            pedido.Confirmar();

        pedido.Cancelar();

        Assert.Equal(StatusPedido.Cancelado, pedido.Status);
        Assert.All(pedido.Itens, x => Assert.Equal(x.QuantidadeSolicitada, x.QuantidadeCancelada));
        Assert.Throws<RegraNegocioException>(pedido.Cancelar);
        Assert.Throws<RegraNegocioException>(pedido.Confirmar);
        Assert.Throws<RegraNegocioException>(() => Alterar(pedido, new ItemSolicitado(1, 1, 1)));
    }

    [Fact]
    public void Alterar_AtualizaMantemIncluiERemoveItens()
    {
        var pedido = Criar();
        var mantido = pedido.Itens.Single(x => x.ProdutoId == 1);

        Alterar(pedido, new(1, 5, 7m), new(3, 8, 0m));

        Assert.Equal([1, 3], pedido.Itens.Select(x => x.ProdutoId));
        Assert.Same(mantido, pedido.Itens.First());
        Assert.Equal((5, 7m), (mantido.QuantidadeSolicitada, mantido.PrecoUnitario));
    }

    [Fact]
    public void CadaMudanca_AlteraAVersao()
    {
        var pedido = Criar();
        var versoes = new List<int> { pedido.Versao };

        Alterar(pedido, new ItemSolicitado(1, 1, 1));
        versoes.Add(pedido.Versao);
        pedido.Confirmar();
        versoes.Add(pedido.Versao);
        pedido.Cancelar();
        versoes.Add(pedido.Versao);

        Assert.Equal(4, versoes.Distinct().Count());
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-1, 1)]
    [InlineData(100_001, 1)]
    [InlineData(1, -0.01)]
    [InlineData(1, 1.005)]
    [InlineData(1, 1_000_000)]
    public void ItemInvalido_ERecusado(int quantidade, double preco) =>
        Assert.Throws<RegraNegocioException>(() => Criar(new ItemSolicitado(1, quantidade, (decimal)preco)));

    [Fact]
    public void DadosInconsistentes_SaoRecusados()
    {
        Assert.Throws<RegraNegocioException>(() => Criar(new(1, 1, 1), new(1, 2, 1)));
        Assert.Throws<RegraNegocioException>(() => new Pedido(1, Hoje, Hoje, null, [], 1));
        Assert.Throws<RegraNegocioException>(
            () => new Pedido(1, Hoje, Hoje.AddDays(-1), null, [new(1, 1, 1)], 1));
    }
}
