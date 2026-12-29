using System.Net.Http.Json;
using GestaoMassas.Api.Autenticacao;
using GestaoMassas.Application.Comum;
using GestaoMassas.Infrastructure.Identidade;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using MysticMind.PostgresEmbed;

namespace GestaoMassas.IntegrationTests.Infra;

/// <summary>
/// Sobe um PostgreSQL real e a API completa, uma única vez para todos os testes.
/// O PostgreSQL é temporário e não exige Docker nem instalação.
/// </summary>
public class AplicacaoFixture : IAsyncLifetime
{
    public const string LoginInicial = "inicial";
    public const string Senha = "senha-somente-de-teste";

    private readonly PgServer _postgres = new("17.6.0");

    public WebApplicationFactory<Program> Api { get; private set; } = null!;

    public CalendarioDeTeste Calendario { get; } = new();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        Api = CriarApi("Testes", servicos => servicos.AddSingleton<Calendario>(Calendario));
        _ = Api.Server;
    }

    public async Task DisposeAsync()
    {
        await Api.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    /// <summary>Cria outra instância da API sobre o mesmo banco, como em um reinício.</summary>
    public WebApplicationFactory<Program> CriarApi(string ambiente, Action<IServiceCollection>? servicos = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(ambiente);
            builder.UseSetting("ConnectionStrings:Padrao", _postgres.ConnectionString);
            builder.UseSetting("Banco:AplicarMigrations", "true");
            builder.UseSetting("UsuarioInicial:Login", LoginInicial);
            builder.UseSetting("UsuarioInicial:Nome", "Usuária Inicial");
            builder.UseSetting("UsuarioInicial:Senha", Senha);

            if (servicos is not null)
                builder.ConfigureServices(servicos);
        });

    public HttpClient CriarCliente(WebApplicationFactory<Program>? api = null) =>
        (api ?? Api).CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });

    /// <summary>Cliente HTTP já autenticado com um usuário novo.</summary>
    public async Task<HttpClient> CriarClienteLogadoAsync()
    {
        var http = CriarCliente();
        var resposta = await http.PostAsJsonAsync(
            "/api/auth/login", new LoginRequest(await CriarUsuarioAsync(), Senha));

        resposta.EnsureSuccessStatusCode();
        return http;
    }

    /// <summary>Cria um usuário exclusivo do teste, para que um teste não interfira em outro.</summary>
    public async Task<string> CriarUsuarioAsync(bool ativo = true)
    {
        var login = $"usuario-{Guid.NewGuid():N}";

        await using var scope = Api.Services.CreateAsyncScope();
        var resultado = await scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>()
            .CreateAsync(new Usuario { UserName = login, Nome = "Pessoa de Teste", Ativo = ativo }, Senha);

        Assert.True(resultado.Succeeded);
        return login;
    }
}

[CollectionDefinition(Nome)]
public class AplicacaoCollection : ICollectionFixture<AplicacaoFixture>
{
    public const string Nome = "Aplicacao";
}
