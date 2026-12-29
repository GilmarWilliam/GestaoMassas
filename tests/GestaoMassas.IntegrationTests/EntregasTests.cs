using System.Net;
using System.Net.Http.Json;
using GestaoMassas.Application.Comum;
using GestaoMassas.Application.Entregas;
using GestaoMassas.Application.Estoque;
using GestaoMassas.Application.Pedidos;
using GestaoMassas.Application.Planejamentos;
using GestaoMassas.Domain.Entregas;
using GestaoMassas.Domain.Estoque;
using GestaoMassas.Domain.Pedidos;
using GestaoMassas.IntegrationTests.Infra;

namespace GestaoMassas.IntegrationTests;

[Collection(AplicacaoCollection.Nome)]
public class EntregasTests(AplicacaoFixture app) : TesteDePlanejamento(app)
{
    private List<QuantidadeRequest> Itens(int meio, int quilo) =>
        Dia(Hoje, meio, quilo).Itens.FindAll(x => x.Quantidade != 0);

    private RegistrarEntregaRequest Entrega(PedidoResponse pedido, int meio, int quilo = 0) => new()
    {
        Chave = Guid.NewGuid(), Versao = pedido.Versao, Data = Hoje, Itens = Itens(meio, quilo)
    };

    private VenderNoBalcaoRequest Venda(int meio, int quilo = 0, string? comprador = null) => new()
    {
        Chave = Guid.NewGuid(), Comprador = comprador,
        Itens = Itens(meio, quilo).ConvertAll(x => new ItemPedidoRequest
        {
            ProdutoId = x.ProdutoId, Quantidade = x.Quantidade, PrecoUnitario = 9m
        })
    };

    private Task<HttpResponseMessage> EnviarAsync(PedidoResponse pedido, RegistrarEntregaRequest dados) =>
        _http.PostAsJsonAsync($"/api/pedidos/{pedido.Id}/entregas", dados, Json);

    private Task<HttpResponseMessage> EnviarAsync(VenderNoBalcaoRequest dados) =>
        _http.PostAsJsonAsync("/api/entregas/balcao", dados, Json);

    /// <summary>Entrega e devolve o pedido atualizado.</summary>
    private async Task<(EntregaResponse Entrega, PedidoResponse Pedido)> EntregarAsync(
        PedidoResponse pedido, int meio, int quilo = 0)
    {
        var entrega = await LerAsync<EntregaResponse>(await EnviarAsync(pedido, Entrega(pedido, meio, quilo)));
        return (entrega, await ObterPedidoAsync(pedido.Id));
    }

    private Task<HttpResponseMessage> EstornarAsync(int id) =>
        _http.PostAsJsonAsync($"/api/entregas/{id}/estornar", new EstornarEntregaRequest { Motivo = "Digitei errado" });

    private async Task<List<PedidoAfetadoResponse>> AvaliarAsync(int? pedido, int meio, int quilo = 0) =>
        await LerAsync<List<PedidoAfetadoResponse>>(await _http.PostAsJsonAsync("/api/entregas/avaliacao",
            new AvaliarSaidaRequest { PedidoId = pedido, Itens = Itens(meio, quilo) }));

    /// <summary>Confere também que o entregue é a soma das entregas não estornadas.</summary>
    private async Task<(int Entregue, int Cancelada, int Saldo)[]> ItensAsync(int id)
    {
        var pedido = await ObterPedidoAsync(id);
        var entregas = (await _http.GetFromJsonAsync<List<EntregaResponse>>($"/api/pedidos/{id}/entregas", Json))!;

        Assert.All(pedido.Itens, item => Assert.Equal(item.QuantidadeEntregue, entregas
            .Where(x => x.Status == StatusEntrega.Confirmada).SelectMany(x => x.Itens)
            .Where(x => x.ProdutoId == item.ProdutoId).Sum(x => x.Quantidade)));

        return pedido.Itens.Select(x => (x.QuantidadeEntregue, x.QuantidadeCancelada, x.Saldo)).ToArray();
    }

    private Task<HttpResponseMessage> EnviarAcaoAsync(PedidoResponse pedido, string acao) =>
        _http.PostAsJsonAsync($"/api/pedidos/{pedido.Id}/{acao}", new VersaoRequest { Versao = pedido.Versao });

