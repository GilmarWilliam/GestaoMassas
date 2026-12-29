using GestaoMassas.Domain.Calculos;

namespace GestaoMassas.UnitTests.Calculos;

/// <summary>Produto 1 = 500 g, produto 2 = 1 kg. Exemplos da modelagem, seções 2.2 a 2.4.</summary>
public class DistribuicaoTests
{
    private const int Dia = 64_000;
    private static readonly Dictionary<int, int> Pesos = new() { [1] = 500, [2] = 1000 };

    private static List<Necessidade> Necessidades(
        (int Obrigatoria, int Reposicao, int Seguranca) meio, (int Obrigatoria, int Reposicao, int Seguranca) quilo) =>
    [
        new(new ProdutoDoCalculo(1, 500, meio.Seguranca), meio.Obrigatoria, meio.Reposicao),
        new(new ProdutoDoCalculo(2, 1000, quilo.Seguranca), quilo.Obrigatoria, quilo.Reposicao)
    ];

    private static readonly DateOnly Entrega = new(2026, 12, 30);

    [Fact]
    public void ExemploInicial_ObrigatoriaReposicaoEDias()
    {
        var pedido = new Demanda(1, Entrega, Entrega, new HashSet<int>(), new Dictionary<int, int> { [1] = 100, [2] = 40 });
        var cobertura = CalculoDeCobertura.Calcular([pedido], new Dictionary<int, int> { [1] = 20, [2] = 10 }, []);

        var n = CalculoDeNecessidade.Calcular([new(1, 500, 30), new(2, 1000, 20)], cobertura);

        Assert.Equal([(80, 30), (30, 20)], n.Select(x => (x.Obrigatoria, x.Reposicao)));
        Assert.Equal((2, 2), (CalculoDeNecessidade.DiasMinimos(n, Dia), CalculoDeNecessidade.DiasParaMeta(n, Dia)));
    }

    [Theory]
    [InlineData(60, 10, 1, 2)]
    [InlineData(0, 10, 0, 1)]
    [InlineData(64, 0, 1, 1)]
    [InlineData(65, 0, 2, 2)]
    [InlineData(0, 0, 0, 0)]
    public void Dias_MinimosParaOsPedidosERecomendadosParaAMeta(int pedidos, int reposicao, int minimos, int meta)
    {
        var n = Necessidades((0, 0, 0), (pedidos, reposicao, reposicao));

        Assert.Equal((minimos, meta), (CalculoDeNecessidade.DiasMinimos(n, Dia), CalculoDeNecessidade.DiasParaMeta(n, Dia)));
    }

    [Fact]
    public void ExemploInicial_DoisDias_130e63()
    {
        var totais = SugestaoDeDistribuicao.Totais(Necessidades((80, 30, 30), (30, 20, 20)), Dia, 2)!;

        Assert.Equal((130, 63), (totais[1], totais[2]));
    }

    [Fact]
    public void ReposicaoQueNaoCabe_EhRepartida_44e42()
    {
        var totais = SugestaoDeDistribuicao.Totais(Necessidades((40, 8, 8), (40, 6, 6)), Dia, 1)!;

        Assert.Equal((44, 42), (totais[1], totais[2]));
    }

    [Fact]
    public void SemSegurancaNemDemanda_UsaTodosOsFormatos()
    {
        var totais = SugestaoDeDistribuicao.Totais(Necessidades((0, 0, 0), (0, 0, 0)), Dia, 1)!;

        Assert.Equal((64, 32), (totais[1], totais[2]));
    }

    [Fact]
    public void DiasInsuficientes_OuPesoQueNaoFecha_NaoGeramSugestaoErrada()
    {
        Assert.Null(SugestaoDeDistribuicao.Totais(Necessidades((0, 0, 0), (65, 0, 0)), Dia, 1));
        Assert.Null(SugestaoDeDistribuicao.Totais([new(new ProdutoDoCalculo(1, 700, 10), 5, 0)], Dia, 1));
    }

    [Fact]
    public void PedidosMaisUrgentes_FicamNosPrimeirosDias()
    {
        var totais = new Dictionary<int, int> { [1] = 128, [2] = 64 };

        var dias = SugestaoDeDistribuicao.PorDia(totais, Pesos, [(2, 50), (1, 128)], Dia, 2)!;

        Assert.Equal((28, 50), (dias[0][1], dias[0][2]));
        Assert.Equal((100, 14), (dias[1][1], dias[1][2]));
    }

    [Theory]
    [InlineData(500, 1000, 0)]
    [InlineData(700, 500, 1000)]
    [InlineData(300, 500, 1000)]
    public void CenariosAleatorios_FechamOPesoECobremOsPedidos(int peso1, int peso2, int peso3)
    {
        var sorteio = new Random(64);
        var pesos = new[] { peso1, peso2, peso3 }.Where(x => x > 0).Select((x, i) => (Id: i + 1, Peso: x)).ToList();
        var tabela = pesos.ToDictionary(x => x.Id, x => x.Peso);

        for (var cenario = 0; cenario < 3_000; cenario++)
        {
            var n = pesos.Select(x =>
            {
                var seguranca = sorteio.Next(40);
                return new Necessidade(
                    new ProdutoDoCalculo(x.Id, x.Peso, seguranca), sorteio.Next(120), sorteio.Next(seguranca + 1));
            }).ToList();
            var dias = CalculoDeNecessidade.DiasMinimos(n, Dia) + sorteio.Next(peso3 > 0 ? 1 : 0, 3);

            var totais = SugestaoDeDistribuicao.Totais(n, Dia, dias);
            Assert.NotNull(totais);
            Assert.All(n, x => Assert.True(totais[x.Produto.ProdutoId] >= x.Obrigatoria));
            Assert.Equal((long)Dia * dias, totais.Sum(x => (long)x.Value * tabela[x.Key]));

            var faltas = n.Select(x => (x.Produto.ProdutoId, x.Obrigatoria)).OrderBy(_ => sorteio.Next()).ToList();
            var porDia = SugestaoDeDistribuicao.PorDia(totais, tabela, faltas, Dia, dias);

            // Com 500 g e 1 kg sempre fecha. Com pesos irregulares pode não haver divisão exata.
            if (porDia is null)
            {
                Assert.True(peso3 > 0);
                continue;
            }

            Assert.All(porDia, d => Assert.Equal(Dia, d.Sum(x => x.Value * tabela[x.Key])));
            Assert.All(totais, t => Assert.Equal(t.Value, porDia.Sum(d => d.GetValueOrDefault(t.Key))));
        }
    }

    [Fact]
    public void Datas_PulamOcupadasEDiasSemProducao()
    {
        // 24/12/2026 é quinta-feira.
        var quinta = new DateOnly(2026, 12, 24);
        var semana = new HashSet<DayOfWeek>
            { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday };

        Assert.Equal([quinta, new(2026, 12, 25), new(2026, 12, 28)],
            SugestaoDeDatas.Proximas(3, quinta, semana, new HashSet<DateOnly>()));
        Assert.Equal([new(2026, 12, 25), new(2026, 12, 29)],
            SugestaoDeDatas.Proximas(2, quinta, semana, new HashSet<DateOnly> { quinta, new(2026, 12, 28) }));
    }
}
