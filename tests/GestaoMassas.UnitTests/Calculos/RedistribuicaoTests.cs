using GestaoMassas.Domain.Calculos;

namespace GestaoMassas.UnitTests.Calculos;

public class RedistribuicaoTests
{
    private const int Dia = 64_000;
    private static readonly Dictionary<int, int> Pesos = new() { [1] = 500, [2] = 1000 };

    private static Dictionary<int, int> Q(int meio, int quilo) => new() { [1] = meio, [2] = quilo };

    private static List<Necessidade> N(int meio, int quilo, int reposicaoMeio = 0, int reposicaoQuilo = 0) =>
    [
        new(new ProdutoDoCalculo(1, 500, 30), meio, reposicaoMeio),
        new(new ProdutoDoCalculo(2, 1000, 20), quilo, reposicaoQuilo)
    ];

    [Fact]
    public void MetaQueAindaFecha_EhMantida() =>
        Assert.Equal(Q(80, 24), SugestaoDeDistribuicao.TotaisRestantes(Q(80, 24), Pesos, N(30, 0), [(1, 30)], Dia, 1));

    [Fact]
    public void FormatoAcimaDaMeta_RefazPelaNecessidade()
    {
        // Meta 100 + 78; fez 128 de 500 g no primeiro dia. Faltariam 78 kg em um dia de 64.
        var totais = SugestaoDeDistribuicao.TotaisRestantes(Q(0, 78), Pesos, N(0, 60, 0, 18), [(2, 60)], Dia, 1)!;

        Assert.Equal(64, totais[2]);
        Assert.Equal(0, totais[1]);
    }

    [Fact]
    public void PedidosQueNaoCabem_AtendeOsMaisUrgentes()
    {
        var totais = SugestaoDeDistribuicao.TotaisRestantes(
            Q(100, 60), Pesos, N(100, 60), [(1, 100), (2, 60)], Dia, 1)!;

        Assert.Equal((100, 14), (totais[1], totais[2]));
    }

    [Fact]
    public void CenariosAleatorios_SempreFechamOPeso_EPriorizamPedidos()
    {
        var sorteio = new Random(8);

        for (var i = 0; i < 20_000; i++)
        {
            var dias = sorteio.Next(1, 4);
            var n = N(sorteio.Next(0, 300), sorteio.Next(0, 150), sorteio.Next(0, 40), sorteio.Next(0, 40));
            var faltas = n.Where(x => x.Obrigatoria > 0).Select(x => (x.Produto.ProdutoId, x.Obrigatoria)).ToList();
            var restante = Q(sorteio.Next(0, 300), sorteio.Next(0, 150));

            var totais = SugestaoDeDistribuicao.TotaisRestantes(restante, Pesos, n, faltas, Dia, dias);

            Assert.NotNull(totais);
            Assert.Equal((long)Dia * dias, totais.Sum(x => (long)x.Value * Pesos[x.Key]));
            Assert.All(totais.Values, x => Assert.True(x >= 0));

            if (restante.Sum(x => (long)x.Value * Pesos[x.Key]) != (long)Dia * dias
                && n.Sum(x => x.PesoObrigatorio) <= (long)Dia * dias)
                Assert.All(n, x => Assert.True(totais[x.Produto.ProdutoId] >= x.Obrigatoria));

            var porDia = SugestaoDeDistribuicao.PorDia(totais, Pesos, faltas, Dia, dias);
            Assert.All(totais, x => Assert.Equal(x.Value, porDia!.Sum(d => d.GetValueOrDefault(x.Key))));
            Assert.All(porDia!, x => Assert.Equal(Dia, x.Sum(q => q.Value * Pesos[q.Key])));
        }
    }
}
