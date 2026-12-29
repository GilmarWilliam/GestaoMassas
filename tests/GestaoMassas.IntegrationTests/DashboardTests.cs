using System.Net;
using System.Net.Http.Json;
using GestaoMassas.Application.Dashboard;
using GestaoMassas.Application.Entregas;
using GestaoMassas.Application.Pedidos;
using GestaoMassas.Application.Producoes;
using GestaoMassas.Domain.Pedidos;
using GestaoMassas.IntegrationTests.Infra;

namespace GestaoMassas.IntegrationTests;

[Collection(AplicacaoCollection.Nome)]
public class DashboardTests(AplicacaoFixture app) : TesteDePlanejamento(app)
{
    private async Task<DashboardResponse> ObterAsync() =>
        (await _http.GetFromJsonAsync<DashboardResponse>("/api/dashboard", Json))!;

    private Task<HttpResponseMessage> ProduzirAsync(DateOnly data, int meio, int quilo) =>
        _http.PostAsJsonAsync("/api/producoes", new RegistrarProducaoRequest
        {
            Chave = Guid.NewGuid(), Data = data, Itens = Dia(data, meio, quilo).Itens
        }, Json);

    [Fact]
    public async Task SemMovimento_MostraTudoZerado()
    {
        var painel = await ObterAsync();

        Assert.Equal((0, 0, 0, 0L), (painel.Pendentes, painel.Confirmados, painel.AguardandoEntrega,
            painel.NecessidadeGramas));
        Assert.Equal(Hoje, painel.NecessidadeAte);
        Assert.Empty(painel.Necessidade);
        Assert.Empty(painel.ProximasEntregas);
        Assert.Empty(painel.ProducoesRecentes);
        Assert.Equal([_meio.Id, _quilo.Id], painel.Estoque.Select(x => x.ProdutoId));
    }

    [Fact]
    public async Task ContaCadaPedidoNoLugarCerto()
    {
        await EstoqueAsync(_meio, 100);
        await LerAsync<PedidoResponse>(await _http.PostAsJsonAsync("/api/pedidos", new CriarPedidoRequest
        {
            Chave = Guid.NewGuid(), ClienteId = _cliente, DataPedido = Hoje, DataEntregaPrevista = Dia28,
            Itens = [new() { ProdutoId = _meio.Id, Quantidade = 500, PrecoUnitario = 10m }]
        }));
        await PedidoAsync(Dia28, 5);
        await AcaoAsync(await PedidoAsync(Dia28, 5), "pronto");
        await AcaoAsync(await PedidoAsync(Dia28, 5), "cancelar");
        await EntregarAsync(await PedidoAsync(Dia28, 5), 5);

        var painel = await ObterAsync();

        // O pendente, o cancelado e o entregue não geram demanda nem aguardam entrega.
        Assert.Equal((1, 1, 2), (painel.Pendentes, painel.Confirmados, painel.AguardandoEntrega));
        Assert.Empty(painel.Necessidade);
    }

    [Fact]
    public async Task Necessidade_ConsideraTodosOsPedidos_EIgualaOPlanejamento()
    {
        await EstoqueAsync(_meio, 30);
        await PedidoAsync(Dia28, 100);
        await PedidoAsync(Dia5, 20, 10);

        var painel = await ObterAsync();
        Assert.Equal(Dia5, painel.NecessidadeAte);
        Assert.Equal([(_meio.Id, 90), (_quilo.Id, 10)], painel.Necessidade.Select(x => (x.ProdutoId, x.Quantidade)));
        Assert.Equal(55_000, painel.NecessidadeGramas);
        Assert.Equal(90, Obrigatoria(await SimularAsync(painel.NecessidadeAte), _meio));

        await PlanejarAsync(Dia5);
        painel = await ObterAsync();
        Assert.Empty(painel.Necessidade);
        Assert.Equal((0, 2), (painel.Confirmados, painel.AguardandoEntrega));
    }

    [Fact]
    public async Task ProximasEntregas_ComecamPelasAtrasadas_ComOQueFalta()
    {
        await EstoqueAsync(_meio, 100);
        for (var i = 0; i < 5; i++)
            await PedidoAsync(Dia30, 1);
        var parcial = await PedidoAsync(Dia28, 20, 10);
        await EntregarAsync(parcial, 20);
        var atrasado = await PedidoAsync(Hoje.AddDays(-1), 3);
        await PedidoAsync(Hoje, 4);

        var entregas = (await ObterAsync()).ProximasEntregas;

        Assert.Equal(5, entregas.Count);
        Assert.Equal((atrasado.Id, true, "Padaria"),
            (entregas[0].PedidoId, entregas[0].Atrasada, entregas[0].ClienteNome));
        Assert.False(entregas[1].Atrasada);
        Assert.Equal((parcial.Id, StatusPedido.Confirmado), (entregas[2].PedidoId, entregas[2].Status));
        Assert.Equal((_quilo.Id, 10), entregas[2].Itens.Select(x => (x.ProdutoId, x.Quantidade)).Single());
    }

    [Fact]
    public async Task EstoqueEProducoes_IgnoramAsEstornadas()
    {
        await SegurancaAsync(40, 50);
        await LerAsync<ProducaoResponse>(await ProduzirAsync(Hoje.AddDays(-2), 50, 39));
        var errada = await LerAsync<ProducaoResponse>(await ProduzirAsync(Hoje.AddDays(-1), 128, 0));
        await LerAsync<ProducaoResponse>(await _http.PostAsJsonAsync(
            $"/api/producoes/{errada.Id}/estornar", new EstornarProducaoRequest { Motivo = "Erro" }));

        var painel = await ObterAsync();

        var producao = Assert.Single(painel.ProducoesRecentes);
        Assert.Equal(Hoje.AddDays(-2), producao.Data);
        Assert.Equal([50, 39], producao.Itens.Select(x => x.Quantidade));
        Assert.Equal([(50, false), (39, true)], painel.Estoque.Select(x => (x.Quantidade, x.AbaixoDaSeguranca)));
    }

    [Fact]
    public async Task ExigeLogin() => Assert.Equal(
        HttpStatusCode.Unauthorized, (await App.CriarCliente().GetAsync("/api/dashboard")).StatusCode);

    private async Task EntregarAsync(PedidoResponse pedido, int meio) =>
        await LerAsync<EntregaResponse>(await _http.PostAsJsonAsync($"/api/pedidos/{pedido.Id}/entregas",
            new RegistrarEntregaRequest
            {
                Chave = Guid.NewGuid(), Versao = pedido.Versao, Data = Hoje,
                Itens = [new() { ProdutoId = _meio.Id, Quantidade = meio }]
            }));
}
