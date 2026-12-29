using Microsoft.AspNetCore.Http;
using System.Net;
using System.Net.Http.Json;
using GestaoMassas.Domain.Comum;
using GestaoMassas.Infrastructure.Identidade;
using GestaoMassas.Infrastructure.Persistencia;
using GestaoMassas.IntegrationTests.Infra;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GestaoMassas.IntegrationTests;

[Collection(AplicacaoCollection.Nome)]
public class AplicacaoTests(AplicacaoFixture app)
{
    [Fact]
    public async Task Health_ConfirmaAcessoAoBanco()
    {
        var resposta = await app.CriarCliente().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("Healthy", await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Migrations_EstaoEmDiaComOModelo()
    {
        await using var scope = app.Api.Services.CreateAsyncScope();
        var banco = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database;

        Assert.False(banco.HasPendingModelChanges());
        Assert.Empty(await banco.GetPendingMigrationsAsync());
    }

    [Fact]
    public async Task UsuarioInicial_NaoEDuplicadoAoReiniciar()
    {
        await using var reiniciada = app.CriarApi("Testes");
        await using var scope = reiniciada.Services.CreateAsyncScope();
        var usuarios = scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>().Users;

        Assert.Equal(1, await usuarios.CountAsync(x => x.UserName == AplicacaoFixture.LoginInicial));
    }

    [Fact]
    public async Task RotaProtegida_SemLogin_Responde401SemRedirecionar()
    {
        var resposta = await app.CriarCliente().GetAsync("/api/auth/eu");

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        Assert.Null(resposta.Headers.Location);
    }

    [Fact]
    public void TodaRotaDaApi_ExigeLogin_ExcetoAsConhecidas()
    {
        var anonimas = app.Api.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(x => x.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(x => x.RoutePattern.RawText!.TrimStart('/'))
            .Distinct()
            .Order(StringComparer.Ordinal);

        Assert.Equal(["api/auth/login", "api/{**rota}", "health", "{*path:nonfile}"], anonimas);
    }

    [Fact]
    public async Task RotaDeApiInexistente_Responde404()
    {
        var resposta = await app.CriarCliente().GetAsync("/api/nao-existe");

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    [Theory]
    [InlineData("regra", HttpStatusCode.Conflict, "Mensagem para a pessoa.")]
    [InlineData("inesperado", HttpStatusCode.InternalServerError, "Ocorreu um erro inesperado. Tente novamente em instantes.")]
    public async Task Erros_MostramSomenteMensagensDeNegocio(string tipo, HttpStatusCode status, string mensagem)
    {
        await using var api = app.CriarApi("Testes", servicos =>
            servicos.AddSingleton<IStartupFilter, RotasQueFalham>());

        var resposta = await app.CriarCliente(api).GetAsync($"/falha/{tipo}");

        Assert.Equal(status, resposta.StatusCode);
        Assert.Equal(mensagem, (await resposta.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail);
    }

    /// <summary>Middleware só de teste, depois do tratamento de erros da aplicação.</summary>
    private sealed class RotasQueFalham : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => builder =>
        {
            builder.UseExceptionHandler();
            builder.Use((HttpContext contexto, RequestDelegate proximo) => contexto.Request.Path.Value switch
            {
                "/falha/regra" => throw new RegraNegocioException("Mensagem para a pessoa."),
                "/falha/inesperado" => throw new InvalidOperationException("Detalhe interno sigiloso."),
                _ => proximo(contexto)
            });
            next(builder);
        };
    }
}
