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
using GestaoMassas.Domain.Estoque;
using GestaoMassas.Domain.Pedidos;
using GestaoMassas.Domain.Planejamentos;
using GestaoMassas.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GestaoMassas.IntegrationTests.Infra;

/// <summary>
/// Base dos testes de planejamento e produção. Os cálculos consideram todos os pedidos do sistema, por isso
/// cada teste começa com o banco limpo.
/// </summary>
public abstract class TesteDePlanejamento(AplicacaoFixture app) : IAsyncLifetime
{
    protected AplicacaoFixture App { get; } = app;

    protected static readonly JsonSerializerOptions Json =
        new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    // Quinta-feira.
    protected static readonly DateOnly Hoje = new(2026, 12, 24);
    protected static readonly DateOnly Dia28 = new(2026, 12, 28);
    protected static readonly DateOnly Dia30 = new(2026, 12, 30);
    protected static readonly DateOnly Dia5 = new(2027, 1, 5);

    protected HttpClient _http = null!;
    protected int _cliente;
    protected ProdutoResponse _meio = null!;
    protected ProdutoResponse _quilo = null!;

    public async Task InitializeAsync()
    {
        App.Calendario.Data = Hoje;
        _http = await App.CriarClienteLogadoAsync();

        await using (var scope = App.Api.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ExecuteSqlRawAsync(
                """TRUNCATE "Clientes", "Produtos", "Pedidos", "Planejamentos" CASCADE""");

        _cliente = (await LerAsync<ClienteResponse>(await _http.PostAsJsonAsync(
            "/api/clientes", new SalvarClienteRequest { Nome = "Padaria" }))).Id;
        _meio = await CriarProdutoAsync("Rolo 500 g", 500);
        _quilo = await CriarProdutoAsync("Rolo 1 kg", 1000);
    }

    public async Task DisposeAsync()
    {
        await ConfigurarAsync(64_000, Enum.GetValues<DayOfWeek>());
        App.Calendario.Data = null;
    }

    protected async Task<ProdutoResponse> CriarProdutoAsync(string nome, int peso) =>
        await LerAsync<ProdutoResponse>(await _http.PostAsJsonAsync("/api/produtos", new SalvarProdutoRequest
        {
            Nome = nome, PesoGramas = peso, PrecoVenda = 10m, EstoqueSeguranca = 0
        }));

    protected async Task SegurancaAsync(int meio, int quilo)
    {
        await LerAsync<ProdutoResponse>(await _http.PutAsJsonAsync(
            $"/api/produtos/{_meio.Id}", _meio with { EstoqueSeguranca = meio }));
        await LerAsync<ProdutoResponse>(await _http.PutAsJsonAsync(
            $"/api/produtos/{_quilo.Id}", _quilo with { EstoqueSeguranca = quilo }));
    }

    protected async Task EstoqueAsync(ProdutoResponse produto, int quantidade) =>
        await LerAsync<MovimentacaoResponse>(await _http.PostAsJsonAsync("/api/estoque/movimentacoes",
            new LancamentoRequest
            {
                Chave = Guid.NewGuid(), ProdutoId = produto.Id, Tipo = TipoLancamento.EstoqueInicial,
                Quantidade = quantidade, Motivo = "Teste"
            }, Json));

    /// <summary>Confere também que cada saldo é igual a entradas menos saídas.</summary>
    protected async Task<(int Meio, int Quilo)> SaldosAsync()
    {
        var saldos = (await _http.GetFromJsonAsync<List<SaldoResponse>>("/api/estoque", Json))!;
        var historico = (await _http.GetFromJsonAsync<ResultadoPaginado<MovimentacaoResponse>>(
            "/api/estoque/movimentacoes", Json))!.Itens;

        Assert.All(saldos, s => Assert.Equal(s.Quantidade, historico.Where(x => x.ProdutoId == s.ProdutoId)
            .Sum(x => x.Tipo == TipoMovimentacao.Entrada ? x.Quantidade : -x.Quantidade)));

        return (Saldo(_meio.Id), Saldo(_quilo.Id));

        int Saldo(int id) => saldos.Single(x => x.ProdutoId == id).Quantidade;
    }

    protected Task<HttpResponseMessage> ConfigurarAsync(int capacidade, params DayOfWeek[] dias) =>
        _http.PutAsJsonAsync("/api/configuracao",
            new ConfiguracaoRequest { CapacidadeDiaGramas = capacidade, DiasDeProducao = [.. dias] }, Json);

    protected static async Task<T> LerAsync<T>(HttpResponseMessage resposta)
    {
        Assert.True(resposta.IsSuccessStatusCode, await resposta.Content.ReadAsStringAsync());
        return (await resposta.Content.ReadFromJsonAsync<T>(Json))!;
    }

    protected static async Task RecusadoAsync(HttpResponseMessage resposta, string mensagem)
    {
        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.Contains(mensagem, (await resposta.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail);
    }

    protected async Task<PedidoResponse> PedidoAsync(DateOnly entrega, int meio, int quilo = 0)
    {
        var itens = new[] { (_meio.Id, meio), (_quilo.Id, quilo) }.Where(x => x.Item2 > 0)
            .Select(x => new ItemPedidoRequest { ProdutoId = x.Id, Quantidade = x.Item2, PrecoUnitario = 10m });
        var pedido = await LerAsync<PedidoResponse>(await _http.PostAsJsonAsync("/api/pedidos",
            new CriarPedidoRequest
            {
                Chave = Guid.NewGuid(), ClienteId = _cliente, DataPedido = new(2026, 12, 1),
                DataEntregaPrevista = entrega, Itens = [.. itens]
            }));

        return await AcaoAsync(pedido, "confirmar");
    }

    protected async Task<PedidoResponse> AcaoAsync(PedidoResponse pedido, string acao) =>
        await LerAsync<PedidoResponse>(await _http.PostAsJsonAsync(
            $"/api/pedidos/{pedido.Id}/{acao}", new VersaoRequest { Versao = pedido.Versao }));

    protected async Task<PedidoResponse> ObterPedidoAsync(int id) =>
        (await _http.GetFromJsonAsync<PedidoResponse>($"/api/pedidos/{id}", Json))!;

    protected async Task<SimulacaoResponse> SimularAsync(DateOnly limite, int? dias = null) =>
        (await _http.GetFromJsonAsync<SimulacaoResponse>(
            $"/api/planejamentos/simulacao?dataLimite={limite:yyyy-MM-dd}&dias={dias}", Json))!;

    protected async Task<SimulacaoResponse> SimularAjusteAsync(int plano) =>
        (await _http.GetFromJsonAsync<SimulacaoResponse>(
            $"/api/planejamentos/simulacao?planejamentoId={plano}", Json))!;

    protected int Obrigatoria(SimulacaoResponse simulacao, ProdutoResponse produto) =>
        simulacao.Produtos.Single(x => x.ProdutoId == produto.Id).Obrigatoria;

    protected DiaRequest Dia(DateOnly data, int meio, int quilo) => new()
    {
        Data = data,
        Itens =
        [
            new() { ProdutoId = _meio.Id, Quantidade = meio }, new() { ProdutoId = _quilo.Id, Quantidade = quilo }
        ]
    };

    protected static List<QuantidadeRequest> Conferida(SimulacaoResponse simulacao) =>
        simulacao.Produtos.Select(x => new QuantidadeRequest { ProdutoId = x.ProdutoId, Quantidade = x.Obrigatoria })
            .ToList();

    protected static ConfirmarPlanejamentoRequest Plano(SimulacaoResponse simulacao, params DiaRequest[] dias) => new()
    {
        Chave = Guid.NewGuid(), DataLimite = simulacao.DataLimite, NecessidadeConferida = Conferida(simulacao),
        Dias = dias.Length > 0
            ? [.. dias]
            : simulacao.Dias.Select(x => new DiaRequest
            {
                Data = x.Data,
                Itens = x.Itens.Select(i => new QuantidadeRequest { ProdutoId = i.ProdutoId, Quantidade = i.Quantidade })
                    .ToList()
            }).ToList()
    };

    protected Task<HttpResponseMessage> EnviarAsync(ConfirmarPlanejamentoRequest dados) =>
        _http.PostAsJsonAsync("/api/planejamentos", dados, Json);

    protected async Task<PlanejamentoResponse> PlanejarAsync(DateOnly limite, params DiaRequest[] dias) =>
        await LerAsync<PlanejamentoResponse>(await EnviarAsync(Plano(await SimularAsync(limite), dias)));

    protected async Task<PlanejamentoResponse> ObterAsync(int id) =>
        (await _http.GetFromJsonAsync<PlanejamentoResponse>($"/api/planejamentos/{id}", Json))!;

    protected Task<HttpResponseMessage> ReagendarAsync(PlanejamentoResponse plano, DateOnly data, int dia = 0) =>
        _http.PostAsJsonAsync($"/api/planejamentos/{plano.Id}/dias/{plano.Dias[dia].Id}/reagendar",
            new ReagendarRequest { Versao = plano.Versao, NovaData = data });

    protected Task<HttpResponseMessage> AcaoAsync(PlanejamentoResponse plano, string acao) =>
        _http.PostAsJsonAsync(
            $"/api/planejamentos/{plano.Id}/{acao}", new VersaoPlanejamentoRequest { Versao = plano.Versao });
}
