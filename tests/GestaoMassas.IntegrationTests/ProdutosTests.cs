using System.Net;
using System.Net.Http.Json;
using GestaoMassas.Application.Produtos;
using GestaoMassas.IntegrationTests.Infra;
using Microsoft.AspNetCore.Mvc;

namespace GestaoMassas.IntegrationTests;

[Collection(AplicacaoCollection.Nome)]
public class ProdutosTests(AplicacaoFixture app) : IAsyncLifetime
{
    private readonly string _marca = Guid.NewGuid().ToString("N");
    private HttpClient _http = null!;

    public async Task InitializeAsync() => _http = await app.CriarClienteLogadoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private Task<HttpResponseMessage> EnviarAsync(string nome, int peso = 500, decimal preco = 7.90m) =>
        _http.PostAsJsonAsync("/api/produtos", new SalvarProdutoRequest
        {
            Nome = $"{nome} {_marca}", PesoGramas = peso, PrecoVenda = preco, EstoqueSeguranca = 30
        });

    private async Task<ProdutoResponse> CriarAsync(string nome, int peso = 500)
    {
        var resposta = await EnviarAsync(nome, peso);
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return (await _http.GetFromJsonAsync<ProdutoResponse>(resposta.Headers.Location))!;
    }

    private Task<HttpResponseMessage> AlterarAsync(ProdutoResponse produto) =>
        _http.PutAsJsonAsync($"/api/produtos/{produto.Id}", produto);

    private static async Task<string?> MensagemAsync(HttpResponseMessage resposta) =>
        (await resposta.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail;

    [Fact]
    public async Task Criar_GravaTodosOsCampos()
    {
        var produto = await CriarAsync("Rolo");

        Assert.Equal(new ProdutoResponse(produto.Id, $"Rolo {_marca}", 500, 7.90m, 30, true), produto);
    }

    [Fact]
    public async Task Atualizar_AlteraTudoEInativa()
    {
        var produto = await CriarAsync("Antes");
        var alterado = new ProdutoResponse(produto.Id, $"Depois {_marca}", 1000, 1234.56m, 0, false);

        Assert.Equal(HttpStatusCode.OK, (await AlterarAsync(alterado)).StatusCode);

        Assert.Equal(alterado, await _http.GetFromJsonAsync<ProdutoResponse>($"/api/produtos/{produto.Id}"));
    }

    [Fact]
    public async Task NomeRepetido_ERecusado_AoCriarEAoEditar()
    {
        await CriarAsync("Rolo Clássico");
        var outro = await CriarAsync("Outro");

        var criar = await EnviarAsync("ROLO CLASSICO");
        var editar = await AlterarAsync(outro with { Nome = $"rolo clássico {_marca}" });

        Assert.Equal(HttpStatusCode.Conflict, criar.StatusCode);
        Assert.Equal("Já existe um produto com esse nome.", await MensagemAsync(criar));
        Assert.Equal(HttpStatusCode.Conflict, editar.StatusCode);
    }

    [Fact]
    public async Task ManterOProprioNome_AoEditar_EPermitido()
    {
        var produto = await CriarAsync("Mesmo nome");

        Assert.Equal(HttpStatusCode.OK, (await AlterarAsync(produto with { PrecoVenda = 9m })).StatusCode);
    }

    [Fact]
    public async Task CriacoesSimultaneas_GravamUmSoProduto()
    {
        var respostas = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => EnviarAsync("Simultâneo")));

        Assert.Single(respostas, x => x.StatusCode == HttpStatusCode.Created);
        Assert.Equal(7, respostas.Count(x => x.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Listar_TrazAtivosPrimeiro_DoMaisLeveAoMaisPesado()
    {
        var pesado = await CriarAsync("Pesado", 1000);
        var leve = await CriarAsync("Leve", 500);
        var inativo = await CriarAsync("Inativo", 100);
        await AlterarAsync(inativo with { Ativo = false });

        var lista = await _http.GetFromJsonAsync<List<ProdutoResponse>>("/api/produtos");

        Assert.Equal([leve.Id, pesado.Id, inativo.Id],
            lista!.Where(x => x.Nome.EndsWith(_marca)).Select(x => x.Id));
    }

    [Fact]
    public async Task CampoAusente_ERecusado_ENaoViraZero()
    {
        var resposta = await _http.PostAsJsonAsync("/api/produtos", new { nome = $"Incompleto {_marca}" });

        var texto = await resposta.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Contains("Informe o peso do produto.", texto);
        Assert.Contains("Informe o estoque de segurança.", texto);
    }

    [Fact]
    public async Task ValorInvalido_ERecusadoComMensagem()
    {
        var resposta = await EnviarAsync("Grátis", preco: 0);

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.StartsWith("O preço deve ser maior que zero", await MensagemAsync(resposta));
    }

    [Fact]
    public async Task ProdutoInexistente_Responde404ComMensagem()
    {
        var resposta = await _http.GetAsync("/api/produtos/999999999");

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        Assert.Equal("Produto não encontrado.", await MensagemAsync(resposta));
    }

    [Fact]
    public async Task SemLogin_NaoMostraProdutos() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.CriarCliente().GetAsync("/api/produtos")).StatusCode);
}
