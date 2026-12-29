using System.Net;
using System.Net.Http.Json;
using GestaoMassas.Api.Autenticacao;
using GestaoMassas.Infrastructure.Identidade;
using GestaoMassas.IntegrationTests.Infra;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace GestaoMassas.IntegrationTests;

[Collection(AplicacaoCollection.Nome)]
public class AutenticacaoTests(AplicacaoFixture app)
{
    private static Task<HttpResponseMessage> EntrarAsync(HttpClient cliente, string login, string senha) =>
        cliente.PostAsJsonAsync("/api/auth/login", new LoginRequest(login, senha));

    [Fact]
    public async Task Login_ComCredenciaisCorretas_AbreSessao()
    {
        var cliente = app.CriarCliente();
        var login = await app.CriarUsuarioAsync();

        var resposta = await EntrarAsync(cliente, login, AplicacaoFixture.Senha);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var usuario = await cliente.GetFromJsonAsync<UsuarioLogadoResponse>("/api/auth/eu");
        Assert.Equal("Pessoa de Teste", usuario!.Nome);
    }

    [Fact]
    public async Task Login_EmiteCookieProtegido()
    {
        var resposta = await EntrarAsync(
            app.CriarCliente(), await app.CriarUsuarioAsync(), AplicacaoFixture.Senha);

        var cookie = Assert.Single(resposta.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith(CookieDeLogin.Nome + "=", cookie);
        Assert.Contains("httponly", cookie);
        Assert.Contains("secure", cookie);
        Assert.Contains("samesite=strict", cookie);
    }

    [Fact]
    public async Task Login_Recusado_RespondeIgualParaSenhaErradaUsuarioInexistenteEInativo()
    {
        var cliente = app.CriarCliente();

        HttpResponseMessage[] respostas =
        [
            await EntrarAsync(cliente, await app.CriarUsuarioAsync(), "senha-errada"),
            await EntrarAsync(cliente, "nao-existe", AplicacaoFixture.Senha),
            await EntrarAsync(cliente, await app.CriarUsuarioAsync(ativo: false), AplicacaoFixture.Senha)
        ];

        Assert.All(respostas, r => Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode));
        Assert.All(respostas, r => Assert.False(r.Headers.Contains("Set-Cookie")));

        var mensagens = new List<string?>();
        foreach (var resposta in respostas)
            mensagens.Add((await resposta.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ProblemDetails>())!.Detail);
        Assert.Single(mensagens.Distinct());
    }

    [Fact]
    public async Task Login_AposCincoSenhasErradas_BloqueiaAteASenhaCorreta()
    {
        var cliente = app.CriarCliente();
        var login = await app.CriarUsuarioAsync();

        for (var i = 0; i < 5; i++)
            await EntrarAsync(cliente, login, "senha-errada");

        var resposta = await EntrarAsync(cliente, login, AplicacaoFixture.Senha);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Login_SemDados_RespondeErroDeValidacao()
    {
        var resposta = await EntrarAsync(app.CriarCliente(), "", "");

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Contains("Informe a senha.", await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Logout_EncerraASessao()
    {
        var cliente = app.CriarCliente();
        await EntrarAsync(cliente, await app.CriarUsuarioAsync(), AplicacaoFixture.Senha);

        var saida = await cliente.PostAsync("/api/auth/logout", null);

        Assert.Equal(HttpStatusCode.NoContent, saida.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.GetAsync("/api/auth/eu")).StatusCode);
    }

    [Fact]
    public async Task Sessao_ContinuaValidaAposReinicioDaAplicacao()
    {
        var resposta = await EntrarAsync(
            app.CriarCliente(), await app.CriarUsuarioAsync(), AplicacaoFixture.Senha);
        var cookie = resposta.Headers.GetValues("Set-Cookie").Single().Split(';')[0];

        await using var reiniciada = app.CriarApi("Testes");
        var requisicao = new HttpRequestMessage(HttpMethod.Get, "/api/auth/eu");
        requisicao.Headers.Add("Cookie", cookie);

        Assert.Equal(HttpStatusCode.OK, (await app.CriarCliente(reiniciada).SendAsync(requisicao)).StatusCode);
    }

    [Fact]
    public async Task Sessao_DeUsuarioDesativado_EEncerradaNaRevalidacao()
    {
        await using var api = app.CriarApi("Testes", servicos =>
            servicos.PostConfigure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero));
        var cliente = app.CriarCliente(api);
        var login = await app.CriarUsuarioAsync();
        await EntrarAsync(cliente, login, AplicacaoFixture.Senha);
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/api/auth/eu")).StatusCode);

        await using (var scope = api.Services.CreateAsyncScope())
        {
            var usuarios = scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
            var usuario = await usuarios.FindByNameAsync(login);
            usuario!.Ativo = false;
            await usuarios.UpdateAsync(usuario);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.GetAsync("/api/auth/eu")).StatusCode);
    }
}
