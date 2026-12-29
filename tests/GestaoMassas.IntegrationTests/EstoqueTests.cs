using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using GestaoMassas.Application.Comum;
using GestaoMassas.Application.Estoque;
using GestaoMassas.Application.Produtos;
using GestaoMassas.Domain.Estoque;
using GestaoMassas.Infrastructure.Persistencia;
using GestaoMassas.IntegrationTests.Infra;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GestaoMassas.IntegrationTests;

[Collection(AplicacaoCollection.Nome)]
public class EstoqueTests(AplicacaoFixture app) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json =
        new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private HttpClient _http = null!;
    private ProdutoResponse _produto = null!;

    public async Task InitializeAsync()
    {
        _http = await app.CriarClienteLogadoAsync();
        _produto = await CriarProdutoAsync();
    }

    /// <summary>Em qualquer cenário, o saldo é igual a entradas menos saídas.</summary>
    public async Task DisposeAsync()
    {
        await using var scope = app.Api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var movimentado = await db.EstoqueMovimentacoes.Where(x => x.ProdutoId == _produto.Id)
            .SumAsync(x => x.Tipo == TipoMovimentacao.Entrada ? x.Quantidade : -x.Quantidade);

        Assert.Equal(movimentado, await db.EstoqueSaldos.Where(x => x.ProdutoId == _produto.Id)
            .SumAsync(x => x.Quantidade));
    }

    private async Task<ProdutoResponse> CriarProdutoAsync() =>
        await LerAsync<ProdutoResponse>(await _http.PostAsJsonAsync("/api/produtos", new SalvarProdutoRequest
        {
            Nome = $"Rolo {Guid.NewGuid():N}", PesoGramas = 500, PrecoVenda = 7.90m, EstoqueSeguranca = 30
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

    private LancamentoRequest Dados(TipoLancamento tipo, int quantidade, int? saldoConferido = null) => new()
    {
        Chave = Guid.NewGuid(), ProdutoId = _produto.Id, Tipo = tipo, Quantidade = quantidade,
        Motivo = "Teste", SaldoConferido = saldoConferido
    };

    private Task<HttpResponseMessage> EnviarAsync(LancamentoRequest dados, HttpClient? http = null) =>
        (http ?? _http).PostAsJsonAsync("/api/estoque/movimentacoes", dados, Json);

    private async Task<MovimentacaoResponse> LancarAsync(
        TipoLancamento tipo, int quantidade, int? saldoConferido = null) =>
        await LerAsync<MovimentacaoResponse>(await EnviarAsync(Dados(tipo, quantidade, saldoConferido)));

    private async Task<SaldoResponse?> SaldoAsync() =>
        (await _http.GetFromJsonAsync<List<SaldoResponse>>("/api/estoque", Json))!
            .SingleOrDefault(x => x.ProdutoId == _produto.Id);

    private async Task<IReadOnlyList<MovimentacaoResponse>> HistoricoAsync() =>
        (await _http.GetFromJsonAsync<ResultadoPaginado<MovimentacaoResponse>>(
            $"/api/estoque/movimentacoes?produtoId={_produto.Id}", Json))!.Itens;

    [Fact]
    public async Task ProdutoNovo_ComecaZerado_ESemHistorico()
    {
        var saldo = (await SaldoAsync())!;

        Assert.Equal((0, false, true), (saldo.Quantidade, saldo.PossuiHistorico, saldo.AbaixoDaSeguranca));
        Assert.Empty(await HistoricoAsync());
    }

    [Fact]
    public async Task Lancamentos_AtualizamOSaldo_EFicamNoHistorico()
    {
        await LancarAsync(TipoLancamento.EstoqueInicial, 50);
        await LancarAsync(TipoLancamento.AjustePositivo, 5);
        await LancarAsync(TipoLancamento.AjusteNegativo, 10);
        await LancarAsync(TipoLancamento.Perda, 3);
        await LancarAsync(TipoLancamento.Contagem, 40, saldoConferido: 42);

        var saldo = (await SaldoAsync())!;
        Assert.Equal((40, true, false), (saldo.Quantidade, saldo.PossuiHistorico, saldo.AbaixoDaSeguranca));

        Assert.Equal(
            [
                (OrigemMovimentacao.AjusteNegativo, 2, 40), (OrigemMovimentacao.Perda, 3, 42),
                (OrigemMovimentacao.AjusteNegativo, 10, 45), (OrigemMovimentacao.AjustePositivo, 5, 55),
                (OrigemMovimentacao.EstoqueInicial, 50, 50)
            ],
            (await HistoricoAsync()).Select(x => (x.Origem, x.Quantidade, x.SaldoApos)));
    }

    [Fact]
    public async Task EstoqueInicial_SoUmaVez()
    {
        await LancarAsync(TipoLancamento.EstoqueInicial, 50);

        await RecusadoAsync(await EnviarAsync(Dados(TipoLancamento.EstoqueInicial, 50)), "já tem movimentações");
        Assert.Equal(50, (await SaldoAsync())!.Quantidade);
    }

    [Fact]
    public async Task SaidaMaiorQueOSaldo_ERecusada_SemDeixarRastro()
    {
        await LancarAsync(TipoLancamento.EstoqueInicial, 5);
        var dados = Dados(TipoLancamento.Perda, 6);

        await RecusadoAsync(await EnviarAsync(dados), "negativo");
        Assert.Single(await HistoricoAsync());

        // A recusa não gasta a chave: a pessoa corrige a quantidade no mesmo formulário e envia.
        await LerAsync<MovimentacaoResponse>(await EnviarAsync(dados with { Quantidade = 5 }));
        Assert.Equal(0, (await SaldoAsync())!.Quantidade);
    }

    [Fact]
    public async Task ContagemComSaldoDesatualizado_ERecusada()
    {
        await LancarAsync(TipoLancamento.EstoqueInicial, 50);
        await LancarAsync(TipoLancamento.Perda, 2);

        await RecusadoAsync(
            await EnviarAsync(Dados(TipoLancamento.Contagem, 49, saldoConferido: 50)), "Saldo atual: 48");
    }

    [Fact]
    public async Task MesmoEnvioEmParalelo_LancaUmaVezSo()
    {
        await LancarAsync(TipoLancamento.EstoqueInicial, 50);
        var dados = Dados(TipoLancamento.Perda, 10);

        var respostas = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => EnviarAsync(dados)));

        var ids = new List<int>();
        foreach (var resposta in respostas)
            ids.Add((await LerAsync<MovimentacaoResponse>(resposta)).Id);
        Assert.Single(ids.Distinct());
        Assert.Equal(40, (await SaldoAsync())!.Quantidade);
        Assert.Equal(2, (await HistoricoAsync()).Count);
    }

    [Fact]
    public async Task MesmaChaveComOutrosDados_OuOutroUsuario_ERecusada()
    {
        var dados = Dados(TipoLancamento.EstoqueInicial, 50);
        await LerAsync<MovimentacaoResponse>(await EnviarAsync(dados));

        await RecusadoAsync(await EnviarAsync(dados with { Quantidade = 60 }), "já foi registrado");
        await RecusadoAsync(await EnviarAsync(dados, await app.CriarClienteLogadoAsync()), "já foi registrado");
        Assert.Equal(50, (await SaldoAsync())!.Quantidade);
    }

    [Fact]
    public async Task SaidasSimultaneas_NaoPassamDoSaldo()
    {
        await LancarAsync(TipoLancamento.EstoqueInicial, 5);

        var respostas = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(_ => EnviarAsync(Dados(TipoLancamento.Perda, 1))));

        Assert.Equal(5, respostas.Count(x => x.StatusCode == HttpStatusCode.OK));
        Assert.Equal(3, respostas.Count(x => x.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(0, (await SaldoAsync())!.Quantidade);
    }

    [Fact]
    public async Task PrimeirosLancamentosSimultaneos_SomamTodos()
    {
        var respostas = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(_ => EnviarAsync(Dados(TipoLancamento.AjustePositivo, 3))));

        Assert.All(respostas, x => Assert.Equal(HttpStatusCode.OK, x.StatusCode));
        Assert.Equal(24, (await SaldoAsync())!.Quantidade);
    }

    [Fact]
    public async Task PesoDoProduto_TravaDepoisDaPrimeiraMovimentacao()
    {
        await LancarAsync(TipoLancamento.EstoqueInicial, 1);

        await RecusadoAsync(await _http.PutAsJsonAsync(
            $"/api/produtos/{_produto.Id}", _produto with { PesoGramas = 600 }), "peso");
    }

    [Fact]
    public async Task ProdutoInativo_SoApareceEnquantoTemEstoque()
    {
        await LancarAsync(TipoLancamento.EstoqueInicial, 4);
        await LerAsync<ProdutoResponse>(await _http.PutAsJsonAsync(
            $"/api/produtos/{_produto.Id}", _produto with { Ativo = false }));

        Assert.False((await SaldoAsync())!.AbaixoDaSeguranca);
        await LancarAsync(TipoLancamento.Perda, 4);
        Assert.Null(await SaldoAsync());
    }

    [Fact]
    public async Task Banco_RecusaSaldoNegativo_MesmoSemPassarPelasRegras()
    {
        await LancarAsync(TipoLancamento.EstoqueInicial, 5);
        await using var scope = app.Api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await Assert.ThrowsAsync<Npgsql.PostgresException>(() => db.EstoqueSaldos
            .Where(x => x.ProdutoId == _produto.Id)
            .ExecuteUpdateAsync(x => x.SetProperty(s => s.Quantidade, -1)));
    }

    [Fact]
    public async Task DadosIncompletos_SaoRecusadosComMensagem()
    {
        var vazio = await _http.PostAsJsonAsync("/api/estoque/movimentacoes", new { });
        var texto = await vazio.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, vazio.StatusCode);
        Assert.Contains("Informe o motivo.", texto);
        Assert.Contains("Informe a chave", texto);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await EnviarAsync(Dados(TipoLancamento.EstoqueInicial, 1) with { Motivo = "  " })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await EnviarAsync(Dados(TipoLancamento.Contagem, 1))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await EnviarAsync(
            Dados(TipoLancamento.EstoqueInicial, 1) with { ProdutoId = 999_999_999 })).StatusCode);
    }

    [Fact]
    public async Task SemLogin_NaoMostraNemLanca()
    {
        var anonimo = app.CriarCliente();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync("/api/estoque")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await EnviarAsync(Dados(TipoLancamento.EstoqueInicial, 1), anonimo)).StatusCode);
    }
}
