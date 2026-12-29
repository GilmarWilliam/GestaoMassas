using System.Net;
using System.Net.Http.Json;
using GestaoMassas.Application.Dashboard;
using GestaoMassas.Application.Entregas;
using GestaoMassas.Application.Pedidos;
using GestaoMassas.Application.Planejamentos;
using GestaoMassas.Application.Producoes;
using GestaoMassas.Application.Relatorios;
using GestaoMassas.Domain.Entregas;
using GestaoMassas.Domain.Pedidos;
using GestaoMassas.Domain.Planejamentos;
using GestaoMassas.IntegrationTests.Infra;

namespace GestaoMassas.IntegrationTests;

/// <summary>O sistema inteiro pela API: do pedido ao relatório, e sequências aleatórias de operações.</summary>
[Collection(AplicacaoCollection.Nome)]
public class FluxoCompletoTests(AplicacaoFixture app) : TesteDePlanejamento(app)
{
    // As movimentações usam a data real do computador; as demais, a data do teste.
    private static readonly string Periodo =
        $"de={DateTime.UtcNow.AddDays(-2):yyyy-MM-dd}&ate={DateTime.UtcNow.AddDays(2):yyyy-MM-dd}";

    private const string PeriodoDoTeste = "de=2026-12-01&ate=2027-06-30";

    private async Task<T> ObterAsync<T>(string rota) => await LerAsync<T>(await _http.GetAsync(rota));

    private Task<RelatorioPedidosResponse> PedidosAsync() =>
        ObterAsync<RelatorioPedidosResponse>($"/api/relatorios/pedidos?{PeriodoDoTeste}");

    private Task<RelatorioProducaoResponse> ProducoesAsync() =>
        ObterAsync<RelatorioProducaoResponse>($"/api/relatorios/producao?{PeriodoDoTeste}");

    private Task<HttpResponseMessage> ProduzirAsync(DiaResponse dia) =>
        _http.PostAsJsonAsync("/api/producoes", new RegistrarProducaoRequest
        {
            Chave = Guid.NewGuid(), Data = dia.Data, DiaId = dia.Id, Itens = Quantidades(dia.Itens)
        }, Json);

    private static List<QuantidadeRequest> Quantidades(IEnumerable<QuantidadeResponse> itens) =>
        itens.Select(x => new QuantidadeRequest { ProdutoId = x.ProdutoId, Quantidade = x.Quantidade }).ToList();

    private Task<HttpResponseMessage> EntregarAsync(PedidoResponse pedido, Func<ItemPedidoResponse, int> quantidade) =>
        _http.PostAsJsonAsync($"/api/pedidos/{pedido.Id}/entregas", new RegistrarEntregaRequest
        {
            Chave = Guid.NewGuid(), Versao = pedido.Versao, Data = App.Calendario.Hoje,
            Itens = pedido.Itens
                .Select(x => new QuantidadeRequest { ProdutoId = x.ProdutoId, Quantidade = quantidade(x) }).ToList()
        });

