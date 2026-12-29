using System.Net;
using System.Net.Http.Json;
using GestaoMassas.Application.Comum;
using GestaoMassas.Application.Estoque;
using GestaoMassas.Application.Pedidos;
using GestaoMassas.Application.Planejamentos;
using GestaoMassas.Application.Producoes;
using GestaoMassas.Application.Produtos;
using GestaoMassas.Domain.Estoque;
using GestaoMassas.Domain.Pedidos;
using GestaoMassas.Domain.Planejamentos;
using GestaoMassas.Domain.Producoes;
using GestaoMassas.IntegrationTests.Infra;

namespace GestaoMassas.IntegrationTests;

[Collection(AplicacaoCollection.Nome)]
public class ProducoesTests(AplicacaoFixture app) : TesteDePlanejamento(app)
{
    private List<QuantidadeRequest> Itens(int meio, int quilo) => Dia(Hoje, meio, quilo).Itens;

    private RegistrarProducaoRequest Producao(DateOnly data, int meio, int quilo, int? dia = null) => new()
    {
        Chave = Guid.NewGuid(), Data = data, DiaId = dia, Itens = Itens(meio, quilo)
    };

    private Task<HttpResponseMessage> EnviarAsync(RegistrarProducaoRequest dados) =>
        _http.PostAsJsonAsync("/api/producoes", dados, Json);

    private async Task<ProducaoResponse> RegistrarAsync(RegistrarProducaoRequest dados) =>
        await LerAsync<ProducaoResponse>(await EnviarAsync(dados));

    private Task<HttpResponseMessage> EstornarAsync(int id, DateOnly? novaData = null) =>
        _http.PostAsJsonAsync($"/api/producoes/{id}/estornar",
            new EstornarProducaoRequest { Motivo = "Digitei errado", NovaData = novaData });

    private async Task<AvaliacaoDaProducaoResponse> AvaliarAsync(AvaliarProducaoRequest dados) =>
        await LerAsync<AvaliacaoDaProducaoResponse>(
            await _http.PostAsJsonAsync("/api/producoes/avaliacao", dados, Json));

    private async Task<List<PedidoCobertoResponse>> CobertosAsync() =>
        (await _http.GetFromJsonAsync<List<PedidoCobertoResponse>>("/api/producoes/pedidos-cobertos", Json))!;

    [Fact]
    public async Task ProducaoAvulsa_EntraNoEstoque_ComHistorico()
    {
        await EstoqueAsync(_meio, 5);
        var producao = await RegistrarAsync(Producao(Hoje, 50, 39));

        Assert.Equal((55, 39), await SaldosAsync());
        Assert.Equal((StatusProducao.Confirmada, 64_000, null, false),
            (producao.Status, producao.PesoTotalGramas, producao.PlanejamentoId, producao.VoltaAoPlano));

        var movimento = (await _http.GetFromJsonAsync<ResultadoPaginado<MovimentacaoResponse>>(
            $"/api/estoque/movimentacoes?produtoId={_quilo.Id}", Json))!.Itens.Single();
        Assert.Equal((OrigemMovimentacao.Producao, "Produção de 24/12/2026"), (movimento.Origem, movimento.Motivo));

        var lista = (await _http.GetFromJsonAsync<ResultadoPaginado<ProducaoResumoResponse>>("/api/producoes", Json))!;
        Assert.Equal(producao.Id, Assert.Single(lista.Itens).Id);
    }

    [Fact]
    public async Task Recusa_PesoErrado_DataFutura_ESegundaNaMesmaData()
    {
        await RecusadoAsync(await EnviarAsync(Producao(Hoje, 50, 38)), "exatamente 64 kg");
        await RecusadoAsync(await EnviarAsync(Producao(Hoje, 50, 40)), "exatamente 64 kg");
        await RecusadoAsync(await EnviarAsync(Producao(Hoje.AddDays(1), 50, 39)), "no dia em que foi feita");
        await LerAsync<ProdutoResponse>(await _http.PutAsJsonAsync(
            $"/api/produtos/{_quilo.Id}", _quilo with { Ativo = false }));
        await RecusadoAsync(await EnviarAsync(Producao(Hoje, 50, 39)), "Confira os produtos");
        Assert.All((await _http.GetFromJsonAsync<List<SaldoResponse>>("/api/estoque", Json))!,
            x => Assert.Equal(0, x.Quantidade));

        await RegistrarAsync(Producao(Hoje, 128, 0));
        await RecusadoAsync(await EnviarAsync(Producao(Hoje, 128, 0)), "Já existe produção registrada");
        await RegistrarAsync(Producao(Hoje.AddDays(-1), 128, 0));
    }

