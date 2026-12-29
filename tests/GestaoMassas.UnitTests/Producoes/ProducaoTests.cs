using GestaoMassas.Domain.Calculos;
using GestaoMassas.Domain.Comum;
using GestaoMassas.Domain.Producoes;

namespace GestaoMassas.UnitTests.Producoes;

public class ProducaoTests
{
    private static readonly DateOnly Hoje = new(2026, 12, 24);
    private static readonly Dictionary<int, ProdutoDoCalculo> Produtos =
        new() { [1] = new(1, 500, 0), [2] = new(2, 1000, 0) };

    private static Producao Nova(int meio, int quilo, DateOnly? data = null) =>
        new(data ?? Hoje, null, 64_000, new Dictionary<int, int> { [1] = meio, [2] = quilo }, Produtos, " ", Hoje, 1);

    [Fact]
    public void Registrar_ExigePesoExato_EDataAteHoje()
    {
        var producao = Nova(50, 39, Hoje.AddDays(-3));

        Assert.Equal((64_000, StatusProducao.Confirmada, null),
            (producao.PesoTotalGramas, producao.Status, producao.Observacao));
        Assert.Equal([(50, 500), (39, 1000)], producao.Itens.Select(x => (x.Quantidade, x.PesoUnitarioGramas)));

        Assert.Throws<RegraNegocioException>(() => Nova(50, 38));
        Assert.Throws<RegraNegocioException>(() => Nova(50, 40));
        Assert.Throws<RegraNegocioException>(() => Nova(130, -1));
        Assert.Throws<RegraNegocioException>(() => Nova(50, 39, Hoje.AddDays(1)));
    }

    [Fact]
    public void Estornar_ExigeMotivo_ESoValeUmaVez()
    {
        var producao = Nova(50, 39);
        Assert.Throws<RegraNegocioException>(() => producao.Estornar(" ", 2));

        producao.Estornar(" Digitei errado ", 2);

        Assert.Equal((StatusProducao.Estornada, "Digitei errado", 2),
            (producao.Status, producao.MotivoEstorno, producao.EstornadaPorId));
        Assert.Throws<RegraNegocioException>(() => producao.Estornar("De novo", 2));
    }
}