    [Fact]
    public async Task DoPedidoAoRelatorio()
    {
        await EstoqueAsync(_meio, 10);
        var primeiro = await PedidoAsync(Dia28, 100, 30);
        var segundo = await PedidoAsync(Dia28, 40, 20);

        var plano = await PlanejarAsync(Dia28);
        Assert.Equal(StatusPedido.EmProducao, (await ObterPedidoAsync(primeiro.Id)).Status);

        foreach (var dia in plano.Dias)
        {
            App.Calendario.Data = dia.Data;
            await LerAsync<ProducaoResponse>(await ProduzirAsync(dia));
        }

        Assert.Equal(StatusPlanejamento.Realizado, (await ObterAsync(plano.Id)).Status);
        var produzido = (await ProducoesAsync()).Totais;
        Assert.Equal((10 + produzido[0].Quantidade, produzido[1].Quantidade), await SaldosAsync());

        App.Calendario.Data = Dia28;
        foreach (var id in new[] { primeiro.Id, segundo.Id })
            await LerAsync<EntregaResponse>(await EntregarAsync(await ObterPedidoAsync(id), x => x.Saldo));

        Assert.Equal((10 + produzido[0].Quantidade - 140, produzido[1].Quantidade - 50), await SaldosAsync());
        var pedidos = await PedidosAsync();
        Assert.All(pedidos.Pedidos, x => Assert.Equal(StatusPedido.Entregue, x.Status));
        Assert.Equal([(140, 0), (50, 0)], pedidos.Totais.Select(x => (x.QuantidadeEntregue, x.Saldo)));

        var inicio = await ObterAsync<DashboardResponse>("/api/dashboard");
        Assert.Equal((0, 0, 0L), (inicio.Confirmados, inicio.AguardandoEntrega, inicio.NecessidadeGramas));
        await ConferirAsync();
    }

    /// <summary>
    /// Mistura todas as operações em ordem aleatória. Cada uma é aceita ou recusada com mensagem de negócio, e
    /// depois de cada uma os números do sistema precisam fechar.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task SequenciasAleatorias_MantemOsNumerosConsistentes(int semente)
    {
        var sorteio = new Random(semente);
        var aceitas = new Dictionary<string, int>();
        await EstoqueAsync(_meio, 60);
        await EstoqueAsync(_quilo, 30);

        for (var passo = 0; passo < 60; passo++)
        {
            var hoje = App.Calendario.Hoje;
            var pedidos = (await PedidosAsync()).Pedidos;
            var abertos = pedidos.Where(x => x.Status
                is StatusPedido.Confirmado or StatusPedido.EmProducao or StatusPedido.Pronto).ToList();

            switch (sorteio.Next(12))
            {
                case 0 or 1:
                    await PedidoAsync(hoje.AddDays(sorteio.Next(2, 9)), sorteio.Next(1, 90), sorteio.Next(0, 50));
                    Contar("pedido");
                    break;
                case 2 or 3:
                    var limite = hoje.AddDays(10);
                    var simulacao = await SimularAsync(limite);
                    if (simulacao.Dias.Count > 0 && await TentarAsync("plano", EnviarAsync(Plano(simulacao))))
                        Assert.All((await SimularAsync(limite)).Produtos, x => Assert.Equal(0, x.Obrigatoria));
                    break;
                case 4 or 5:
                    var formulario = await ObterAsync<FormularioDaProducaoResponse>("/api/producoes/formulario");
                    if (formulario.Dias.OrderBy(x => x.Data).FirstOrDefault() is { } dia)
                    {
                        if (dia.Data > hoje)
                            App.Calendario.Data = dia.Data;
                        await TentarAsync("produção", _http.PostAsJsonAsync("/api/producoes",
                            new RegistrarProducaoRequest
                            {
                                Chave = Guid.NewGuid(), Data = dia.Data, DiaId = dia.Id, Itens = Quantidades(dia.Itens)
                            }, Json));
                    }
                    break;
                case 6 or 7 when abertos.Count > 0:
                    await TentarAsync("entrega", EntregarAsync(Um(abertos), x => sorteio.Next(0, x.Saldo + 1)));
                    break;
                case 8:
                    await TentarAsync("balcão", _http.PostAsJsonAsync("/api/entregas/balcao", new VenderNoBalcaoRequest
                    {
                        Chave = Guid.NewGuid(),
                        Itens = [new() { ProdutoId = _meio.Id, Quantidade = sorteio.Next(1, 20), PrecoUnitario = 10m }]
                    }));
                    break;
                case 9 when pedidos.Count > 0:
                    var entregas = (await EntregasAsync(Um(pedidos).Id))
                        .Where(x => x.Status == StatusEntrega.Confirmada).ToList();
                    if (entregas.Count > 0)
                        await TentarAsync("estorno de entrega", _http.PostAsJsonAsync(
                            $"/api/entregas/{Um(entregas).Id}/estornar", new EstornarEntregaRequest { Motivo = "Teste" }));
                    break;
                case 10 when abertos.Count > 0:
                    var pedido = Um(abertos);
                    var acao = pedido.Itens.Any(x => x.QuantidadeEntregue > 0) ? "encerrar" : "cancelar";
                    await TentarAsync("cancelamento", _http.PostAsJsonAsync(
                        $"/api/pedidos/{pedido.Id}/{acao}", new VersaoRequest { Versao = pedido.Versao }));
                    break;
                case 11 when (await ProducoesAsync()).Producoes is { Count: > 0 } producoes:
                    await TentarAsync("estorno de produção", _http.PostAsJsonAsync(
                        $"/api/producoes/{Um(producoes).Id}/estornar",
                        new EstornarProducaoRequest { Motivo = "Teste", NovaData = hoje.AddDays(sorteio.Next(1, 20)) }));
                    break;
            }

            await ConferirAsync();
        }

        // Garante que a sequência de fato exercitou o ciclo.
        Assert.All(["pedido", "plano", "produção", "entrega"], x => Assert.True(aceitas.GetValueOrDefault(x) > 0, x));

        T Um<T>(IReadOnlyList<T> lista) => lista[sorteio.Next(lista.Count)];

        void Contar(string operacao) => aceitas[operacao] = aceitas.GetValueOrDefault(operacao) + 1;

        async Task<bool> TentarAsync(string operacao, Task<HttpResponseMessage> envio)
        {
            var resposta = await envio;
            if (resposta.IsSuccessStatusCode)
                Contar(operacao);
            else
                Assert.True(resposta.StatusCode == HttpStatusCode.Conflict,
                    $"{operacao}: {resposta.StatusCode} {await resposta.Content.ReadAsStringAsync()}");
            return resposta.IsSuccessStatusCode;
        }
    }