    [Fact]
    public async Task ExemploDaModelagem_EntregaParcial_EEncerramento()
    {
        await EstoqueAsync(_meio, 30);
        await EstoqueAsync(_quilo, 30);
        var (entrega, pedido) = await EntregarAsync(await PedidoAsync(Dia28, 20, 10), 10, 5);

        Assert.Equal((20, 25), await SaldosAsync());
        Assert.Equal([(10, 0, 10), (5, 0, 5)], await ItensAsync(pedido.Id));
        Assert.Equal((StatusPedido.Confirmado, 300m), (pedido.Status, pedido.ValorEfetivo));
        Assert.Equal((pedido.Id, "Padaria", Hoje), (entrega.PedidoId, entrega.ClienteNome, entrega.Data));

        var movimento = (await _http.GetFromJsonAsync<ResultadoPaginado<MovimentacaoResponse>>(
            $"/api/estoque/movimentacoes?produtoId={_meio.Id}", Json))!.Itens[0];
        Assert.Equal((OrigemMovimentacao.Entrega, $"Entrega do pedido nº {pedido.Id}"),
            (movimento.Origem, movimento.Motivo));

        await RecusadoAsync(await EnviarAcaoAsync(pedido, "cancelar"), "já teve entrega");
        pedido = await AcaoAsync(pedido, "encerrar");
        Assert.Equal((StatusPedido.Encerrado, 300m, 150m), (pedido.Status, pedido.ValorTotal, pedido.ValorEfetivo));
        Assert.Equal([(10, 10, 0), (5, 5, 0)], await ItensAsync(pedido.Id));
        Assert.Equal((20, 25), await SaldosAsync());
        await RecusadoAsync(await EnviarAsync(pedido, Entrega(pedido, 1)), "já foi concluído");
    }

    [Fact]
    public async Task Entregar_ReduzANecessidade_SoDoQueFalta()
    {
        await EstoqueAsync(_meio, 30);
        var pedido = await PedidoAsync(Dia28, 100);
        Assert.Equal(70, Obrigatoria(await SimularAsync(Dia28), _meio));

        // Saíram 30 do estoque e 30 da demanda: continuam faltando 70.
        (_, pedido) = await EntregarAsync(pedido, 30);
        Assert.Equal(70, Obrigatoria(await SimularAsync(Dia28), _meio));

        await AcaoAsync(pedido, "encerrar");
        await PedidoAsync(Dia28, 1);
        Assert.Equal(1, Obrigatoria(await SimularAsync(Dia28), _meio));
    }

    [Fact]
    public async Task Recusa_SemNadaGravar()
    {
        await EstoqueAsync(_meio, 15);
        var pedido = await PedidoAsync(Dia28, 20, 10);

        await RecusadoAsync(await EnviarAsync(pedido, Entrega(pedido, 21)), "faltam 20");
        await RecusadoAsync(await EnviarAsync(pedido, Entrega(pedido, 16)),
            "Não há estoque suficiente de Rolo 500 g: você informou 16 e há 15.");
        await RecusadoAsync(await EnviarAsync(pedido, Entrega(pedido, 10, 1)), "Rolo 1 kg");
        await RecusadoAsync(await EnviarAsync(pedido, Entrega(pedido, 0)), "ao menos um produto");
        await RecusadoAsync(
            await EnviarAsync(pedido, Entrega(pedido, 1) with { Data = Hoje.AddDays(1) }), "no dia em que foi feita");
        await RecusadoAsync(
            await EnviarAsync(pedido, Entrega(pedido, 1) with { Versao = pedido.Versao - 1 }), "");
        await RecusadoAsync(await EnviarAsync(Venda(16)), "Não há estoque suficiente");

        Assert.Equal((15, 0), await SaldosAsync());
        Assert.Equal([(0, 0, 20), (0, 0, 10)], await ItensAsync(pedido.Id));
        Assert.Equal(1, (await _http.GetFromJsonAsync<ResultadoPaginado<PedidoResponse>>("/api/pedidos", Json))!.Total);
    }

    [Fact]
    public async Task PedidoPendente_NaoRecebeEntrega()
    {
        await EstoqueAsync(_meio, 15);
        var pedido = await LerAsync<PedidoResponse>(await _http.PostAsJsonAsync("/api/pedidos", new CriarPedidoRequest
        {
            Chave = Guid.NewGuid(), ClienteId = _cliente, DataPedido = Hoje, DataEntregaPrevista = Hoje,
            Itens = [new() { ProdutoId = _meio.Id, Quantidade = 5, PrecoUnitario = 10m }]
        }));

        await RecusadoAsync(await EnviarAsync(pedido, Entrega(pedido, 5)), "Somente pedidos confirmados");
    }

