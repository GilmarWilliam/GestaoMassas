using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using GestaoMassas.Application.Clientes;
using GestaoMassas.Application.Comum;
using GestaoMassas.Application.Configuracoes;
using GestaoMassas.Application.Estoque;
using GestaoMassas.Application.Pedidos;
using GestaoMassas.Application.Planejamentos;
using GestaoMassas.Application.Produtos;
using GestaoMassas.Domain.Calculos;
using GestaoMassas.Domain.Pedidos;
using GestaoMassas.Domain.Planejamentos;
using GestaoMassas.Infrastructure.Persistencia;
using GestaoMassas.IntegrationTests.Infra;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GestaoMassas.IntegrationTests;

[Collection(AplicacaoCollection.Nome)]
public class PlanejamentosTests(AplicacaoFixture app) : TesteDePlanejamento(app)
{
    [Fact]
    public async Task Simular_ExemploDaModelagem()
    {
        await SegurancaAsync(30, 20);
        await EstoqueAsync(_meio, 20);
        await EstoqueAsync(_quilo, 10);
        await PedidoAsync(Dia28, 100, 40);

        var s = await SimularAsync(Dia30);

        Assert.Equal([(100, 20, 80, 30), (40, 10, 30, 20)],
            s.Produtos.Select(x => (x.Demanda, x.Estoque, x.Obrigatoria, x.Reposicao)));
        Assert.Equal((2, 2, 2), (s.DiasMinimos, s.DiasParaMeta, s.DiasEscolhidos));
        Assert.Equal([Hoje, Hoje.AddDays(1)], s.Dias.Select(x => x.Data));
        Assert.Equal((130, 63), (Total(_meio), Total(_quilo)));
        Assert.All(s.Dias, d => Assert.Equal(64_000,
            d.Itens.Sum(i => i.Quantidade * (i.ProdutoId == _meio.Id ? 500 : 1000))));

        int Total(ProdutoResponse p) => s.Dias.SelectMany(x => x.Itens).Where(x => x.ProdutoId == p.Id).Sum(x => x.Quantidade);
    }

    [Fact]
    public async Task Simular_PreSelecionaOMinimo_ERecomendaAMeta()
    {
        await SegurancaAsync(0, 10);
        Assert.Equal((0, 1, 0), Dias(await SimularAsync(Dia30)));

        await PedidoAsync(Dia28, 0, 60);
        Assert.Equal((1, 2, 1), Dias(await SimularAsync(Dia30)));
        Assert.Equal((1, 2, 2), Dias(await SimularAsync(Dia30, 2)));
        Assert.Equal((1, 2, 1), Dias(await SimularAsync(Dia30, 0)));

        static (int, int, int) Dias(SimulacaoResponse s) => (s.DiasMinimos, s.DiasParaMeta, s.DiasEscolhidos);
    }

    [Fact]
    public async Task PendentesECancelados_NaoGeramNecessidade_EPosterioresAparecemAParte()
    {
        await AcaoAsync(await PedidoAsync(Dia28, 50), "cancelar");
        var depois = await PedidoAsync(Dia5, 10);

        var s = await SimularAsync(Dia30);

        Assert.Equal(0, Obrigatoria(s, _meio));
        Assert.Equal(depois.Id, Assert.Single(s.PedidosDepois).PedidoId);
    }

    [Fact]
    public async Task Confirmar_ZeraANecessidade_MarcaOsPedidos_ENaoMexeNoEstoque()
    {
        await EstoqueAsync(_meio, 5);
        var pedido = await PedidoAsync(Dia28, 80, 30);
        var coberto = await PedidoAsync(Hoje, 5);

        var plano = await PlanejarAsync(Dia30);
        var s = await SimularAsync(Dia30);

        Assert.Equal((0, 0, 0), (Obrigatoria(s, _meio), Obrigatoria(s, _quilo), s.DiasMinimos));
        Assert.Equal(StatusPedido.EmProducao, (await ObterPedidoAsync(pedido.Id)).Status);
        Assert.Equal(StatusPedido.Confirmado, (await ObterPedidoAsync(coberto.Id)).Status);
        Assert.Equal([pedido.Id], plano.Cobertura.Select(x => x.PedidoId).Distinct());
        Assert.All(plano.Cobertura, x => Assert.Equal(SituacaoDaCobertura.CobertoPelaProducao, x.Situacao));
        Assert.Equal(5, (await _http.GetFromJsonAsync<List<SaldoResponse>>("/api/estoque", Json))!
            .Single(x => x.ProdutoId == _meio.Id).Quantidade);
    }

