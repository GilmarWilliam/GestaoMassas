using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using GestaoMassas.Application.Clientes;
using GestaoMassas.Application.Comum;
using GestaoMassas.Application.Pedidos;
using GestaoMassas.Application.Produtos;
using GestaoMassas.Domain.Pedidos;
using GestaoMassas.IntegrationTests.Infra;
using Microsoft.AspNetCore.Mvc;

namespace GestaoMassas.IntegrationTests;

[Collection(AplicacaoCollection.Nome)]
public class PedidosTests(AplicacaoFixture app) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json =
        new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private static readonly DateOnly Dia = new(2026, 12, 23);

    private readonly string _marca = Guid.NewGuid().ToString("N");
    private HttpClient _http = null!;
    private ClienteResponse _cliente = null!;
    private ProdutoResponse _meio = null!;
    private ProdutoResponse _quilo = null!;

    public async Task InitializeAsync()
    {
        _http = await app.CriarClienteLogadoAsync();
        _cliente = await CriarClienteAsync("Padaria São João");
        _meio = await CriarProdutoAsync("Rolo 500 g", 500, 7.90m);
        _quilo = await CriarProdutoAsync("Rolo 1 kg", 1000, 12.50m);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<ClienteResponse> CriarClienteAsync(string nome) =>
        await LerAsync<ClienteResponse>(await _http.PostAsJsonAsync(
            "/api/clientes", new SalvarClienteRequest { Nome = $"{nome} {_marca}" }));

    private async Task<ProdutoResponse> CriarProdutoAsync(string nome, int peso, decimal preco) =>
        await LerAsync<ProdutoResponse>(await _http.PostAsJsonAsync("/api/produtos", new SalvarProdutoRequest
        {
            Nome = $"{nome} {_marca}", PesoGramas = peso, PrecoVenda = preco, EstoqueSeguranca = 0
        }));

    private static async Task<T> LerAsync<T>(HttpResponseMessage resposta)
    {
        Assert.True(resposta.IsSuccessStatusCode, await resposta.Content.ReadAsStringAsync());
        return (await resposta.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private static async Task RecusadoAsync(HttpResponseMessage resposta, string mensagem)
    {
        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.Contains(mensagem, (await resposta.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail);
    }

    private static ItemPedidoRequest Item(ProdutoResponse produto, int quantidade, decimal? preco = null) =>
        new() { ProdutoId = produto.Id, Quantidade = quantidade, PrecoUnitario = preco ?? produto.PrecoVenda };

    private AtualizarPedidoRequest Dados(params ItemPedidoRequest[] itens) => new()
    {
        ClienteId = _cliente.Id, DataPedido = Dia, DataEntregaPrevista = Dia.AddDays(2), Itens = [.. itens]
    };

    private Task<HttpResponseMessage> EnviarAsync(SalvarPedidoRequest dados, Guid? chave = null) =>
        _http.PostAsJsonAsync("/api/pedidos", new CriarPedidoRequest
        {
            Chave = chave ?? Guid.NewGuid(), ClienteId = dados.ClienteId, DataPedido = dados.DataPedido,
            DataEntregaPrevista = dados.DataEntregaPrevista, Observacoes = dados.Observacoes, Itens = dados.Itens
        });

    private async Task<PedidoResponse> CriarAsync(SalvarPedidoRequest? dados = null) =>
        await LerAsync<PedidoResponse>(await EnviarAsync(dados ?? Dados(Item(_meio, 20), Item(_quilo, 10))));

    private Task<HttpResponseMessage> AlterarAsync(PedidoResponse pedido, AtualizarPedidoRequest dados) =>
        _http.PutAsJsonAsync($"/api/pedidos/{pedido.Id}", dados with { Versao = pedido.Versao });

    private Task<HttpResponseMessage> AcaoAsync(PedidoResponse pedido, string acao) =>
        _http.PostAsJsonAsync($"/api/pedidos/{pedido.Id}/{acao}", new VersaoRequest { Versao = pedido.Versao });

    private async Task<PedidoResponse> ObterAsync(int id) =>
        (await _http.GetFromJsonAsync<PedidoResponse>($"/api/pedidos/{id}", Json))!;

    private async Task<int[]> ListarAsync(string filtros = "") =>
        (await _http.GetFromJsonAsync<ResultadoPaginado<PedidoResponse>>(
            $"/api/pedidos?cliente={_marca}{filtros}", Json))!.Itens.Select(x => x.Id).ToArray();

    [Fact]
    public async Task Criar_GravaPendente_ComPrecoAlteradoETotal()
    {
        var criado = await CriarAsync(
            Dados(Item(_quilo, 10), Item(_meio, 20, 7.00m)) with { Observacoes = " Entregar cedo " });

        var pedido = await ObterAsync(criado.Id);

        Assert.Equal(StatusPedido.Pendente, pedido.Status);
        Assert.Equal(_cliente.Nome, pedido.ClienteNome);
        Assert.Equal((Dia, Dia.AddDays(2)), (pedido.DataPedido, pedido.DataEntregaPrevista));
        Assert.Equal("Entregar cedo", pedido.Observacoes);
        Assert.Equal(
            [new(_meio.Id, _meio.Nome, 20, 7.00m, 0, 0), new(_quilo.Id, _quilo.Nome, 10, 12.50m, 0, 0)], pedido.Itens);
        Assert.Equal(265.00m, pedido.ValorTotal);
    }

    [Fact]
    public async Task MesmoEnvioEmParalelo_CriaUmPedidoSo()
    {
        var chave = Guid.NewGuid();
        var dados = Dados(Item(_meio, 20), Item(_quilo, 10));

        var respostas = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => EnviarAsync(dados, chave)));

        Assert.All(respostas, x => Assert.Equal(HttpStatusCode.Created, x.StatusCode));
        var id = Assert.Single(await ListarAsync());
        await RecusadoAsync(await EnviarAsync(Dados(Item(_meio, 21)), chave), "já foi registrado");
        Assert.Equal([id], await ListarAsync());
    }

    [Fact]
    public async Task MudarPrecoDoProduto_NaoAlteraPedidoExistente()
    {
        var pedido = await CriarAsync(Dados(Item(_meio, 1)));

        await LerAsync<ProdutoResponse>(await _http.PutAsJsonAsync(
            $"/api/produtos/{_meio.Id}", _meio with { PrecoVenda = 99m }));

        Assert.Equal(7.90m, (await ObterAsync(pedido.Id)).ValorTotal);
    }

    [Fact]
    public async Task PesoDoProduto_TravaDepoisDoPrimeiroPedido()
    {
        var livre = await _http.PutAsJsonAsync($"/api/produtos/{_quilo.Id}", _quilo with { PesoGramas = 1100 });
        Assert.Equal(HttpStatusCode.OK, livre.StatusCode);

        await CriarAsync(Dados(Item(_meio, 1)));

        await RecusadoAsync(
            await _http.PutAsJsonAsync($"/api/produtos/{_meio.Id}", _meio with { PesoGramas = 600 }), "peso");
    }

    [Fact]
    public async Task Alterar_TrocaItensDatasEQuantidades_MesmoConfirmado()
    {
        var pedido = await LerAsync<PedidoResponse>(await AcaoAsync(await CriarAsync(), "confirmar"));
        var outro = await CriarProdutoAsync("Outro", 700, 9m);

        await LerAsync<PedidoResponse>(await AlterarAsync(
            pedido, Dados(Item(_meio, 5), Item(outro, 3)) with { DataEntregaPrevista = Dia.AddDays(9) }));

        var alterado = await ObterAsync(pedido.Id);
        Assert.Equal(StatusPedido.Confirmado, alterado.Status);
        Assert.Equal(Dia.AddDays(9), alterado.DataEntregaPrevista);
        Assert.Equal([(_meio.Id, 5), (outro.Id, 3)], alterado.Itens.Select(x => (x.ProdutoId, x.Quantidade)));
    }

    [Fact]
    public async Task EdicaoComDadosAntigos_ERecusada_SemPerderAPrimeira()
    {
        var aberto = await CriarAsync();

        // Só o item muda: a versão precisa mudar mesmo assim.
        await LerAsync<PedidoResponse>(await AlterarAsync(aberto, Dados(Item(_meio, 1))));
        var segunda = await AlterarAsync(aberto, Dados(Item(_meio, 999)));

        await RecusadoAsync(segunda, "alterado");
        Assert.Equal(1, Assert.Single((await ObterAsync(aberto.Id)).Itens).Quantidade);
    }

    [Fact]
    public async Task AlteracoesSimultaneas_SoUmaVale()
    {
        var pedido = await CriarAsync();

        var respostas = await Task.WhenAll(
            Enumerable.Range(1, 8).Select(x => AlterarAsync(pedido, Dados(Item(_meio, x)))));

        Assert.Single(respostas, x => x.StatusCode == HttpStatusCode.OK);
        Assert.Equal(7, respostas.Count(x => x.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Cancelar_TravaOPedido()
    {
        var pedido = await LerAsync<PedidoResponse>(await AcaoAsync(await CriarAsync(), "cancelar"));

        Assert.Equal(StatusPedido.Cancelado, pedido.Status);
        await RecusadoAsync(await AlterarAsync(pedido, Dados(Item(_meio, 1))), "cancelado");
        await RecusadoAsync(await AcaoAsync(pedido, "confirmar"), "pendentes");
    }

    [Fact]
    public async Task Inativos_NaoEntramEmPedidoNovo_MasOsExistentesContinuam()
    {
        var pedido = await CriarAsync(Dados(Item(_meio, 1)));
        await LerAsync<ClienteResponse>(await _http.PutAsJsonAsync(
            $"/api/clientes/{_cliente.Id}", _cliente with { Ativo = false }));
        await LerAsync<ProdutoResponse>(await _http.PutAsJsonAsync(
            $"/api/produtos/{_meio.Id}", _meio with { Ativo = false }));

        await RecusadoAsync(await EnviarAsync(Dados(Item(_quilo, 1))), "cliente ativo");

        var ativo = await CriarClienteAsync("Ativo");
        await RecusadoAsync(
            await EnviarAsync(Dados(Item(_meio, 1)) with { ClienteId = ativo.Id }), "produtos ativos");

        await LerAsync<PedidoResponse>(await AlterarAsync(pedido, Dados(Item(_meio, 8))));
    }

    [Fact]
    public async Task Listar_FiltraPorStatusEPeriodo_EmOrdemDeEntrega()
    {
        var depois = await CriarAsync(Dados(Item(_meio, 1)) with { DataEntregaPrevista = Dia.AddDays(5) });
        var antes = await CriarAsync(Dados(Item(_meio, 1)) with { DataEntregaPrevista = Dia.AddDays(1) });
        var cancelado = await CriarAsync(Dados(Item(_meio, 1)) with { DataEntregaPrevista = Dia.AddDays(3) });
        await AcaoAsync(antes, "confirmar");
        await AcaoAsync(cancelado, "cancelar");

        Assert.Equal([antes.Id, cancelado.Id, depois.Id], await ListarAsync());
        Assert.Equal([antes.Id, depois.Id], await ListarAsync("&status=Pendente&status=Confirmado"));
        Assert.Equal([depois.Id], await ListarAsync("&status=Pendente"));
        Assert.Equal([cancelado.Id, depois.Id], await ListarAsync("&entregaDe=2026-12-26&entregaAte=2026-12-28"));
        Assert.Equal([antes.Id], await ListarAsync("&entregaAte=2026-12-24"));
    }

    [Fact]
    public async Task DadosIncompletos_SaoRecusadosComMensagem()
    {
        var vazio = await _http.PostAsJsonAsync("/api/pedidos", new { });

        Assert.Equal(HttpStatusCode.BadRequest, vazio.StatusCode);
        Assert.Contains("Escolha o cliente.", await vazio.Content.ReadAsStringAsync());
        await RecusadoAsync(await EnviarAsync(Dados()), "ao menos um produto");
        await RecusadoAsync(
            await EnviarAsync(Dados(Item(_meio, 1)) with { DataEntregaPrevista = Dia.AddDays(-1) }), "data de entrega");
    }

    [Fact]
    public async Task PedidoInexistente_Responde404() =>
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync("/api/pedidos/999999999")).StatusCode);

    [Fact]
    public async Task SemLogin_NaoMostraPedidos() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.CriarCliente().GetAsync("/api/pedidos")).StatusCode);
}
