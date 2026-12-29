using GestaoMassas.Domain.Calculos;
using GestaoMassas.Domain.Comum;
using GestaoMassas.Domain.Planejamentos;

namespace GestaoMassas.UnitTests.Planejamentos;

/// <summary>Produto 1 = 500 g, produto 2 = 1 kg. Usa o painel de exemplo da seção 2.5 da modelagem.</summary>
public class PlanejamentoTests
{
    private static readonly DateOnly Hoje = new(2026, 12, 24);
    private static readonly Dictionary<int, ProdutoDoCalculo> Produtos =
        new() { [1] = new(1, 500, 30), [2] = new(2, 1000, 20) };

    private static readonly Dictionary<int, int> Nada = [];

    private static Dictionary<int, int> Q(int meio, int quilo) =>
        new Dictionary<int, int> { [1] = meio, [2] = quilo }.Where(x => x.Value > 0).ToDictionary();

    /// <summary>Os ids viriam do banco; aqui o dia i recebe o id i + 1.</summary>
    private static Planejamento Plano(params Dictionary<int, int>[] dias)
    {
        var plano = new Planejamento(Hoje.AddDays(9), 64_000, null,
            [new(Produtos[1], 60, 30), new(Produtos[2], 30, 20)],
            dias.Select((x, i) => new DiaProposto(Hoje.AddDays(i), x)).ToList(), [7], Hoje, 1);

        foreach (var (dia, i) in plano.Dias.Select((x, i) => (x, i)))
            typeof(PlanejamentoDia).GetProperty(nameof(PlanejamentoDia.Id))!.SetValue(dia, i + 1);

        return plano;
    }

    private static int[] Metas(Planejamento plano) => plano.Itens.Select(x => x.QuantidadeMeta).ToArray();

    [Fact]
    public void ProduzirDiferente_PedeRedistribuicao_DeOitentaEVinteEQuatro()
    {
        var plano = Plano(Q(66, 31), Q(64, 32));
        plano.Realizar(1, Produtos.Values);

        Assert.True(plano.PrecisaRedistribuir(Q(50, 39)));
        Assert.Equal(Q(80, 24), plano.Restante(Q(50, 39)));
        Assert.False(plano.PrecisaRedistribuir(Q(66, 31)));

        plano.Redistribuir(new Dictionary<int, IReadOnlyDictionary<int, int>> { [2] = Q(80, 24) }, Produtos, Q(50, 39));

        Assert.False(plano.PrecisaRedistribuir(Q(50, 39)));
        Assert.Equal([130, 63], Metas(plano));

        plano.Realizar(2, Produtos.Values);
        Assert.Equal(StatusPlanejamento.Realizado, plano.Status);
    }

    [Fact]
    public void Redistribuir_ExigeTodosOsDias_EPesoExato()
    {
        var plano = Plano(Q(66, 31), Q(64, 32));

        Assert.Throws<RegraNegocioException>(() => plano.Redistribuir(
            new Dictionary<int, IReadOnlyDictionary<int, int>> { [1] = Q(128, 0) }, Produtos, Nada));
        Assert.Throws<RegraNegocioException>(() => plano.Redistribuir(
            new Dictionary<int, IReadOnlyDictionary<int, int>> { [1] = Q(128, 0), [2] = Q(10, 10) }, Produtos, Nada));
    }

    [Fact]
    public void Dispensar_ReduzAMeta_EEncerraSeParteFoiFeita()
    {
        var plano = Plano(Q(66, 31), Q(64, 32), Q(128, 0));
        plano.Dispensar(3);
        Assert.Equal([130, 63], Metas(plano));

        plano.Realizar(1, Produtos.Values);
        plano.Dispensar(2);
        Assert.Equal(StatusPlanejamento.Encerrado, plano.Status);

        var outro = Plano(Q(66, 31), Q(64, 32));
        outro.Realizar(1, Produtos.Values);
        outro.Cancelar();
        Assert.Equal(StatusPlanejamento.Encerrado, outro.Status);

        var nada = Plano(Q(66, 31));
        nada.Cancelar();
        Assert.Equal(StatusPlanejamento.Cancelado, nada.Status);
    }

    [Fact]
    public void Estorno_ReabreOPlanoRealizado_MasNaoOEncerrado()
    {
        var plano = Plano(Q(66, 31));
        plano.Realizar(1, Produtos.Values);
        Assert.Throws<RegraNegocioException>(() => plano.DesfazerRealizacao(1, Hoje.AddDays(-1), Hoje));

        plano.DesfazerRealizacao(1, Hoje.AddDays(2), Hoje);
        Assert.Equal((StatusPlanejamento.Confirmado, Hoje.AddDays(2)), (plano.Status, plano.Dias.Single().DataPrevista));

        var encerrado = Plano(Q(66, 31), Q(64, 32));
        encerrado.Realizar(1, Produtos.Values);
        encerrado.Cancelar();
        encerrado.DesfazerRealizacao(1, Hoje.AddDays(-1), Hoje);
        Assert.Equal(StatusPlanejamento.Encerrado, encerrado.Status);
        Assert.All(encerrado.Dias, x => Assert.Equal(StatusPlanejamentoDia.Dispensado, x.Status));
    }

    [Fact]
    public void Ajustar_SomaOJaProduzidoAMeta()
    {
        var plano = Plano(Q(66, 31), Q(64, 32));
        plano.Realizar(1, Produtos.Values);

        plano.Ajustar(null, [new(Produtos[1], 30, 0)], [new(Hoje.AddDays(4), Q(128, 0))], [], Q(66, 31), Hoje);

        Assert.Equal([194, 31], Metas(plano));
        Assert.Equal(2, plano.Dias.Count);
        Assert.False(plano.PrecisaRedistribuir(Q(66, 31)));
    }
}