    [Fact]
    public async Task Confirmar_RecusaPlanoInvalido()
    {
        await PedidoAsync(Dia28, 100);
        var s = await SimularAsync(Dia30);

        await RecusadoAsync(await EnviarAsync(Plano(s, Dia(Hoje, 126, 0))), "exatamente 64 kg");
        await RecusadoAsync(await EnviarAsync(Plano(s, Dia(Hoje, 128, 1))), "exatamente 64 kg");
        await RecusadoAsync(await EnviarAsync(Plano(s, Dia(Hoje, 98, 15))), "não cobre");
        await RecusadoAsync(await EnviarAsync(Plano(s, Dia(Hoje.AddDays(-1), 128, 0))), "já passou");
        await RecusadoAsync(await EnviarAsync(Plano(s, Dia(Hoje, 128, 0), Dia(Hoje, 128, 0))), "data diferente");
        await RecusadoAsync(await EnviarAsync(Plano(s) with { Dias = [] }), "ao menos um dia");

        await PedidoAsync(Dia28, 1);
        await RecusadoAsync(await EnviarAsync(Plano(s, Dia(Hoje, 128, 0))), "mudaram");

        // Nenhuma das tentativas pode ter deixado plano ou mudado pedidos.
        Assert.Equal(101, Obrigatoria(await SimularAsync(Dia30), _meio));
    }

