using GestaoMassas.Domain.Calculos;

namespace GestaoMassas.UnitTests.Calculos;

/// <summary>Produto 1 = rolo de 500 g. As datas seguem os exemplos da modelagem, seção 2.2.</summary>
public class CoberturaTests
{
    private const int Rolo = 1;
    private static readonly DateOnly Dia30 = new(2026, 12, 30);
    private static readonly DateOnly Dia5 = new(2027, 1, 5);

    private static Demanda Pedido(int id, DateOnly entrega, int quantidade, params int[] planos) =>
        new(id, entrega, new DateOnly(2026, 12, 1), planos.ToHashSet(), Rolos(quantidade));

    private static DiaPlanejado Dia(int plano, DateOnly data, int quantidade) =>
        new(plano, plano, data, Rolos(quantidade));

    private static Dictionary<int, int> Rolos(int quantidade) => new() { [Rolo] = quantidade };

    private static Cobertura Calcular(int estoque, Demanda[] pedidos, params DiaPlanejado[] dias) =>
        CalculoDeCobertura.Calcular(pedidos, Rolos(estoque), dias);

    private static CoberturaDoItem Item(Cobertura cobertura, int pedido) =>
        cobertura.Itens.Single(x => x.PedidoId == pedido);

    [Fact]
    public void Cenario1_ProducaoComprometida_SoASobraVaiParaOutroPedido()
    {
        var c = Calcular(0, [Pedido(1, Dia5, 90, 1), Pedido(2, Dia30, 40)], Dia(1, new(2026, 12, 28), 100));

        Assert.Equal((0, 30), (Item(c, 1).Falta, Item(c, 2).Falta));
    }

    [Fact]
    public void Cenario2_ProducaoDepoisDaEntrega_NaoServeAOutroPedido()
    {
        var c = Calcular(0, [Pedido(1, Dia5, 60, 1), Pedido(2, Dia30, 40)], Dia(1, new(2027, 1, 4), 100));

        Assert.Equal((0, 40, 40), (Item(c, 1).Falta, Item(c, 2).Falta, c.Sobra(Rolo)));
    }

    [Fact]
    public void Cenario3_EstoqueVaiParaAEntregaMaisProxima()
    {
        var c = Calcular(20, [Pedido(1, Dia5, 110, 1), Pedido(2, Dia30, 20)], Dia(1, new(2026, 12, 28), 100));

        Assert.Equal((10, 0, 20), (Item(c, 1).Falta, Item(c, 2).Falta, Item(c, 2).DoEstoque));
    }

    [Fact]
    public void MesmoEstoque_NaoAtendeDoisPedidos()
    {
        var c = Calcular(50, [Pedido(2, Dia5, 30), Pedido(1, Dia30, 30)]);

        Assert.Equal([1, 2], c.Itens.Select(x => x.PedidoId));
        Assert.Equal(SituacaoDaCobertura.CobertoPeloEstoque, Item(c, 1).Situacao);
        Assert.Equal((SituacaoDaCobertura.Parcial, 10), (Item(c, 2).Situacao, Item(c, 2).Falta));
    }

    [Fact]
    public void Situacoes_DaProducaoPlanejada()
    {
        var c = Calcular(0, [Pedido(1, Dia30, 10, 1), Pedido(2, Dia5, 10), Pedido(3, Dia5, 99)],
            Dia(1, Dia30.AddDays(2), 10), Dia(2, Dia30, 10));

        Assert.Equal((SituacaoDaCobertura.CobertoComAtraso, 2), (Item(c, 1).Situacao, Item(c, 1).DiasDeAtraso));
        Assert.Equal(SituacaoDaCobertura.CobertoPelaProducao, Item(c, 2).Situacao);
        Assert.Equal(SituacaoDaCobertura.SemCobertura, Item(c, 3).Situacao);
    }

    [Fact]
    public void ProducaoDaMesmaDataDaEntrega_Atende() =>
        Assert.Equal(0, Item(Calcular(0, [Pedido(1, Dia30, 10)], Dia(1, Dia30, 10)), 1).Falta);