    private Task<List<EntregaResponse>> EntregasAsync(int pedido) =>
        ObterAsync<List<EntregaResponse>>($"/api/pedidos/{pedido}/entregas");

    /// <summary>Saldo = entradas − saídas; entregue = soma das entregas ativas; uma produção de 64 kg por data.</summary>
    private async Task ConferirAsync()
    {
        var saldos = await ObterAsync<List<Application.Estoque.SaldoResponse>>("/api/estoque");
        var movimentos = await ObterAsync<RelatorioMovimentacoesResponse>($"/api/relatorios/movimentacoes?{Periodo}");
        Assert.All(saldos, s =>
        {
            Assert.True(s.Quantidade >= 0);
            Assert.Equal(s.Quantidade, movimentos.Totais.Where(x => x.ProdutoId == s.ProdutoId)
                .Sum(x => x.Entradas - x.Saidas));
        });

        foreach (var pedido in (await PedidosAsync()).Pedidos)
        {
            var entregas = (await EntregasAsync(pedido.Id)).Where(x => x.Status == StatusEntrega.Confirmada)
                .SelectMany(x => x.Itens).ToList();
            Assert.All(pedido.Itens, item =>
            {
                Assert.True(item.Saldo >= 0);
                Assert.Equal(item.QuantidadeEntregue,
                    entregas.Where(x => x.ProdutoId == item.ProdutoId).Sum(x => x.Quantidade));
            });
            Assert.Equal(pedido.Status is StatusPedido.Entregue or StatusPedido.Encerrado or StatusPedido.Cancelado,
                pedido.Itens.All(x => x.Saldo == 0));
        }

        var producoes = (await ProducoesAsync()).Producoes;
        Assert.Equal(producoes.Count, producoes.DistinctBy(x => x.Data).Count());
        Assert.All(producoes, x => Assert.Equal(64_000, x.PesoTotalGramas));
    }
}