    [Fact]
    public async Task MesmoEnvioEmParalelo_CriaUmPlanoSo()
    {
        await PedidoAsync(Dia28, 100);
        var dados = Plano(await SimularAsync(Dia30));

        var respostas = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => EnviarAsync(dados)));

        var ids = new List<int>();
        foreach (var resposta in respostas)
            ids.Add((await LerAsync<PlanejamentoResponse>(resposta)).Id);
        Assert.Single(ids.Distinct());
    }

    [Fact]
    public async Task PlanosSimultaneosParaOMesmoPedido_SoUmVale()
    {
        await PedidoAsync(Dia28, 100);
        var s = await SimularAsync(Dia30);

        var respostas = await Task.WhenAll(
            Enumerable.Range(0, 6).Select(i => EnviarAsync(Plano(s, Dia(Hoje.AddDays(i), 100, 14)))));

        Assert.Single(respostas, x => x.StatusCode == HttpStatusCode.Created);
        Assert.Equal(5, respostas.Count(x => x.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task PlanosSobrepostos_ProtegemOPedidoComprometido()
    {
        await PedidoAsync(Dia5, 90);
        await PlanejarAsync(Dia5, Dia(Dia28, 100, 14));
        var z = await PedidoAsync(Dia30, 40);

        var s = await SimularAsync(Dia30);
        Assert.Equal(30, Obrigatoria(s, _meio));
        Assert.Equal([Dia28], s.DatasOcupadas);

        await RecusadoAsync(await EnviarAsync(Plano(s, Dia(Dia28, 128, 0))), "28/12/2026");
        await LerAsync<PlanejamentoResponse>(await EnviarAsync(Plano(s, Dia(Hoje, 30, 49))));
        Assert.Equal(0, Obrigatoria(await SimularAsync(Dia5), _meio));
        Assert.Equal(StatusPedido.EmProducao, (await ObterPedidoAsync(z.Id)).Status);
    }

    [Fact]
    public async Task ProducaoDepoisDaEntrega_NaoServeAOutroPedido()
    {
        await PedidoAsync(Dia5, 60);
        await PlanejarAsync(Dia5, Dia(new(2027, 1, 4), 100, 14));
        await PedidoAsync(Dia30, 40);

        Assert.Equal(40, Obrigatoria(await SimularAsync(Dia30), _meio));
    }

    [Fact]
    public async Task DiaAtrasado_DeixaDeCobrir_EReagendarRestaura()
    {
        var pedido = await PedidoAsync(Dia30, 90);
        var plano = await PlanejarAsync(Dia30, Dia(Dia28, 100, 14));

        App.Calendario.Data = Dia28;
        Assert.False((await ObterAsync(plano.Id)).Dias[0].Atrasado);
        Assert.Equal(0, Obrigatoria(await SimularAsync(Dia30), _meio));

        App.Calendario.Data = Dia28.AddDays(1);
        plano = await ObterAsync(plano.Id);
        Assert.True(plano.Dias[0].Atrasado);
        Assert.Equal(StatusPlanejamentoDia.Previsto, plano.Dias[0].Status);
        Assert.Equal((pedido.Id, SituacaoDaCobertura.SemCobertura),
            plano.Cobertura.Select(x => (x.PedidoId, x.Situacao)).Single());
        Assert.Equal((0, 90), (plano.Produtos[0].Planejado, plano.Produtos[0].NecessidadeAgora));

        // Entra mesmo com um período que não alcança a entrega, porque pertence a um plano em aberto.
        var s = await SimularAsync(Dia28);
        Assert.Equal(90, Obrigatoria(s, _meio));
        Assert.True(s.HaDiasAtrasados);

        await RecusadoAsync(await ReagendarAsync(plano, Dia28), "já passou");
        plano = await LerAsync<PlanejamentoResponse>(await ReagendarAsync(plano, Dia30));
        Assert.False(plano.Dias[0].Atrasado);
        Assert.Equal(0, Obrigatoria(await SimularAsync(Dia30), _meio));
    }

    [Fact]
    public async Task AvaliarReagendamento_MostraAtrasadosEDescobertos()
    {
        var doPlano = await PedidoAsync(Dia30, 90);
        var plano = await PlanejarAsync(Dia30, Dia(Dia28, 100, 14));
        var daSobra = await PedidoAsync(Dia30, 10);

        var a = (await _http.GetFromJsonAsync<AvaliacaoResponse>(
            $"/api/planejamentos/{plano.Id}/dias/{plano.Dias[0].Id}/avaliacao?novaData=2027-01-02", Json))!;
        Assert.Equal([(doPlano.Id, 0, 3), (daSobra.Id, 10, 0)],
            a.Pedidos.Select(x => (x.PedidoId, x.Falta, x.DiasDeAtraso)));

        var dispensar = (await _http.GetFromJsonAsync<AvaliacaoResponse>(
            $"/api/planejamentos/{plano.Id}/dias/{plano.Dias[0].Id}/avaliacao", Json))!;
        Assert.Equal([(doPlano.Id, 90), (daSobra.Id, 10)], dispensar.Pedidos.Select(x => (x.PedidoId, x.Falta)));

        // É só um aviso: a mudança continua permitida.
        await LerAsync<PlanejamentoResponse>(await ReagendarAsync(plano, new(2027, 1, 2)));
    }

    [Fact]
    public async Task Avaliar_AvisaPrazoImpossivel_ESegurancaNaoAtingida()
    {
        await SegurancaAsync(0, 10);
        await PedidoAsync(Hoje, 0, 100);
        var s = await SimularAsync(Dia30);

        var a = await LerAsync<AvaliacaoResponse>(await _http.PostAsJsonAsync("/api/planejamentos/avaliacao",
            new AvaliarRequest { DataLimite = Dia30, Dias = [Dia(Hoje, 0, 64), Dia(Hoje.AddDays(1), 50, 39)] }, Json));

        Assert.Equal((0, 1), a.Pedidos.Select(x => (x.Falta, x.DiasDeAtraso)).Single());
        Assert.Equal((3, 10), a.Sobras.Where(x => x.ProdutoId == _quilo.Id)
            .Select(x => (x.Sobra, x.EstoqueSeguranca)).Single());
        await LerAsync<PlanejamentoResponse>(await EnviarAsync(Plano(s)));
    }

    [Fact]
    public async Task DispensarUmDia_MantemOPlano_EDispensarTodos_Cancela()
    {
        var pedido = await PedidoAsync(Dia30, 200);
        var plano = await PlanejarAsync(Dia30, Dia(Hoje, 128, 0), Dia(Dia28, 72, 28));

        plano = await LerAsync<PlanejamentoResponse>(await AcaoAsync(plano, $"dias/{plano.Dias[1].Id}/dispensar"));
        Assert.Equal(StatusPlanejamento.Confirmado, plano.Status);
        Assert.Equal(72, Obrigatoria(await SimularAsync(Dia30), _meio));

        plano = await LerAsync<PlanejamentoResponse>(await AcaoAsync(plano, $"dias/{plano.Dias[0].Id}/dispensar"));
        Assert.Equal(StatusPlanejamento.Cancelado, plano.Status);
        Assert.Equal(StatusPedido.Confirmado, (await ObterPedidoAsync(pedido.Id)).Status);
        await RecusadoAsync(await ReagendarAsync(plano, Dia30), "finalizado");
    }

    [Fact]
    public async Task Cancelar_DevolveANecessidade_ESoLiberaPedidosSemOutroPlano()
    {
        var nosDois = await PedidoAsync(Dia30, 100);
        var primeiro = await PlanejarAsync(Dia30, Dia(Hoje, 100, 14));
        var alterado = await ObterPedidoAsync(nosDois.Id);
        await LerAsync<PedidoResponse>(await _http.PutAsJsonAsync($"/api/pedidos/{nosDois.Id}",
            new AtualizarPedidoRequest
            {
                Versao = alterado.Versao, ClienteId = _cliente, DataPedido = alterado.DataPedido,
                DataEntregaPrevista = Dia30,
                Itens = [new() { ProdutoId = _meio.Id, Quantidade = 150, PrecoUnitario = 10m }]
            }));
        Assert.Equal((100, 150), (await ObterAsync(primeiro.Id)).Produtos
            .Where(x => x.ProdutoId == _meio.Id).Select(x => (x.Planejado, x.NecessidadeAgora)).Single());

        var segundo = await PlanejarAsync(Dia30, Dia(Dia28, 50, 39));
        await LerAsync<PlanejamentoResponse>(await AcaoAsync(primeiro, "cancelar"));

        Assert.Equal(100, Obrigatoria(await SimularAsync(Dia30), _meio));
        Assert.Equal(StatusPedido.EmProducao, (await ObterPedidoAsync(nosDois.Id)).Status);

        await LerAsync<PlanejamentoResponse>(await AcaoAsync(segundo, "cancelar"));
        Assert.Equal(StatusPedido.Confirmado, (await ObterPedidoAsync(nosDois.Id)).Status);
        Assert.Equal(150, Obrigatoria(await SimularAsync(Dia30), _meio));
    }

    [Fact]
    public async Task Ajustar_RefazOsDias_ComAsMesmasValidacoes()
    {
        await PedidoAsync(Dia30, 100);
        var plano = await PlanejarAsync(Dia30, Dia(Hoje, 100, 14), Dia(Dia28, 0, 64));
        var s = await SimularAjusteAsync(plano.Id);
        Assert.Equal(100, Obrigatoria(s, _meio));

        AjustarPlanejamentoRequest Dados(params DiaRequest[] dias) => new()
        {
            Versao = plano.Versao, NecessidadeConferida = Conferida(s), Dias = [.. dias]
        };
        Task<HttpResponseMessage> AjustarAsync(AjustarPlanejamentoRequest dados) =>
            _http.PutAsJsonAsync($"/api/planejamentos/{plano.Id}", dados, Json);

        await RecusadoAsync(await AjustarAsync(Dados(Dia(Hoje, 98, 15))), "não cobre");

        // Mantém uma das datas do próprio plano e troca a outra.
        var dados = Dados(Dia(Dia28, 128, 0), Dia(Dia30, 2, 63));
        var ajustado = await LerAsync<PlanejamentoResponse>(await AjustarAsync(dados));
        Assert.Equal([Dia28, Dia30], ajustado.Dias.Select(x => x.Data));
        Assert.Equal([130, 63], ajustado.Produtos.Select(x => x.Meta));

        await RecusadoAsync(await AjustarAsync(dados), "alterado");
        Assert.Equal(0, Obrigatoria(await SimularAsync(Dia30), _meio));
    }

    [Fact]
    public async Task Cobertura_NaoContaOMesmoEstoqueDuasVezes()
    {
        await EstoqueAsync(_meio, 50);
        var b = await PedidoAsync(Dia5, 30);
        var a = await PedidoAsync(Dia30, 30);

        var cobertura = (await _http.GetFromJsonAsync<List<CoberturaResponse>>("/api/planejamentos/cobertura", Json))!;

        Assert.Equal(
            [(a.Id, 30, 0, SituacaoDaCobertura.CobertoPeloEstoque), (b.Id, 20, 10, SituacaoDaCobertura.Parcial)],
            cobertura.Select(x => (x.PedidoId, x.DoEstoque, x.Falta, x.Situacao)));
    }

    [Fact]
    public async Task DiasDaSemana_OrientamASugestao_SemBloquearOutraData()
    {
        await LerAsync<ConfiguracaoResponse>(await ConfigurarAsync(64_000, DayOfWeek.Monday, DayOfWeek.Thursday));
        await PedidoAsync(Dia30, 0, 190);

        var s = await SimularAsync(Dia30);
        Assert.Equal([Hoje, Dia28, new(2026, 12, 31)], s.Dias.Select(x => x.Data));

        // Sexta, sábado e domingo.
        var plano = await PlanejarAsync(Dia30,
            Dia(Hoje.AddDays(1), 0, 64), Dia(Hoje.AddDays(2), 0, 64), Dia(Hoje.AddDays(3), 0, 64));

        await RecusadoAsync(await ConfigurarAsync(64_000), "ao menos um dia");
        await LerAsync<ConfiguracaoResponse>(await ConfigurarAsync(80_000, DayOfWeek.Monday));
        var depois = await ObterAsync(plano.Id);
        Assert.Equal(64_000, depois.CapacidadeDiaGramas);
        Assert.Equal(plano.Dias.Select(x => x.Data), depois.Dias.Select(x => x.Data));
        Assert.Equal(80_000, (await SimularAsync(Dia30)).CapacidadeDiaGramas);
    }

    [Fact]
    public async Task PesoDoProduto_TravaDepoisDoPlano()
    {
        await SegurancaAsync(0, 10);
        await LerAsync<PlanejamentoResponse>(await EnviarAsync(Plano(await SimularAsync(Dia30, 1))));

        await RecusadoAsync(await _http.PutAsJsonAsync(
            $"/api/produtos/{_quilo.Id}", _quilo with { PesoGramas = 1100 }), "peso");
    }

    [Fact]
    public async Task Produtos_AparecemDoMaisLeveAoMaisPesado()
    {
        (_meio, _quilo) = (_quilo, _meio);
        await LerAsync<ProdutoResponse>(await _http.PutAsJsonAsync(
            $"/api/produtos/{_quilo.Id}", _quilo with { Nome = "Pesado", PesoGramas = 2000 }));
        await PedidoAsync(Dia30, 10, 10);
        int[] ordem = [_meio.Id, _quilo.Id];

        var s = await SimularAsync(Dia30);
        Assert.Equal(ordem, s.Dias[0].Itens.Select(x => x.ProdutoId));

        var plano = await LerAsync<PlanejamentoResponse>(await EnviarAsync(Plano(s)));
        Assert.Equal(ordem, plano.Dias[0].Itens.Select(x => x.ProdutoId));
        Assert.Equal(ordem, plano.Cobertura.Select(x => x.ProdutoId));
    }

    [Fact]
    public async Task Listar_FiltraPorStatus()
    {
        await PedidoAsync(Dia30, 10);
        var plano = await PlanejarAsync(Dia30);

        async Task<int[]> ListarAsync(string status) =>
            (await _http.GetFromJsonAsync<ResultadoPaginado<PlanejamentoResumoResponse>>(
                $"/api/planejamentos?status={status}", Json))!.Itens.Select(x => x.Id).ToArray();

        Assert.Equal([plano.Id], await ListarAsync("Confirmado"));
        await LerAsync<PlanejamentoResponse>(await AcaoAsync(plano, "cancelar"));
        Assert.Empty(await ListarAsync("Confirmado"));
        Assert.Equal([plano.Id], await ListarAsync(""));
    }

    [Fact]
    public async Task DadosIncompletosEInexistentes()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _http.GetAsync("/api/planejamentos/simulacao")).StatusCode);
        var vazio = await _http.PostAsJsonAsync("/api/planejamentos", new { });
        Assert.Equal(HttpStatusCode.BadRequest, vazio.StatusCode);
        Assert.Contains("Informe a chave", await vazio.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync("/api/planejamentos/999999")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await App.CriarCliente().GetAsync("/api/planejamentos")).StatusCode);
    }
}
