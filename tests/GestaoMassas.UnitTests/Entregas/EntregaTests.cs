using GestaoMassas.Domain.Comum;
using GestaoMassas.Domain.Entregas;
using GestaoMassas.Domain.Pedidos;

namespace GestaoMassas.UnitTests.Entregas;

public class EntregaTests
{
    private static readonly DateOnly Hoje = new(2026, 12, 24);

    /// <summary>O exemplo da modelagem: 20 de 500 g e 10 de 1 kg.</summary>
    private static Pedido Confirmado()
    {
        var pedido = new Pedido(1, Hoje, Hoje, null, [new(1, 20, 7m), new(2, 10, 12m)], 1);
        pedido.Confirmar();
        return pedido;
    }

    private static Entrega Entregar(Pedido pedido, int meio, int quilo) =>
        new(pedido, Hoje, new[] { (1, meio), (2, quilo) }.Where(x => x.Item2 != 0)
            .ToDictionary(x => x.Item1, x => x.Item2), null, Hoje, 1);

    private static (int, int, int)[] Quantidades(Pedido pedido) =>
        pedido.Itens.Select(x => (x.QuantidadeEntregue, x.QuantidadeCancelada, x.Saldo)).ToArray();

    [Fact]
    public void ExemploDaModelagem_EntregaParcial_EEncerramento()
    {
        var pedido = Confirmado();
        Entregar(pedido, 10, 5);
        Assert.Equal([(10, 0, 10), (5, 0, 5)], Quantidades(pedido));
        Assert.Equal(StatusPedido.Confirmado, pedido.Status);
        Assert.Throws<RegraNegocioException>(pedido.Cancelar);

        pedido.EncerrarSaldo();
        Assert.Equal([(10, 10, 0), (5, 5, 0)], Quantidades(pedido));
        Assert.Equal(StatusPedido.Encerrado, pedido.Status);
        Assert.Throws<RegraNegocioException>(() => Entregar(pedido, 1, 0));
    }

    [Fact]
    public void EntregarTudo_EmPartes_ConcluiOPedido()
    {
        var pedido = Confirmado();
        Entregar(pedido, 20, 0);
        Entregar(pedido, 0, 10);

        Assert.Equal(StatusPedido.Entregue, pedido.Status);
        Assert.Throws<RegraNegocioException>(pedido.EncerrarSaldo);
        Assert.Throws<RegraNegocioException>(pedido.Cancelar);
        Assert.Throws<RegraNegocioException>(() => pedido.Alterar(1, Hoje, Hoje, null, [new(1, 30, 7m)]));
    }

    [Theory]
    [InlineData(21, 0)]
    [InlineData(-1, 0)]
    [InlineData(0, 0)]
    public void Recusa_AcimaDoSaldo_NegativaOuVazia(int meio, int quilo)
    {
        var pedido = Confirmado();
        Assert.Throws<RegraNegocioException>(() => Entregar(pedido, meio, quilo));
        Assert.Equal([(0, 0, 20), (0, 0, 10)], Quantidades(pedido));
    }

    [Fact]
    public void Recusa_Pendente_DataFutura_EProdutoDeForaDoPedido()
    {
        var pendente = new Pedido(1, Hoje, Hoje, null, [new(1, 20, 7m)], 1);
        Assert.Throws<RegraNegocioException>(() => Entregar(pendente, 1, 0));
        Assert.Throws<RegraNegocioException>(() => new Entrega(
            Confirmado(), Hoje.AddDays(1), new Dictionary<int, int> { [1] = 1 }, null, Hoje, 1));
        Assert.Throws<RegraNegocioException>(() => new Entrega(
            Confirmado(), Hoje, new Dictionary<int, int> { [3] = 1 }, null, Hoje, 1));
        Assert.Throws<RegraNegocioException>(Confirmado().EncerrarSaldo);
    }

    [Fact]
    public void Estornar_DevolveOSaldo_UmaVezSo()
    {
        var pedido = Confirmado();
        Entregar(pedido, 5, 0);
        var entrega = Entregar(pedido, 15, 10);
        Assert.Equal(StatusPedido.Entregue, pedido.Status);

        Assert.Throws<RegraNegocioException>(() => entrega.Estornar(" ", 1));
        entrega.Estornar(" Errei ", 1);

        Assert.Equal([(5, 0, 15), (0, 0, 10)], Quantidades(pedido));
        Assert.Equal((StatusPedido.Confirmado, StatusEntrega.Estornada, "Errei"),
            (pedido.Status, entrega.Status, entrega.MotivoEstorno));
        Assert.Throws<RegraNegocioException>(() => entrega.Estornar("De novo", 1));
    }

    [Fact]
    public void Estornar_DepoisDeEncerrar_NaoRessuscitaOQueFoiCancelado()
    {
        var pedido = Confirmado();
        var entrega = Entregar(pedido, 10, 5);
        pedido.EncerrarSaldo();
        entrega.Estornar("Errei", 1);

        Assert.Equal([(0, 10, 10), (0, 5, 5)], Quantidades(pedido));
        Assert.Equal(StatusPedido.Confirmado, pedido.Status);

        // Parte do pedido foi cancelada, então a nova entrega o deixa encerrado, e não entregue.
        Entregar(pedido, 10, 5);
        Assert.Equal(StatusPedido.Encerrado, pedido.Status);
    }

    [Fact]
    public void Editar_DepoisDaEntrega_RespeitaOEntregue_ETravaOPreco()
    {
        var pedido = Confirmado();
        Entregar(pedido, 10, 0);

        void Alterar(params ItemSolicitado[] itens) => pedido.Alterar(1, Hoje, Hoje, null, itens);
        Assert.Throws<RegraNegocioException>(() => Alterar(new(1, 9, 7m), new(2, 10, 12m)));
        Assert.Throws<RegraNegocioException>(() => Alterar(new(1, 20, 8m), new(2, 10, 12m)));
        Assert.Throws<RegraNegocioException>(() => Alterar(new(1, 20, 7m), new(2, 10, 13m)));
        Assert.Throws<RegraNegocioException>(() => Alterar(new ItemSolicitado(2, 10, 12m)));

        Alterar(new(1, 15, 7m), new(3, 4, 9m));
        Assert.Equal([(10, 0, 5), (0, 0, 4)], Quantidades(pedido));

        // Reduzir até o que já foi entregue conclui o pedido.
        Alterar(new ItemSolicitado(1, 10, 7m));
        Assert.Equal(StatusPedido.Entregue, pedido.Status);
    }

    [Fact]
    public void Balcao_NasceEntregue_EOEstornoCancela()
    {
        var pedido = Pedido.DeBalcao("  ", Hoje, [new(1, 3, 7m)], 1);
        var entrega = Entregar(pedido, 3, 0);
        Assert.Equal((TipoPedido.Balcao, StatusPedido.Entregue, null, null),
            (pedido.Tipo, pedido.Status, pedido.ClienteId, pedido.IdentificacaoComprador));

        entrega.Estornar("Desistiu", 1);
        Assert.Equal(StatusPedido.Cancelado, pedido.Status);
        Assert.Equal([(0, 3, 0)], Quantidades(pedido));
    }
}