    [Fact]
    public async Task EnviosParalelos_NaoDuplicam()
    {
        var mesma = Producao(Hoje, 50, 39);
        var ids = new List<int>();
        foreach (var resposta in await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => EnviarAsync(mesma))))
            ids.Add((await LerAsync<ProducaoResponse>(resposta)).Id);
        Assert.Single(ids.Distinct());
        Assert.Equal((50, 39), await SaldosAsync());

        // Chaves diferentes para a mesma data: só uma vale.
        var outras = await Task.WhenAll(
            Enumerable.Range(0, 5).Select(_ => EnviarAsync(Producao(Hoje.AddDays(-1), 128, 0))));
        Assert.Single(outras, x => x.StatusCode == HttpStatusCode.Created);
        Assert.Equal((178, 39), await SaldosAsync());

        var estornos = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => EstornarAsync(ids[0])));
        Assert.Single(estornos, x => x.IsSuccessStatusCode);
        Assert.Equal((128, 0), await SaldosAsync());
    }

    [Fact]
    public async Task PlanoDeTresDias_RealizadoEmTresRegistros()
    {
        var pedido = await PedidoAsync(Dia30, 200, 80);
        var plano = await PlanejarAsync(Dia30,
            Dia(Hoje, 100, 14), Dia(Hoje.AddDays(1), 60, 34), Dia(Hoje.AddDays(2), 48, 40));

        // A data já planejada só aceita o registro ligado ao plano.
        await RecusadoAsync(await EnviarAsync(Producao(Hoje, 100, 14)), $"plano nº {plano.Id}");

        for (var i = 0; i < 3; i++)
        {
            App.Calendario.Data = Hoje.AddDays(i);
            var itens = plano.Dias[i].Itens.ToDictionary(x => x.ProdutoId, x => x.Quantidade);
            await RegistrarAsync(Producao(Hoje.AddDays(i), itens[_meio.Id], itens[_quilo.Id], plano.Dias[i].Id));

            var atual = await ObterAsync(plano.Id);
            Assert.Equal(i + 1, atual.Dias.Count(x => x.Status == StatusPlanejamentoDia.Realizado));
            Assert.False(atual.PrecisaRedistribuir);
            Assert.Equal(i == 2 ? StatusPlanejamento.Realizado : StatusPlanejamento.Confirmado, atual.Status);
            Assert.All(atual.Produtos, x => Assert.Equal(x.Meta, x.Produzido + x.Restante));
            Assert.Equal(0, Obrigatoria(await SimularAsync(Dia30), _meio));
        }

        Assert.Equal((208, 88), await SaldosAsync());
        Assert.Equal(StatusPedido.EmProducao, (await ObterPedidoAsync(pedido.Id)).Status);

        // Hoje já tem produção: não pode ser usado em outro plano.
        Assert.Contains(Hoje.AddDays(2), (await SimularAsync(Dia30)).DatasOcupadas);
        await PedidoAsync(Dia30, 50);
        var s = await SimularAsync(Dia30);
        Assert.DoesNotContain(Hoje.AddDays(2), s.Dias.Select(x => x.Data));
        await RecusadoAsync(await base.EnviarAsync(Plano(s, Dia(Hoje.AddDays(2), 128, 0))), "Já existe produção registrada");
    }

    [Fact]
    public async Task PainelDaModelagem_ProduzirDiferente_ERedistribuir()
    {
        await SegurancaAsync(30, 20);
        await EstoqueAsync(_meio, 20);
        await EstoqueAsync(_quilo, 10);
        await PedidoAsync(Dia28, 100, 40);
        var plano = await PlanejarAsync(Dia30, Dia(Hoje, 66, 31), Dia(Hoje.AddDays(1), 64, 32));
        var registro = Producao(Hoje, 50, 39, plano.Dias[0].Id);

        var avaliacao = await AvaliarAsync(registro);
        Assert.True(avaliacao.PrecisaRedistribuir);
        Assert.Equal((plano.Dias[1].Id, "80,24"),
            avaliacao.Proposta.Select(x => (x.Id, string.Join(",", x.Itens.Select(i => i.Quantidade)))).Single());
        Assert.False((await AvaliarAsync(Producao(Hoje, 66, 31, plano.Dias[0].Id))).PrecisaRedistribuir);

        await RegistrarAsync(registro);
        plano = await ObterAsync(plano.Id);
        Assert.True(plano.PrecisaRedistribuir);
        Assert.Equal([(130, 50, 80, 64), (63, 39, 24, 32)],
            plano.Produtos.Select(x => (x.Meta, x.Produzido, x.Restante, x.Planejado)));
        Assert.Equal([50, 39], plano.Dias[0].Itens.Select(x => x.Quantidade));
        Assert.Equal(Hoje, plano.Dias[0].ProduzidoEm);
    }

    [Fact]
    public async Task Redistribuicao_EhGravadaJunto_EValidada()
    {
        await PedidoAsync(Dia30, 130, 63);
        var plano = await PlanejarAsync(Dia30, Dia(Hoje, 66, 31), Dia(Hoje.AddDays(1), 64, 32));

        RegistrarProducaoRequest Com(int meio, int quilo) => Producao(Hoje, 50, 39, plano.Dias[0].Id) with
        {
            Redistribuicao = [new() { DiaId = plano.Dias[1].Id, Itens = Itens(meio, quilo) }]
        };

        await RecusadoAsync(await EnviarAsync(Com(80, 23)), "exatamente 64 kg");
        await RecusadoAsync(await EnviarAsync(Com(80, 24) with { Redistribuicao = [] }), "dias restantes");
        Assert.Equal((0, 0), await SaldosAsync());

        // Mantendo a divisão antiga, faltariam 16 rolos de 500 g.
        Assert.Equal((_meio.Nome, 16), (await AvaliarAsync(Producao(Hoje, 50, 39, plano.Dias[0].Id)))
            .Pedidos.Select(x => (x.ProdutoNome, x.Falta)).Single());
        Assert.Empty((await AvaliarAsync(Com(80, 24))).Pedidos);

        await RegistrarAsync(Com(80, 24));
        plano = await ObterAsync(plano.Id);
        Assert.False(plano.PrecisaRedistribuir);
        Assert.Equal([80, 24], plano.Dias[1].Itens.Select(x => x.Quantidade));
        Assert.Equal(0, Obrigatoria(await SimularAsync(Dia30), _meio));
    }

    [Fact]
    public async Task FormatoAcimaDaMeta_PropoeEAtualizaAMeta()
    {
        await PedidoAsync(Dia30, 40, 80);
        var plano = await PlanejarAsync(Dia30, Dia(Hoje, 40, 44), Dia(Hoje.AddDays(1), 0, 64));
        var registro = Producao(Hoje, 128, 0, plano.Dias[0].Id);

        var avaliacao = await AvaliarAsync(registro);
        Assert.Equal([64], avaliacao.Proposta.Single().Itens.Select(x => x.Quantidade));

        await RegistrarAsync(registro with
        {
            Redistribuicao = [new() { DiaId = plano.Dias[1].Id, Itens = Itens(0, 64) }]
        });
        plano = await ObterAsync(plano.Id);
        Assert.Equal([128, 64], plano.Produtos.Select(x => x.Meta));
        Assert.False(plano.PrecisaRedistribuir);

        // 80 pedidos e 64 previstos: o que não coube volta para a necessidade.
        Assert.Equal(16, Obrigatoria(await SimularAsync(Dia30), _quilo));
    }

    [Fact]
    public async Task UltimoDiaDiferente_TerminaOPlano_EDevolveANecessidade()
    {
        var pedido = await PedidoAsync(Dia30, 100);
        var plano = await PlanejarAsync(Dia30, Dia(Hoje, 100, 14));
        var registro = Producao(Hoje, 60, 34, plano.Dias[0].Id);

        var avaliacao = await AvaliarAsync(registro);
        Assert.False(avaliacao.PrecisaRedistribuir);
        Assert.Equal((pedido.Id, 40), avaliacao.Pedidos.Select(x => (x.PedidoId, x.Falta)).Single());

        await RegistrarAsync(registro);
        Assert.Equal(StatusPlanejamento.Realizado, (await ObterAsync(plano.Id)).Status);
        Assert.Equal(StatusPedido.Confirmado, (await ObterPedidoAsync(pedido.Id)).Status);
        Assert.Equal(40, Obrigatoria(await SimularAsync(Dia30), _meio));
    }

    [Fact]
    public async Task ProduzirEmOutraData_ReagendaODiaQueAOcupava()
    {
        await PedidoAsync(Dia30, 200);
        var plano = await PlanejarAsync(Dia30, Dia(Hoje, 128, 0), Dia(Dia28, 72, 28));
        var registro = Producao(Hoje, 72, 28, plano.Dias[1].Id);

        await RecusadoAsync(await EnviarAsync(registro), "Informe a nova data");
        await RecusadoAsync(await EnviarAsync(registro with { NovaDataDoOutroDia = Hoje }), "Já existe produção registrada");
        await RecusadoAsync(
            await EnviarAsync(registro with { NovaDataDoOutroDia = Hoje.AddDays(-1) }), "já passou");
        Assert.Equal((0, 0), await SaldosAsync());

        // A data do dia que foi adiantado fica livre, inclusive para o outro.
        await RegistrarAsync(registro with { NovaDataDoOutroDia = Dia28 });
        plano = await ObterAsync(plano.Id);
        Assert.Equal([(Dia28, 128, (DateOnly?)null), (Dia28, 72, Hoje)],
            plano.Dias.OrderBy(x => x.Status).Select(x => (x.Data, x.Itens[0].Quantidade, x.ProduzidoEm)));
    }

    [Fact]
    public async Task DiaAtrasado_PodeSerRegistradoComADataReal()
    {
        await PedidoAsync(Dia30, 90);
        var plano = await PlanejarAsync(Dia30, Dia(Hoje, 100, 14));
        App.Calendario.Data = Dia28;

        var formulario = (await _http.GetFromJsonAsync<FormularioDaProducaoResponse>(
            $"/api/producoes/formulario?data={Hoje:yyyy-MM-dd}", Json))!;
        Assert.True(Assert.Single(formulario.Dias).Atrasado);
        Assert.Null(formulario.ProducaoNaData);

        var producao = await RegistrarAsync(Producao(Hoje, 100, 14, plano.Dias[0].Id));
        Assert.Equal(StatusPlanejamento.Realizado, (await ObterAsync(plano.Id)).Status);
        Assert.Equal(0, Obrigatoria(await SimularAsync(Dia30), _meio));
        Assert.Equal(producao.Id, (await _http.GetFromJsonAsync<FormularioDaProducaoResponse>(
            $"/api/producoes/formulario?data={Hoje:yyyy-MM-dd}", Json))!.ProducaoNaData);
    }

    [Fact]
    public async Task CancelarOResto_EncerraOPlano_EMantemOProduzido()
    {
        var pedido = await PedidoAsync(Dia30, 200);
        var plano = await PlanejarAsync(Dia30, Dia(Hoje, 128, 0), Dia(Dia28, 72, 28));
        var producao = await RegistrarAsync(Producao(Hoje, 128, 0, plano.Dias[0].Id));

        plano = await LerAsync<PlanejamentoResponse>(await AcaoAsync(await ObterAsync(plano.Id), "cancelar"));

        Assert.Equal(StatusPlanejamento.Encerrado, plano.Status);
        Assert.Equal((128, 0), await SaldosAsync());
        Assert.Equal(72, Obrigatoria(await SimularAsync(Dia30), _meio));
        Assert.Equal(StatusPedido.Confirmado, (await ObterPedidoAsync(pedido.Id)).Status);

        // O plano encerrado não reabre: o estorno só devolve o estoque.
        producao = (await _http.GetFromJsonAsync<ProducaoResponse>($"/api/producoes/{producao.Id}", Json))!;
        Assert.False(producao.VoltaAoPlano);
        producao = await LerAsync<ProducaoResponse>(await EstornarAsync(producao.Id));
        Assert.Equal((StatusProducao.Estornada, "Digitei errado"), (producao.Status, producao.MotivoEstorno));
        Assert.Equal(StatusPlanejamento.Encerrado, (await ObterAsync(plano.Id)).Status);
        Assert.Equal(200, Obrigatoria(await SimularAsync(Dia30), _meio));
    }

    [Fact]
    public async Task Estornar_ReabreOPlano_LiberaAData_EPermiteCorrigir()
    {
        var pedido = await PedidoAsync(Dia30, 100);
        var plano = await PlanejarAsync(Dia30, Dia(Hoje, 100, 14));
        var producao = await RegistrarAsync(Producao(Hoje, 60, 34, plano.Dias[0].Id));
        Assert.Equal((true, false), (producao.VoltaAoPlano, producao.PrecisaDeNovaData));

        await LerAsync<ProducaoResponse>(await EstornarAsync(producao.Id));

        plano = await ObterAsync(plano.Id);
        Assert.Equal((StatusPlanejamento.Confirmado, StatusPlanejamentoDia.Previsto),
            (plano.Status, plano.Dias[0].Status));
        Assert.Equal(StatusPedido.EmProducao, (await ObterPedidoAsync(pedido.Id)).Status);
        Assert.Equal((0, 0), await SaldosAsync());

        await RegistrarAsync(Producao(Hoje, 100, 14, plano.Dias[0].Id));
        Assert.Equal((100, 14), await SaldosAsync());
    }

    [Fact]
    public async Task Estornar_DeOutroDia_ExigeNovaData_EDepoisOPlanoPodeSerAjustado()
    {
        await PedidoAsync(Dia30, 100);
        var plano = await PlanejarAsync(Dia30, Dia(Hoje, 100, 14));
        var producao = await RegistrarAsync(Producao(Hoje, 100, 14, plano.Dias[0].Id));
        App.Calendario.Data = Dia28;

        producao = (await _http.GetFromJsonAsync<ProducaoResponse>($"/api/producoes/{producao.Id}", Json))!;
        Assert.True(producao.PrecisaDeNovaData);
        await RecusadoAsync(await EstornarAsync(producao.Id), "Informe a nova data");
        await RecusadoAsync(await EstornarAsync(producao.Id, Hoje), "já passou");
        Assert.Equal((100, 14), await SaldosAsync());
        await LerAsync<ProducaoResponse>(await EstornarAsync(producao.Id, Dia30));

        // O ajuste substitui o dia; a produção estornada continua no histórico.
        plano = await ObterAsync(plano.Id);
        await LerAsync<PlanejamentoResponse>(await _http.PutAsJsonAsync($"/api/planejamentos/{plano.Id}",
            new AjustarPlanejamentoRequest
            {
                Versao = plano.Versao, NecessidadeConferida = Conferida(await SimularAjusteAsync(plano.Id)),
                Dias = [Dia(Dia28, 128, 0)]
            }, Json));
        producao = (await _http.GetFromJsonAsync<ProducaoResponse>($"/api/producoes/{producao.Id}", Json))!;
        Assert.Equal((StatusProducao.Estornada, null), (producao.Status, producao.PlanejamentoId));
    }

    [Fact]
    public async Task Estornar_ExigeEstoque()
    {
        var producao = await RegistrarAsync(Producao(Hoje, 128, 0));
        await LerAsync<MovimentacaoResponse>(await _http.PostAsJsonAsync("/api/estoque/movimentacoes",
            new LancamentoRequest
            {
                Chave = Guid.NewGuid(), ProdutoId = _meio.Id, Tipo = TipoLancamento.Perda, Quantidade = 1, Motivo = "Rasgou"
            }, Json));

        await RecusadoAsync(await EstornarAsync(producao.Id), "só restam 127");
        Assert.Equal((127, 0), await SaldosAsync());
    }

    [Fact]
    public async Task PlanoComParteProduzida_PodeSerAjustado()
    {
        await PedidoAsync(Dia30, 200);
        var plano = await PlanejarAsync(Dia30, Dia(Hoje, 128, 0), Dia(Dia28, 72, 28));
        await RegistrarAsync(Producao(Hoje, 128, 0, plano.Dias[0].Id));
        plano = await ObterAsync(plano.Id);

        plano = await LerAsync<PlanejamentoResponse>(await _http.PutAsJsonAsync($"/api/planejamentos/{plano.Id}",
            new AjustarPlanejamentoRequest
            {
                Versao = plano.Versao, NecessidadeConferida = Conferida(await SimularAjusteAsync(plano.Id)),
                Dias = [Dia(Dia30, 100, 14)]
            }, Json));

        Assert.Equal([(228, 128), (14, 0)], plano.Produtos.Select(x => (x.Meta, x.Produzido)));
        Assert.Equal([StatusPlanejamentoDia.Realizado, StatusPlanejamentoDia.Previsto], plano.Dias.Select(x => x.Status));
        Assert.False(plano.PrecisaRedistribuir);
    }

    [Fact]
    public async Task PedidosCobertos_SaoMarcadosComoProntos_EContinuamGerandoDemanda()
    {
        await PedidoAsync(Dia5, 100);
        var a = await PedidoAsync(Dia30, 100, 14);
        var plano = await PlanejarAsync(Dia30, Dia(Hoje, 100, 14));
        Assert.Empty(await CobertosAsync());

        await RegistrarAsync(Producao(Hoje, 100, 14, plano.Dias[0].Id));
        var coberto = Assert.Single(await CobertosAsync());
        Assert.Equal((a.Id, 100), (coberto.PedidoId, coberto.Itens[0].Quantidade));

        var pronto = await LerAsync<PedidoResponse>(await _http.PostAsJsonAsync(
            $"/api/pedidos/{a.Id}/pronto", new VersaoRequest { Versao = coberto.Versao }));
        Assert.Equal(StatusPedido.Pronto, pronto.Status);
        Assert.Empty(await CobertosAsync());
        await RecusadoAsync(await _http.PostAsJsonAsync(
            $"/api/pedidos/{a.Id}/pronto", new VersaoRequest { Versao = pronto.Versao }), "Somente pedidos confirmados");

        // Os rolos separados não aparecem como livres para o outro pedido.
        Assert.Equal(100, Obrigatoria(await SimularAsync(Dia5), _meio));
    }

    [Fact]
    public async Task MudarAConfiguracao_NaoAlteraProducoesNemPlanos()
    {
        await PedidoAsync(Dia30, 100);
        var plano = await PlanejarAsync(Dia30, Dia(Hoje, 100, 14));
        var antiga = await RegistrarAsync(Producao(Hoje.AddDays(-1), 128, 0));
        await ConfigurarAsync(80_000, DayOfWeek.Monday);

        await RegistrarAsync(Producao(Hoje, 100, 14, plano.Dias[0].Id));
        await RecusadoAsync(await EnviarAsync(Producao(Hoje.AddDays(-2), 128, 0)), "exatamente 80 kg");
        await RegistrarAsync(Producao(Hoje.AddDays(-2), 160, 0));
        Assert.Equal(64_000, (await _http.GetFromJsonAsync<ProducaoResponse>(
            $"/api/producoes/{antiga.Id}", Json))!.PesoTotalGramas);
    }

    [Fact]
    public async Task DadosIncompletosEInexistentes()
    {
        var vazio = await _http.PostAsJsonAsync("/api/producoes", new { });
        Assert.Equal(HttpStatusCode.BadRequest, vazio.StatusCode);
        Assert.Contains("Informe a data", await vazio.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest,
            (await _http.PostAsJsonAsync("/api/producoes/1/estornar", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync("/api/producoes/999999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await EstornarAsync(999999)).StatusCode);
        await RecusadoAsync(await EnviarAsync(Producao(Hoje, 128, 0, 999999)), "não está mais previsto");
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await App.CriarCliente().GetAsync("/api/producoes")).StatusCode);
    }
}
