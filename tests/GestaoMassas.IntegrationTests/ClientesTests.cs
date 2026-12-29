using System.Net;
using System.Net.Http.Json;
using GestaoMassas.Application.Clientes;
using GestaoMassas.Application.Comum;
using GestaoMassas.IntegrationTests.Infra;
using Microsoft.AspNetCore.Mvc;

namespace GestaoMassas.IntegrationTests;

[Collection(AplicacaoCollection.Nome)]
public class ClientesTests(AplicacaoFixture app) : IAsyncLifetime
{
    // Faz parte dos nomes criados aqui, para isolar as pesquisas de cada teste.
    private readonly string _marca = Guid.NewGuid().ToString("N");
    private HttpClient _http = null!;

    public async Task InitializeAsync() => _http = await app.CriarClienteLogadoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<ClienteResponse> CriarAsync(string nome, string? telefone = null)
    {
        var resposta = await _http.PostAsJsonAsync(
            "/api/clientes", new SalvarClienteRequest { Nome = $"{nome} {_marca}", Telefone = telefone });

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<ClienteResponse>())!;
    }

    private async Task<ResultadoPaginado<ClienteResponse>> ListarAsync(string pesquisa, string outros = "") =>
        (await _http.GetFromJsonAsync<ResultadoPaginado<ClienteResponse>>(
            $"/api/clientes?pesquisa={Uri.EscapeDataString(pesquisa)}{outros}"))!;

    [Fact]
    public async Task Criar_GravaTodosOsCampos()
    {
        var resposta = await _http.PostAsJsonAsync("/api/clientes", new SalvarClienteRequest
        {
            Nome = "Lanchonete da Praça",
            Telefone = "(19) 3333-4444",
            Endereco = "Rua A, 10",
            Observacoes = "Entregar pela manhã"
        });

        var gravado = await _http.GetFromJsonAsync<ClienteResponse>(resposta.Headers.Location);
        Assert.Equal(
            new ClienteResponse(gravado!.Id, "Lanchonete da Praça", "(19) 3333-4444", "Rua A, 10", "Entregar pela manhã", true),
            gravado);
    }

    [Fact]
    public async Task Atualizar_AlteraEInativa()
    {
        var cliente = await CriarAsync("Antes", "111");

        var resposta = await _http.PutAsJsonAsync($"/api/clientes/{cliente.Id}",
            new AtualizarClienteRequest { Nome = "Depois", Ativo = false });

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal(new ClienteResponse(cliente.Id, "Depois", null, null, null, false),
            await _http.GetFromJsonAsync<ClienteResponse>($"/api/clientes/{cliente.Id}"));
    }

    [Theory]
    [InlineData("pastelaria joao")]
    [InlineData("JOÃO")]
    public async Task Pesquisa_IgnoraAcentosEMaiusculas(string termo)
    {
        var cliente = await CriarAsync("Pastelaria João");
        await CriarAsync("Mercado Central");

        // O nome completo inclui a marca: "Pastelaria João <marca>".
        var resultado = await ListarAsync($"{termo} {_marca}");

        Assert.Equal(cliente.Id, Assert.Single(resultado.Itens).Id);
    }

    [Theory]
    [InlineData("(19) 98877")]
    [InlineData("9887766")]
    [InlineData("98877-66")]
    public async Task Pesquisa_EncontraTelefoneComOuSemFormatacao(string inicio)
    {
        var final = Random.Shared.Next(10, 99);
        var cliente = await CriarAsync("Com telefone", $"(19) 98877-66{final}");

        var resultado = await ListarAsync(inicio, "&tamanhoPagina=100");

        Assert.Contains(resultado.Itens, x => x.Id == cliente.Id);
    }

    [Fact]
    public async Task Pesquisa_TrataCuringasComoTexto()
    {
        await CriarAsync("Sem curinga");

        Assert.Empty((await ListarAsync($"%{_marca}")).Itens);
    }

    [Fact]
    public async Task Listar_FiltraPorSituacao()
    {
        var ativo = await CriarAsync("A");
        var inativo = await CriarAsync("B");
        await _http.PutAsJsonAsync($"/api/clientes/{inativo.Id}",
            new AtualizarClienteRequest { Nome = inativo.Nome, Ativo = false });

        Assert.Equal([ativo.Id], (await ListarAsync(_marca, "&ativo=true")).Itens.Select(x => x.Id));
        Assert.Equal([inativo.Id], (await ListarAsync(_marca, "&ativo=false")).Itens.Select(x => x.Id));
        Assert.Equal(2, (await ListarAsync(_marca)).Total);
    }

    [Fact]
    public async Task Listar_PaginaEmOrdemAlfabetica()
    {
        foreach (var nome in new[] { "Carla", "Álvaro", "Bruno" })
            await CriarAsync(nome);

        var primeira = await ListarAsync(_marca, "&tamanhoPagina=2");
        var segunda = await ListarAsync(_marca, "&tamanhoPagina=2&pagina=2");

        Assert.Equal(3, primeira.Total);
        Assert.Equal(["Álvaro", "Bruno", "Carla"],
            primeira.Itens.Concat(segunda.Itens).Select(x => x.Nome.Split(' ')[0]));
    }

    [Fact]
    public async Task DadosInvalidos_SaoRecusadosComMensagem()
    {
        var semNome = await _http.PostAsJsonAsync("/api/clientes", new { nome = "  " });
        var longo = await _http.PostAsJsonAsync("/api/clientes", new { nome = new string('a', 151) });
        var pagina = await _http.GetAsync("/api/clientes?tamanhoPagina=101");

        Assert.Equal(HttpStatusCode.BadRequest, semNome.StatusCode);
        Assert.Contains("Informe o nome do cliente.", await semNome.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, longo.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, pagina.StatusCode);
    }

    [Fact]
    public async Task Atualizar_SemInformarSituacao_NaoInativaPorEngano()
    {
        var cliente = await CriarAsync("Continua ativo");

        var resposta = await _http.PutAsJsonAsync($"/api/clientes/{cliente.Id}", new { nome = "Outro" });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal(cliente, await _http.GetFromJsonAsync<ClienteResponse>($"/api/clientes/{cliente.Id}"));
    }

    [Fact]
    public async Task ClienteInexistente_Responde404ComMensagem()
    {
        var resposta = await _http.GetAsync("/api/clientes/999999999");

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        Assert.Equal("Cliente não encontrado.",
            (await resposta.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail);
    }

    [Fact]
    public async Task SemLogin_NaoMostraClientes() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.CriarCliente().GetAsync("/api/clientes")).StatusCode);
}