    [Fact]
    public async Task EnviosParalelos_NaoDuplicam()
    {
        await EstoqueAsync(_meio, 100);
        var pedido = await PedidoAsync(Dia28, 50);

        var mesma = Entrega(pedido, 10);
        var entregas = new HashSet<int>();
        foreach (var resposta in await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => EnviarAsync(pedido, mesma))))
            entregas.Add((await LerAsync<EntregaResponse>(resposta)).Id);
        var venda = Venda(7);
        var vendas = new HashSet<int>();
        foreach (var resposta in await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => EnviarAsync(venda))))
            vendas.Add((await LerAsync<EntregaResponse>(resposta)).PedidoId);

        Assert.Single(vendas);
        Assert.Equal((83, 0), await SaldosAsync());

        var estornos = await Task.WhenAll(
            Enumerable.Range(0, 5).Select(_ => EstornarAsync(Assert.Single(entregas))));
        Assert.Single(estornos, x => x.IsSuccessStatusCode);
        Assert.Equal((93, 0), await SaldosAsync());
        Assert.Equal([(0, 0, 50)], await ItensAsync(pedido.Id));
    }

    [Fact]
    public async Task DisputaPeloUltimoRolo_SoUmaSaidaVale()
    {
        await EstoqueAsync(_meio, 1);
        var (a, b) = (await PedidoAsync(Dia28, 1), await PedidoAsync(Dia28, 1));

        var saidas = await Task.WhenAll(
            EnviarAsync(a, Entrega(a, 1)), EnviarAsync(b, Entrega(b, 1)), EnviarAsync(Venda(1)));

        Assert.Single(saidas, x => x.IsSuccessStatusCode);
        Assert.Equal(2, saidas.Count(x => x.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal((0, 0), await SaldosAsync());
        await ItensAsync(a.Id);
        await ItensAsync(b.Id);
    }

    [Fact]
    public async Task Estornar_DevolveAoEstoque_EReabreOPedido()
    {
        await EstoqueAsync(_meio, 20);
        var (entrega, pedido) = await EntregarAsync(await PedidoAsync(Dia28, 20), 20);
        Assert.Equal(StatusPedido.Entregue, pedido.Status);

        var estornada = await LerAsync<EntregaResponse>(await EstornarAsync(entrega.Id));
        Assert.Equal((StatusEntrega.Estornada, "Digitei errado"), (estornada.Status, estornada.MotivoEstorno));
        Assert.Equal((20, 0), await SaldosAsync());
        Assert.Equal([(0, 0, 20)], await ItensAsync(pedido.Id));
        pedido = await ObterPedidoAsync(pedido.Id);
        Assert.Equal(StatusPedido.Confirmado, pedido.Status);
        await RecusadoAsync(await EstornarAsync(entrega.Id), "já foi estornada");

        // Sem entrega ativa, pode ser cancelado.
        Assert.Equal(StatusPedido.Cancelado, (await AcaoAsync(pedido, "cancelar")).Status);
    }

    [Fact]
    public async Task Estornar_ComPlanoAberto_VoltaParaEmProducao()
    {
        await EstoqueAsync(_meio, 10);
        var pedido = await PedidoAsync(Dia28, 138);
        await PlanejarAsync(Dia28, Dia(Dia28, 128, 0));
        var (entrega, _) = await EntregarAsync(await ObterPedidoAsync(pedido.Id), 10);
        await LerAsync<EntregaResponse>(await EstornarAsync(entrega.Id));

        Assert.Equal(StatusPedido.EmProducao, (await ObterPedidoAsync(pedido.Id)).Status);
        Assert.Equal(0, Obrigatoria(await SimularAsync(Dia28), _meio));
    }

    [Fact]
    public async Task Balcao_SemCliente_NasceEntregue_EOEstornoNaoGeraDemanda()
    {
        await EstoqueAsync(_meio, 10);
        var venda = await LerAsync<EntregaResponse>(await EnviarAsync(Venda(3)));
        var comNome = await LerAsync<EntregaResponse>(await EnviarAsync(Venda(2, comprador: " João da Feira ")));

        Assert.Equal((5, 0), await SaldosAsync());
        Assert.Equal((TipoPedido.Balcao, "Venda de balcão", "João da Feira"),
            (venda.Tipo, venda.ClienteNome, comNome.ClienteNome));
        var pedido = await ObterPedidoAsync(venda.PedidoId);
        Assert.Equal((StatusPedido.Entregue, null, 27m), (pedido.Status, pedido.ClienteId, pedido.ValorTotal));

        // A busca por nome também encontra quem comprou no balcão.
        var busca = (await _http.GetFromJsonAsync<ResultadoPaginado<PedidoResponse>>(
            "/api/pedidos?cliente=joão da", Json))!;
        Assert.Equal(comNome.PedidoId, Assert.Single(busca.Itens).Id);

        await LerAsync<EntregaResponse>(await EstornarAsync(venda.Id));
        Assert.Equal((8, 0), await SaldosAsync());
        Assert.Equal(StatusPedido.Cancelado, (await ObterPedidoAsync(venda.PedidoId)).Status);
        Assert.Equal([(0, 3, 0)], await ItensAsync(venda.PedidoId));

        var origens = (await _http.GetFromJsonAsync<ResultadoPaginado<MovimentacaoResponse>>(
            "/api/estoque/movimentacoes", Json))!.Itens.Select(x => x.Origem);
        Assert.Equal([OrigemMovimentacao.EstornoVendaBalcao, OrigemMovimentacao.VendaBalcao], origens.Take(2));
    }

    [Fact]
    public async Task Avaliar_AvisaQuemFicaSemRolos_SemGravar()
    {
        await EstoqueAsync(_meio, 20);
        var proximo = await PedidoAsync(Dia28, 20);
        var distante = await PedidoAsync(Dia30, 20);

        Assert.Equal(proximo.Id, Assert.Single(await AvaliarAsync(distante.Id, 5)).PedidoId);
        Assert.Equal(proximo.Id, Assert.Single(await AvaliarAsync(null, 5)).PedidoId);
        Assert.Empty(await AvaliarAsync(proximo.Id, 20));
        Assert.Equal((20, 0), await SaldosAsync());

        // Só avisa: a entrega fora de ordem é aceita.
        await EntregarAsync(distante, 20);
    }

    [Fact]
    public async Task Editar_DepoisDaEntrega_RespeitaOHistorico()
    {
        await EstoqueAsync(_meio, 20);
        var (entrega, pedido) = await EntregarAsync(await PedidoAsync(Dia28, 20, 10), 10);

        Task<HttpResponseMessage> Editar(int meio, decimal preco, bool soQuilo = false) =>
            _http.PutAsJsonAsync($"/api/pedidos/{pedido.Id}", new AtualizarPedidoRequest
            {
                Versao = pedido.Versao, ClienteId = _cliente, DataPedido = pedido.DataPedido,
                DataEntregaPrevista = pedido.DataEntregaPrevista,
                Itens = new List<ItemPedidoRequest>
                {
                    new() { ProdutoId = _meio.Id, Quantidade = meio, PrecoUnitario = preco },
                    new() { ProdutoId = _quilo.Id, Quantidade = 10, PrecoUnitario = 10m }
                }.Skip(soQuilo ? 1 : 0).ToList()
            });

        await RecusadoAsync(await Editar(9, 10m), "menor que 10");
        await RecusadoAsync(await Editar(20, 11m), "O preço não pode mudar");
        await RecusadoAsync(await Editar(0, 0, soQuilo: true), "não pode sair do pedido");
        pedido = await LerAsync<PedidoResponse>(await Editar(12, 10m));
        Assert.Equal([(10, 0, 2), (0, 0, 10)], await ItensAsync(pedido.Id));

        // Mesmo estornada, a entrega precisa do item no histórico.
        await LerAsync<EntregaResponse>(await EstornarAsync(entrega.Id));
        pedido = await ObterPedidoAsync(pedido.Id);
        await RecusadoAsync(await Editar(0, 0, soQuilo: true), "não pode sair do pedido");
    }

    [Fact]
    public async Task ListaDeConcluidos_ComecaPelosMaisRecentes()
    {
        await EstoqueAsync(_meio, 20);
        var (_, antigo) = await EntregarAsync(await PedidoAsync(Dia28, 5), 5);
        var (_, recente) = await EntregarAsync(await PedidoAsync(Dia30, 5), 5);

        Assert.Equal([recente.Id, antigo.Id], await ListarAsync("status=Entregue&status=Encerrado"));
        Assert.Equal([antigo.Id, recente.Id], await ListarAsync("status=Entregue&status=Pronto"));

        async Task<IEnumerable<int>> ListarAsync(string filtro) =>
            (await _http.GetFromJsonAsync<ResultadoPaginado<PedidoResponse>>($"/api/pedidos?{filtro}", Json))!
                .Itens.Select(x => x.Id);
    }

    [Fact]
    public async Task DadosIncompletosEInexistentes()
    {
        foreach (var rota in new[] { "/api/entregas/balcao", "/api/pedidos/1/entregas", "/api/entregas/1/estornar" })
            Assert.Equal(HttpStatusCode.BadRequest, (await _http.PostAsJsonAsync(rota, new { })).StatusCode);

        await EstoqueAsync(_meio, 5);
        var pedido = await PedidoAsync(Dia28, 5);
        Assert.Equal(HttpStatusCode.NotFound,
            (await EnviarAsync(pedido with { Id = 999999 }, Entrega(pedido, 1))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await EstornarAsync(999999)).StatusCode);
        Assert.False((await EnviarAsync(Venda(0))).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await App.CriarCliente().GetAsync("/api/pedidos/1/entregas")).StatusCode);
    }
}