    [Fact]
    public void Remaneja_SobraDeOutroPlano_SemAtrasarNinguem()
    {
        // O pedido 1 usa a sobra do plano 1, mas também serve no plano 2. O pedido 2 só pode usar o plano 1.
        var c = Calcular(0, [Pedido(1, Dia5, 10, 2), Pedido(2, Dia30, 10)],
            Dia(1, Dia30, 10), Dia(2, Dia5, 10));

        Assert.Equal((0, 0, 0), (Item(c, 1).Falta, Item(c, 2).Falta, Item(c, 1).DiasDeAtraso));
    }

    [Fact]
    public void NaoRemaneja_SeIssoAtrasarOOutroPedido()
    {
        var c = Calcular(0, [Pedido(1, Dia30.AddDays(-1), 10, 1), Pedido(2, Dia30, 10)],
            Dia(1, Dia30.AddDays(-1), 10), Dia(1, Dia5, 10));

        Assert.Equal((0, 0, 10), (Item(c, 1).Falta, Item(c, 1).DiasDeAtraso, Item(c, 2).Falta));
    }

    /// <summary>
    /// Sequências aleatórias de pedidos e planos sobrepostos: nenhum rolo some nem é usado duas vezes, e
    /// confirmar um plano que cobre a necessidade sempre a leva a zero.
    /// </summary>
    [Fact]
    public void PlanosSobrepostos_NuncaDeixamNecessidadeDepoisDeConfirmados()
    {
        var sorteio = new Random(2026);
        DateOnly Data() => Dia30.AddDays(sorteio.Next(20));
        var confirmados = 0;

        for (var cenario = 0; cenario < 20_000; cenario++)
        {
            var estoque = sorteio.Next(20);
            var pedidos = new List<Demanda>();
            var dias = new List<DiaPlanejado>();

            for (var passo = 1; passo <= 6; passo++)
            {
                if (sorteio.Next(3) > 0)
                    pedidos.Add(Pedido(passo, Data(), sorteio.Next(1, 30)));
                if (pedidos.Count > 0 && sorteio.Next(4) == 0)
                {
                    var i = sorteio.Next(pedidos.Count);
                    pedidos[i] = pedidos[i] with { Saldos = Rolos(sorteio.Next(1, 30)) };
                }
                if (pedidos.Count > 0 && sorteio.Next(6) == 0)
                    pedidos.RemoveAt(sorteio.Next(pedidos.Count));
                if (sorteio.Next(8) == 0)
                    dias.RemoveAll(x => x.PlanoId == sorteio.Next(1, passo + 1));

                var limite = Data();
                bool Entra(Demanda x) => x.DataEntrega <= limite || x.Planos.Count > 0;
                var antes = Calcular(estoque, pedidos.Where(Entra).ToArray(), [.. dias]);
                Conferir(antes);

                var falta = antes.Falta(Rolo);
                if (falta == 0 || sorteio.Next(3) == 0)
                    continue;

                var primeiroDia = sorteio.Next(falta + 1);
                dias.Add(Dia(passo, Data(), primeiroDia));
                dias.Add(Dia(passo, Data(), falta - primeiroDia + sorteio.Next(10)));

                foreach (var item in antes.Itens.Where(x => x.Falta > 0))
                {
                    var i = pedidos.FindIndex(x => x.PedidoId == item.PedidoId);
                    pedidos[i] = pedidos[i] with { Planos = pedidos[i].Planos.Append(passo).ToHashSet() };
                }

                var depois = Calcular(estoque, pedidos.Where(Entra).ToArray(), [.. dias]);
                Conferir(depois);
                Assert.Equal(0, depois.Falta(Rolo));
                confirmados++;
            }

            void Conferir(Cobertura c)
            {
                Assert.All(c.Itens, x => Assert.True(x.Falta >= 0 && x.DoEstoque >= 0 && x.DaProducao >= 0));
                Assert.Equal(estoque + dias.Sum(x => x.Quantidades[Rolo]),
                    c.Itens.Sum(x => x.DoEstoque + x.DaProducao) + c.Sobra(Rolo));
            }
        }

        Assert.True(confirmados > 10_000);
    }
}
